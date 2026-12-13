using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>What the user is looking for: a resource of a game, or an artwork of one of its soundtrack albums (R7).</summary>
public sealed record ArtworkRequest(ResourceKind? Kind, MusicArt? Music = null)
{
    public static ArtworkRequest For(ResourceKind kind) => new(kind);
    public static ArtworkRequest ForAlbum(MusicArt art) => new(null, art);
}

/// <summary>The terms of a search: the game (or album) title, its platform, its Steam app and the album's artist.</summary>
/// <param name="Part">The part being looked for, in English («front cover», «disc»…), for the web search.</param>
/// <param name="OtherPlatform">The platform the game runs on when it is shown on another console's shelf.</param>
/// <param name="Region">The region the user prefers for this game (USA, Europe, Japan), first in the results.</param>
public sealed record ArtworkQuery(string Title, string Platform = "", uint? SteamAppId = null, string Artist = "",
    string Part = "", string OtherPlatform = "", string Region = "");

/// <summary>What kind of image a result is: a scan of the real item, a clean reconstruction, fan art, or found on the web.</summary>
public enum ArtworkVariant { Unknown, Scan, Reconstructed, FanArt, Official, Web }

/// <summary>
/// One image a provider offers: a thumbnail for the grid, the full image, its size when known, the licence or terms it
/// comes with, and the page that shows its source.
/// </summary>
public sealed record ArtworkCandidate(string Provider, string Title, Uri Thumbnail, Uri Image, int Width, int Height,
    string License, Uri? Page)
{
    /// <summary>The SHA-1 that Commons publishes for the file, checked after the download.</summary>
    public string? Sha1 { get; init; }
    /// <summary>The region printed on the item (LaunchBox: North America, Europe, Japan…), or empty.</summary>
    public string Region { get; init; } = "";
    public ArtworkVariant Variant { get; init; }
    /// <summary>Width over height of the picture when the provider tells it (Bing: its thumbnail), or 0.</summary>
    public float Shape { get; init; }
    /// <summary>A full cover offered on the front or back cover tab: the part is cut out of it when it is used.</summary>
    public bool Whole { get; init; }

    /// <summary>Width over height, from the size or the shape the provider gave, or 0 when unknown.</summary>
    public float Aspect => Width > 0 && Height > 0 ? Width / (float)Height : Shape;
}

/// <summary>
/// The pieces of one edition of a game from the same source (R7, «Conjuntos»): front, back, spine and discs of one
/// region, applied together.
/// </summary>
public sealed record ArtworkSet(string Provider, string Region, string Platform, IReadOnlyList<(ResourceKind Kind, int Slot, ArtworkCandidate Image)> Pieces);

/// <summary>Whether a provider can be used now: open to everyone, or waiting for the user's own key or token.</summary>
public enum ProviderAccess { Open, Credential, LocalBase }

/// <summary>A source of artwork with the common search of R7.</summary>
public interface IArtworkProvider
{
    string Id { get; }
    string Name { get; }
    ProviderAccess Access { get; }
    bool Supports(ArtworkRequest request);
    /// <summary>Only images from the provider's own servers are downloaded.</summary>
    bool Serves(Uri image);
    Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation);
}

/// <summary>How a provider answered a search.</summary>
public enum ProviderOutcomeKind { Found, Empty, NeedsCredential, Rejected, Throttled, Failed, NeedsDownload }
public sealed record ProviderOutcome(string Provider, ProviderOutcomeKind Kind, int Count);
public sealed record ArtworkSearchResult(IReadOnlyList<ArtworkCandidate> Candidates, IReadOnlyList<ProviderOutcome> Outcomes);

/// <summary>A provider the R7 evaluation looked at, with its decision and why (shown in the provider settings).</summary>
public enum ProviderDecision { Integrated, IntegratedWithCredential, Blocked, Discarded }
public sealed record ProviderEvaluation(string Id, string Name, ProviderDecision Decision, string Spanish, string English, Uri Site);

public static class ArtworkProviders
{
    internal const string UserAgent = "ProjectLauncher/0.1 (personal desktop artwork)";
    public const long MaxImageBytes = ResourceStore.MaxPresentationImageBytes;

    /// <summary>The integrated providers, in their default priority.</summary>
    public static IReadOnlyList<IArtworkProvider> All { get; } =
        [new LaunchBoxProvider(), new SteamGridDbProvider(), new CommonsProvider(), new MusicBrainzProvider(), new DiscogsProvider(), new BingImagesProvider()];

    public static IArtworkProvider? Find(string id) => All.FirstOrDefault(provider => provider.Id == id);

