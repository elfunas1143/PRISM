using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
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
/// <param name="Page">Which page of results, from 0: the next ones are asked for as the user scrolls down.</param>
public sealed record ArtworkQuery(string Title, string Platform = "", uint? SteamAppId = null, string Artist = "",
    string Part = "", string OtherPlatform = "", string Region = "", int Page = 0);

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
    /// <summary>A document (a manual's PDF) rather than an image: downloaded as it is, up to <see cref="ArtworkProviders.MaxDocumentBytes"/>.</summary>
    public bool Document { get; init; }

    /// <summary>Album art: the format of the edition the image belongs to (vinyl, CD, digital…), when the provider says it.</summary>
    public MusicFormat Format { get; init; }
    /// <summary>Album art: the album and artist as the provider names them, its year and edition, when it gives them.</summary>
    public string Album { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Year { get; init; } = "";
    public string Edition { get; init; } = "";
    /// <summary>
    /// Album art whose part or album is not certain (an unclassified photo, a different artist credit, a web result):
    /// shown for the user to review and never applied by the automatic search.
    /// </summary>
    public bool Review { get; init; }
    /// <summary>Album art: how well the album matches the search (higher first), for the ranking.</summary>
    public int Match { get; init; }
    /// <summary>Album art: a front cover offered on the back cover tab, for the user to pick by hand; never automatic.</summary>
    public bool OfferedFront { get; init; }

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
    /// <summary>Whether it gives more results page after page (<see cref="ArtworkQuery.Page"/>); otherwise all come on the first.</summary>
    bool Pages => false;
    Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation);
}

/// <summary>
/// How a provider answered a search. Empty: nothing for these terms. AlbumNotFound: the provider does not know the
/// album; NoImages: it knows it but has no image of the part asked for. Rejected: the key (or the request) was refused;
/// Throttled: too many requests (429, or a «busy» 503 with Retry-After); Unavailable: the service failed (5xx);
/// Offline: no connection, DNS, TLS or no answer in time; Failed: an unexpected answer or an error of the program.
/// </summary>
public enum ProviderOutcomeKind { Found, Empty, NeedsCredential, Rejected, Throttled, Failed, NeedsDownload, AlbumNotFound, NoImages, Unavailable, Offline, LowQuality }
public sealed record ProviderOutcome(string Provider, ProviderOutcomeKind Kind, int Count)
{
    /// <summary>When a throttled or unavailable provider is tried again by the automatic search.</summary>
    public DateTimeOffset? RetryAt { get; init; }
}

/// <summary>A service that answered with a server error (500, 502, 503 without Retry-After, 504).</summary>
public sealed class ProviderUnavailableException(System.Net.HttpStatusCode status)
    : HttpRequestException($"The provider answered {(int)status}.", null, status);

/// <summary>What a music provider found: the images, and whether it knew the album at all.</summary>
public sealed class MusicReply(bool albumFound, IEnumerable<ArtworkCandidate> images) : List<ArtworkCandidate>(images)
{
    public bool AlbumFound { get; } = albumFound;
    /// <summary>How many images were dropped for being too small.</summary>
    public int LowQuality { get; init; }
}
public sealed record ArtworkSearchResult(IReadOnlyList<ArtworkCandidate> Candidates, IReadOnlyList<ProviderOutcome> Outcomes);

/// <summary>A provider the R7 evaluation looked at, with its decision and why (shown in the provider settings).</summary>
public enum ProviderDecision { Integrated, IntegratedWithCredential, Blocked, Discarded }
public sealed record ProviderEvaluation(string Id, string Name, ProviderDecision Decision, string Spanish, string English, Uri Site);

public static class ArtworkProviders
{
    // MusicBrainz asks for «application/version ( contact )»; the launcher is personal and has no public contact.
    internal const string UserAgent = "ProjectLauncher/0.2 ( personal desktop launcher )";
    public const long MaxImageBytes = ResourceStore.MaxPresentationImageBytes;
    /// <summary>The largest manual a provider may hand over.</summary>
    public const long MaxDocumentBytes = 200L * 1024 * 1024;

