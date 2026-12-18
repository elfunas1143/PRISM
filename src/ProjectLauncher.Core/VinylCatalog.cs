using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProjectLauncher.Core;

/// <summary>The album whose record is searched, as the library knows it.</summary>
public sealed record VinylAlbum(string Title, string Artist = "", string Year = "", string? GameTitle = null, bool Soundtrack = false)
{
    public ArtworkQuery Query => new(Title, Artist: Artist, Part: "vinyl record disc");

    /// <summary>The artist when it helps a search: not «Various Artists» nor empty.</summary>
    public string SearchArtist => Regex.IsMatch(Artist, @"^\s*(various( artists)?|varios( artistas)?|v\.?a\.?)\s*$", RegexOptions.IgnoreCase) ? "" : Artist.Trim();

    /// <summary>The game of a soundtrack: its own title, or the album's without «Original Soundtrack» and the like.</summary>
    public string Game => GameTitle is { Length: > 0 } game ? game.Trim()
        : Regex.Replace(Title, @"[\(\[]?\b(original\s+)?(game\s+)?(sound\s*track|ost|score|music)\b.*$", "", RegexOptions.IgnoreCase).Trim(' ', '-', ':', '(', '[');
}

/// <summary>
/// What the catalogues tell about the album's physical editions, gathered while searching: catalogue numbers,
/// barcodes, labels, years, edition names, colours and other titles.
/// </summary>
public sealed class VinylMetadata
{
    private readonly object _lock = new();
    private readonly Dictionary<string, HashSet<string>> _values = new(StringComparer.Ordinal);

    public const string CatalogNumber = "catno", Barcode = "barcode", Label = "label", Year = "year", Edition = "edition", Colour = "colour",
        Title = "title", Store = "store";

    public void Add(string kind, string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > 120 || value.Equals("none", StringComparison.OrdinalIgnoreCase))
            return;
        lock (_lock)
        {
            if (!_values.TryGetValue(kind, out var set))
                _values[kind] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (set.Count < 40)
                set.Add(value);
        }
    }

    public IReadOnlyList<string> Get(string kind)
    {
        lock (_lock)
            return _values.TryGetValue(kind, out var set) ? set.ToArray() : [];
    }
}

/// <summary>An image that may show the record, with where it came from and what its edition says.</summary>
public sealed record VinylImageRef(string SourceId, string SourceName, ArtworkCandidate Image, DiscHints Hints, bool Web)
{
    /// <summary>A smaller copy to use when the original cannot be downloaded.</summary>
    public Uri? Fallback { get; init; }
    /// <summary>The edition the image belongs to («2017 · US · iam8bit · Red/Black»), or empty.</summary>
    public string Edition { get; init; } = "";
    /// <summary>Whether the provider's terms let the original be kept on disk with the applied record.</summary>
    public bool KeepOriginal { get; init; }
    /// <summary>The order inside its source (catalogue images classified as the record first).</summary>
    public int Priority { get; init; }
}

/// <summary>
/// Discogs for the record (https://www.discogs.com/developers): the album's master and its vinyl versions (all the
/// pressings and reissues), or a search of vinyl releases; then each version's details with every image, main and
/// secondary, and its formats (descriptions and the free text that names colours and variants), labels, catalogue
/// numbers and barcodes. The versions are opened in steps of 5, 10 and 20 while not enough records are found. Each
/// image keeps its edition. 60 authenticated requests a minute.
/// </summary>
public static class DiscogsVinyl
{
    /// <summary>60 authenticated requests a minute (replaced in tests).</summary>
    internal static RateGate Gate { get; set; } = new(TimeSpan.FromSeconds(1.05));

    public sealed record Release(long Id, string Title, string Year, string Country, string Format, string Label, string CatalogNumber, Uri? Page);