    /// <summary>The evaluation of R7-01 (2026-12-09), checked with real requests to every service.</summary>
    public static IReadOnlyList<ProviderEvaluation> Evaluated { get; } =
    [
        new("launchbox", "LaunchBox Games Database", ProviderDecision.Integrated,
            "Sin API de búsqueda: se descarga su base pública (Metadata.zip, unos 110 MB, actualizada a diario) y se consulta en tu equipo, como hacen otros programas. Las imágenes vienen de images.launchbox-app.com.",
            "No search API: its public database (Metadata.zip, about 110 MB, updated daily) is downloaded and searched on your computer, as other programs do. Images come from images.launchbox-app.com.",
            new Uri("https://gamesdb.launchbox-app.com")),
        new("bing", "Bing Imágenes", ProviderDecision.Integrated,
            "Búsqueda web automática con el título, la plataforma y la parte buscada. Lee la página pública de resultados, contra las condiciones de Bing, por decisión expresa del usuario para su uso personal (D-R7-07); si Bing bloquea la búsqueda, se detiene sin reintentar.",
            "Automatic web search with the title, platform and part. It reads the public results page, against Bing's terms, by the user's express decision for personal use (D-R7-07); if Bing blocks the search, it stops without retrying.",
            new Uri("https://www.bing.com/images")),
        new("google", "Google Imágenes", ProviderDecision.Blocked,
            "Su API de búsqueda está cerrada a clientes nuevos y se apaga el 1 de enero de 2027, y la web solo responde a navegadores con JavaScript. Sustituida por Bing (decisión del usuario).",
            "Its search API is closed to new customers and shuts down on 1 January 2027, and the site only answers browsers with JavaScript. Replaced by Bing (the user's decision).",
            new Uri("https://images.google.com")),
        new("commons", "Wikimedia Commons", ProviderDecision.Integrated,
            "API pública sin clave. Solo imágenes CC0, con la página de origen.",
            "Public API without a key. CC0 images only, with their source page.", new Uri("https://commons.wikimedia.org")),
        new("steamgriddb", "SteamGridDB", ProviderDecision.IntegratedWithCredential,
            "API v2 con clave personal gratuita (cuenta de SteamGridDB → Preferencias → API). Sin clave responde «Authentication Required».",
            "API v2 with a free personal key (SteamGridDB account → Preferences → API). Without a key it answers \"Authentication Required\".",
            new Uri("https://www.steamgriddb.com/api/v2")),
        new("musicbrainz", "MusicBrainz y Cover Art Archive", ProviderDecision.Integrated,
            "API pública sin clave (una consulta por segundo). Portadas, contraportadas y arte del vinilo.",
            "Public API without a key (one request per second). Front covers, back covers and vinyl record art.", new Uri("https://musicbrainz.org/doc/MusicBrainz_API")),
        new("discogs", "Discogs", ProviderDecision.IntegratedWithCredential,
            "La búsqueda exige un token personal (cuenta de Discogs → Ajustes → Desarrolladores). Sin él responde 401.",
            "Search needs a personal token (Discogs account → Settings → Developers). Without one it answers 401.",
            new Uri("https://www.discogs.com/developers")),
        new("screenscraper", "ScreenScraper", ProviderDecision.Blocked,
            "La API exige credenciales de desarrollador del programa (devid y devpassword), que concede ScreenScraper; sin ellas responde 403. No se integra hasta tenerlas.",
            "The API needs the program's developer credentials (devid and devpassword), granted by ScreenScraper; without them it answers 403. Not integrated until they exist.",
            new Uri("https://www.screenscraper.fr")),
        new("thecoverproject", "The Cover Project", ProviderDecision.Discarded,
            "Sin API; la web exige un desafío de navegador (Cloudflare) a los clientes automáticos. No se salta esa protección; el usuario decidió dejarlo descartado (2026-12-10).",
            "No API; the site puts automated clients through a browser challenge (Cloudflare). That protection is not bypassed; the user chose to leave it out (2026-12-10).",
            new Uri("https://www.thecoverproject.net"))
    ];

    /// <summary>
    /// Whether a result has the shape of what is wanted, when its shape is known: a card is a wide banner (92:43), a
    /// spine a narrow strip, upright or lying. Anything else, and a result of unknown shape, passes.
    /// </summary>
    public static bool Fits(ArtworkRequest request, ArtworkCandidate candidate)
    {
        float aspect = candidate.Aspect;
        if (aspect <= 0)
            return true;
        return request.Kind switch
        {
            ResourceKind.Card => aspect is >= 1.7f and <= 2.75f,
            ResourceKind.Spine => aspect <= 0.3f || aspect >= 1 / 0.3f,
            _ => true
        };
    }

