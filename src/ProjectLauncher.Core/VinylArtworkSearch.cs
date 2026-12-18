using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>One record found: the texture cut out of a photo, the photo it came from, and why it is rated so.</summary>
public sealed record VinylCandidate(string Key, VinylImageRef Origin, ExtractedDisc Extracted, DiscEvaluation Evaluation, int DiscCount,
    int OriginalWidth, int OriginalHeight)
{
    /// <summary>The downloaded photo, kept in memory while the window is open (to compare and to reprocess).</summary>
    public required byte[] OriginalBytes { get; init; }
    public required string OriginalExtension { get; init; }
    public required string OriginalHash { get; init; }
    public byte[] ProcessedPng => _png ??= Extracted.Png();
    private byte[]? _png;
    public DetectedDisc Disc => Extracted.Disc;
    public int Resolution => Extracted.Texture.Width;
    /// <summary>Shown among the results: never an optical disc or a lone label, and uncertain ones only when asked.</summary>
    public bool Valid => Evaluation.Confidence != DiscConfidence.Invalid;
}

/// <summary>What the search is doing, for the window's status line.</summary>
public sealed record VinylSearchProgress(string Stage, string Spanish, string English, int Images, int Analysed, int Found, int Requests);

/// <summary>
/// The numbers of one search (section 9): candidates, records identified, usable ones, false positives (round objects
/// that were not records), requests per provider, time searching and processing, and memory.
/// </summary>
public sealed record VinylSearchReport
{
    public VinylSearchLevel Level { get; init; }
    public int Images { get; init; }
    public int Downloaded { get; init; }
    public int Duplicates { get; init; }
    public int WithoutDisc { get; init; }
    public int Discs { get; init; }
    public int Usable { get; init; }
    public int Rejected { get; init; }
    public int Uncertain { get; init; }
    public IReadOnlyDictionary<string, int> Requests { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, string> Errors { get; init; } = new Dictionary<string, string>();
    public TimeSpan Searching { get; init; }
    public TimeSpan Processing { get; init; }
    public long PeakMemory { get; init; }
    public bool Cancelled { get; init; }
    public int TotalRequests => Requests.Values.Sum();
}

/// <summary>What the search needs from the launcher: the network, the keys, a decoder and where to count paid requests.</summary>
public sealed record VinylSearchServices(HttpClient Api, HttpClient Web, Func<string, string?> Credential, Func<byte[], string, RgbaImage?> Decode,
    IVinylUsage Usage)
{
    /// <summary>Overrides the downloads (tests).</summary>
    public Func<VinylImageRef, CancellationToken, Task<(byte[] Bytes, string Extension)>>? Download { get; init; }
}

/// <summary>
/// The record search (sections 3 to 8): every enabled source in the user's order, from the exact editions (Discogs,
/// MusicBrainz) to the shops and the general web search, deeper at each level and only while not enough records were
/// found. Every image goes through the detection; each record found is handed over as soon as it is ready. One
/// source's failure never stops the others. Downloads and analyses run in the background with limits, and everything
/// stops when the search is cancelled.
/// </summary>
public sealed class VinylArtworkSearch
{
    private readonly VinylSearchServices _services;
    private readonly VinylSearchSettings _settings;
    private readonly ConcurrentDictionary<string, int> _requests = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _errors = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _seenUrls = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _seenHashes = new(StringComparer.Ordinal);
    private readonly List<ulong> _seenLooks = [];
    private readonly ConcurrentBag<VinylCandidate> _found = [];
    private readonly SemaphoreSlim _downloads;
    private readonly SemaphoreSlim _analyses;
    private readonly List<Task> _work = [];
    private readonly Stopwatch _processing = new();
    private int _processingRuns;
    private int _images, _downloaded, _duplicates, _withoutDisc, _discs, _rejected, _uncertain;
    private long _peak;
    private int _braveUsed;
    private CancellationToken _token;

    /// <summary>Each record found, from a background thread, as soon as it is ready.</summary>
    public Action<VinylCandidate>? Found { get; init; }
    public Action<VinylSearchProgress>? Progress { get; init; }
    /// <summary>One line per provider error, without keys or addresses.</summary>
    public Action<string>? Diagnostics { get; init; }

    public VinylArtworkSearch(VinylSearchServices services, VinylSearchSettings settings)
    {
        _services = services;
        _settings = settings.Normalised();
        _downloads = new SemaphoreSlim(_settings.Downloads);
        _analyses = new SemaphoreSlim(_settings.Analyses);
    }

