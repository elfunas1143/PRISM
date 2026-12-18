using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>
/// The format of the edition an album image comes from. Every album is shown as a vinyl record whatever it was
/// published on; the format only decides which images are preferred (vinyl, CD, other physical, digital).
/// </summary>
public enum MusicFormat { Unknown, Vinyl, Cd, OtherPhysical, Digital }

public static class MusicFormats
{
    /// <summary>One medium's format as MusicBrainz or Discogs write it («12" Vinyl», «Enhanced CD», «Digital Media», «File»…).</summary>
    public static MusicFormat Classify(string format)
    {
        string text = format.Trim().ToLowerInvariant();
        if (text.Length == 0)
            return MusicFormat.Unknown;
        if (text.Contains("vinyl") || text is "lp" or "flexi-disc" or "acetate" or "lathe cut")
            return MusicFormat.Vinyl;
        if (text.Contains("cd") || text.Contains("compact disc"))
            return MusicFormat.Cd;
        if (text.Contains("digital") || text is "file" or "download" or "streaming")
            return MusicFormat.Digital;
        return MusicFormat.OtherPhysical;
    }

    /// <summary>
    /// The format of an edition from its media: all vinyl is vinyl; CD without vinyl is CD; vinyl mixed with CD (a box
    /// with both) is «other», because its images do not say which disc they show; only files is digital.
    /// </summary>
    public static MusicFormat Of(IEnumerable<string> media)
    {
        var formats = media.Select(Classify).Where(format => format != MusicFormat.Unknown).ToArray();
        if (formats.Length == 0)
            return MusicFormat.Unknown;
        if (formats.All(format => format == MusicFormat.Vinyl))
            return MusicFormat.Vinyl;
        if (formats.Contains(MusicFormat.Vinyl))
            return MusicFormat.OtherPhysical;
        if (formats.Contains(MusicFormat.Cd))
            return MusicFormat.Cd;
        return formats.All(format => format == MusicFormat.Digital) ? MusicFormat.Digital : MusicFormat.OtherPhysical;
    }

    /// <summary>The default priority: vinyl, CD, other physical, digital, unknown.</summary>
    public static int Rank(MusicFormat format) => format switch
    {
        MusicFormat.Vinyl => 0,
        MusicFormat.Cd => 1,
        MusicFormat.OtherPhysical => 2,
        MusicFormat.Digital => 3,
        _ => 4
    };
}

/// <summary>
/// Whether a provider's album is the one searched: titles compared word by word without case, accents, punctuation,
/// words such as «original soundtrack» and editions in brackets; a different number (Persona 3 / Persona 5) never matches.
/// </summary>
public static class MusicMatch
{
    private static readonly HashSet<string> Noise = new(StringComparer.Ordinal)
    {
        "the", "a", "an", "original", "soundtrack", "soundtracks", "ost", "edition", "deluxe", "remastered", "remaster",
        "expanded", "anniversary", "music", "from", "video", "game", "motion", "picture", "score", "album", "version", "of"
    };

    private static readonly HashSet<string> EditionWords = new(StringComparer.Ordinal)
    {
        "deluxe", "edition", "remaster", "remastered", "remasters", "anniversary", "expanded", "bonus", "track", "tracks", "version",
        "original", "soundtrack", "soundtracks", "ost", "game", "video", "music", "from", "the", "motion", "picture", "score", "digital",
        "japan", "japanese", "special", "limited", "collector", "collectors", "explicit", "clean", "mono", "stereo", "reissue",
        "complete", "year", "years", "super", "standard", "anniv", "of", "and", "album", "mix", "mixes"
    };

    /// <summary>100: the same title; 90: the same apart from an edition in brackets; 64–80: close; 0: another album.</summary>
    public static int Title(string wanted, string found)
    {
        if (wanted.Trim().Length == 0 || found.Trim().Length == 0)
            return 0;
        var exact = Words(wanted, strip: false, noise: false);
        var other = Words(found, strip: false, noise: false);
        if (exact.SetEquals(other))
            return 100;
        var a = Words(wanted, strip: true, noise: true);
        var b = Words(found, strip: true, noise: true);
        if (a.Count == 0 || b.Count == 0)
            return 0;
        // A different number is a different album or volume.
        if (!a.Where(IsNumber).ToHashSet().SetEquals(b.Where(IsNumber)))
            return 0;
        // Equal apart from brackets that only name an edition («10th Anniversary Edition», «Remastered 2019»); other
        // brackets («Covers, Vol. 3», «Drumless Edition», «Live») are another album.
        if (a.SetEquals(b))
            return Words(wanted, strip: false, noise: false).Union(Words(found, strip: false, noise: false))
                .Except(Words(wanted, strip: true, noise: false)).Except(Words(found, strip: true, noise: false))
                .All(word => EditionWords.Contains(word) || IsNumber(word) || word.Length <= 2) ? 90 : 0;
        double jaccard = a.Intersect(b).Count() / (double)a.Union(b).Count();
        return jaccard >= 0.8 ? (int)Math.Round(jaccard * 80) : 0;
    }

    /// <summary>Whether the artist credit fits: unknown on either side counts as a fit.</summary>
    public static bool Artist(string wanted, string found)
    {
        var a = Words(wanted, strip: false, noise: false);
        var b = Words(found, strip: false, noise: false);
        a.Remove("the");
        b.Remove("the");
        if (a.Count == 0 || b.Count == 0 || b.SetEquals(["various", "artists"]))
            return true;
        if (a.IsSubsetOf(b) || b.IsSubsetOf(a))
            return true;
        return a.Intersect(b).Count() / (double)a.Union(b).Count() >= 0.5;
    }

    /// <summary>The edition named in brackets («Deluxe Edition», «Remastered 2019»), or empty.</summary>
    public static string Edition(string title)
    {
        var parts = new List<string>();
        int depth = 0, start = -1;
        for (int index = 0; index < title.Length; index++)
        {
            if (title[index] is '(' or '[')
            {
                if (depth++ == 0)
                    start = index + 1;
            }
            else if (title[index] is ')' or ']' && depth > 0 && --depth == 0 && start >= 0)
                parts.Add(title[start..index].Trim());
        }
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    private static bool IsNumber(string word) => word.All(char.IsDigit);

    private static HashSet<string> Words(string text, bool strip, bool noise)
    {
        if (strip)
        {
            var kept = new StringBuilder();
            int depth = 0;
            foreach (char character in text)
            {
                if (character is '(' or '[')
                    depth++;
                else if (character is ')' or ']')
                    depth = Math.Max(0, depth - 1);
                else if (depth == 0)
                    kept.Append(character);
            }
            text = kept.ToString();
        }
        var plain = new StringBuilder();
        char previous = ' ';
        foreach (char character in text.Replace("&", " and ").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;
            char lower = char.ToLowerInvariant(character);
            if (!char.IsLetterOrDigit(lower))
                lower = ' ';
            // «Persona3» is «Persona 3».
            else if (char.IsDigit(lower) != char.IsDigit(previous) && char.IsLetterOrDigit(previous))
                plain.Append(' ');
            plain.Append(lower);
            previous = lower;
        }
        var words = plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => IsNumber(word) ? word.TrimStart('0') is { Length: > 0 } number ? number : "0" : word).ToHashSet(StringComparer.Ordinal);
        if (noise && words.Except(Noise).Any())
            words.ExceptWith(Noise);
        return words;
    }
}