    /// <summary>The integrated providers, in their default priority.</summary>
    public static IReadOnlyList<IArtworkProvider> All { get; } =
        [new LaunchBoxProvider(), new SteamGridDbProvider(), new CommonsProvider(), new MusicBrainzProvider(), new DiscogsProvider(),
            new ITunesProvider(), new FanartTvProvider(), new TheAudioDbProvider(), new DeezerProvider(), new BraveImagesProvider(),
            new BingImagesProvider(), new InternetArchiveManualProvider()];

    public static IArtworkProvider? Find(string id) => All.FirstOrDefault(provider => provider.Id == id);

    /// <summary>The evaluation of R7-01 (2026-12-09), checked with real requests to every service.</summary>
    public static IReadOnlyList<ProviderEvaluation> Evaluated { get; } =
    [
        new("launchbox", "LaunchBox Games Database", ProviderDecision.Integrated,
            "Sin API de búsqueda: se descarga su base pública (Metadata.zip, unos 110 MB, actualizada a diario) y se consulta en tu equipo, como hacen otros programas. Las imágenes vienen de images.launchbox-app.com.",
            "No search API: its public database (Metadata.zip, about 110 MB, updated daily) is downloaded and searched on your computer, as other programs do. Images come from images.launchbox-app.com.",
            new Uri("https://gamesdb.launchbox-app.com")),
        new("bing", "Bing Imágenes", ProviderDecision.Integrated,
            "Búsqueda web automática con el título, la plataforma y la parte buscada. No usa una API: lee la página pública de resultados, contra las condiciones de Bing (su API oficial se retiró el 11 de agosto de 2025), por decisión expresa del usuario para su uso personal (D-R7-07); si Bing bloquea la búsqueda, se detiene sin reintentar. En la búsqueda de vinilos queda desactivado por defecto y lo sustituye Brave Search; puedes volver a activarlo allí.",
            "Automatic web search with the title, platform and part. It uses no API: it reads the public results page, against Bing's terms (its official API was retired on 11 August 2025), by the user's express decision for personal use (D-R7-07); if Bing blocks the search, it stops without retrying. In the record search it is off by default and Brave Search replaces it; you can turn it back on there.",
            new Uri("https://www.bing.com/images")),
        new("brave", "Brave Search", ProviderDecision.IntegratedWithCredential,
            "API oficial de búsqueda de imágenes con tu clave personal (api-dashboard.search.brave.com). Solo para el vinilo: búsqueda general y búsquedas limitadas a tiendas especializadas. Respeta los límites de consultas por álbum y al mes que configures; sus resultados no se guardan en disco (sus condiciones solo permiten un almacenamiento temporal).",
            "Official image search API with your personal key (api-dashboard.search.brave.com). For the record only: a general search and searches limited to specialised shops. It keeps the per-album and monthly limits you set; its results are not written to disk (its terms only allow transient storage).",
            new Uri("https://brave.com/search/api/")),
        new("google", "Google Imágenes", ProviderDecision.Blocked,
            "Su API de búsqueda está cerrada a clientes nuevos y se apaga el 1 de enero de 2027, y la web solo responde a navegadores con JavaScript. Sustituida por Bing (decisión del usuario).",
            "Its search API is closed to new customers and shuts down on 1 January 2027, and the site only answers browsers with JavaScript. Replaced by Bing (the user's decision).",
            new Uri("https://images.google.com")),
        new("archive", "Internet Archive", ProviderDecision.Integrated,
            "Manuales de juegos escaneados en PDF, de sus colecciones de manuales (consolas, PC y Xbox). API pública sin clave; el manual elegido se descarga entero (hasta 200 MB).",
            "Scanned game manuals as PDF, from its manual collections (consoles, PC and Xbox). Public API without a key; the chosen manual is downloaded whole (up to 200 MB).",
            new Uri("https://archive.org/details/consolemanuals")),
        new("commons", "Wikimedia Commons", ProviderDecision.Integrated,
            "API pública sin clave. Solo imágenes CC0, con la página de origen.",
            "Public API without a key. CC0 images only, with their source page.", new Uri("https://commons.wikimedia.org")),
        new("steamgriddb", "SteamGridDB", ProviderDecision.IntegratedWithCredential,
            "API v2 con clave personal gratuita (cuenta de SteamGridDB → Preferencias → API). Sin clave responde «Authentication Required».",
            "API v2 with a free personal key (SteamGridDB account → Preferences → API). Without a key it answers \"Authentication Required\".",
            new Uri("https://www.steamgriddb.com/api/v2")),
        new("musicbrainz", "MusicBrainz y Cover Art Archive", ProviderDecision.Integrated,
            "API pública sin clave. MusicBrainz identifica el álbum, sus ediciones y su formato (una consulta por segundo); Cover Art Archive da las imágenes clasificadas de cada edición. Portada, contraportada y vinilo (solo de ediciones en vinilo). Cuando MusicBrainz está saturado responde 503 «busy»: se reintenta respetando Retry-After.",
            "Public API without a key. MusicBrainz identifies the album, its editions and their format (one request per second); the Cover Art Archive gives each edition's classified images. Front, back and record (vinyl editions only). When MusicBrainz is overloaded it answers 503 «busy»: it is retried honouring Retry-After.",
            new Uri("https://musicbrainz.org/doc/MusicBrainz_API")),
        new("discogs", "Discogs", ProviderDecision.IntegratedWithCredential,
            "La búsqueda exige un token personal (cuenta de Discogs → Ajustes → Desarrolladores). Sin él responde 401. Portada de cada edición con su formato; sus otras fotos no dicen qué parte muestran y se ofrecen como contraportada o vinilo para que las revises.",
            "Search needs a personal token (Discogs account → Settings → Developers). Without one it answers 401. Each edition's front with its format; its other photos do not say which part they show and are offered as back or record for you to review.",
            new Uri("https://www.discogs.com/developers")),
        new("itunes", "iTunes (Apple Search API)", ProviderDecision.Integrated,
            "API pública sin clave (unas 20 consultas por minuto). Portadas de las ediciones digitales.",
            "Public API without a key (about 20 requests a minute). Fronts of the digital editions.",
            new Uri("https://performance-partners.apple.com/search-api")),
        new("fanarttv", "Fanart.tv", ProviderDecision.IntegratedWithCredential,
            "Necesita tu clave de API personal (cuenta de Fanart.tv → API). Usa el álbum que identifica MusicBrainz. Solo portadas: su «cdart» es el disco CD y no se usa.",
            "Needs your personal API key (Fanart.tv account → API). Uses the album MusicBrainz identifies. Fronts only: its «cdart» is the CD and is not used.",
            new Uri("https://fanart.tv/api-docs/")),
        new("theaudiodb", "TheAudioDB", ProviderDecision.Integrated,
            "API con la clave gratuita pública (30 consultas por minuto). Portada y contraportada; su «CDart» y sus cajas 3D no se usan.",
            "API with the free public key (30 requests a minute). Front and back; its «CDart» and 3D cases are not used.",
            new Uri("https://www.theaudiodb.com/free_music_api")),
        new("deezer", "Deezer", ProviderDecision.Integrated,
            "API pública sin clave (50 consultas cada 5 segundos). Portadas digitales de 1000 × 1000.",
            "Public API without a key (50 requests every 5 seconds). Digital fronts of 1000 × 1000.",
            new Uri("https://developers.deezer.com/api")),
        new("vgmdb", "VGMdb", ProviderDecision.Blocked,
            "Sin API oficial; la web exige un desafío de navegador de Cloudflare a todo cliente automático (comprobado el 2026-12-13, incluso robots.txt) y la réplica no oficial vgmdb.info no responde. No se salta esa protección. Puedes importar sus imágenes como archivo local.",
            "No official API; the site puts every automated client through a Cloudflare browser challenge (checked on 2026-12-13, even robots.txt) and the unofficial mirror vgmdb.info does not answer. That protection is not bypassed. You can import its images as a local file.",
            new Uri("https://vgmdb.net")),
        new("spotify", "Spotify", ProviderDecision.Blocked,
            "Exige Client ID y Client Secret de una app propia, y su política de desarrolladores solo permite mostrar las portadas junto al contenido de Spotify y sin recortarlas ni modificarlas; usarlas como textura de una funda propia lo incumple.",
            "Needs the Client ID and Client Secret of your own app, and its developer policy only allows showing covers alongside Spotify content and without cropping or changing them; using them as the texture of a sleeve breaks it.",
            new Uri("https://developer.spotify.com/documentation/web-api")),
        new("bandcamp", "Bandcamp", ProviderDecision.Blocked,
            "Sin API pública de búsqueda (su API es solo para sellos aprobados) y su robots.txt prohíbe /search y /api a los clientes automáticos. Puedes importar sus portadas como archivo local.",
            "No public search API (its API is only for approved labels) and its robots.txt forbids /search and /api to automated clients. You can import its covers as a local file.",
            new Uri("https://bandcamp.com")),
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
    /// user did not enter is not contacted. One provider's error never stops the others: it becomes its outcome.
    /// With <paramref name="automatic"/>, a provider waiting after a recent outage is skipped until it may be tried again.
    /// </summary>
    public static async Task<ArtworkSearchResult> SearchAsync(HttpClient client, IEnumerable<IArtworkProvider> providers,
        ArtworkQuery query, ArtworkRequest request, Func<string, string?> credential, CancellationToken cancellation = default,
        LaunchBoxIndex? launchBox = null, bool automatic = false)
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
                    var local = (await Task.Run(() => launchBox.Find(query, request), cancellation).ConfigureAwait(false))
                        .Skip(query.Page * LaunchBoxPage).Take(LaunchBoxPage).ToArray();
                    candidates.AddRange(local);
                    outcomes.Add(new(provider.Id, local.Length == 0 ? ProviderOutcomeKind.Empty : ProviderOutcomeKind.Found, local.Length));
                }
                catch (Exception error) when (error is SqliteException or IOException)
                {
                    outcomes.Add(new(provider.Id, ProviderOutcomeKind.Failed, 0));
                }
                continue;
            }
            string? secret = provider.Access == ProviderAccess.Credential ? credential(provider.Id) : null;
            if (provider.Access == ProviderAccess.Credential && string.IsNullOrWhiteSpace(secret))
            {
                outcomes.Add(new(provider.Id, ProviderOutcomeKind.NeedsCredential, 0));
                continue;
            }
            if (automatic && ProviderHealth.WaitingUntil(provider.Id) is { } waiting)
            {
                outcomes.Add(new(provider.Id, ProviderHealth.Last(provider.Id)?.Kind ?? ProviderOutcomeKind.Unavailable, 0) { RetryAt = waiting });
                continue;
            }
            var outcome = await SearchOne(provider, secret).ConfigureAwait(false);
            ProviderHealth.Report(outcome);
            outcomes.Add(outcome);
        }
        return new ArtworkSearchResult(candidates, outcomes);

        async Task<ProviderOutcome> SearchOne(IArtworkProvider provider, string? secret)
        {
            try
            {
                string cacheKey = ResultCache.Key(provider.Id, query, request, secret);
                if (ResultCache.Get(client, cacheKey) is not { } found)
                {
                    found = await provider.SearchAsync(client, query, request, secret, cancellation).ConfigureAwait(false);
                    // Album art: the real size of every image, read from its header; small images are dropped.
                    if (request.Music is not null && found.Count > 0)
                        found = await MusicImageSize.MeasureAsync(client, provider, found, cancellation).ConfigureAwait(false);
                    ResultCache.Put(client, cacheKey, found);
                }
                var usable = found.Where(item => provider.Serves(item.Image) && provider.Serves(item.Thumbnail) && Fits(request, item))
                    .DistinctBy(item => item.Image.AbsoluteUri).Take(100).ToArray();
                candidates.AddRange(usable);
                var kind = usable.Length > 0 ? ProviderOutcomeKind.Found
                    : found is MusicReply { LowQuality: > 0 } ? ProviderOutcomeKind.LowQuality
                    : found is MusicReply reply ? reply.AlbumFound ? ProviderOutcomeKind.NoImages : ProviderOutcomeKind.AlbumNotFound
                    : ProviderOutcomeKind.Empty;
                return new(provider.Id, kind, usable.Length);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                var kind = Classify(error);
                Diagnostics?.Invoke($"Artwork provider {provider.Id}: {kind} ({Describe(error)}).");
                return new(provider.Id, kind, 0)
                {
                    RetryAt = error is MetadataThrottledException throttled ? DateTimeOffset.UtcNow + throttled.RetryAfter : null
                };
            }
        }
    }

    /// <summary>How many images of the local LaunchBox copy come in each page.</summary>
    public const int LaunchBoxPage = 40;

    /// <summary>Receives one line per provider error (provider, outcome and status; never keys or addresses).</summary>
    public static Action<string>? Diagnostics { get; set; }

    /// <summary>What an error of a provider means for the user.</summary>
    public static ProviderOutcomeKind Classify(Exception error) => error switch
    {
        UnauthorizedAccessException => ProviderOutcomeKind.Rejected,
        MetadataThrottledException => ProviderOutcomeKind.Throttled,
        ProviderUnavailableException => ProviderOutcomeKind.Unavailable,
        HttpRequestException { StatusCode: { } status } when (int)status >= 500 => ProviderOutcomeKind.Unavailable,
        // No status: DNS, refused connection, TLS. A timeout of the client comes as a cancellation nobody asked for.
        HttpRequestException { StatusCode: null } => ProviderOutcomeKind.Offline,
        OperationCanceledException or TimeoutException or IOException => ProviderOutcomeKind.Offline,
        _ => ProviderOutcomeKind.Failed
    };

    private static string Describe(Exception error) => error switch
    {
        HttpRequestException { StatusCode: { } status } => $"HTTP {(int)status}",
        HttpRequestException { HttpRequestError: var reason } => $"HTTP {reason}",
        MetadataThrottledException throttled => $"retry after {throttled.RetryAfter.TotalSeconds:0}s",
        _ => error.GetType().Name
    };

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
        bool document = candidate.Document && !thumbnail;
        long limit = document ? MaxDocumentBytes : MaxImageBytes;
        if (response.Content.Headers.ContentLength > limit)
            throw new InvalidDataException("The image is too large.");
        await response.Content.LoadIntoBufferAsync(limit, cancellation).ConfigureAwait(false);
        byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);
        string extension = ImageExtension(bytes) ?? (document && bytes.AsSpan().StartsWith("%PDF-"u8) ? ".pdf" : null)
            ?? throw new InvalidDataException("Not an image.");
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

    /// <summary>
    /// 401 and 403 refuse the request or the key; 429, and a 503 that gives Retry-After (MusicBrainz's «busy»), ask
    /// for a pause; any other server error means the service is failing.
    /// </summary>
    internal static void ThrowForStatus(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new UnauthorizedAccessException("The provider refused the request.");
        if (response.StatusCode == HttpStatusCode.TooManyRequests
            || response.StatusCode == HttpStatusCode.ServiceUnavailable && response.Headers.RetryAfter is not null)
            throw new MetadataThrottledException(RetryAfter(response) ?? TimeSpan.FromSeconds(30));
        if ((int)response.StatusCode >= 500)
            throw new ProviderUnavailableException(response.StatusCode);
        response.EnsureSuccessStatusCode();
    }

    internal static TimeSpan? RetryAfter(HttpResponseMessage response) => response.Headers.RetryAfter switch
    {
        { Delta: { } delta } => delta,
        { Date: { } date } => date - DateTimeOffset.UtcNow is var left && left > TimeSpan.Zero ? left : TimeSpan.Zero,
        _ => null
    };

    /// <summary>
    /// A JSON answer, or an empty object for 404. Pauses asked for (429, «busy» 503) and passing server or connection
    /// errors are retried <paramref name="attempts"/> times in all, waiting 1, 2, 4, 4… seconds, or longer when
    /// Retry-After asks it (more than 12 s gives up). Each provider's pace is kept by <paramref name="gate"/>.
    /// </summary>
    internal static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url, CancellationToken cancellation,
        Action<HttpRequestMessage>? authorize = null, int attempts = 3, RateGate? gate = null)
    {
        for (int attempt = 1; ; attempt++)
        {
            if (gate is not null)
                await gate.WaitAsync(cancellation).ConfigureAwait(false);
            try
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
            catch (Exception error) when (attempt < attempts && !cancellation.IsCancellationRequested && Transient(error))
            {
                // MusicBrainz asks for 1 s while its whole server sheds load for several: the wait grows anyway.
                var backoff = TimeSpan.FromSeconds(Math.Min(1 << (attempt - 1), 4));
                var wait = error is MetadataThrottledException throttled && throttled.RetryAfter > backoff ? throttled.RetryAfter : backoff;
                if (wait > TimeSpan.FromSeconds(12))
                    throw;
                await Task.Delay(wait + TimeSpan.FromMilliseconds(200), cancellation).ConfigureAwait(false);
            }
        }
    }

    private static bool Transient(Exception error) => error is MetadataThrottledException or ProviderUnavailableException
        || error is HttpRequestException { StatusCode: null } || error is TaskCanceledException { InnerException: TimeoutException };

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
    public bool Pages => true;
    public bool Supports(ArtworkRequest request) => request.Kind is { } kind && kind is not (ResourceKind.Music or ResourceKind.Manual);
    public bool Serves(Uri image) => CommonsArtwork.IsMediaUrl(image);

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        var found = await new CommonsArtwork(client).FindAsync(query.Title, cancellation, query.Page).ConfigureAwait(false);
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
    public bool Pages => true;
    public bool Serves(Uri image) => ArtworkProviders.HostIs(image, "cdn2.steamgriddb.com", "cdn.steamgriddb.com", "steamgriddb.com", "www.steamgriddb.com");

    private static string? Section(ArtworkRequest request) => request.Kind switch
    {
        ResourceKind.Card or ResourceKind.FrontCover => "grids",
        ResourceKind.Background => "heroes",
        ResourceKind.Logo => "logos",
        ResourceKind.Icon => "icons",
        _ => null
    };

    /// <summary>The SteamGridDB game found for a title, so later pages and other parts do not search it again.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> Games = new(StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        string section = Section(request) ?? throw new ArgumentException("Unsupported resource.", nameof(request));
        void Authorize(HttpRequestMessage message) => message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        // Vertical grids are the ones shaped like a box; the wide ones (92:43) are cards.
        string filter = request.Kind == ResourceKind.Card ? "dimensions=920x430,460x215&"
            : section == "grids" ? "dimensions=600x900,342x482,660x930&" : "";
        filter = $"?{filter}page={query.Page.ToString(CultureInfo.InvariantCulture)}";
        // By the Steam app first; a game SteamGridDB has no images for under that app is looked up by name.
        if (query.SteamAppId is { } appId)
        {
            var bySteam = await Images($"{section}/steam/{appId.ToString(CultureInfo.InvariantCulture)}").ConfigureAwait(false);
            if (bySteam.Count > 0 || query.Page > 0)
                return bySteam;
        }
        if (await FindGame().ConfigureAwait(false) is not { } game)
            return [];
        return await Images($"{section}/game/{game.ToString(CultureInfo.InvariantCulture)}").ConfigureAwait(false);

        // The game whose name answers the title best, trying other ways to write it when the search finds nothing close.
        async Task<int?> FindGame()
        {
            if (Games.TryGetValue(query.Title.Trim(), out int known))
                return known;
            int? fallback = null;
            foreach (string terms in GameTitleMatch.Alternatives(query.Title).Take(5))
            {
                using var search = await ArtworkProviders.GetJsonAsync(client, $"{Api}/search/autocomplete/{Uri.EscapeDataString(terms)}",
                    cancellation, Authorize).ConfigureAwait(false);
                if (!search.RootElement.TryGetProperty("data", out var games) || games.ValueKind != JsonValueKind.Array || games.GetArrayLength() == 0)
                    continue;
                var best = games.EnumerateArray().Select((item, index) => (Id: ArtworkProviders.Number(item, "id"),
                        Score: GameTitleMatch.Score(query.Title, ArtworkProviders.Text(item, "name")) - index))
                    .OrderByDescending(item => item.Score).First();
                fallback ??= ArtworkProviders.Number(games[0], "id");
                if (best.Score >= 60)
                {
                    Games[query.Title.Trim()] = best.Id;
                    return best.Id;
                }
            }
            // Nothing close: the first answer to the title as written, as before.
            if (fallback is { } first)
                Games[query.Title.Trim()] = first;
            return fallback;
        }

        async Task<IReadOnlyList<ArtworkCandidate>> Images(string target)
        {
            try
            {
                return await Read(client, target, filter, section, credential, cancellation).ConfigureAwait(false);
            }
            catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return [];
            }
        }
    }

    private async Task<IReadOnlyList<ArtworkCandidate>> Read(HttpClient client, string target, string filter, string section, string? credential, CancellationToken cancellation)
    {
        void Authorize(HttpRequestMessage message) => message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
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

    /// <summary>
    /// The enabled providers that offer a part of an album (front, back, record) in the user's order for that part:
    /// the saved order first, then the default one (<see cref="MusicArtworkPriority.Default"/>), then the rest.
    /// </summary>
    public IReadOnlyList<IArtworkProvider> MusicOrder(MusicArt art, bool enabledOnly = true)
    {
        var request = ArtworkRequest.ForAlbum(art);
        var stored = new Dictionary<string, long>(StringComparer.Ordinal);
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("SELECT provider, position FROM music_artwork_priority WHERE art=$art;", connection))
        {
            command.Parameters.AddWithValue("$art", (int)art);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                stored[reader.GetString(0)] = reader.GetInt64(1);
        }
        var defaults = MusicArtworkPriority.Default(art).ToList();
        var candidates = enabledOnly ? Enabled() : Order().Select(item => item.Provider).ToArray();
        return candidates.Where(provider => provider.Supports(request))
            .OrderBy(provider => stored.TryGetValue(provider.Id, out long position) ? position : 1000 + (defaults.IndexOf(provider.Id) is var index and >= 0 ? index : 100))
            .ToArray();
    }

    public void SaveMusicOrder(MusicArt art, IReadOnlyList<string> order)
    {
        if (art is not (MusicArt.Cover or MusicArt.Back or MusicArt.Vinyl) || order.Any(id => ArtworkProviders.Find(id) is not { } provider
            || !provider.Supports(ArtworkRequest.ForAlbum(art))) || order.Distinct().Count() != order.Count)
            throw new ArgumentException("Unknown, repeated or unsuitable provider.", nameof(order));
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("DELETE FROM music_artwork_priority WHERE art=$art;", connection, transaction);
        command.Parameters.AddWithValue("$art", (int)art);
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO music_artwork_priority(art, provider, position) VALUES($art, $provider, $position);";
        var provider = command.Parameters.Add("$provider", SqliteType.Text);
        var position = command.Parameters.Add("$position", SqliteType.Integer);
        for (int index = 0; index < order.Count; index++)
        {
            provider.Value = order[index];
            position.Value = index;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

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