    /// <summary>
    /// Searches the providers in priority order and keeps each one's answer. A provider that needs a credential the
    /// user did not enter is not contacted.
    /// </summary>
    public static async Task<ArtworkSearchResult> SearchAsync(HttpClient client, IEnumerable<IArtworkProvider> providers,
        ArtworkQuery query, ArtworkRequest request, Func<string, string?> credential, CancellationToken cancellation = default,
        LaunchBoxIndex? launchBox = null)
    {
        var candidates = new List<ArtworkCandidate>();
        var outcomes = new List<ProviderOutcome>();
        foreach (var provider in providers.Where(provider => provider.Supports(request)))
        {
            // LaunchBox is searched in its local copy, once the user has downloaded it.
            if (provider.Access == ProviderAccess.LocalBase)
            {
                if (launchBox is not { Available: true })
                {
                    outcomes.Add(new(provider.Id, ProviderOutcomeKind.NeedsDownload, 0));
                    continue;
                }
                try
                {
                    var local = await Task.Run(() => launchBox.Find(query, request), cancellation).ConfigureAwait(false);
                    candidates.AddRange(local);
                    outcomes.Add(new(provider.Id, local.Count == 0 ? ProviderOutcomeKind.Empty : ProviderOutcomeKind.Found, local.Count));
                }
                catch (Exception error) when (error is SqliteException or IOException)
                {
                    outcomes.Add(new(provider.Id, ProviderOutcomeKind.Failed, 0));
                }
                continue;
            }
            try
            {
                string? secret = provider.Access == ProviderAccess.Credential ? credential(provider.Id) : null;
                if (provider.Access == ProviderAccess.Credential && string.IsNullOrWhiteSpace(secret))
                {
                    outcomes.Add(new(provider.Id, ProviderOutcomeKind.NeedsCredential, 0));
                    continue;
                }
                var found = await provider.SearchAsync(client, query, request, secret, cancellation).ConfigureAwait(false);
                found = found.Where(item => provider.Serves(item.Image) && provider.Serves(item.Thumbnail) && Fits(request, item)).Take(40).ToArray();
                candidates.AddRange(found);
                outcomes.Add(new(provider.Id, found.Count == 0 ? ProviderOutcomeKind.Empty : ProviderOutcomeKind.Found, found.Count));
            }
            catch (UnauthorizedAccessException) { outcomes.Add(new(provider.Id, ProviderOutcomeKind.Rejected, 0)); }
            catch (MetadataThrottledException) { outcomes.Add(new(provider.Id, ProviderOutcomeKind.Throttled, 0)); }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is (HttpRequestException or IOException
                or InvalidDataException or JsonException or OperationCanceledException or ArgumentException))
            {
                outcomes.Add(new(provider.Id, ProviderOutcomeKind.Failed, 0));
            }
        }
        return new ArtworkSearchResult(candidates, outcomes);
    }

    /// <summary>
    /// Downloads an image a provider offered: HTTPS from the provider's servers, at most 16 MB, a real PNG, JPEG, WebP
    /// or GIF, and the published SHA-1 when there is one. Returns the bytes and their extension.
    /// </summary>
    public static async Task<(byte[] Bytes, string Extension)> DownloadAsync(HttpClient client, ArtworkCandidate candidate,
        bool thumbnail = false, CancellationToken cancellation = default)
    {
        var provider = Find(candidate.Provider) ?? throw new ArgumentException("Unknown provider.", nameof(candidate));
        var uri = thumbnail ? candidate.Thumbnail : candidate.Image;
        if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0 || !provider.Serves(uri))
            throw new ArgumentException("The image is not on the provider's servers.", nameof(candidate));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        ThrowForStatus(response);
        if (response.Content.Headers.ContentLength > MaxImageBytes)
            throw new InvalidDataException("The image is too large.");
        await response.Content.LoadIntoBufferAsync(MaxImageBytes, cancellation).ConfigureAwait(false);
        byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);
        string extension = ImageExtension(bytes) ?? throw new InvalidDataException("Not an image.");
        if (!thumbnail && candidate.Sha1 is { } sha1 && !Convert.ToHexString(SHA1.HashData(bytes)).Equals(sha1, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The image does not match its published checksum.");
        return (bytes, extension);
    }

    /// <summary>The extension of an image from its first bytes, or null when it is not one the launcher shows.</summary>
    public static string? ImageExtension(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return ".png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return ".jpg";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
            return ".webp";
        if (bytes.Length >= 6 && (bytes[..6].SequenceEqual("GIF87a"u8) || bytes[..6].SequenceEqual("GIF89a"u8)))
            return ".gif";
        return null;
    }

    internal static void ThrowForStatus(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException("The provider refused the request.");
        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            throw new MetadataThrottledException(response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1));
        response.EnsureSuccessStatusCode();
    }

    internal static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url, CancellationToken cancellation,
        Action<HttpRequestMessage>? authorize = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        authorize?.Invoke(request);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return JsonDocument.Parse("{}");
        ThrowForStatus(response);
        await response.Content.LoadIntoBufferAsync(4 * 1024 * 1024, cancellation).ConfigureAwait(false);
        using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellation).ConfigureAwait(false);
    }

    internal static string Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()! : "";

    internal static int Number(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : 0;

    public static Uri? Https(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 ? uri : null;

    internal static bool HostIs(Uri uri, params string[] hosts) =>
        uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && hosts.Any(host => uri.IdnHost.Equals(host, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Wikimedia Commons: CC0 images only, through the existing search (phase 4).</summary>
internal sealed class CommonsProvider : IArtworkProvider
{
    public string Id => "commons";
    public string Name => "Wikimedia Commons";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Supports(ArtworkRequest request) => request.Kind is { } kind && kind is not (ResourceKind.Music or ResourceKind.Manual);
    public bool Serves(Uri image) => CommonsArtwork.IsMediaUrl(image);

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        var found = await new CommonsArtwork(client).FindAsync(query.Title, cancellation).ConfigureAwait(false);
        return found.Select(item => new ArtworkCandidate(Id, item.Name, item.Download, item.Download, 0, 0, CommonsArtwork.License, item.Page)
        {
            Sha1 = item.Sha1
        }).ToArray();
    }
}

/// <summary>
/// SteamGridDB (API v2, https://www.steamgriddb.com/api/v2): grids (vertical box art for covers, the wide 92:43 ones for
/// cards), heroes (backgrounds), logos and icons made by its community. Needs the user's own API key. Not asked for
/// screenshots: its heroes are backgrounds, not captures of the game.
/// </summary>
internal sealed class SteamGridDbProvider : IArtworkProvider
{
    private const string Api = "https://www.steamgriddb.com/api/v2";
    public string Id => "steamgriddb";
    public string Name => "SteamGridDB";
    public ProviderAccess Access => ProviderAccess.Credential;
    public bool Supports(ArtworkRequest request) => Section(request) is not null;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "cdn2.steamgriddb.com", "cdn.steamgriddb.com", "steamgriddb.com", "www.steamgriddb.com");

    private static string? Section(ArtworkRequest request) => request.Kind switch
    {
        ResourceKind.Card or ResourceKind.FrontCover => "grids",
        ResourceKind.Background => "heroes",
        ResourceKind.Logo => "logos",
        ResourceKind.Icon => "icons",
        _ => null
    };

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        string section = Section(request) ?? throw new ArgumentException("Unsupported resource.", nameof(request));
        void Authorize(HttpRequestMessage message) => message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        // Vertical grids are the ones shaped like a box; the wide ones (92:43) are cards.
        string filter = request.Kind == ResourceKind.Card ? "?dimensions=920x430,460x215"
            : section == "grids" ? "?dimensions=600x900,342x482,660x930" : "";
        string target;
        if (query.SteamAppId is { } appId)
            target = $"{section}/steam/{appId.ToString(CultureInfo.InvariantCulture)}";
        else
        {
            using var search = await ArtworkProviders.GetJsonAsync(client, $"{Api}/search/autocomplete/{Uri.EscapeDataString(query.Title)}",
                cancellation, Authorize).ConfigureAwait(false);
            if (!search.RootElement.TryGetProperty("data", out var games) || games.ValueKind != JsonValueKind.Array || games.GetArrayLength() == 0)
                return [];
            target = $"{section}/game/{ArtworkProviders.Number(games[0], "id").ToString(CultureInfo.InvariantCulture)}";
        }
        using var document = await ArtworkProviders.GetJsonAsync(client, $"{Api}/{target}{filter}", cancellation, Authorize).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            return [];
        string page = section switch { "grids" => "grid", "heroes" => "hero", "logos" => "logo", _ => "icon" };
        var candidates = new List<ArtworkCandidate>();
        foreach (var item in data.EnumerateArray())
        {
            if (ArtworkProviders.Https(ArtworkProviders.Text(item, "url")) is not { } image)
                continue;
            var thumb = ArtworkProviders.Https(ArtworkProviders.Text(item, "thumb")) ?? image;
            string author = item.TryGetProperty("author", out var who) ? ArtworkProviders.Text(who, "name") : "";
            int id = ArtworkProviders.Number(item, "id");
            candidates.Add(new ArtworkCandidate(Id, author.Length > 0 ? $"SteamGridDB · {author}" : "SteamGridDB", thumb, image,
                ArtworkProviders.Number(item, "width"), ArtworkProviders.Number(item, "height"),
                "SteamGridDB: obra de su autor · its author's work", new Uri($"https://www.steamgriddb.com/{page}/{id}")));
        }
        return candidates;
    }
}

/// <summary>
/// MusicBrainz (https://musicbrainz.org/doc/MusicBrainz_API) finds the soundtrack's releases and the Cover Art Archive
/// (https://coverartarchive.org) gives their artwork. MusicBrainz allows one request per second.
/// </summary>
internal sealed class MusicBrainzProvider : IArtworkProvider
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset _last = DateTimeOffset.MinValue;
    public string Id => "musicbrainz";
    public string Name => "MusicBrainz · Cover Art Archive";
    public ProviderAccess Access => ProviderAccess.Open;
    public bool Supports(ArtworkRequest request) => request.Music is MusicArt.Cover or MusicArt.Back or MusicArt.Vinyl;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "coverartarchive.org", "archive.org")
        || (image.Scheme == Uri.UriSchemeHttps && image.IsDefaultPort && image.IdnHost.EndsWith(".archive.org", StringComparison.OrdinalIgnoreCase));

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        string title = $"release:\"{Escape(query.Title)}\"";
        string artist = Escape(query.Artist);
        string format = request.Music == MusicArt.Vinyl ? " AND format:(vinyl OR 7vinyl OR 10vinyl OR 12vinyl OR quadvinyl)" : "";
        var releases = await FindReleases(title + (artist.Length == 0 ? "" : $" AND artist:\"{artist}\"") + format).ConfigureAwait(false);
        if (releases.Length == 0 && artist.Length > 0)
            releases = await FindReleases(title + format).ConfigureAwait(false);

        var candidates = new List<ArtworkCandidate>();
        ExceptionDispatchInfo? failed = null;
        var seen = new HashSet<Uri>();
        foreach (var release in releases)
            await AddImages("release", release.Id, release.Title).ConfigureAwait(false);
        if (candidates.Count == 0 && request.Music == MusicArt.Cover)
        {
            foreach (var group in releases.Where(release => Guid.TryParse(release.Group, out _)).DistinctBy(release => release.Group))
            {
                await AddImages("release-group", group.Group, group.Title).ConfigureAwait(false);
                if (candidates.Count > 0)
                    break;
            }
        }
        if (candidates.Count == 0)
            failed?.Throw();
        return candidates;

        async Task<(string Id, string Title, string Group)[]> FindReleases(string terms)
        {
            using var document = await Polite(() => ArtworkProviders.GetJsonAsync(client,
                "https://musicbrainz.org/ws/2/release/?fmt=json&limit=6&query=" + Uri.EscapeDataString(terms), cancellation),
                cancellation).ConfigureAwait(false);
            return Array(document.RootElement, "releases")
                .Where(release => ArtworkProviders.Number(release, "score") >= 70
                    && Guid.TryParse(ArtworkProviders.Text(release, "id"), out _)
                    // In a mixed CD/vinyl edition, the archive's "Medium" tag does not identify which disc is pictured.
                    && (request.Music != MusicArt.Vinyl || IsVinylEdition(release)))
                .Take(4)
                .Select(release => (ArtworkProviders.Text(release, "id"), ArtworkProviders.Text(release, "title"),
                    release.TryGetProperty("release-group", out var group) ? ArtworkProviders.Text(group, "id") : ""))
                .ToArray();
        }

        async Task AddImages(string scope, string id, string editionTitle)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(TimeSpan.FromSeconds(6));
            try
            {
                using var art = await ArtworkProviders.GetJsonAsync(client, $"https://coverartarchive.org/{scope}/{id}",
                    deadline.Token).ConfigureAwait(false);
                foreach (var image in Array(art.RootElement, "images").Where(MatchesPart))
                {
                    // The archive publishes http:// links for images it can serve over https.
                    var thumbnails = image.TryGetProperty("thumbnails", out var sizes) ? sizes : default;
                    var full = Secure(ArtworkProviders.Text(thumbnails, "1200")) ?? Secure(ArtworkProviders.Text(image, "image"));
                    var thumb = Secure(ArtworkProviders.Text(thumbnails, "500")) ?? Secure(ArtworkProviders.Text(thumbnails, "large")) ?? full;
                    if (full is null || thumb is null || !Serves(full) || !Serves(thumb) || !seen.Add(full))
                        continue;
                    candidates.Add(new ArtworkCandidate(Id, editionTitle, thumb, full, 0, 0,
                        "Cover Art Archive: derechos de sus titulares · rights of their owners", new Uri($"https://musicbrainz.org/{scope}/{id}")));
                }
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested && error is (HttpRequestException or IOException
                or InvalidDataException or JsonException or UnauthorizedAccessException or MetadataThrottledException or OperationCanceledException))
            {
                failed ??= ExceptionDispatchInfo.Capture(error is OperationCanceledException
                    ? new HttpRequestException("Cover Art Archive did not respond in time.", error) : error);
            }
        }

        bool MatchesPart(JsonElement image) => image.ValueKind == JsonValueKind.Object && (request.Music switch
        {
            MusicArt.Cover => image.TryGetProperty("front", out var front) && front.ValueKind == JsonValueKind.True,
            MusicArt.Back => image.TryGetProperty("back", out var back) && back.ValueKind == JsonValueKind.True,
            MusicArt.Vinyl => Array(image, "types").Any(type => type.ValueKind == JsonValueKind.String
                && string.Equals(type.GetString(), "Medium", StringComparison.OrdinalIgnoreCase)),
            _ => false
        });
    }

    private static bool IsVinylEdition(JsonElement release)
    {
        var media = Array(release, "media");
        return media.Any() && media.All(medium => ArtworkProviders.Text(medium, "format").EndsWith("Vinyl", StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<JsonElement> Array(JsonElement parent, string property) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(property, out var values) && values.ValueKind == JsonValueKind.Array
            ? values.EnumerateArray() : [];

    private static string Escape(string text) => text.Replace("\\", " ").Replace("\"", " ").Trim();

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

    private static async Task<T> Polite<T>(Func<Task<T>> work, CancellationToken cancellation)
    {
        await Gate.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            // MusicBrainz often answers "busy" (503) for a moment: up to three tries before giving up.
            for (int attempt = 1; ; attempt++)
            {
                var wait = _last + TimeSpan.FromSeconds(attempt == 1 ? 1.1 : 2.0 * attempt) - DateTimeOffset.UtcNow;
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, cancellation).ConfigureAwait(false);
                try { return await work().ConfigureAwait(false); }
                catch (MetadataThrottledException) when (attempt < 3) { }
                finally { _last = DateTimeOffset.UtcNow; }
            }
        }
        finally { Gate.Release(); }
    }
}