    public IReadOnlyList<VinylCandidate> Candidates => _found.ToArray();

    /// <summary>
    /// Searches at <paramref name="level"/>; a quick search that finds too little goes on as an extended one when the
    /// settings allow it. Images already looked at by an earlier run of this object are not looked at again.
    /// </summary>
    public async Task<VinylSearchReport> RunAsync(VinylAlbum album, VinylSearchLevel level, CancellationToken cancellation)
    {
        var watch = Stopwatch.StartNew();
        _token = cancellation;
        var metadata = new VinylMetadata();
        bool cancelled = false;
        var reached = level;
        try
        {
            await Pass(album, metadata, level, cancellation).ConfigureAwait(false);
            if (level == VinylSearchLevel.Quick && _settings.Escalate && Usable() < _settings.Enough)
            {
                reached = VinylSearchLevel.Extended;
                Report("escalate", "Pocos resultados: se amplía la búsqueda…", "Few results: widening the search…");
                await Pass(album, metadata, VinylSearchLevel.Extended, cancellation).ConfigureAwait(false);
            }
            await Drain().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            cancelled = true;
            try { await Drain().ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        watch.Stop();
        return new VinylSearchReport
        {
            Level = reached, Images = _images, Downloaded = _downloaded, Duplicates = _duplicates, WithoutDisc = _withoutDisc, Discs = _discs,
            Usable = Usable(), Rejected = _rejected, Uncertain = _uncertain, Requests = new Dictionary<string, int>(_requests),
            Errors = new Dictionary<string, string>(_errors), Searching = watch.Elapsed, Processing = _processing.Elapsed,
            PeakMemory = Math.Max(_peak, GC.GetTotalMemory(false)), Cancelled = cancelled
        };

        async Task Drain()
        {
            Task[] pending;
            lock (_work)
                pending = _work.ToArray();
            await Task.WhenAll(pending).ConfigureAwait(false);
        }
    }

    private int Usable() => _found.Count(item => item.Evaluation.Confidence is DiscConfidence.High or DiscConfidence.Medium);

    private bool Enough(VinylSearchLevel level) => level != VinylSearchLevel.Deep && Usable() >= _settings.Enough;

    private void Report(string stage, string spanish, string english) =>
        Progress?.Invoke(new VinylSearchProgress(stage, spanish, english, _images, _discs + _withoutDisc, _found.Count, _requests.Values.Sum()));

    private void Count(string provider) => _requests.AddOrUpdate(provider, 1, (_, count) => count + 1);

    private void Fail(string source, Exception error)
    {
        var kind = error is BraveQuotaException ? ProviderOutcomeKind.Throttled : ArtworkProviders.Classify(error);
        string text = error switch
        {
            BraveQuotaException => "quota",
            BraveRejectedException rejected => "rejected " + rejected.Code,
            HttpRequestException { StatusCode: { } status } => $"HTTP {(int)status}",
            _ => kind.ToString()
        };
        _errors[source] = text;
        Diagnostics?.Invoke($"Vinyl search: source {source} failed: {kind} ({text}).");
        if (VinylSources.Find(source) is { } known && ArtworkProviders.Find(known.Id) is not null)
            ProviderHealth.Report(new ProviderOutcome(known.Id, kind, 0));
    }

    // ---- One pass over the sources ----

    private async Task Pass(VinylAlbum album, VinylMetadata metadata, VinylSearchLevel level, CancellationToken cancellation)
    {
        int braveBudget = _settings.BraveBudget(level);
        foreach (var setting in _settings.Ordered().Where(item => item.Enabled))
        {
            cancellation.ThrowIfCancellationRequested();
            if (VinylSources.Find(setting.Id) is not { } source)
                continue;
            if (Enough(level))
                break;
            try
            {
                switch (source.Group)
                {
                    case VinylSourceGroup.Discogs:
                        await DiscogsPass(album, metadata, level, cancellation).ConfigureAwait(false);
                        break;
                    case VinylSourceGroup.MusicBrainz:
                        await MusicBrainzPass(album, metadata, level, cancellation).ConfigureAwait(false);
                        break;
                    case VinylSourceGroup.GameStores or VinylSourceGroup.Databases or VinylSourceGroup.MusicStores:
                        if (Wanted(source, album, level))
                            foreach (string domain in source.Domains)
                                await SitePass(source, domain, album, braveBudget, cancellation).ConfigureAwait(false);
                        break;
                    case VinylSourceGroup.OfficialStores:
                        if (level != VinylSearchLevel.Quick)
                            foreach (string domain in metadata.Get(VinylMetadata.OfficialDomain).Concat(_settings.CustomDomains)
                                .Distinct(StringComparer.OrdinalIgnoreCase).Take(level == VinylSearchLevel.Deep ? 8 : 3))
                                await SitePass(source, domain, album, braveBudget, cancellation).ConfigureAwait(false);
                        break;
                    case VinylSourceGroup.WebSearch:
                        await WebPass(source, album, metadata, level, braveBudget, cancellation).ConfigureAwait(false);
                        break;
                    case VinylSourceGroup.Unofficial:
                        await BingPass(album, cancellation).ConfigureAwait(false);
                        break;
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { throw; }
            catch (Exception error) when (error is HttpRequestException or IOException or JsonException or UnauthorizedAccessException
                or MetadataThrottledException or InvalidDataException or ArgumentException or OperationCanceledException or TimeoutException)
            {
                Fail(source.Id, error);
            }
            // The images of this source are looked at before deciding whether the next one is needed.
            await Settle(cancellation).ConfigureAwait(false);
        }
    }

    /// <summary>Which shops a level asks: game shops for soundtracks first; the others from the extended search on.</summary>
    private static bool Wanted(VinylSource source, VinylAlbum album, VinylSearchLevel level)
    {
        bool game = album.Soundtrack || album.GameTitle is not null;
        return level switch
        {
            VinylSearchLevel.Deep => true,
            VinylSearchLevel.Extended => game || source.Group != VinylSourceGroup.GameStores,
            _ => game && source.Group == VinylSourceGroup.GameStores
        } && (source.Id != "vgmdb" || game);
    }

    private async Task DiscogsPass(VinylAlbum album, VinylMetadata metadata, VinylSearchLevel level, CancellationToken cancellation)
    {
        if (_services.Credential("discogs") is not { Length: > 0 } token)
        {
            _errors["discogs"] = "needs-credential";
            return;
        }
        Report("discogs", "Buscando ediciones en vinilo en Discogs…", "Searching vinyl editions on Discogs…");
        var releases = await DiscogsVinyl.ReleasesAsync(_services.Api, token, album, metadata, () => Count("discogs"), cancellation).ConfigureAwait(false);
        // Five editions first, then ten and twenty while not enough records are found.
        int limit = level switch { VinylSearchLevel.Deep => 20, VinylSearchLevel.Extended => 10, _ => 5 };
        int opened = 0;
        foreach (int step in new[] { 5, 10, 20 })
        {
            if (step > limit && opened > 0)
                break;
            foreach (var release in releases.Skip(opened).Take(Math.Min(step, limit) - opened))
            {
                cancellation.ThrowIfCancellationRequested();
                opened++;
                try
                {
                    var images = await DiscogsVinyl.ImagesAsync(_services.Api, token, release, album, metadata, () => Count("discogs"), cancellation).ConfigureAwait(false);
                    foreach (var image in images.OrderBy(item => item.Priority))
                        Enqueue(image, cancellation);
                }
                catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or JsonException or IOException or OperationCanceledException)
                {
                    Fail("discogs", error);
                }
            }
            await Settle(cancellation).ConfigureAwait(false);
            if (Enough(level) || opened >= releases.Count)
                break;
        }
    }

    private async Task MusicBrainzPass(VinylAlbum album, VinylMetadata metadata, VinylSearchLevel level, CancellationToken cancellation)
    {
        Report("musicbrainz", "Buscando en MusicBrainz y Cover Art Archive…", "Searching MusicBrainz and the Cover Art Archive…");
        var releases = await MusicBrainzVinyl.ReleasesAsync(_services.Api, album, metadata, () => Count("musicbrainz"), cancellation).ConfigureAwait(false);
        int limit = level switch { VinylSearchLevel.Deep => 16, VinylSearchLevel.Extended => 8, _ => 4 };
        // The catalogue numbers and official sites of the first editions feed the other searches.
        foreach (var release in releases.Where(item => item.Format == MusicFormat.Vinyl).Take(level == VinylSearchLevel.Quick ? 1 : 2))
        {
            try { await MusicBrainzVinyl.DetailsAsync(_services.Api, release, metadata, () => Count("musicbrainz"), cancellation).ConfigureAwait(false); }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or JsonException or MetadataThrottledException or OperationCanceledException)
            {
                Fail("musicbrainz", error);
            }
        }
        foreach (var release in releases.Take(limit))
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                foreach (var image in (await MusicBrainzVinyl.ImagesAsync(_services.Api, release, album, () => Count("coverartarchive"), cancellation).ConfigureAwait(false))
                    .Take(level == VinylSearchLevel.Deep ? 20 : 8))
                    Enqueue(image, cancellation);
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or JsonException or IOException or OperationCanceledException or MetadataThrottledException)
            {
                Fail("musicbrainz", error);
            }
            if (Enough(level))
                break;
        }
    }