    /// <summary>The vinyl releases of the album, most relevant first (exact title, then the master's own order).</summary>
    public static async Task<IReadOnlyList<Release>> ReleasesAsync(HttpClient client, string token, VinylAlbum album, VinylMetadata metadata,
        Action counted, CancellationToken cancellation)
    {
        void Authorize(HttpRequestMessage message) => message.Headers.Authorization = new AuthenticationHeaderValue("Discogs", "token=" + token);
        async Task<JsonDocument> Get(string url)
        {
            counted();
            return await ArtworkProviders.GetJsonAsync(client, url, cancellation, Authorize, gate: Gate).ConfigureAwait(false);
        }
        string artist = album.SearchArtist;
        string terms = "release_title=" + Uri.EscapeDataString(album.Title) + (artist.Length > 0 ? "&artist=" + Uri.EscapeDataString(artist) : "");
        var releases = new List<Release>();
        // The master gathers every version; its vinyl versions are the pressings and reissues.
        using (var masters = await Get("https://api.discogs.com/database/search?type=master&per_page=10&" + terms).ConfigureAwait(false))
        {
            var master = MusicBrainzIdentity.Items(masters.RootElement, "results")
                .Select(item => (Id: Id(item), Match: MusicMatch.Title(album.Title, AfterDash(ArtworkProviders.Text(item, "title")))))
                .Where(item => item.Id > 0 && item.Match >= 64).OrderByDescending(item => item.Match).FirstOrDefault();
            if (master.Id > 0)
            {
                using var versions = await Get($"https://api.discogs.com/masters/{master.Id}/versions?format=Vinyl&per_page=100&page=1").ConfigureAwait(false);
                foreach (var item in MusicBrainzIdentity.Items(versions.RootElement, "versions"))
                {
                    string format = ArtworkProviders.Text(item, "format");
                    var majors = MusicBrainzIdentity.Items(item, "major_formats").Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!).ToArray();
                    if (!majors.Contains("Vinyl") && !format.Contains("Vinyl", StringComparison.OrdinalIgnoreCase) && !format.Contains("LP", StringComparison.Ordinal))
                        continue;
                    string released = ArtworkProviders.Text(item, "released");
                    releases.Add(new Release(Id(item), ArtworkProviders.Text(item, "title"), released.Length >= 4 ? released[..4] : "",
                        ArtworkProviders.Text(item, "country"), format, ArtworkProviders.Text(item, "label"), ArtworkProviders.Text(item, "catno"), Page(item)));
                }
            }
        }
        // Without a master (or with few vinyl versions): the vinyl releases found by title.
        if (releases.Count < 5)
        {
            using var search = await Get("https://api.discogs.com/database/search?type=release&format=Vinyl&per_page=50&" + terms).ConfigureAwait(false);
            foreach (var item in MusicBrainzIdentity.Items(search.RootElement, "results"))
            {
                if (MusicMatch.Title(album.Title, AfterDash(ArtworkProviders.Text(item, "title"))) == 0)
                    continue;
                var formats = MusicBrainzIdentity.Items(item, "format").Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!).ToArray();
                if (!formats.Contains("Vinyl"))
                    continue;
                foreach (var barcode in MusicBrainzIdentity.Items(item, "barcode").Where(value => value.ValueKind == JsonValueKind.String).Take(3))
                    metadata.Add(VinylMetadata.Barcode, Digits(barcode.GetString()!));
                var labels = MusicBrainzIdentity.Items(item, "label").Where(value => value.ValueKind == JsonValueKind.String).Select(value => value.GetString()!).ToArray();
                releases.Add(new Release(Id(item), AfterDash(ArtworkProviders.Text(item, "title")), ArtworkProviders.Text(item, "year"), ArtworkProviders.Text(item, "country"),
                    string.Join(", ", formats), labels.FirstOrDefault() ?? "", ArtworkProviders.Text(item, "catno"), Page(item)));
            }
        }
        foreach (var release in releases)
        {
            metadata.Add(VinylMetadata.CatalogNumber, release.CatalogNumber);
            metadata.Add(VinylMetadata.Label, release.Label);
            metadata.Add(VinylMetadata.Year, release.Year);
        }
        return releases.Where(release => release.Id > 0).DistinctBy(release => release.Id).ToArray();
    }

    /// <summary>Every image of one release, with its edition's texts.</summary>
    public static async Task<IReadOnlyList<VinylImageRef>> ImagesAsync(HttpClient client, string token, Release release, VinylAlbum album,
        VinylMetadata metadata, Action counted, CancellationToken cancellation)
    {
        counted();
        using var details = await ArtworkProviders.GetJsonAsync(client, $"https://api.discogs.com/releases/{release.Id}", cancellation,
            message => message.Headers.Authorization = new AuthenticationHeaderValue("Discogs", "token=" + token), gate: Gate).ConfigureAwait(false);
        var root = details.RootElement;
        var formats = MusicBrainzIdentity.Items(root, "formats").ToArray();
        var media = formats.Select(f => ArtworkProviders.Text(f, "name")).ToArray();
        var texts = formats.SelectMany(f => MusicBrainzIdentity.Items(f, "descriptions").Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => value.GetString()!).Append(ArtworkProviders.Text(f, "text"))).Where(text => text.Length > 0).ToArray();
        foreach (var label in MusicBrainzIdentity.Items(root, "labels"))
        {
            metadata.Add(VinylMetadata.Label, ArtworkProviders.Text(label, "name"));
            metadata.Add(VinylMetadata.CatalogNumber, ArtworkProviders.Text(label, "catno"));
        }
        foreach (var identifier in MusicBrainzIdentity.Items(root, "identifiers"))
            if (ArtworkProviders.Text(identifier, "type") == "Barcode")
                metadata.Add(VinylMetadata.Barcode, Digits(ArtworkProviders.Text(identifier, "value")));
        foreach (var medium in formats)
            if (ArtworkProviders.Text(medium, "text") is { Length: > 0 } colour && Regex.IsMatch(colour, @"vinyl|colou?r|red|blue|green|black|white|clear|transparent|marble|splatter|swirl|smoke|gold|silver|pink|purple|orange|yellow|picture", RegexOptions.IgnoreCase))
                metadata.Add(VinylMetadata.Colour, colour);
        string year = ArtworkProviders.Text(root, "year") is { Length: > 0 } y && y != "0" ? y : release.Year;
        metadata.Add(VinylMetadata.Year, year);
        string notes = ArtworkProviders.Text(root, "notes");
        string description = string.Join(", ", media.Concat(texts)) + (notes.Length > 0 ? " · " + notes[..Math.Min(400, notes.Length)] : "");
        string edition = string.Join(" · ", new[] { year, ArtworkProviders.Text(root, "country"), release.Label, release.CatalogNumber,
            string.Join(", ", texts.Where(text => !Regex.IsMatch(text, @"^(LP|Album|Reissue|Repress|Remastered|Stereo|Gatefold)$", RegexOptions.IgnoreCase))) }
            .Where(text => text.Length > 0));
        var format = MusicFormats.Of(media);
        var page = ArtworkProviders.Https(ArtworkProviders.Text(root, "uri")) ?? release.Page;
        int match = MusicMatch.Title(album.Title, ArtworkProviders.Text(root, "title") is { Length: > 0 } title ? title : release.Title);
        var images = new List<VinylImageRef>();
        int order = 0;
        foreach (var image in MusicBrainzIdentity.Items(root, "images"))
        {
            if (ArtworkProviders.Https(ArtworkProviders.Text(image, "uri")) is not { } full)
                continue;
            var thumb = ArtworkProviders.Https(ArtworkProviders.Text(image, "uri150")) ?? full;
            bool primary = ArtworkProviders.Text(image, "type") == "primary";
            // The main image is the front almost always; it is still looked at (some editions show the record there).
            images.Add(new VinylImageRef("discogs", "Discogs", new ArtworkCandidate("discogs", release.Title, thumb, full,
                ArtworkProviders.Number(image, "width"), ArtworkProviders.Number(image, "height"), "Discogs: derechos de sus titulares · rights of their owners", page)
            {
                Format = format, Year = year, Region = ArtworkProviders.Text(root, "country"), Edition = edition, Album = release.Title, Match = match, Review = true
            }, new DiscHints(format, description, match), Web: false) { Edition = edition, Priority = primary ? 50 + order : order });
            order++;
        }
        return images;
    }

    private static long Id(JsonElement item) => item.TryGetProperty("id", out var id) && id.TryGetInt64(out long number) ? number : 0;
    private static Uri? Page(JsonElement item) => ArtworkProviders.Text(item, "uri") is { Length: > 0 } path
        ? path.StartsWith('/') ? new Uri("https://www.discogs.com" + path) : ArtworkProviders.Https(path) : null;
    private static string AfterDash(string text) => text.IndexOf(" - ", StringComparison.Ordinal) is var split and > 0 ? text[(split + 3)..] : text;
    private static string Digits(string text) => new(text.Where(char.IsDigit).ToArray());
}