/// <summary>Keeps one provider's pace: at least the interval between the starts of two requests.</summary>
public sealed class RateGate(TimeSpan interval)
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private DateTimeOffset _next = DateTimeOffset.MinValue;

    public async Task WaitAsync(CancellationToken cancellation)
    {
        await _lock.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            var wait = _next - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, cancellation).ConfigureAwait(false);
            _next = DateTimeOffset.UtcNow + interval;
        }
        finally { _lock.Release(); }
    }
}

/// <summary>
/// The answers of the last searches of each provider, for 30 minutes (per HTTP client), so changing tab or searching
/// again does not repeat the requests. Errors are never kept.
/// </summary>
internal static class ResultCache
{
    private sealed record Entry(IReadOnlyList<ArtworkCandidate> Found, DateTimeOffset Until);
    private static readonly ConditionalWeakTable<HttpClient, ConcurrentDictionary<string, Entry>> Caches = new();
    private static readonly TimeSpan Life = TimeSpan.FromMinutes(30);

    public static string Key(string provider, ArtworkQuery query, ArtworkRequest request, string? secret) =>
        string.Join('\u001f', provider, query.Title.Trim().ToLowerInvariant(), query.Artist.Trim().ToLowerInvariant(), query.Platform,
            query.Part, query.Region, query.Page.ToString(System.Globalization.CultureInfo.InvariantCulture), request.Kind?.ToString() ?? "", request.Music?.ToString() ?? "",
            secret is null ? "" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)))[..12]);

    public static IReadOnlyList<ArtworkCandidate>? Get(HttpClient client, string key)
    {
        if (!Caches.TryGetValue(client, out var cache) || !cache.TryGetValue(key, out var entry))
            return null;
        if (entry.Until > DateTimeOffset.UtcNow)
            return entry.Found;
        cache.TryRemove(key, out _);
        return null;
    }

    public static void Put(HttpClient client, string key, IReadOnlyList<ArtworkCandidate> found)
    {
        var cache = Caches.GetValue(client, _ => new ConcurrentDictionary<string, Entry>(StringComparer.Ordinal));
        if (cache.Count > 300)
            cache.Clear();
        cache[key] = new Entry(found, DateTimeOffset.UtcNow + Life);
    }
}

/// <summary>
/// The state of each provider in this session (shown in the provider settings): operating, or failing since an error.
/// After a pause asked for or an outage the automatic search waits — what Retry-After says, otherwise 30 s, doubling up
/// to 10 minutes — and then tries again by itself; a manual search always tries. Nothing blocks a provider for good.
/// </summary>
public static class ProviderHealth
{
    public sealed record Status(ProviderOutcomeKind Kind, DateTimeOffset At, DateTimeOffset? Until, int Failures);
    private static readonly ConcurrentDictionary<string, Status> States = new(StringComparer.Ordinal);

    public static void Report(ProviderOutcome outcome)
    {
        var now = DateTimeOffset.UtcNow;
        switch (outcome.Kind)
        {
            case ProviderOutcomeKind.Throttled or ProviderOutcomeKind.Unavailable or ProviderOutcomeKind.Offline:
                int failures = (States.TryGetValue(outcome.Provider, out var before) && before.Until is not null ? before.Failures : 0) + 1;
                var pause = TimeSpan.FromSeconds(Math.Min(600, 30 * Math.Pow(2, failures - 1)));
                var until = outcome.RetryAt is { } asked && asked > now ? asked : now + pause;
                States[outcome.Provider] = new Status(outcome.Kind, now, until, failures);
                break;
            case ProviderOutcomeKind.Rejected or ProviderOutcomeKind.Failed:
                States[outcome.Provider] = new Status(outcome.Kind, now, null, 0);
                break;
            case ProviderOutcomeKind.NeedsCredential or ProviderOutcomeKind.NeedsDownload:
                break;
            default:
                States[outcome.Provider] = new Status(ProviderOutcomeKind.Found, now, null, 0);
                break;
        }
    }

    public static Status? Last(string provider) => States.TryGetValue(provider, out var status) ? status : null;

    /// <summary>Until when the automatic search leaves the provider alone, or null when it may be used.</summary>
    public static DateTimeOffset? WaitingUntil(string provider) =>
        States.TryGetValue(provider, out var status) && status.Until is { } until && until > DateTimeOffset.UtcNow ? until : null;

    internal static void Reset() => States.Clear();
}

/// <summary>
/// The album as MusicBrainz knows it: its release groups (the album) and their releases (each edition, with country,
/// date, media formats and which Cover Art Archive images exist). Shared by the Cover Art Archive and Fanart.tv
/// (which looks albums up by release group MBID), and kept for an hour so the three parts reuse it.
/// </summary>
internal static class MusicBrainzIdentity
{
    internal const string Api = "https://musicbrainz.org/ws/2";
    /// <summary>
    /// MusicBrainz allows one request per second per client. When its whole server is overloaded it answers 503 with
    /// «X-RateLimit-Who: global» and Retry-After: 1 for several seconds in a row: each request is tried up to eight times
    /// over about 25 seconds.
    /// </summary>
    internal static readonly RateGate Gate = new(TimeSpan.FromSeconds(1.1));
    private const int Attempts = 8;

    internal sealed record Group(string Id, string Title, string Artist, int Match, bool ArtistFits);
    internal sealed record Release(string Id, string Title, string Country, string Year, string Edition, MusicFormat Format,
        bool Artwork, bool Front, bool Back, int Count, Group Group);
    internal sealed record Album(IReadOnlyList<Group> Groups, IReadOnlyList<Release> Releases);