/// <summary>Discogs (https://www.discogs.com/developers): album covers, with the user's personal token.</summary>
internal sealed class DiscogsProvider : IArtworkProvider
{
    public string Id => "discogs";
    public string Name => "Discogs";
    public ProviderAccess Access => ProviderAccess.Credential;
    public bool Supports(ArtworkRequest request) => request.Music == MusicArt.Cover;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "i.discogs.com", "img.discogs.com", "st.discogs.com");

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        string url = "https://api.discogs.com/database/search?type=release&per_page=20&q=" + Uri.EscapeDataString(query.Title)
            + (query.Artist.Length > 0 ? "&artist=" + Uri.EscapeDataString(query.Artist) : "");
        using var document = await ArtworkProviders.GetJsonAsync(client, url, cancellation,
            message => message.Headers.Authorization = new AuthenticationHeaderValue("Discogs", "token=" + credential)).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return [];
        var candidates = new List<ArtworkCandidate>();
        foreach (var item in results.EnumerateArray())
        {
            if (ArtworkProviders.Https(ArtworkProviders.Text(item, "cover_image")) is not { } image || image.AbsolutePath.EndsWith("spacer.gif", StringComparison.Ordinal))
                continue;
            var thumb = ArtworkProviders.Https(ArtworkProviders.Text(item, "thumb")) ?? image;
            string path = ArtworkProviders.Text(item, "uri");
            candidates.Add(new ArtworkCandidate(Id, ArtworkProviders.Text(item, "title"), thumb, image, 0, 0,
                "Discogs: derechos de sus titulares · rights of their owners",
                path.StartsWith('/') ? new Uri("https://www.discogs.com" + path) : null));
        }
        return candidates;
    }
}