    /// <summary>A Brave request within the album's and the month's budget; null when the budget or the key is missing.</summary>
    private async Task<IReadOnlyList<BraveImage>?> Brave(string terms, int budget, CancellationToken cancellation)
    {
        if (_services.Credential("brave") is not { Length: > 0 } key)
        {
            _errors["brave"] = "needs-credential";
            return null;
        }
        if (_braveUsed >= budget)
            return null;
        if (_services.Usage.Used("brave") >= _settings.BraveMonthly)
        {
            _errors["brave"] = "monthly-limit";
            return null;
        }
        if (_errors.TryGetValue("brave", out var known) && (known == "quota" || known.StartsWith("rejected", StringComparison.Ordinal)))
            return null;
        _braveUsed++;
        Count("brave");
        _services.Usage.Count("brave", 1);
        return await BraveImageSearch.SearchAsync(_services.Api, key, terms, 40, cancellation).ConfigureAwait(false);
    }

    private async Task SitePass(VinylSource source, string domain, VinylAlbum album, int budget, CancellationToken cancellation)
    {
        Report(source.Id, $"Buscando en {domain}…", $"Searching {domain}…");
        IReadOnlyList<BraveImage>? found;
        try { found = await Brave(VinylQueries.ForSite(album, domain), budget, cancellation).ConfigureAwait(false); }
        catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or UnauthorizedAccessException or JsonException or MetadataThrottledException or OperationCanceledException)
        {
            Fail("brave", error);
            return;
        }
        if (found is null)
            return;
        // Brave may or may not honour «site:»; only the site's own results are kept.
        var own = found.Where(item => VinylDomains.Within(item.Page, domain) || item.Source.EndsWith(domain, StringComparison.OrdinalIgnoreCase))
            .Where(item => VinylQueries.Relevance(album, item.Title + " " + item.Page.AbsolutePath.Replace('-', ' ')) >= 50).ToArray();
        foreach (var item in own.Take(12))
            EnqueueWeb(source, item, album);
        // The product pages publish their gallery for sharing (Open Graph, JSON-LD): read when the site allows it.
        if (!source.ReadsPages)
            return;
        foreach (var page in own.Select(item => item.Page).Distinct().Take(3))
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                if (!await RobotsRules.AllowsAsync(_services.Web, page, cancellation).ConfigureAwait(false))
                    continue;
                Count("pages");
                if (await PublicWeb.PageAsync(_services.Web, page, cancellation).ConfigureAwait(false) is not { } html)
                    continue;
                foreach (var image in PageImages.Read(html, page).Take(8))
                    EnqueueWeb(source, new BraveImage(album.Title, page, domain, image, image, 0, 0, ""), album);
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or IOException or OperationCanceledException)
            {
                Diagnostics?.Invoke($"Vinyl search: a product page of {source.Id} could not be read ({error.GetType().Name}).");
            }
        }
    }

    private async Task WebPass(VinylSource source, VinylAlbum album, VinylMetadata metadata, VinylSearchLevel level, int budget, CancellationToken cancellation)
    {
        foreach (var query in VinylQueries.Build(album, metadata, level))
        {
            cancellation.ThrowIfCancellationRequested();
            if (Enough(level))
                return;
            Report("brave", $"Buscando en la web: «{query.Text}»…", $"Searching the web: “{query.Text}”…");
            IReadOnlyList<BraveImage>? found;
            try { found = await Brave(query.Text, budget, cancellation).ConfigureAwait(false); }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or UnauthorizedAccessException or JsonException or MetadataThrottledException or OperationCanceledException)
            {
                Fail("brave", error);
                return;
            }
            if (found is null)
                return;
            foreach (var item in found.Where(item => VinylQueries.Relevance(album, item.Title + " " + item.Page.AbsolutePath.Replace('-', ' ')) >= 50).Take(15))
                EnqueueWeb(source, item, album);
            await Settle(cancellation).ConfigureAwait(false);
        }
    }

    private async Task BingPass(VinylAlbum album, CancellationToken cancellation)
    {
        if (ArtworkProviders.Find("bing") is not { } bing)
            return;
        Report("bing", "Buscando en Bing (no oficial)…", "Searching Bing (unofficial)…");
        Count("bing");
        var found = await bing.SearchAsync(_services.Api, album.Query, ArtworkRequest.ForAlbum(MusicArt.Vinyl), null, cancellation).ConfigureAwait(false);
        foreach (var item in found.Take(20))
            EnqueueWeb(VinylSources.Find("bing")!, new BraveImage(item.Title, item.Page ?? item.Image, item.Region, item.Thumbnail, item.Image, 0, 0, ""), album);
    }

    private void EnqueueWeb(VinylSource source, BraveImage item, VinylAlbum album)
    {
        var original = item.Original ?? item.Thumbnail;
        if (original is null || !PublicWeb.Allowed(original))
            return;
        // A thumbnail is only the last resort when there is no original.
        var thumbnail = item.Thumbnail is { } thumb && PublicWeb.Allowed(thumb) ? thumb : original;
        int match = VinylQueries.Relevance(album, item.Title + " " + item.Page.AbsolutePath.Replace('-', ' '));
        var candidate = new ArtworkCandidate(source.Id, item.Title.Length > 0 ? item.Title : item.Source, thumbnail, original, item.Width, item.Height,
            "Web: derechos de sus titulares · rights of their owners", item.Page)
        { Variant = ArtworkVariant.Web, Region = item.Source, Review = true, Match = match };
        Enqueue(new VinylImageRef(source.Id, source.Name, candidate, new DiscHints(MusicFormat.Unknown, item.Title + " " + item.Page.AbsolutePath, match), Web: true)
        {
            Fallback = item.Original is not null && item.Thumbnail is { } small && PublicWeb.Allowed(small) ? small : null, Priority = 20
        }, _token);
    }

    // ---- Processing ----

    private void Enqueue(VinylImageRef image, CancellationToken cancellation)
    {
        if (!_seenUrls.TryAdd(image.Image.Image.AbsoluteUri, 0))
            return;
        Interlocked.Increment(ref _images);
        var task = Task.Run(() => Process(image, cancellation), CancellationToken.None);
        lock (_work)
            _work.Add(task);
    }

    /// <summary>Waits for the images queued so far (the next source is decided on what they gave).</summary>
    private async Task Settle(CancellationToken cancellation)
    {
        Task[] pending;
        lock (_work)
            pending = _work.Where(task => !task.IsCompleted).ToArray();
        if (pending.Length > 0)
            await Task.WhenAll(pending).WaitAsync(cancellation).ConfigureAwait(false);
    }

    private async Task Process(VinylImageRef image, CancellationToken cancellation)
    {
        // The per-image deadline (downloads already have their own) never lets one picture hold the search.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        try
        {
            byte[] bytes;
            string extension;
            await _downloads.WaitAsync(token).ConfigureAwait(false);
            try { (bytes, extension) = await Download(image, token).ConfigureAwait(false); }
            finally { _downloads.Release(); }
            Interlocked.Increment(ref _downloaded);
            string hash = ImageFingerprint.Exact(bytes);
            if (!_seenHashes.TryAdd(hash, 0))
            {
                Interlocked.Increment(ref _duplicates);
                return;
            }
            await _analyses.WaitAsync(token).ConfigureAwait(false);
            DiscAnalysis analysis;
            RgbaImage decoded;
            try
            {
                lock (_processing)
                    if (_processingRuns++ == 0)
                        _processing.Start();
                decoded = _services.Decode(bytes, extension) ?? throw new InvalidDataException("The image could not be decoded.");
                ulong look = ImageFingerprint.Perceptual(decoded);
                lock (_seenLooks)
                {
                    if (_seenLooks.Any(other => ImageFingerprint.Similar(other, look)))
                    {
                        Interlocked.Increment(ref _duplicates);
                        return;
                    }
                    _seenLooks.Add(look);
                }
                analysis = AnalysisCache.Get(hash, image.Hints) ?? DiscDetector.Analyse(decoded, image.Hints, token);
                AnalysisCache.Put(hash, image.Hints, analysis);
                _peak = Math.Max(_peak, GC.GetTotalMemory(false));
            }
            finally
            {
                lock (_processing)
                    if (--_processingRuns == 0)
                        _processing.Stop();
                _analyses.Release();
            }
            if (analysis.Discs.Count == 0)
            {
                Interlocked.Increment(ref _withoutDisc);
                return;
            }
            Interlocked.Add(ref _discs, analysis.Discs.Count);
            foreach (var disc in analysis.Discs.Where(disc => analysis.Extracted.All(item => item.Disc != disc)))
                Interlocked.Increment(ref _rejected);
            foreach (var candidate in CandidatesOf(image, analysis, bytes, extension, hash))
            {
                if (candidate.Evaluation.Confidence == DiscConfidence.Invalid)
                    Interlocked.Increment(ref _rejected);
                else if (candidate.Evaluation.Confidence == DiscConfidence.UncertainFormat)
                    Interlocked.Increment(ref _uncertain);
                _found.Add(candidate);
                Found?.Invoke(candidate);
            }
            Report("found", "Analizando imágenes…", "Analysing images…");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is HttpRequestException or InvalidDataException or ArgumentException or IOException
            or UnauthorizedAccessException or MetadataThrottledException or OperationCanceledException or JsonException)
        {
            Diagnostics?.Invoke($"Vinyl search: an image of {image.SourceId} was skipped ({error.GetType().Name}).");
        }
    }

    private async Task<(byte[] Bytes, string Extension)> Download(VinylImageRef image, CancellationToken cancellation)
    {
        if (_services.Download is { } fake)
            return await fake(image, cancellation).ConfigureAwait(false);
        try
        {
            if (image.Web)
                return await PublicWeb.ImageAsync(_services.Web, image.Image.Image, cancellation).ConfigureAwait(false);
            var result = await ArtworkProviders.DownloadAsync(_services.Api, image.Image, cancellation: cancellation).ConfigureAwait(false);
            PublicWeb.Validate(result.Bytes);
            return result;
        }
        // Too large or unreachable: the smaller copy, when there is one.
        catch (Exception error) when (image.Fallback is { } smaller && !cancellation.IsCancellationRequested
            && error is InvalidDataException or HttpRequestException or OperationCanceledException)
        {
            if (image.Web)
                return await PublicWeb.ImageAsync(_services.Web, smaller, cancellation).ConfigureAwait(false);
            var result = await ArtworkProviders.DownloadAsync(_services.Api, image.Image with { Image = smaller }, cancellation: cancellation).ConfigureAwait(false);
            PublicWeb.Validate(result.Bytes);
            return result;
        }
    }

    /// <summary>
    /// The record the automatic completion may apply on its own: only a high-confidence one (a complete, regular, large
    /// vinyl of the right album), the best rated; never a medium, uncertain or incomplete one, which wait for the user.
    /// </summary>
    public static VinylCandidate? Automatic(IEnumerable<VinylCandidate> candidates) => candidates
        .Where(item => item.Evaluation.Confidence == DiscConfidence.High && item.Disc.Kind is DiscKind.Vinyl or DiscKind.PictureDisc)
        .OrderByDescending(item => item.Evaluation.Score).ThenByDescending(item => item.Resolution).FirstOrDefault();

    /// <summary>One candidate per record cut out of a photo, each rated on its own.</summary>
    public static IReadOnlyList<VinylCandidate> CandidatesOf(VinylImageRef image, DiscAnalysis analysis, byte[] bytes, string extension, string hash) =>
        analysis.Extracted.Select(extracted => new VinylCandidate($"{hash[..16]}-{extracted.Disc.Index}", image, extracted,
            DiscEvaluator.Evaluate(extracted.Disc, image.Hints.AlbumMatch, image.Edition.Length > 0), analysis.Discs.Count, analysis.Width, analysis.Height)
        {
            OriginalBytes = bytes, OriginalExtension = extension, OriginalHash = hash
        }).ToArray();

    /// <summary>
    /// Reprocesses one photo (the «retry» of the window): the detection again, without the cache, and the records it
    /// finds in it now (one photo may give several).
    /// </summary>
    public static IReadOnlyList<VinylCandidate> Reprocess(VinylCandidate candidate, Func<byte[], string, RgbaImage?> decode, CancellationToken cancellation)
    {
        var decoded = decode(candidate.OriginalBytes, candidate.OriginalExtension) ?? throw new InvalidDataException("The image could not be decoded.");
        var analysis = DiscDetector.Analyse(decoded, candidate.Origin.Hints, cancellation);
        AnalysisCache.Put(candidate.OriginalHash, candidate.Origin.Hints, analysis);
        return CandidatesOf(candidate.Origin, analysis, candidate.OriginalBytes, candidate.OriginalExtension, candidate.OriginalHash);
    }
}