    private sealed record Entry(Task<Album> Work, DateTimeOffset Until);
    private static readonly ConditionalWeakTable<HttpClient, ConcurrentDictionary<string, Entry>> Caches = new();

    public static Task<Album> FindAsync(HttpClient client, ArtworkQuery query, CancellationToken cancellation)
    {
        var cache = Caches.GetValue(client, _ => new ConcurrentDictionary<string, Entry>(StringComparer.Ordinal));
        string key = query.Title.Trim().ToLowerInvariant() + "\u001f" + query.Artist.Trim().ToLowerInvariant();
        if (cache.TryGetValue(key, out var entry) && entry.Until > DateTimeOffset.UtcNow && !entry.Work.IsFaulted && !entry.Work.IsCanceled)
            return entry.Work;
        var work = Load(client, query, cancellation);
        cache[key] = new Entry(work, DateTimeOffset.UtcNow + TimeSpan.FromHours(1));
        return work;
    }

    private static async Task<Album> Load(HttpClient client, ArtworkQuery query, CancellationToken cancellation)
    {
        string title = $"releasegroup:\"{Escape(query.Title)}\"";
        string artist = Escape(query.Artist);
        var groups = await Search(title + (artist.Length == 0 ? "" : $" AND artist:\"{artist}\""), 10, aliases: false).ConfigureAwait(false);
        // The local artist credit (a composer, «Various Artists») may not be the one MusicBrainz uses.
        if (groups.Count == 0 && artist.Length > 0)
            groups = await Search(title, 10, aliases: false).ConfigureAwait(false);
        // Loose words find «Original Soundtracks» for «Original Soundtrack», and the albums whose official title is in
        // another script (『ペルソナ5』オリジナル・サウンドトラック) through their English alias.
        if (groups.Count == 0)
            groups = await Search(Loose(query.Title), 25, aliases: true).ConfigureAwait(false);
        var releases = new List<Release>();
        foreach (var group in groups)
        {
            using var browse = await ArtworkProviders.GetJsonAsync(client,
                $"{Api}/release?release-group={group.Id}&inc=media&fmt=json&limit=100", cancellation, attempts: Attempts, gate: Gate).ConfigureAwait(false);
            foreach (var release in Items(browse.RootElement, "releases"))
            {
                string id = ArtworkProviders.Text(release, "id");
                if (!Guid.TryParse(id, out _))
                    continue;
                var art = release.TryGetProperty("cover-art-archive", out var archive) ? archive : default;
                string date = ArtworkProviders.Text(release, "date");
                string edition = string.Join(" · ", new[] { ArtworkProviders.Text(release, "disambiguation"), ArtworkProviders.Text(release, "packaging") }
                    .Where(part => part.Length > 0 && part != "None"));
                releases.Add(new Release(id, ArtworkProviders.Text(release, "title"), ArtworkProviders.Text(release, "country"),
                    date.Length >= 4 ? date[..4] : "", edition,
                    MusicFormats.Of(Items(release, "media").Select(medium => ArtworkProviders.Text(medium, "format"))),
                    Flag(art, "artwork") && !Flag(art, "darkened"), Flag(art, "front"), Flag(art, "back"), ArtworkProviders.Number(art, "count"), group));
            }
        }
        return new Album(groups, releases);

        async Task<IReadOnlyList<Group>> Search(string terms, int limit, bool aliases)
        {
            if (terms.Trim().Length == 0)
                return [];
            using var document = await ArtworkProviders.GetJsonAsync(client,
                $"{Api}/release-group/?fmt=json&limit={limit}&query=" + Uri.EscapeDataString(terms), cancellation, attempts: Attempts, gate: Gate).ConfigureAwait(false);
            return Items(document.RootElement, "release-groups")
                .Select(group =>
                {
                    string name = ArtworkProviders.Text(group, "title");
                    string credit = string.Concat(Items(group, "artist-credit").Select(part => ArtworkProviders.Text(part, "name") + ArtworkProviders.Text(part, "joinphrase")));
                    int score = ArtworkProviders.Number(group, "score");
                    int match = MusicMatch.Title(query.Title, name);
                    // A full score for a title in another script is a match of its alias: offered for review only.
                    if (match == 0 && aliases && score >= 98 && name.Any(character => character > '\u024F' && char.IsLetter(character)))
                        match = 70;
                    return (Score: score, Item: new Group(ArtworkProviders.Text(group, "id"), name, credit, match, MusicMatch.Artist(query.Artist, credit)));
                })
                .Where(item => item.Score >= 70 && item.Item.Match > 0 && Guid.TryParse(item.Item.Id, out _))
                .OrderByDescending(item => item.Item.Match).ThenByDescending(item => item.Item.ArtistFits).ThenByDescending(item => item.Score)
                .Take(2).Select(item => item.Item).ToArray();
        }
    }

    internal static IEnumerable<JsonElement> Items(JsonElement parent, string property) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(property, out var values) && values.ValueKind == JsonValueKind.Array
            ? values.EnumerateArray() : [];

    private static bool Flag(JsonElement parent, string property) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    internal static string Escape(string text) => text.Replace("\\", " ").Replace("\"", " ").Trim();

    /// <summary>The title's words without Lucene's special characters, for a search by loose words.</summary>
    private static string Loose(string text) => string.Join(' ', System.Text.RegularExpressions.Regex.Replace(text, @"[+\-&|!(){}\[\]^""~*?:\\/]", " ")
        .Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(word => word is not ("AND" or "OR" or "NOT")));
}