/// <summary>The user's order and switch for each provider (R7-04.4), kept in the database with its backups.</summary>
public sealed class ArtworkProviderSettings
{
    private readonly LauncherDatabase _database;
    internal ArtworkProviderSettings(LauncherDatabase database) => _database = database;

    /// <summary>Every integrated provider in the user's order, new ones last and enabled.</summary>
    public IReadOnlyList<(IArtworkProvider Provider, bool Enabled)> Order()
    {
        var stored = new Dictionary<string, (long Position, bool Enabled)>(StringComparer.Ordinal);
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("SELECT provider, position, enabled FROM artwork_providers;", connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                stored[reader.GetString(0)] = (reader.GetInt64(1), reader.GetInt64(2) == 1);
        }
        return ArtworkProviders.All.Select((provider, index) => (provider, index))
            .OrderBy(item => stored.TryGetValue(item.provider.Id, out var saved) ? saved.Position : 1000 + item.index)
            .Select(item => (item.provider, !stored.TryGetValue(item.provider.Id, out var saved) || saved.Enabled)).ToArray();
    }

    /// <summary>The enabled providers in priority order.</summary>
    public IReadOnlyList<IArtworkProvider> Enabled() => Order().Where(item => item.Enabled).Select(item => item.Provider).ToArray();