/// <summary>
/// MusicBrainz and the Cover Art Archive for the record: the album's editions with images, vinyl-only first, then mixed
/// boxes (whose images may show a CD: the detection decides); every image type is looked at, «Medium» first, because a
/// photo of the record is often filed as «Other», «Raw/Unedited» or even «Front». Also the editions' labels,
/// catalogue numbers, barcodes and the official sites linked to the release and its artist, for the other searches.
/// One MusicBrainz request a second, with the identifiable User-Agent.
/// </summary>
internal static class MusicBrainzVinyl
{
    private static readonly RateGate ArchiveGate = new(TimeSpan.FromMilliseconds(250));

    public static async Task<IReadOnlyList<MusicBrainzIdentity.Release>> ReleasesAsync(HttpClient client, VinylAlbum album, VinylMetadata metadata,
        Action counted, CancellationToken cancellation)
    {
        counted();
        var identity = await MusicBrainzIdentity.FindAsync(client, album.Query, cancellation).ConfigureAwait(false);
        foreach (var group in identity.Groups)
            if (!group.Title.Equals(album.Title, StringComparison.OrdinalIgnoreCase))
                metadata.Add(VinylMetadata.Title, group.Title);
        foreach (var release in identity.Releases)
        {
            if (release.Format is MusicFormat.Vinyl or MusicFormat.OtherPhysical)
            {
                metadata.Add(VinylMetadata.Year, release.Year);
                metadata.Add(VinylMetadata.Edition, release.Edition);
            }
            if (!release.Title.Equals(album.Title, StringComparison.OrdinalIgnoreCase))
                metadata.Add(VinylMetadata.Title, release.Title);
        }
        // Vinyl only first, then the mixed boxes; CDs and digital never give the record.
        return identity.Releases.Where(release => release.Artwork && release.Format is MusicFormat.Vinyl or MusicFormat.OtherPhysical)
            .OrderBy(release => release.Format == MusicFormat.Vinyl ? 0 : 1).ThenByDescending(release => release.Group.Match)
            .ThenByDescending(release => release.Count).ToArray();
    }