/// <summary>
/// MusicBrainz (https://musicbrainz.org/doc/MusicBrainz_API) identifies the album and its editions; the Cover Art Archive
/// (https://musicbrainz.org/doc/Cover_Art_Archive/API) gives each edition's images, classified by the community (Front,
/// Back, Medium…). Only the releases that have the part asked for are opened, vinyl first. The record art only comes from
/// all-vinyl editions: a «Medium» of a CD is the CD.
/// </summary>
internal sealed class MusicBrainzProvider : IArtworkProvider
{
    private static readonly RateGate ArchiveGate = new(TimeSpan.FromMilliseconds(250));
    private static readonly string[] Doubtful = ["Raw/Unedited", "Watermark"];
    public string Id => "musicbrainz";
    public string Name => "MusicBrainz · Cover Art Archive";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Supports(ArtworkRequest request) => request.Music is MusicArt.Cover or MusicArt.Back or MusicArt.Vinyl;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "coverartarchive.org", "archive.org")
        || (image.Scheme == Uri.UriSchemeHttps && image.IsDefaultPort && image.IdnHost.EndsWith(".archive.org", StringComparison.OrdinalIgnoreCase));

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        var album = await MusicBrainzIdentity.FindAsync(client, query, cancellation).ConfigureAwait(false);
        if (album.Groups.Count == 0)
            return new MusicReply(false, []);
        var art = request.Music ?? MusicArt.Cover;
        var editions = album.Releases
            .Where(release => release.Artwork && art switch
            {
                MusicArt.Cover => release.Front,
                MusicArt.Back => release.Back,
                // Images other than the front and the back: the record may be one of them.
                _ => release.Format == MusicFormat.Vinyl && release.Count > (release.Front ? 1 : 0) + (release.Back ? 1 : 0)
            })
            .OrderBy(release => MusicFormats.Rank(release.Format)).ThenByDescending(release => release.Group.Match)
            .ThenBy(release => release.Year.Length == 0 ? "9999" : release.Year)
            .Take(6).ToArray();

        var candidates = new List<ArtworkCandidate>();
        Exception? failed = null;
        int answered = 0;
        foreach (var release in editions)
        {
            try
            {
                candidates.AddRange(await Images("release", release.Id, release, art).ConfigureAwait(false));
                answered++;
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is HttpRequestException or IOException
                or JsonException or UnauthorizedAccessException or MetadataThrottledException or OperationCanceledException)
            {
                failed ??= error is OperationCanceledException ? new HttpRequestException("The Cover Art Archive did not respond in time.", error) : error;
            }
        }
        // The album's own front (the one the community chose) when no edition gave one.
        if (candidates.Count == 0 && art == MusicArt.Cover && failed is null)
        {
            foreach (var group in album.Groups)
                candidates.AddRange(await Images("release-group", group.Id, null, art).ConfigureAwait(false));
        }
        if (candidates.Count == 0 && failed is not null && answered == 0)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failed);
        return new MusicReply(true, candidates);

        async Task<IReadOnlyList<ArtworkCandidate>> Images(string scope, string id, MusicBrainzIdentity.Release? release, MusicArt part)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromSeconds(15));
            // The archive answers 307 to archive.org's index.json, which the client follows.
            using var document = await ArtworkProviders.GetJsonAsync(client, $"https://coverartarchive.org/{scope}/{id}", deadline.Token,
                attempts: 2, gate: ArchiveGate).ConfigureAwait(false);
            var found = new List<ArtworkCandidate>();
            var group = release?.Group ?? album.Groups.First(item => item.Id == id);
            foreach (var image in MusicBrainzIdentity.Items(document.RootElement, "images"))
            {
                var types = MusicBrainzIdentity.Items(image, "types").Where(type => type.ValueKind == JsonValueKind.String)
                    .Select(type => type.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
                bool front = image.TryGetProperty("front", out var isFront) && isFront.ValueKind == JsonValueKind.True || types.Contains("Front");
                bool back = image.TryGetProperty("back", out var isBack) && isBack.ValueKind == JsonValueKind.True || types.Contains("Back");
                bool matches = part switch
                {
                    MusicArt.Cover => front,
                    MusicArt.Back => back && !front,
                    // The record: «Medium» first, but a photo filed as «Other» or unclassified may show it too (to review).
                    _ => (types.Contains("Medium") || types.Contains("Other") || types.Contains("Raw/Unedited") || types.Count == 0) && !front && !back
                        && release?.Format == MusicFormat.Vinyl
                };
                if (!matches)
                    continue;
                var thumbnails = image.TryGetProperty("thumbnails", out var sizes) ? sizes : default;
                var full = Secure(ArtworkProviders.Text(thumbnails, "1200")) ?? Secure(ArtworkProviders.Text(image, "image"));
                var thumb = Secure(ArtworkProviders.Text(thumbnails, "500")) ?? Secure(ArtworkProviders.Text(thumbnails, "large")) ?? full;
                if (full is null || thumb is null || !Serves(full) || !Serves(thumb) || full.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                    continue;
                string comment = ArtworkProviders.Text(image, "comment");
                // A photo with its case, sticker or shrink wrap, or an unedited scan, is for the user to judge.
                bool doubtful = Doubtful.Any(types.Contains) || types.Count > 2 || part == MusicArt.Vinyl && !types.Contains("Medium")
                    || System.Text.RegularExpressions.Regex.IsMatch(comment, @"\b(case|jewel|shrink|sticker|hype|obi|photo)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                found.Add(new ArtworkCandidate(Id, release?.Title ?? group.Title, thumb, full, 0, 0,
                    "Cover Art Archive: derechos de sus titulares · rights of their owners", new Uri($"https://musicbrainz.org/{scope}/{id}"))
                {
                    Format = release?.Format ?? MusicFormat.Unknown, Region = release?.Country ?? "", Year = release?.Year ?? "",
                    Edition = string.Join(" · ", new[] { release?.Edition ?? "", comment }.Where(text => text.Length > 0)),
                    Album = group.Title, Artist = group.Artist, Match = group.Match, Review = doubtful || !group.ArtistFits || group.Match < 90
                });
            }
            return found;
        }
    }

    /// <summary>An archive link as https: http:// links of the archive itself are upgraded, any other stays refused.</summary>
    internal static Uri? Secure(string text)
    {
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp && uri.UserInfo.Length == 0
            && (uri.IdnHost.Equals("coverartarchive.org", StringComparison.OrdinalIgnoreCase)
                || uri.IdnHost.Equals("archive.org", StringComparison.OrdinalIgnoreCase)
                || uri.IdnHost.EndsWith(".archive.org", StringComparison.OrdinalIgnoreCase)))
            text = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.AbsoluteUri;
        return ArtworkProviders.Https(text);
    }
}