/// <summary>
/// The analyses of this session, by the photo's hash, so a photo found again (another search, another level) is not
/// processed twice. Memory only: nothing from a search engine is written to disk.
/// </summary>
internal static class AnalysisCache
{
    private static readonly ConcurrentDictionary<string, DiscAnalysis> Analyses = new(StringComparer.Ordinal);

    public static DiscAnalysis? Get(string hash, DiscHints hints) => Analyses.TryGetValue(Key(hash, hints), out var analysis) ? analysis : null;

    public static void Put(string hash, DiscHints hints, DiscAnalysis analysis)
    {
        if (Analyses.Count > 120)
            Analyses.Clear();
        Analyses[Key(hash, hints)] = analysis;
    }

    private static string Key(string hash, DiscHints hints) => hash + "\u001f" + hints.GetHashCode();

    internal static void Reset() => Analyses.Clear();
}

/// <summary>
/// What is kept of an applied record (section 5.9): the processed texture goes into the album like any image; next to
/// it, in «music-art/vinyl/&lt;album&gt;», a description (provider, page, edition, date, sizes, transformations,
/// confidence, whether the user chose it) and the original photo only when its provider allows keeping it (the Cover
/// Art Archive). Web search results are never kept (Brave's terms allow only transient storage).
/// </summary>
public static class VinylArchive
{
    public sealed record Record(string Provider, string Source, string Image, string? Page, string Edition, DateTimeOffset Obtained,
        int OriginalWidth, int OriginalHeight, int ProcessedSide, IReadOnlyList<string> Transformations, string Confidence, int Score,
        IReadOnlyList<string> Reasons, bool Validated, bool Manual, string? OriginalFile, string OriginalHash);