    /// <summary>Every image of one release in the archive, «Medium» first, then «Other» and the rest; PDFs never.</summary>
    public static async Task<IReadOnlyList<VinylImageRef>> ImagesAsync(HttpClient client, MusicBrainzIdentity.Release release, VinylAlbum album,
        Action counted, CancellationToken cancellation)
    {
        counted();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        using var document = await ArtworkProviders.GetJsonAsync(client, $"https://coverartarchive.org/release/{release.Id}", deadline.Token,
            attempts: 2, gate: ArchiveGate).ConfigureAwait(false);
        var found = new List<VinylImageRef>();
        string edition = string.Join(" · ", new[] { release.Year, release.Country, release.Edition }.Where(text => text.Length > 0));
        foreach (var image in MusicBrainzIdentity.Items(document.RootElement, "images"))
        {
            var types = MusicBrainzIdentity.Items(image, "types").Where(type => type.ValueKind == JsonValueKind.String).Select(type => type.GetString()!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var thumbnails = image.TryGetProperty("thumbnails", out var sizes) ? sizes : default;
            var full = MusicBrainzProvider.Secure(ArtworkProviders.Text(image, "image"));
            var large = MusicBrainzProvider.Secure(ArtworkProviders.Text(thumbnails, "1200"));
            var thumb = MusicBrainzProvider.Secure(ArtworkProviders.Text(thumbnails, "500")) ?? MusicBrainzProvider.Secure(ArtworkProviders.Text(thumbnails, "large")) ?? large ?? full;
            if (full is null || thumb is null || full.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                continue;
            // Booklets, spines, tracklists, stickers, obis and the like are never the record.
            if (types.Count > 0 && types.All(type => type is "Booklet" or "Spine" or "Tray" or "Track" or "Liner" or "Sticker" or "Poster" or "Obi" or "Watermark" or "Matrix/Runout" or "Top" or "Bottom"))
                continue;
            int priority = types.Contains("Medium") ? 0 : types.Contains("Other") || types.Contains("Raw/Unedited") || types.Count == 0 ? 10
                : types.Contains("Back") ? 30 : 40;
            string comment = ArtworkProviders.Text(image, "comment");
            string description = string.Join(", ", types) + (comment.Length > 0 ? " · " + comment : "") + (release.Format == MusicFormat.Vinyl ? " · Vinyl" : "");
            found.Add(new VinylImageRef("musicbrainz", "MusicBrainz · Cover Art Archive", new ArtworkCandidate("musicbrainz", release.Title, thumb, full, 0, 0,
                "Cover Art Archive: derechos de sus titulares · rights of their owners", new Uri($"https://musicbrainz.org/release/{release.Id}"))
            {
                Format = release.Format, Region = release.Country, Year = release.Year, Edition = edition, Album = release.Group.Title,
                Artist = release.Group.Artist, Match = release.Group.Match, Review = true
            }, new DiscHints(release.Format, description, release.Group.Match), Web: false)
            { Fallback = large, Edition = edition, KeepOriginal = true, Priority = priority });
        }
        return found.OrderBy(item => item.Priority).ToArray();
    }
}

/// <summary>How well a text found on the web names the album.</summary>
public static class VinylQueries
{
    /// <summary>How much of the album's title (or game) a web text names, from 0 to 100.</summary>
    public static int Relevance(VinylAlbum album, string text)
    {
        // Numbers stuck to words («ペルソナ5», «P5», «4xLP») are words of their own.
        static HashSet<string> Words(string value) => Regex.Split(Regex.Replace(value.ToLowerInvariant().Normalize(NormalizationForm.FormKD),
                @"(?<=\p{L})(?=\p{N})|(?<=\p{N})(?=\p{L})", " "), @"[^\p{L}\p{N}]+")
            .Where(word => (word.Length > 1 || word.All(char.IsDigit)) && word is not ("the" or "original" or "soundtrack" or "ost" or "vinyl" or "lp" or "record" or "edition" or "of" or "and"))
            .ToHashSet();
        var wanted = Words(album.Title);
        if (wanted.Count == 0)
            return 0;
        var found = Words(text);
        int score = (int)Math.Round(100.0 * wanted.Count(found.Contains) / wanted.Count);
        // A different number (Persona 3 / Persona 5) is another album.
        var numbers = wanted.Where(word => word.All(char.IsDigit)).ToArray();
        if (numbers.Length > 0 && found.Any(word => word.All(char.IsDigit) && word.Length <= 2) && !numbers.Any(found.Contains))
            return 0;
        if (album.Game is { Length: > 0 } title && score < 100)
        {
            var gameWords = Words(title);
            if (gameWords.Count > 0)
                score = Math.Max(score, (int)Math.Round(100.0 * gameWords.Count(found.Contains) / gameWords.Count) - 10);
        }
        return score;
    }

    private static bool Latin(string text) => text.All(character => character < '\u0250' || !char.IsLetter(character));
}