/// <summary>
/// Discogs (https://www.discogs.com/developers), with the user's personal token: the editions of the album with their
/// format, country and year. The search gives each edition's main image (its front); the other photos of an edition
/// (back, labels, inner sleeves, run-outs…) are not classified by Discogs, so they are offered as back or record for
/// the user to review, and never applied automatically. Authenticated clients may make 60 requests a minute.
/// </summary>
internal sealed class DiscogsProvider : IArtworkProvider
{
    private static readonly RateGate Gate = new(TimeSpan.FromSeconds(1.05));
    public string Id => "discogs";
    public string Name => "Discogs";
    public ProviderAccess Access => ProviderAccess.Credential;
    public bool Pages => true;
    public bool Supports(ArtworkRequest request) => request.Music is MusicArt.Cover or MusicArt.Back or MusicArt.Vinyl;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "i.discogs.com", "img.discogs.com", "st.discogs.com");

    private sealed record Edition(long Id, string Title, string Artist, string Country, string Year, string Notes, MusicFormat Format,
        Uri? Cover, Uri? Thumb, Uri? Page, int Match, bool ArtistFits);

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        void Authorize(HttpRequestMessage message) => message.Headers.Authorization = new AuthenticationHeaderValue("Discogs", "token=" + credential);
        var editions = await Find(query.Artist.Length > 0
            ? "release_title=" + Uri.EscapeDataString(query.Title) + "&artist=" + Uri.EscapeDataString(query.Artist)
            : "q=" + Uri.EscapeDataString(query.Title)).ConfigureAwait(false);
        if (editions.Count == 0 && query.Artist.Length > 0)
            editions = await Find("q=" + Uri.EscapeDataString(query.Title)).ConfigureAwait(false);
        if (editions.Count == 0)
            return new MusicReply(false, []);
        var art = request.Music ?? MusicArt.Cover;
        var ordered = editions.OrderBy(edition => MusicFormats.Rank(edition.Format)).ThenByDescending(edition => edition.Match).ToArray();
        var candidates = new List<ArtworkCandidate>();
        if (art == MusicArt.Cover)
        {
            foreach (var edition in ordered.Where(edition => edition.Cover is not null))
                candidates.Add(Candidate(edition, edition.Thumb ?? edition.Cover!, edition.Cover!, 0, 0, review: !edition.ArtistFits || edition.Match < 90));
            return new MusicReply(true, candidates);
        }
        // The other photos of the best editions; for the record, of vinyl editions only.
        // Five editions (the record search of VinylArtworkSearch goes on to ten and twenty when it needs more).
        foreach (var edition in ordered.Where(edition => art != MusicArt.Vinyl || edition.Format == MusicFormat.Vinyl).Take(5))
        {
            using var details = await ArtworkProviders.GetJsonAsync(client, $"https://api.discogs.com/releases/{edition.Id}", cancellation,
                Authorize, gate: Gate).ConfigureAwait(false);
            string colour = string.Join(" · ", MusicBrainzIdentity.Items(details.RootElement, "formats")
                .Select(format => ArtworkProviders.Text(format, "text")).Where(text => text.Length > 0));
            foreach (var image in MusicBrainzIdentity.Items(details.RootElement, "images"))
            {
                if (ArtworkProviders.Text(image, "type") != "secondary" || ArtworkProviders.Https(ArtworkProviders.Text(image, "uri")) is not { } full)
                    continue;
                var thumb = ArtworkProviders.Https(ArtworkProviders.Text(image, "uri150")) ?? full;
                candidates.Add(Candidate(edition with { Notes = string.Join(" · ", new[] { edition.Notes, colour }.Where(text => text.Length > 0)) },
                    thumb, full, ArtworkProviders.Number(image, "width"), ArtworkProviders.Number(image, "height"), review: true));
            }
        }
        return new MusicReply(true, candidates);

        ArtworkCandidate Candidate(Edition edition, Uri thumb, Uri full, int width, int height, bool review) =>
            new(Id, edition.Title, thumb, full, width, height, "Discogs: derechos de sus titulares · rights of their owners", edition.Page)
            {
                Format = edition.Format, Region = edition.Country, Year = edition.Year, Edition = edition.Notes, Album = edition.Title,
                Artist = edition.Artist, Match = edition.Match, Review = review
            };

        async Task<IReadOnlyList<Edition>> Find(string terms)
        {
            using var document = await ArtworkProviders.GetJsonAsync(client, $"https://api.discogs.com/database/search?type=release&per_page=50&page={query.Page + 1}&" + terms,
                cancellation, Authorize, gate: Gate).ConfigureAwait(false);
            var found = new List<Edition>();
            foreach (var item in MusicBrainzIdentity.Items(document.RootElement, "results"))
            {
                // «Artist - Title».
                string both = ArtworkProviders.Text(item, "title");
                int split = both.IndexOf(" - ", StringComparison.Ordinal);
                string artist = split > 0 ? both[..split] : "", title = split > 0 ? both[(split + 3)..] : both;
                int match = MusicMatch.Title(query.Title, title);
                if (match == 0)
                    continue;
                var formats = MusicBrainzIdentity.Items(item, "format").Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!).ToArray();
                var cover = ArtworkProviders.Https(ArtworkProviders.Text(item, "cover_image"));
                if (cover is not null && cover.AbsolutePath.EndsWith("spacer.gif", StringComparison.Ordinal))
                    cover = null;
                string path = ArtworkProviders.Text(item, "uri");
                found.Add(new Edition(item.TryGetProperty("id", out var id) && id.TryGetInt64(out long number) ? number : 0, title, artist,
                    ArtworkProviders.Text(item, "country"), ArtworkProviders.Text(item, "year"),
                    string.Join(", ", formats.Where(format => !IsMedium(format))),
                    MusicFormats.Of(formats.Where(IsMedium)), cover, ArtworkProviders.Https(ArtworkProviders.Text(item, "thumb")),
                    path.StartsWith('/') ? new Uri("https://www.discogs.com" + path) : null, match, MusicMatch.Artist(query.Artist, artist)));
            }
            return found.Where(edition => edition.Id > 0).ToArray();
        }
    }

    /// <summary>The medium in Discogs' format list («Vinyl», «CD», «File»…), not its descriptions («LP», «Album», «Reissue»).</summary>
    private static bool IsMedium(string format) => format is "Vinyl" or "CD" or "CDr" or "SACD" or "File" or "Cassette" or "DVD" or "Blu-ray"
        or "Minidisc" or "Hybrid" or "Shellac" or "Flexi-disc" or "Lathe Cut" or "Acetate" or "8-Track Cartridge" or "Reel-To-Reel" or "Memory Stick"
        or "All Media" or "SHM-CD" or "Blu-spec CD" or "HDCD" or "DVD-Audio" or "Floppy Disk" or "USB" or "Box Set";
}