    public static string Folder(string dataDirectory, long albumId) =>
        Path.Combine(dataDirectory, "music-art", "vinyl", albumId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static Record Save(string dataDirectory, long albumId, VinylCandidate candidate, bool manual, DateTimeOffset? now = null)
    {
        string folder = Folder(dataDirectory, albumId);
        Directory.CreateDirectory(folder);
        // One record per album: the previous description and original go.
        foreach (string file in Directory.EnumerateFiles(folder))
            File.Delete(file);
        string? original = null;
        if (candidate.Origin.KeepOriginal)
        {
            original = "original" + candidate.OriginalExtension;
            File.WriteAllBytes(Path.Combine(folder, original), candidate.OriginalBytes);
        }
        var record = new Record(candidate.Origin.Image.Provider, candidate.Origin.SourceName, candidate.Origin.Image.Image.AbsoluteUri,
            candidate.Origin.Image.Page?.AbsoluteUri, candidate.Origin.Edition, now ?? DateTimeOffset.UtcNow, candidate.OriginalWidth, candidate.OriginalHeight,
            candidate.Resolution, candidate.Extracted.Transformations.Select(step => step.English).ToArray(), candidate.Evaluation.Confidence.ToString(),
            candidate.Evaluation.Score, candidate.Evaluation.Reasons.Select(reason => reason.English).ToArray(), true, manual, original, candidate.OriginalHash);
        string temporary = Path.Combine(folder, "record.json.tmp");
        File.WriteAllText(temporary, JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, Path.Combine(folder, "record.json"), overwrite: true);
        return record;
    }

    public static Record? Load(string dataDirectory, long albumId)
    {
        string file = Path.Combine(Folder(dataDirectory, albumId), "record.json");
        try { return File.Exists(file) ? JsonSerializer.Deserialize<Record>(File.ReadAllText(file)) : null; }
        catch (Exception error) when (error is JsonException or IOException) { return null; }
    }
}