    public void Save(IReadOnlyList<(string Id, bool Enabled)> order)
    {
        if (order.Any(item => ArtworkProviders.Find(item.Id) is null) || order.Select(item => item.Id).Distinct().Count() != order.Count)
            throw new ArgumentException("Unknown or repeated provider.", nameof(order));
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("DELETE FROM artwork_providers;", connection, transaction);
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO artwork_providers(provider, position, enabled) VALUES($provider, $position, $enabled);";
        var provider = command.Parameters.Add("$provider", SqliteType.Text);
        var position = command.Parameters.Add("$position", SqliteType.Integer);
        var enabled = command.Parameters.Add("$enabled", SqliteType.Integer);
        for (int index = 0; index < order.Count; index++)
        {
            provider.Value = order[index].Id;
            position.Value = index;
            enabled.Value = order[index].Enabled ? 1 : 0;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }
}

/// <summary>
/// The keys and tokens the user enters for providers (R7-04.3), encrypted for the Windows user with DPAPI in a file of
/// their own next to the database: never in the database, its backups or the logs. The launcher never asks for them.
/// </summary>
public sealed class ProviderCredentials
{
    private static readonly byte[] Entropy = "ProjectLauncher.ProviderCredentials.v1"u8.ToArray();
    private readonly string _file;
    private readonly object _lock = new();