/// <summary>
/// iTunes Search API (https://performance-partners.apple.com/search-api): albums of the digital store, without a key,
/// about 20 requests a minute. Its artwork links name a size, so the same image is asked for at 600 and 3000 pixels.
/// </summary>
internal sealed class ITunesProvider : IArtworkProvider
{
    private static readonly RateGate Gate = new(TimeSpan.FromSeconds(3.1));
    public string Id => "itunes";
    public string Name => "iTunes";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Supports(ArtworkRequest request) => request.Music == MusicArt.Cover;
    public bool Serves(Uri image) => image.Scheme == Uri.UriSchemeHttps && image.IsDefaultPort
        && image.IdnHost.EndsWith(".mzstatic.com", StringComparison.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        var reply = await Find(string.Join(' ', new[] { query.Artist, query.Title }.Where(text => text.Trim().Length > 0))).ConfigureAwait(false);
        // The store may credit someone else (a team instead of the composer): then by the title alone.
        if (!reply.AlbumFound && query.Artist.Trim().Length > 0)
            reply = await Find(query.Title).ConfigureAwait(false);
        return reply;

        async Task<MusicReply> Find(string term)
        {
            JsonDocument document;
            try
            {
                document = await ArtworkProviders.GetJsonAsync(client, "https://itunes.apple.com/search?media=music&entity=album&limit=25&term="
                    + Uri.EscapeDataString(term), cancellation, gate: Gate).ConfigureAwait(false);
            }
            // Over its limit Apple answers 403 for a while.
            catch (UnauthorizedAccessException) { throw new MetadataThrottledException(TimeSpan.FromMinutes(1)); }
            using (document)
            {
                var candidates = new List<ArtworkCandidate>();
                bool known = false;
                foreach (var item in MusicBrainzIdentity.Items(document.RootElement, "results"))
                {
                    string title = ArtworkProviders.Text(item, "collectionName"), artist = ArtworkProviders.Text(item, "artistName");
                    int match = MusicMatch.Title(query.Title, title);
                    if (match == 0)
                        continue;
                    known = true;
                    string small = ArtworkProviders.Text(item, "artworkUrl100");
                    var sized = System.Text.RegularExpressions.Regex.Match(small, @"/\d+x\d+bb\.(jpg|png)$");
                    if (!sized.Success || ArtworkProviders.Https(small[..sized.Index] + "/3000x3000bb." + sized.Groups[1].Value) is not { } full
                        || ArtworkProviders.Https(small[..sized.Index] + "/600x600bb." + sized.Groups[1].Value) is not { } thumb)
                        continue;
                    string date = ArtworkProviders.Text(item, "releaseDate");
                    candidates.Add(new ArtworkCandidate(Id, title, thumb, full, 0, 0, "Apple: derechos de sus titulares · rights of their owners",
                        ArtworkProviders.Https(ArtworkProviders.Text(item, "collectionViewUrl")))
                    {
                        Format = MusicFormat.Digital, Year = date.Length >= 4 ? date[..4] : "", Region = ArtworkProviders.Text(item, "country"),
                        Edition = MusicMatch.Edition(title), Album = title, Artist = artist, Match = match,
                        Review = !MusicMatch.Artist(query.Artist, artist) || match < 90
                    });
                }
                return new MusicReply(known, candidates);
            }
        }
    }
}

/// <summary>
/// Deezer (https://developers.deezer.com/api): album search without a key, 50 requests every 5 seconds; its errors come
/// with status 200 and an «error» object (code 4: quota). Fronts of 1000 × 1000.
/// </summary>
internal sealed class DeezerProvider : IArtworkProvider
{
    private static readonly RateGate Gate = new(TimeSpan.FromMilliseconds(150));
    public string Id => "deezer";
    public string Name => "Deezer";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Pages => true;
    public bool Supports(ArtworkRequest request) => request.Music == MusicArt.Cover;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "cdn-images.dzcdn.net", "e-cdns-images.dzcdn.net", "cdns-images.dzcdn.net");

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        string album = $"album:\"{MusicBrainzIdentity.Escape(query.Title)}\"";
        var found = await Find(query.Artist.Trim().Length > 0 ? $"artist:\"{MusicBrainzIdentity.Escape(query.Artist)}\" {album}" : album).ConfigureAwait(false);
        if (found.Count == 0 && query.Artist.Trim().Length > 0)
            found = await Find(album).ConfigureAwait(false);
        return new MusicReply(found.Count > 0, found.Where(item => item.Image is not null).Select(item => item.Image!));

        async Task<IReadOnlyList<(ArtworkCandidate? Image, int Match)>> Find(string terms)
        {
            using var document = await ArtworkProviders.GetJsonAsync(client, $"https://api.deezer.com/search/album?limit=25&index={query.Page * 25}&q=" + Uri.EscapeDataString(terms),
                cancellation, gate: Gate).ConfigureAwait(false);
            if (document.RootElement.TryGetProperty("error", out var error))
            {
                int code = ArtworkProviders.Number(error, "code");
                if (code == 4)
                    throw new MetadataThrottledException(TimeSpan.FromSeconds(5));
                if (code == 700)
                    throw new ProviderUnavailableException(System.Net.HttpStatusCode.ServiceUnavailable);
                if (code == 800)
                    return [];
                throw new InvalidDataException("Deezer answered with an error.");
            }
            var list = new List<(ArtworkCandidate?, int)>();
            foreach (var item in MusicBrainzIdentity.Items(document.RootElement, "data"))
            {
                string title = ArtworkProviders.Text(item, "title");
                string artist = item.TryGetProperty("artist", out var who) ? ArtworkProviders.Text(who, "name") : "";
                int match = MusicMatch.Title(query.Title, title);
                if (match == 0)
                    continue;
                var full = ArtworkProviders.Https(ArtworkProviders.Text(item, "cover_xl"));
                var thumb = ArtworkProviders.Https(ArtworkProviders.Text(item, "cover_medium")) ?? full;
                list.Add((full is null || thumb is null ? null : new ArtworkCandidate(Id, title, thumb, full, 1000, 1000,
                    "Deezer: derechos de sus titulares · rights of their owners", ArtworkProviders.Https(ArtworkProviders.Text(item, "link")))
                {
                    Format = MusicFormat.Digital, Edition = MusicMatch.Edition(title), Album = title, Artist = artist, Match = match,
                    Review = !MusicMatch.Artist(query.Artist, artist) || match < 90
                }, match));
            }
            return list;
        }
    }
}

