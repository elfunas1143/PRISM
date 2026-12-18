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
/// What the catalogues tell about the album's physical editions, gathered while searching and used for the next
/// queries (section 4.2): catalogue numbers, barcodes, labels, years, edition names, colours, other titles and the
/// artist's or label's official sites.
/// </summary>
public sealed class VinylMetadata
{
    private readonly object _lock = new();
    private readonly Dictionary<string, HashSet<string>> _values = new(StringComparer.Ordinal);

    public const string CatalogNumber = "catno", Barcode = "barcode", Label = "label", Year = "year", Edition = "edition", Colour = "colour",
        Title = "title", OfficialDomain = "official", Store = "store";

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

    /// <summary>The labels, catalogue numbers, barcode and official links of one release and its first artist.</summary>
    public static async Task DetailsAsync(HttpClient client, MusicBrainzIdentity.Release release, VinylMetadata metadata, Action counted, CancellationToken cancellation)
    {
        counted();
        using var document = await ArtworkProviders.GetJsonAsync(client,
            $"{MusicBrainzIdentity.Api}/release/{release.Id}?inc=labels+url-rels+artist-credits&fmt=json", cancellation, attempts: 4, gate: MusicBrainzIdentity.Gate).ConfigureAwait(false);
        var root = document.RootElement;
        metadata.Add(VinylMetadata.Barcode, ArtworkProviders.Text(root, "barcode"));
        foreach (var info in MusicBrainzIdentity.Items(root, "label-info"))
        {
            metadata.Add(VinylMetadata.CatalogNumber, ArtworkProviders.Text(info, "catalog-number"));
            if (info.TryGetProperty("label", out var label))
                metadata.Add(VinylMetadata.Label, ArtworkProviders.Text(label, "name"));
        }
        Links(root);
        var artist = MusicBrainzIdentity.Items(root, "artist-credit").Select(part => part.TryGetProperty("artist", out var who) ? ArtworkProviders.Text(who, "id") : "")
            .FirstOrDefault(id => Guid.TryParse(id, out _));
        if (artist is not null)
        {
            counted();
            using var person = await ArtworkProviders.GetJsonAsync(client, $"{MusicBrainzIdentity.Api}/artist/{artist}?inc=url-rels&fmt=json", cancellation,
                attempts: 4, gate: MusicBrainzIdentity.Gate).ConfigureAwait(false);
            Links(person.RootElement);
        }

        void Links(JsonElement element)
        {
            foreach (var relation in MusicBrainzIdentity.Items(element, "relations"))
            {
                string type = ArtworkProviders.Text(relation, "type");
                if (type is not ("official homepage" or "purchase for mail-order" or "bandcamp" or "purchase for download"))
                    continue;
                if (relation.TryGetProperty("url", out var url) && ArtworkProviders.Https(ArtworkProviders.Text(url, "resource")) is { } link
                    && VinylDomains.Normalise(link.Host) is { } domain && !VinylDomains.NotAShop(domain) && domain != "bandcamp.com")
                    metadata.Add(VinylMetadata.OfficialDomain, domain);
            }
        }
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

/// <summary>One search of the web: its words, what it is based on, and the language.</summary>
public sealed record VinylQuery(string Text, string Kind, string Language = "en");

/// <summary>
/// The queries for the web sources (section 4), most useful first: the exact edition (catalogue number, barcode),
/// then the album's words with «vinyl», then the game's for a soundtrack, then other languages. Each level uses more of
/// them; the budget of requests decides how many are really sent.
/// </summary>
public static class VinylQueries
{
    public static IReadOnlyList<VinylQuery> Build(VinylAlbum album, VinylMetadata metadata, VinylSearchLevel level)
    {
        var list = new List<VinylQuery>();
        string artist = album.SearchArtist;
        string title = album.Title.Trim();
        string both = string.Join(' ', new[] { artist, title }.Where(text => text.Length > 0));
        void Add(string text, string kind, string language = "en")
        {
            text = Regex.Replace(text, @"\s+", " ").Trim();
            if (text.Length > 0 && list.All(item => !item.Text.Equals(text, StringComparison.OrdinalIgnoreCase)))
                list.Add(new VinylQuery(text, kind, language));
        }
        var catalog = metadata.Get(VinylMetadata.CatalogNumber).Where(value => value.Length >= 3 && !value.Equals("none", StringComparison.OrdinalIgnoreCase)).Take(3).ToArray();
        var barcodes = metadata.Get(VinylMetadata.Barcode).Where(value => value.Length >= 8).Take(2).ToArray();
        string game = album.Soundtrack || album.GameTitle is not null ? album.Game : "";

        // The exact edition first: it finds that pressing's own photos.
        foreach (string number in catalog.Take(level == VinylSearchLevel.Quick ? 1 : 3))
            Add($"{title} {number} vinyl", "catalog");
        if (game.Length > 0)
        {
            Add($"{game} soundtrack vinyl record", "game");
            Add($"{game} OST vinyl LP", "game");
        }
        Add($"{both} vinyl record", "basic");
        Add($"{both} vinyl LP", "basic");
        Add($"{both} vinyl product photo", "basic");
        Add($"{both} vinyl record isolated", "basic");
        if (level == VinylSearchLevel.Quick)
            return list;

        foreach (string barcode in barcodes)
            Add(barcode, "barcode");
        foreach (string label in metadata.Get(VinylMetadata.Label).Take(2))
            Add($"{label} {title} vinyl", "label");
        foreach (string colour in metadata.Get(VinylMetadata.Colour).Take(3))
            Add($"{title} {colour} vinyl", "colour");
        foreach (string edition in metadata.Get(VinylMetadata.Edition).Take(2))
            Add($"{title} {edition} vinyl", "edition");
        foreach (string year in metadata.Get(VinylMetadata.Year).OrderBy(value => value).Take(2))
            Add($"{both} {year} vinyl", "year");
        if (game.Length > 0)
        {
            Add($"{game} original soundtrack LP", "game");
            Add($"{game} collector edition vinyl", "game");
            Add($"{game} game soundtrack record", "game");
            Add($"{game} vinyl box set", "game");
            foreach (string number in catalog.Take(1))
                Add($"{game} vinyl {number}", "game");
            Add($"{game} vinyl pressing", "game");
        }
        Add($"{both} vinyl disc", "basic");
        Add($"{both} vinyl pressing", "basic");
        Add($"{both} vinyl record transparent PNG", "basic");
        foreach (string other in metadata.Get(VinylMetadata.Title).Where(text => !text.Equals(title, StringComparison.OrdinalIgnoreCase)).Take(2))
            Add($"{other} vinyl", "title", Latin(other) ? "en" : "ja");
        if (level == VinylSearchLevel.Extended)
            return list;

        Add($"{both} vinyl mockup", "basic");
        Add($"{both} vinyl unboxing", "basic");
        Add($"{both} vinyl side A", "basic");
        Add($"{both} vinyl side B", "basic");
        Add($"{both} vinyl record label", "label-photo");
        // Other languages (section 4.4): Spanish always; Japanese for a soundtrack or an original title in Japanese.
        Add($"{both} disco de vinilo", "language", "es");
        Add($"{title} vinilo LP", "language", "es");
        var japanese = metadata.Get(VinylMetadata.Title).FirstOrDefault(text => Regex.IsMatch(text, @"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]"))
            ?? (Regex.IsMatch(title, @"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]") ? title : null);
        if (japanese is not null || game.Length > 0)
        {
            string name = japanese ?? (game.Length > 0 ? game : title);
            Add($"{name} レコード", "language", "ja");
            Add($"{name} アナログレコード", "language", "ja");
            Add($"{name} LP盤", "language", "ja");
            Add($"{name} サウンドトラック レコード", "language", "ja");
        }
        return list;
    }

    /// <summary>The query for one shop: the best words for it plus «site:» (the results are filtered by the site anyway).</summary>
    public static string ForSite(VinylAlbum album, string domain, int variant = 0)
    {
        string game = album.Soundtrack || album.GameTitle is not null ? album.Game : "";
        string words = variant == 0
            ? game.Length > 0 ? $"{game} vinyl" : $"{album.SearchArtist} {album.Title} vinyl"
            : $"{album.Title} vinyl record";
        return Regex.Replace($"{words} site:{domain}", @"\s+", " ").Trim();
    }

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