    public ProviderCredentials(string dataDirectory) => _file = Path.Combine(dataDirectory, "credentials", "providers.dat");

    public bool Has(string provider) => !string.IsNullOrEmpty(Get(provider));

    public string? Get(string provider)
    {
        lock (_lock)
        {
            return Read().TryGetValue(provider, out var stored) ? Unprotect(stored) : null;
        }
    }

    /// <summary>Stores a key for a provider, or removes it with null or an empty text.</summary>
    public void Set(string provider, string? secret)
    {
        if (ArtworkProviders.Find(provider) is not { Access: ProviderAccess.Credential })
            throw new ArgumentException("This provider takes no credential.", nameof(provider));
        secret = secret?.Trim();
        if (secret is { Length: > 512 } || secret?.Any(char.IsControl) == true)
            throw new ArgumentException("Invalid credential.", nameof(secret));
        lock (_lock)
        {
            var all = Read();
            if (string.IsNullOrEmpty(secret))
                all.Remove(provider);
            else
                all[provider] = Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(secret)));
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            string temporary = _file + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(all));
            File.Move(temporary, _file, overwrite: true);
        }
    }

    /// <summary>The raw stored file, for tests that check nothing readable is written.</summary>
    internal string? StoredText() => File.Exists(_file) ? File.ReadAllText(_file) : null;

    private Dictionary<string, string> Read()
    {
        try
        {
            return File.Exists(_file) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_file)) ?? [] : [];
        }
        catch (Exception error) when (error is JsonException or IOException)
        {
            return [];
        }
    }

    private static string? Unprotect(string stored)
    {
        try { return Encoding.UTF8.GetString(Dpapi(Convert.FromBase64String(stored), protect: false)); }
        // Encrypted for another Windows user or machine: as if there were none.
        catch (Exception error) when (error is CryptographicException or FormatException) { return null; }
    }

    private static byte[] Protect(byte[] plain) => Dpapi(plain, protect: true);

    private static byte[] Dpapi(byte[] input, bool protect)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Credentials are encrypted with Windows DPAPI.");
        var data = Blob.From(input);
        var entropy = Blob.From(Entropy);
        var output = default(Blob);
        try
        {
            const int UiForbidden = 0x1;
            bool done = protect
                ? CryptProtectData(ref data, null, ref entropy, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output)
                : CryptUnprotectData(ref data, IntPtr.Zero, ref entropy, IntPtr.Zero, IntPtr.Zero, UiForbidden, ref output);
            if (!done)
                throw new CryptographicException(Marshal.GetLastWin32Error());
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(data.Data);
            Marshal.FreeHGlobal(entropy.Data);
            if (output.Data != IntPtr.Zero)
                LocalFree(output.Data);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Size;
        public IntPtr Data;

        public static Blob From(byte[] bytes)
        {
            var blob = new Blob { Size = bytes.Length, Data = Marshal.AllocHGlobal(Math.Max(1, bytes.Length)) };
            Marshal.Copy(bytes, 0, blob.Data, bytes.Length);
            return blob;
        }
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref Blob dataIn, string? description, ref Blob entropy, IntPtr reserved,
        IntPtr prompt, int flags, ref Blob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref Blob dataIn, IntPtr description, ref Blob entropy, IntPtr reserved,
        IntPtr prompt, int flags, ref Blob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}