/// <summary>
/// TheAudioDB (https://www.theaudiodb.com/free_music_api) with its free public key: front and back of an album found by
/// artist and title, 30 requests a minute. Its «CDart» is the CD and its 3D cases are renders: neither is used.
/// </summary>
internal sealed class TheAudioDbProvider : IArtworkProvider
{
    /// <summary>The key TheAudioDB publishes for free use (the old test key «2» answers 404 since 2025).</summary>
    private const string FreeKey = "123";
    private static readonly RateGate Gate = new(TimeSpan.FromSeconds(2.1));
    public string Id => "theaudiodb";
    public string Name => "TheAudioDB";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Supports(ArtworkRequest request) => request.Music is MusicArt.Cover or MusicArt.Back;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "r2.theaudiodb.com", "www.theaudiodb.com");

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        // Its album search needs the artist.
        if (query.Artist.Trim().Length == 0)
            return new MusicReply(false, []);
        using var document = await ArtworkProviders.GetJsonAsync(client, $"https://www.theaudiodb.com/api/v1/json/{FreeKey}/searchalbum.php?s="
            + Uri.EscapeDataString(query.Artist.Trim()) + "&a=" + Uri.EscapeDataString(query.Title.Trim()), cancellation, gate: Gate).ConfigureAwait(false);
        var candidates = new List<ArtworkCandidate>();
        bool known = false;
        foreach (var item in MusicBrainzIdentity.Items(document.RootElement, "album"))
        {
            string title = ArtworkProviders.Text(item, "strAlbum"), artist = ArtworkProviders.Text(item, "strArtist");
            int match = MusicMatch.Title(query.Title, title);
            if (match == 0)
                continue;
            known = true;
            string link = request.Music == MusicArt.Back ? ArtworkProviders.Text(item, "strAlbumBack")
                : ArtworkProviders.Text(item, "strAlbumThumbHQ") is { Length: > 0 } hq ? hq : ArtworkProviders.Text(item, "strAlbumThumb");
            if (ArtworkProviders.Https(link) is not { } full)
                continue;
            string id = ArtworkProviders.Text(item, "idAlbum");
            candidates.Add(new ArtworkCandidate(Id, title, ArtworkProviders.Https(link + "/preview") ?? full, full, 0, 0,
                "TheAudioDB: derechos de sus titulares · rights of their owners", id.Length > 0 ? new Uri($"https://www.theaudiodb.com/album/{Uri.EscapeDataString(id)}") : null)
            {
                Year = ArtworkProviders.Text(item, "intYearReleased"), Album = title, Artist = artist, Match = match,
                Edition = MusicMatch.Edition(title), Review = !MusicMatch.Artist(query.Artist, artist) || match < 90
            });
        }
        return new MusicReply(known, candidates);
    }
}

/// <summary>
/// Fanart.tv (https://fanart.tv/api-docs/), with the user's API key: the album covers its community uploads, looked up
/// by the release group MBID that MusicBrainz gives. Its «cdart» is the CD, never used for the record.
/// </summary>
internal sealed class FanartTvProvider : IArtworkProvider
{
    private static readonly RateGate Gate = new(TimeSpan.FromMilliseconds(250));
    public string Id => "fanarttv";
    public string Name => "Fanart.tv";
    public ProviderAccess Access => ProviderAccess.Credential;
    public bool Supports(ArtworkRequest request) => request.Music == MusicArt.Cover;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "assets.fanart.tv");

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        var album = await MusicBrainzIdentity.FindAsync(client, query, cancellation).ConfigureAwait(false);
        if (album.Groups.Count == 0)
            return new MusicReply(false, []);
        var candidates = new List<ArtworkCandidate>();
        foreach (var group in album.Groups)
        {
            using var document = await ArtworkProviders.GetJsonAsync(client, $"https://webservice.fanart.tv/v3/music/albums/{group.Id}?api_key="
                + Uri.EscapeDataString(credential ?? ""), cancellation, gate: Gate).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("albums", out var albums) || albums.ValueKind != JsonValueKind.Object
                || !albums.TryGetProperty(group.Id, out var art))
                continue;
            foreach (var cover in MusicBrainzIdentity.Items(art, "albumcover"))
            {
                if (ArtworkProviders.Https(ArtworkProviders.Text(cover, "url")) is not { } full)
                    continue;
                var thumb = ArtworkProviders.Https(full.AbsoluteUri.Replace("/fanart/", "/preview/", StringComparison.Ordinal)) ?? full;
                candidates.Add(new ArtworkCandidate(Id, group.Title, thumb, full, 0, 0, "Fanart.tv: obra de su autor · its author's work",
                    new Uri($"https://fanart.tv/music/{group.Id}"))
                {
                    Album = group.Title, Artist = group.Artist, Match = group.Match, Review = !group.ArtistFits || group.Match < 90
                });
            }
        }
        return new MusicReply(true, candidates);
    }
}

/// <summary>
/// The real size of album images, read from the first bytes of each file (PNG, JPEG, GIF, WebP) with a ranged request,
/// so that low quality images are dropped before they are offered: a side under <see cref="MinimumSide"/> pixels.
/// An image whose size cannot be read is kept with its size unknown; the automatic search checks it after the download.
/// </summary>
public static class MusicImageSize
{
    /// <summary>The shorter side an album image needs: below it the image is low quality.</summary>
    public const int MinimumSide = 500;
    private const int HeaderBytes = 256 * 1024;
    private static readonly SemaphoreSlim Parallel = new(6);

    public static bool TooSmall(int width, int height) => width > 0 && height > 0 && Math.Min(width, height) < MinimumSide;

    internal static async Task<IReadOnlyList<ArtworkCandidate>> MeasureAsync(HttpClient client, IArtworkProvider provider,
        IReadOnlyList<ArtworkCandidate> found, CancellationToken cancellation)
    {
        var measured = await Task.WhenAll(found.Select(async item =>
        {
            if (item.Width > 0 && item.Height > 0 || !provider.Serves(item.Image))
                return item;
            var size = await ReadAsync(client, item.Image, cancellation).ConfigureAwait(false);
            return size is { } known ? item with { Width = known.Width, Height = known.Height } : item;
        })).ConfigureAwait(false);
        var kept = measured.Where(item => !TooSmall(item.Width, item.Height)).ToArray();
        return new MusicReply(found is not MusicReply reply || reply.AlbumFound, kept) { LowQuality = measured.Length - kept.Length };
    }

    /// <summary>The width and height of a remote image, or null when it cannot be read in time.</summary>
    public static async Task<(int Width, int Height)?> ReadAsync(HttpClient client, Uri image, CancellationToken cancellation)
    {
        await Parallel.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromSeconds(10));
            using var message = new HttpRequestMessage(HttpMethod.Get, image);
            message.Headers.Range = new RangeHeaderValue(0, HeaderBytes - 1);
            message.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return null;
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            var buffer = new byte[HeaderBytes];
            int length = 0;
            while (length < buffer.Length)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(length), deadline.Token).ConfigureAwait(false);
                if (read == 0)
                    break;
                length += read;
                if (Parse(buffer.AsSpan(0, length)) is { } early)
                    return early;
            }
            return Parse(buffer.AsSpan(0, length));
        }
        // Measuring never fails the search: an image that cannot be read keeps its size unknown.
        catch (Exception) when (!cancellation.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            Parallel.Release();
        }
    }

    /// <summary>The size written in an image header, or null when the bytes are not enough or not a known format.</summary>
    public static (int Width, int Height)? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 24 && data[0] == 0x89 && data[1] == (byte)'P' && data[2] == (byte)'N' && data[3] == (byte)'G')
            return (BigEndian(data, 16, 4), BigEndian(data, 20, 4));
        if (data.Length >= 10 && data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F')
            return (data[6] | data[7] << 8, data[8] | data[9] << 8);
        if (data.Length >= 30 && data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F'
            && data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B' && data[11] == (byte)'P')
        {
            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)' ')
                return ((data[26] | data[27] << 8) & 0x3FFF, (data[28] | data[29] << 8) & 0x3FFF);
            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'L' && data.Length >= 25)
            {
                int bits = data[21] | data[22] << 8 | data[23] << 16 | data[24] << 24;
                return ((bits & 0x3FFF) + 1, (bits >> 14 & 0x3FFF) + 1);
            }
            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'X')
                return (1 + (data[24] | data[25] << 8 | data[26] << 16), 1 + (data[27] | data[28] << 8 | data[29] << 16));
            return null;
        }
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
            return null;
        // JPEG: walk the segments up to a start of frame (SOF0–SOF15 but DHT, JPG and DAC).
        int at = 2;
        while (at + 9 < data.Length)
        {
            if (data[at] != 0xFF)
                return null;
            byte marker = data[at + 1];
            if (marker == 0xFF) { at++; continue; }
            if (marker is 0xD8 or 0x01 or >= 0xD0 and <= 0xD7) { at += 2; continue; }
            int size = BigEndian(data, at + 2, 2);
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                return (BigEndian(data, at + 7, 2), BigEndian(data, at + 5, 2));
            if (marker == 0xDA || size < 2)
                return null;
            at += 2 + size;
        }
        return null;
    }

    private static int BigEndian(ReadOnlySpan<byte> data, int at, int count)
    {
        int value = 0;
        for (int index = 0; index < count; index++)
            value = value << 8 | data[at + index];
        return value;
    }
}

/// <summary>The order of the music providers for each part (front, back, record), defaults and ranking.</summary>
public static class MusicArtworkPriority
{
    /// <summary>The default order of the providers that offer each part; the web search is last and never automatic.</summary>
    public static IReadOnlyList<string> Default(MusicArt art) => art switch
    {
        MusicArt.Back => ["discogs", "musicbrainz", "theaudiodb", "bing"],
        MusicArt.Vinyl => ["discogs", "musicbrainz", "brave", "bing"],
        _ => ["discogs", "musicbrainz", "itunes", "fanarttv", "theaudiodb", "deezer", "bing"]
    };

    /// <summary>
    /// The results in the order they are offered: the certain ones before those to review, then the edition's format
    /// (vinyl, CD, other physical, digital, unknown) over the provider, then the closer title, the provider's priority,
    /// an image of <paramref name="sameEdition"/> (for a back that matches the front), and the larger image.
    /// </summary>
    public static IReadOnlyList<ArtworkCandidate> Rank(IEnumerable<ArtworkCandidate> candidates, IReadOnlyList<string> order, Uri? sameEdition = null)
    {
        int Position(string provider) => order.ToList().IndexOf(provider) is var index and >= 0 ? index : order.Count;
        return candidates.OrderBy(item => item.OfferedFront ? 1 : 0)
            .ThenBy(item => NeedsReview(item) ? 1 : 0)
            .ThenBy(item => MusicFormats.Rank(item.Format))
            .ThenBy(item => item.Match >= 100 ? 0 : item.Match >= 90 ? 1 : 2)
            .ThenBy(item => sameEdition is not null && item.Page == sameEdition ? 0 : 1)
            .ThenBy(item => Position(item.Provider))
            .ThenByDescending(item => Math.Max(item.Width, item.Height))
            .ToArray();
    }

    /// <summary>Whether a result must be checked by the user: marked so, or found by the web search.</summary>
    public static bool NeedsReview(ArtworkCandidate candidate) => candidate.Review || candidate.Provider == "bing";

    /// <summary>Whether the automatic search may apply a result: certain, and the part it was searched for.</summary>
    public static bool Automatic(ArtworkCandidate candidate) => !NeedsReview(candidate) && !candidate.OfferedFront
        && !MusicImageSize.TooSmall(candidate.Width, candidate.Height);
}

/// <summary>What the automatic search chose for one part of an album, and how each provider answered.</summary>
public sealed record MusicArtChoice(MusicArt Art, ArtworkCandidate? Candidate, IReadOnlyList<ProviderOutcome> Outcomes, int Reviewable)
{
    /// <summary>The other results the automatic search may apply, best first, for when the chosen one cannot be used.</summary>
    public IReadOnlyList<ArtworkCandidate> Alternatives { get; init; } = [];
}

/// <summary>
/// The automatic search of an album's artwork (front, back and record, each on its own): every enabled provider that
/// offers the part is asked at once, each at its own pace, and the best certain result wins by format first. Results
/// to review and the web search are never applied. Nothing is downloaded here.
/// </summary>
public static class MusicArtworkAutomatic
{
    public static async Task<MusicArtChoice> FindAsync(HttpClient client, IReadOnlyList<IArtworkProvider> ordered, ArtworkQuery query, MusicArt art,
        Func<string, string?> credential, CancellationToken cancellation = default, IReadOnlyCollection<string>? taken = null, Uri? sameEdition = null)
    {
        var request = ArtworkRequest.ForAlbum(art);
        var providers = ordered.Where(provider => provider.Id != "bing" && provider.Supports(request)).ToArray();
        var replies = await Task.WhenAll(providers.Select(provider =>
            ArtworkProviders.SearchAsync(client, [provider], query, request, credential, cancellation, automatic: true))).ConfigureAwait(false);
        var ranked = MusicArtworkPriority.Rank(replies.SelectMany(reply => reply.Candidates), providers.Select(provider => provider.Id).ToArray(), sameEdition);
        var usable = ranked.Where(item => MusicArtworkPriority.Automatic(item) && taken?.Contains(item.Image.AbsoluteUri) != true).ToArray();
        return new MusicArtChoice(art, usable.FirstOrDefault(), replies.SelectMany(reply => reply.Outcomes).ToArray(), ranked.Count(MusicArtworkPriority.NeedsReview))
        {
            Alternatives = usable.Skip(1).ToArray()
        };
    }
}