/// <summary>One tab of the resource manager: a resource kind (and disc number) with the shape of its surface.</summary>
/// <param name="Aspect">Width over height of the real surface, for thumbnails that keep its proportions.</param>
public sealed record ResourceTab(ResourceKind Kind, int Slot, string Spanish, string English, float Aspect, bool Round = false)
{
    public string Name(LauncherLanguage language) => language == LauncherLanguage.Spanish ? Spanish : English;
}

/// <summary>The tabs of the resource manager, derived from the physical format assigned to the game (R7-03.1).</summary>
public static class ResourceCatalog
{
    /// <summary>
    /// The shape of a full cover (back, spine and front side by side) for formats with a spine, or null. It decides how
    /// much of a full cover found on the front or back tab is that side.
    /// </summary>
    public static float? FullCoverAspect(PhysicalAssignment assignment) =>
        assignment.Format.Template is PhysicalTemplate.HingedCase or PhysicalTemplate.CardboardBox or PhysicalTemplate.VirtualCase
            ? (assignment.Format.Width * 2 + assignment.Format.Depth) / assignment.Format.Height : null;

    public static IReadOnlyList<ResourceTab> Tabs(PhysicalAssignment assignment)
    {
        var format = assignment.Format;
        float cover = format.Width / format.Height;
        var tabs = new List<ResourceTab>
        {
            new(ResourceKind.Icon, 0, "Icono", "Icon", 1),
            new(ResourceKind.Logo, 0, "Logotipo", "Logo", 2.4f),
            new(ResourceKind.Card, 0, "Tarjeta", "Card", 92 / 43f),
            new(ResourceKind.Background, 0, "Fondo", "Background", 16 / 9f),
            new(ResourceKind.Screenshot, 0, "Capturas", "Screenshots", 16 / 9f),
            new(ResourceKind.FrontCover, 0, "Portada", "Front cover", cover)
        };
        tabs.Add(new(ResourceKind.BackCover, 0, "Contraportada", "Back cover", cover));
        // There is no full cover tab (user's decision, 2026-12-12): the full covers found are offered on the front and
        // back, which cut their side out of them (see FullCoverAspect).
        if (format.Template is PhysicalTemplate.HingedCase or PhysicalTemplate.CardboardBox or PhysicalTemplate.VirtualCase)
            tabs.Add(new(ResourceKind.Spine, 0, "Lomo", "Spine", Math.Max(0.05f, format.Depth / format.Height)));
        // No inside tab either (user's decision, 2026-12-12): a case shows its plain inside unless one was stored before.
        int media = Math.Max(1, assignment.MediaCount);
        switch (format.Media)
        {
            case PhysicalMedia.Disc:
                for (int disc = 0; disc < media; disc++)
                    tabs.Add(media == 1 ? new(ResourceKind.Disc, 0, "Disco", "Disc", 1, true)
                        : new(ResourceKind.Disc, disc, $"Disco {disc + 1}", $"Disc {disc + 1}", 1, true));
                break;
            case PhysicalMedia.Umd:
                tabs.Add(new(ResourceKind.Disc, 0, "UMD", "UMD", 1, true));
                break;
            case PhysicalMedia.Cartridge:
                for (int cartridge = 0; cartridge < media; cartridge++)
                    tabs.Add(new(ResourceKind.Disc, cartridge, media == 1 ? "Etiqueta del cartucho" : $"Cartucho {cartridge + 1}",
                        media == 1 ? "Cartridge label" : $"Cartridge {cartridge + 1}", Math.Max(0.3f, format.MediaWidth / Math.Max(1, format.MediaHeight))));
                break;
        }
        // Cover and manual stay separate resources (R7, point 11). There is no booklet tab: the digital booklet of a PC
        // game prints the front cover (user's decision, 2026-12-12).
        tabs.Add(new(ResourceKind.Manual, 0, "Manual", "Manual", 0.7f));
        tabs.Add(new(ResourceKind.Music, 0, "Música", "Music", 1));
        return tabs;
    }

    /// <summary>The tab that opens first: the front cover when the game has a physical object, otherwise its icon.</summary>
    public static int Default(IReadOnlyList<ResourceTab> tabs, ResourceKind? wanted = null)
    {
        int index = wanted is { } kind ? tabs.ToList().FindIndex(tab => tab.Kind == kind) : -1;
        return index >= 0 ? index : Math.Max(0, tabs.ToList().FindIndex(tab => tab.Kind == ResourceKind.FrontCover));
    }
}
