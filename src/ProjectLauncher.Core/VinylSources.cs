using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>The three depths of the record search (section 4.5): quick by default, then extended, then deep.</summary>
public enum VinylSearchLevel { Quick, Extended, Deep }

/// <summary>The groups of record sources, in their default order (section 3).</summary>
public enum VinylSourceGroup { Discogs, MusicBrainz, GameStores, Databases, MusicStores, OfficialStores, WebSearch, Unofficial }

/// <summary>
/// One source of record photos. Discogs and MusicBrainz are APIs of their own; the others are searches of the Brave
/// image search restricted to a site (they are not APIs), sharing Brave's key and budget.
/// </summary>
public sealed record VinylSource(string Id, string Name, VinylSourceGroup Group, IReadOnlyList<string> Domains, bool GameMusic = false,
    bool ReadsPages = true)
{
    public bool UsesBrave => Group is VinylSourceGroup.GameStores or VinylSourceGroup.Databases or VinylSourceGroup.MusicStores
        or VinylSourceGroup.OfficialStores or VinylSourceGroup.WebSearch;
}

public static class VinylSources
{
    /// <summary>
    /// Every source in its default order. Domains checked on 2026-12-18 (all answer; vgmdb.net puts automated
    /// clients through a Cloudflare challenge, so its pages are never read, only Brave's results for it are used).
    /// </summary>
    public static IReadOnlyList<VinylSource> All { get; } =
    [
        new("discogs", "Discogs", VinylSourceGroup.Discogs, []),
        new("musicbrainz", "MusicBrainz · Cover Art Archive", VinylSourceGroup.MusicBrainz, []),
        new("iam8bit", "iam8bit", VinylSourceGroup.GameStores, ["iam8bit.com"], GameMusic: true),
        new("mondo", "Mondo", VinylSourceGroup.GameStores, ["mondoshop.com"], GameMusic: true),
        new("fangamer", "Fangamer", VinylSourceGroup.GameStores, ["fangamer.com"], GameMusic: true),
        new("laced", "Laced Records", VinylSourceGroup.GameStores, ["lacedrecords.co"], GameMusic: true),
        new("materia", "Materia Store", VinylSourceGroup.GameStores, ["materia.store"], GameMusic: true),
        new("blackscreen", "Black Screen Records", VinylSourceGroup.GameStores, ["blackscreenrecords.com"], GameMusic: true),
        new("datadiscs", "Data Discs", VinylSourceGroup.GameStores, ["data-discs.com"], GameMusic: true),
        new("shiptoshore", "Ship to Shore", VinylSourceGroup.GameStores, ["shiptoshoremedia.com"], GameMusic: true),
        new("limitedrun", "Limited Run Games", VinylSourceGroup.GameStores, ["limitedrungames.com"], GameMusic: true),
        new("bandcamp", "Bandcamp", VinylSourceGroup.Databases, ["bandcamp.com"]),
        new("vgmdb", "VGMdb", VinylSourceGroup.Databases, ["vgmdb.net"], GameMusic: true, ReadsPages: false),
        new("lightintheattic", "Light in the Attic", VinylSourceGroup.MusicStores, ["lightintheattic.net"]),
        new("vinylmeplease", "Vinyl Me, Please", VinylSourceGroup.MusicStores, ["vinylmeplease.com"]),
        new("roughtrade", "Rough Trade", VinylSourceGroup.MusicStores, ["roughtrade.com"]),
        new("turntablelab", "Turntable Lab", VinylSourceGroup.MusicStores, ["turntablelab.com"]),
        new("official", "Tiendas oficiales · Official stores", VinylSourceGroup.OfficialStores, []),
        new("brave", "Brave Search", VinylSourceGroup.WebSearch, []),
        // Off by default: reads Bing's public results page, which its terms do not allow (see docs/VINYL_SEARCH.md).
        new("bing", "Bing Imágenes (no oficial)", VinylSourceGroup.Unofficial, [], ReadsPages: false)
    ];

    public static VinylSource? Find(string id) => All.FirstOrDefault(source => source.Id == id);

    /// <summary>Sources off until the user turns them on.</summary>
    public static bool OffByDefault(string id) => id == "bing";
}

/// <summary>One source's place and switch in the user's order.</summary>
public sealed record VinylSourceSetting(string Id, bool Enabled);

/// <summary>The settings of the record search (section 3), kept in the database with the backups. Keys are not here.</summary>
public sealed record VinylSearchSettings
{
    public VinylSearchLevel Level { get; init; } = VinylSearchLevel.Quick;
    /// <summary>A quick search that finds too little goes on as an extended one, within the budget.</summary>
    public bool Escalate { get; init; } = true;
    public IReadOnlyList<VinylSourceSetting> Sources { get; init; } = Defaults();
    /// <summary>Brave requests one album may use at each level, and in a month for every search together.</summary>
    public int BraveQuick { get; init; } = 6;
    public int BraveExtended { get; init; } = 15;
    public int BraveDeep { get; init; } = 40;
    public int BraveMonthly { get; init; } = 900;
    /// <summary>Shops of the user's own choice (domains), searched with the official stores.</summary>
    public IReadOnlyList<string> CustomDomains { get; init; } = [];
    public bool ShowUncertain { get; init; }
    /// <summary>How many good records are enough to stop.</summary>
    public int Enough { get; init; } = 6;
    public int Downloads { get; init; } = 4;
    public int Analyses { get; init; } = 2;

    public static IReadOnlyList<VinylSourceSetting> Defaults() =>
        VinylSources.All.Select(source => new VinylSourceSetting(source.Id, !VinylSources.OffByDefault(source.Id))).ToArray();

    /// <summary>Every known source once, in the saved order, new ones in their default place.</summary>
    public IReadOnlyList<VinylSourceSetting> Ordered()
    {
        var known = Sources.Where(item => VinylSources.Find(item.Id) is not null).DistinctBy(item => item.Id).ToList();
        foreach (var source in VinylSources.All)
            if (known.All(item => item.Id != source.Id))
            {
                int at = VinylSources.All.ToList().IndexOf(source);
                known.Insert(Math.Min(known.Count, at), new VinylSourceSetting(source.Id, !VinylSources.OffByDefault(source.Id)));
            }
        return known;
    }

    public int BraveBudget(VinylSearchLevel level) => level switch
    {
        VinylSearchLevel.Deep => BraveDeep,
        VinylSearchLevel.Extended => BraveExtended,
        _ => BraveQuick
    };

    public VinylSearchSettings Normalised() => this with
    {
        Sources = Ordered(),
        BraveQuick = Math.Clamp(BraveQuick, 0, 200),
        BraveExtended = Math.Clamp(BraveExtended, 0, 400),
        BraveDeep = Math.Clamp(BraveDeep, 0, 1000),
        BraveMonthly = Math.Clamp(BraveMonthly, 0, 1_000_000),
        Enough = Math.Clamp(Enough, 1, 50),
        Downloads = Math.Clamp(Downloads, 1, 8),
        Analyses = Math.Clamp(Analyses, 1, 4),
        CustomDomains = CustomDomains.Select(VinylDomains.Normalise).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(50).ToArray()
    };
}

/// <summary>The settings and the monthly request count of the record search, in the launcher's database.</summary>
public sealed class VinylSearchStore
{
    private readonly LauncherDatabase _database;
    internal VinylSearchStore(LauncherDatabase database) => _database = database;

    public VinylSearchSettings Settings()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM vinyl_search_settings WHERE id = 1;", connection);
        if (command.ExecuteScalar() is string json)
        {
            try
            {
                if (JsonSerializer.Deserialize<VinylSearchSettings>(json) is { } stored)
                    return stored.Normalised();
            }
            catch (JsonException) { }
        }
        return new VinylSearchSettings().Normalised();
    }

    public void Save(VinylSearchSettings settings)
    {
        string json = JsonSerializer.Serialize(settings.Normalised());
        using var connection = _database.Open();
        using var command = new SqliteCommand("INSERT INTO vinyl_search_settings(id, settings) VALUES(1, $json) ON CONFLICT(id) DO UPDATE SET settings = excluded.settings;", connection);
        command.Parameters.AddWithValue("$json", json);
        command.ExecuteNonQuery();
    }

    /// <summary>The requests made to a paid service this month (UTC).</summary>
    public int Used(string provider, DateTimeOffset? now = null)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT requests FROM vinyl_search_usage WHERE month = $month AND provider = $provider;", connection);
        command.Parameters.AddWithValue("$month", Month(now));
        command.Parameters.AddWithValue("$provider", provider);
        return command.ExecuteScalar() is long count ? (int)count : 0;
    }

    public void Count(string provider, int requests = 1, DateTimeOffset? now = null)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO vinyl_search_usage(month, provider, requests) VALUES($month, $provider, $count)
            ON CONFLICT(month, provider) DO UPDATE SET requests = requests + excluded.requests;
            """, connection);
        command.Parameters.AddWithValue("$month", Month(now));
        command.Parameters.AddWithValue("$provider", provider);
        command.Parameters.AddWithValue("$count", requests);
        command.ExecuteNonQuery();
    }

    private static string Month(DateTimeOffset? now) => (now ?? DateTimeOffset.UtcNow).UtcDateTime.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Where the monthly budget of a paid service is counted: the database, or memory in tests.</summary>
public interface IVinylUsage
{
    int Used(string provider);
    void Count(string provider, int requests);
}

public sealed class StoredVinylUsage(VinylSearchStore store) : IVinylUsage
{
    public int Used(string provider) => store.Used(provider);
    public void Count(string provider, int requests) => store.Count(provider, requests);
}

public sealed class MemoryVinylUsage : IVinylUsage
{
    private readonly Dictionary<string, int> _used = new(StringComparer.Ordinal);
    public int Used(string provider) { lock (_used) return _used.GetValueOrDefault(provider); }
    public void Count(string provider, int requests) { lock (_used) _used[provider] = _used.GetValueOrDefault(provider) + requests; }
}

public static class VinylDomains
{
    /// <summary>A domain the user typed («https://www.shop.com/a», «shop.com»), as a bare host, or null when it is not one.</summary>
    public static string? Normalise(string text)
    {
        text = text.Trim().ToLowerInvariant();
        if (text.Length == 0)
            return null;
        if (!text.Contains("://"))
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.HostNameType != UriHostNameType.Dns || !uri.IdnHost.Contains('.'))
            return null;
        string host = uri.IdnHost;
        if (host.StartsWith("www.", StringComparison.Ordinal))
            host = host[4..];
        return PublicWeb.IsPublicName(host) ? host : null;
    }

    /// <summary>Whether a link belongs to a domain or one of its subdomains.</summary>
    public static bool Within(Uri? uri, string domain) => uri is not null
        && (uri.IdnHost.Equals(domain, StringComparison.OrdinalIgnoreCase) || uri.IdnHost.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));

    /// <summary>Hosts that are never an artist's or label's shop (social networks, encyclopedias, databases, streaming).</summary>
    public static bool NotAShop(string host) => Regex.IsMatch(host,
        @"(^|\.)(facebook|twitter|x|instagram|youtube|youtu|tiktok|wikipedia|wikidata|discogs|musicbrainz|allmusic|last|spotify|apple|deezer|soundcloud|genius|imdb|vgmdb|myspace|reddit|linkedin|threads|bsky|tumblr|setlist|songkick|bandsintown|rateyourmusic|amazon|google|twitch)\.[a-z.]+$",
        RegexOptions.IgnoreCase);
}

/// <summary>
/// Requests to addresses found on the web (images and product pages from search results): HTTPS on the default port,
/// public names only, and every connection checked after DNS so no link can reach this computer or the local network.
/// </summary>
public static class PublicWeb
{
    public static bool IsPublicName(string host) => host.Contains('.') && !host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
        && !host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase) && !host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase)
        && !host.EndsWith(".home", StringComparison.OrdinalIgnoreCase) && !host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        && !host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);

    /// <summary>A link that may be requested: HTTPS, default port, no user name, a public DNS name (never an IP literal).</summary>
    public static bool Allowed(Uri? uri) => uri is { Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0, HostNameType: UriHostNameType.Dns }
        && IsPublicName(uri.IdnHost);

    /// <summary>Whether an address is on the public internet (not loopback, private, link-local, shared or reserved).</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.Equals(IPAddress.IPv6None))
            return false;
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return !(bytes[0] == 10 || bytes[0] == 0 || bytes[0] == 127 || bytes[0] >= 224
                || bytes[0] == 172 && bytes[1] is >= 16 and <= 31
                || bytes[0] == 192 && bytes[1] == 168
                || bytes[0] == 169 && bytes[1] == 254
                || bytes[0] == 100 && bytes[1] is >= 64 and <= 127
                || bytes[0] == 192 && bytes[1] == 0 && bytes[2] is 0 or 2
                || bytes[0] == 198 && bytes[1] is 18 or 19
                || bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100
                || bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113);
        }
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal
                || bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0d && bytes[3] == 0xb8
                || bytes.Take(15).All(value => value == 0));
        return false;
    }

    /// <summary>An HTTP client that connects only to public addresses, resolved and checked at each connection (no DNS rebinding).</summary>
    public static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            MaxAutomaticRedirections = 4,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectCallback = async (context, cancellation) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellation).ConfigureAwait(false);
                var usable = addresses.Where(IsPublic).ToArray();
                if (usable.Length == 0 || usable.Length != addresses.Length)
                    throw new HttpRequestException("The address is not on the public internet.");
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(usable, context.DnsEndPoint.Port, cancellation).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
    }

    /// <summary>
    /// Downloads an image from the web: an allowed link, at most <see cref="ArtworkProviders.MaxImageBytes"/>, a real
    /// PNG, JPEG, WebP or GIF whose header size is not over <see cref="RgbaImage.MaxSide"/>.
    /// </summary>
    public static async Task<(byte[] Bytes, string Extension)> ImageAsync(HttpClient client, Uri uri, CancellationToken cancellation)
    {
        if (!Allowed(uri))
            throw new ArgumentException("The link is not a public HTTPS address.", nameof(uri));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("image/*"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
        if (response.RequestMessage?.RequestUri is { } final && !Allowed(final))
            throw new HttpRequestException("The image moved to an address that is not allowed.");
        ArtworkProviders.ThrowForStatus(response);
        if (response.Content.Headers.ContentLength > ArtworkProviders.MaxImageBytes)
            throw new InvalidDataException("The image is too large.");
        await response.Content.LoadIntoBufferAsync(ArtworkProviders.MaxImageBytes, deadline.Token).ConfigureAwait(false);
        var bytes = await response.Content.ReadAsByteArrayAsync(deadline.Token).ConfigureAwait(false);
        return (bytes, Validate(bytes));
    }

    /// <summary>The extension of a real image whose size can be decoded safely; an error otherwise (corrupt, disguised or huge).</summary>
    public static string Validate(byte[] bytes)
    {
        string extension = ArtworkProviders.ImageExtension(bytes) ?? throw new InvalidDataException("Not an image.");
        if (MusicImageSize.Parse(bytes) is not { } size)
            throw new InvalidDataException("The image header cannot be read.");
        if (size.Width <= 0 || size.Height <= 0 || size.Width > RgbaImage.MaxSide || size.Height > RgbaImage.MaxSide
            || (long)size.Width * size.Height > RgbaImage.MaxPixels)
            throw new InvalidDataException("The image is too large to decode.");
        return extension;
    }

    /// <summary>The text of a public web page (at most 2 MB), or null.</summary>
    public static async Task<string?> PageAsync(HttpClient client, Uri uri, CancellationToken cancellation)
    {
        if (!Allowed(uri))
            return null;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType is { } type && !type.Contains("html", StringComparison.OrdinalIgnoreCase)
            && !type.Contains("text", StringComparison.OrdinalIgnoreCase))
            return null;
        await response.Content.LoadIntoBufferAsync(2 * 1024 * 1024, deadline.Token).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync(deadline.Token).ConfigureAwait(false);
    }
}

/// <summary>
/// The rules a site gives automated clients (robots.txt, «User-agent: *»), kept for an hour per host. A page whose
/// path is disallowed is not read; a robots.txt that cannot be read lets the page be read (the usual convention),
/// except when the site refuses it outright (401/403), which closes the whole site.
/// </summary>
public static class RobotsRules
{
    private sealed record Entry(IReadOnlyList<(bool Allow, string Path)> Rules, DateTimeOffset Until);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Entry> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<bool> AllowsAsync(HttpClient client, Uri page, CancellationToken cancellation)
    {
        if (!PublicWeb.Allowed(page))
            return false;
        if (!Cache.TryGetValue(page.IdnHost, out var entry) || entry.Until < DateTimeOffset.UtcNow)
        {
            IReadOnlyList<(bool, string)> rules;
            try
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                deadline.CancelAfter(TimeSpan.FromSeconds(10));
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(page, "/robots.txt"));
                request.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
                using var response = await client.SendAsync(request, deadline.Token).ConfigureAwait(false);
                rules = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? [(false, "/")]
                    : response.IsSuccessStatusCode ? Parse(await response.Content.ReadAsStringAsync(deadline.Token).ConfigureAwait(false)) : [];
            }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException && !cancellation.IsCancellationRequested)
            {
                rules = [(false, "/")];
            }
            entry = Cache[page.IdnHost] = new Entry(rules, DateTimeOffset.UtcNow.AddHours(1));
        }
        return Allows(entry.Rules, page.AbsolutePath);
    }

    /// <summary>The rules of the «*» group (the longest matching rule wins; Allow wins a tie).</summary>
    public static IReadOnlyList<(bool Allow, string Path)> Parse(string text)
    {
        var rules = new List<(bool, string)>();
        bool inGroup = false, groupHasRules = false;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Split('#')[0].Trim();
            int colon = line.IndexOf(':');
            if (colon <= 0)
                continue;
            string field = line[..colon].Trim().ToLowerInvariant(), value = line[(colon + 1)..].Trim();
            if (field == "user-agent")
            {
                if (groupHasRules)
                {
                    inGroup = false;
                    groupHasRules = false;
                }
                inGroup |= value == "*";
            }
            else if (field is "allow" or "disallow")
            {
                groupHasRules = true;
                if (inGroup && value.Length > 0)
                    rules.Add((field == "allow", value));
            }
        }
        return rules;
    }

    public static bool Allows(IReadOnlyList<(bool Allow, string Path)> rules, string path)
    {
        (bool Allow, int Length)? best = null;
        foreach (var (allow, pattern) in rules)
        {
            if (!Matches(pattern, path))
                continue;
            if (best is null || pattern.Length > best.Value.Length || pattern.Length == best.Value.Length && allow)
                best = (allow, pattern.Length);
        }
        return best?.Allow ?? true;
    }

    private static bool Matches(string pattern, string path)
    {
        string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\$", "$");
        return Regex.IsMatch(path, regex);
    }

    internal static void Reset() => Cache.Clear();
}

/// <summary>The product images a page publishes for sharing: Open Graph (og:image) and JSON-LD «image» of products.</summary>
public static class PageImages
{
    public static IReadOnlyList<Uri> Read(string html, Uri page)
    {
        var found = new List<Uri>();
        void Add(string text)
        {
            text = WebUtility.HtmlDecode(text.Trim());
            if (text.StartsWith("//", StringComparison.Ordinal))
                text = "https:" + text;
            if (Uri.TryCreate(page, text, out var uri) && PublicWeb.Allowed(uri) && found.All(item => item != uri))
                found.Add(uri);
        }
        foreach (Match meta in Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase))
        {
            string tag = meta.Value;
            if (Regex.IsMatch(tag, @"(property|name)\s*=\s*[""'](og:image(:secure_url)?|twitter:image)[""']", RegexOptions.IgnoreCase)
                && Regex.Match(tag, @"content\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase) is { Success: true } content)
                Add(content.Groups[1].Value);
        }
        foreach (Match script in Regex.Matches(html, @"<script[^>]*type\s*=\s*[""']application/ld\+json[""'][^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            try
            {
                using var document = JsonDocument.Parse(script.Groups[1].Value);
                Walk(document.RootElement, 0);
            }
            catch (JsonException) { }
        }
        return found.Take(24).ToArray();

        void Walk(JsonElement element, int depth)
        {
            if (depth > 6)
                return;
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                    Walk(item, depth + 1);
                return;
            }
            if (element.ValueKind != JsonValueKind.Object)
                return;
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals("image"))
                    Images(property.Value);
                else if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    Walk(property.Value, depth + 1);
            }
        }

        void Images(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.String:
                    Add(value.GetString()!);
                    break;
                case JsonValueKind.Array:
                    foreach (var item in value.EnumerateArray())
                        Images(item);
                    break;
                case JsonValueKind.Object when value.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String:
                    Add(url.GetString()!);
                    break;
            }
        }
    }
}

/// <summary>A Brave answer: its images, or why there are none.</summary>
public sealed record BraveImage(string Title, Uri Page, string Source, Uri? Thumbnail, Uri? Original, int Width, int Height, string Confidence);

/// <summary>Brave refused the key or the plan does not include image search.</summary>
public sealed class BraveRejectedException(string code) : UnauthorizedAccessException($"Brave refused the request ({code}).")
{
    public string Code { get; } = code;
}

/// <summary>The month's quota of the user's Brave plan is spent; nothing is retried until it resets.</summary>
public sealed class BraveQuotaException(string code) : HttpRequestException($"Brave's quota is spent ({code}).", null, HttpStatusCode.TooManyRequests)
{
    public string Code { get; } = code;
}

/// <summary>
/// The Brave Search API's image search (https://api-dashboard.search.brave.com/app/documentation/image-search),
/// checked on 2026-12-18: GET https://api.search.brave.com/res/v1/images/search with the key in X-Subscription-Token;
/// «q» up to 400 characters and 50 words, «count» up to 200 (no pages), «safesearch» off or strict. Each result gives
/// the page («url»), the site («source»), a 500 px proxied thumbnail and the original («properties.url», with its size
/// when known). Errors: 422 SUBSCRIPTION_TOKEN_INVALID, 429 RATE_LIMITED (wait about a second) or QUOTA_LIMITED (wait
/// for the month), 402 credit spent. Results may only be kept transiently (terms, section 3(b)(i)): they live in
/// memory for this session and are never written to disk.
/// </summary>
public static class BraveImageSearch
{
    public const string Endpoint = "https://api.search.brave.com/res/v1/images/search";
    /// <summary>One request a second, the free plan's rate (replaced in tests).</summary>
    internal static RateGate Gate { get; set; } = new(TimeSpan.FromSeconds(1.05));
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (IReadOnlyList<BraveImage> Found, DateTimeOffset Until)> Transient = new();

    public static string Query(string terms) => string.Join(' ', terms.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(50)) is var text && text.Length > 400 ? text[..400] : text;

    public static async Task<IReadOnlyList<BraveImage>> SearchAsync(HttpClient client, string key, string terms, int count, CancellationToken cancellation)
    {
        string q = Query(terms);
        string cacheKey = q.ToLowerInvariant() + "\u001f" + count;
        if (Transient.TryGetValue(cacheKey, out var cached) && cached.Until > DateTimeOffset.UtcNow)
            return cached.Found;
        string url = $"{Endpoint}?q={Uri.EscapeDataString(q)}&count={Math.Clamp(count, 1, 200)}&safesearch=strict&spellcheck=false";
        for (int attempt = 1; ; attempt++)
        {
            await Gate.WaitAsync(cancellation).ConfigureAwait(false);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
            request.Headers.TryAddWithoutValidation("X-Subscription-Token", key);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
            await response.Content.LoadIntoBufferAsync(4 * 1024 * 1024, cancellation).ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var found = Parse(body);
                if (Transient.Count > 500)
                    Transient.Clear();
                Transient[cacheKey] = (found, DateTimeOffset.UtcNow.AddMinutes(30));
                return found;
            }
            string code = ErrorCode(body);
            int status = (int)response.StatusCode;
            if (status == 429 && code is "RATE_LIMITED" or "")
            {
                if (attempt < 3)
                {
                    // Brave sends no Retry-After today; when it does, it is honoured (within 10 s).
                    var wait = response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero
                        ? TimeSpan.FromTicks(Math.Min(delta.Ticks, TimeSpan.FromSeconds(10).Ticks)) : TimeSpan.FromSeconds(1.2 * attempt);
                    await Task.Delay(wait, cancellation).ConfigureAwait(false);
                    continue;
                }
                throw new MetadataThrottledException(TimeSpan.FromSeconds(5));
            }
            if (status is 429 or 402)
                throw new BraveQuotaException(code.Length > 0 ? code : "QUOTA_LIMITED");
            if (status is 400 or 401 or 403 or 404 or 422)
                throw new BraveRejectedException(code.Length > 0 ? code : status.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (status >= 500)
                throw new ProviderUnavailableException(response.StatusCode);
            throw new HttpRequestException($"Brave answered {status}.", null, response.StatusCode);
        }
    }

    private static string ErrorCode(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("error", out var error) ? ArtworkProviders.Text(error, "code") : "";
        }
        catch (JsonException) { return ""; }
    }

    public static IReadOnlyList<BraveImage> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var found = new List<BraveImage>();
        foreach (var item in MusicBrainzIdentity.Items(document.RootElement, "results"))
        {
            if (ArtworkProviders.Https(ArtworkProviders.Text(item, "url")) is not { } page)
                continue;
            var thumbnail = item.TryGetProperty("thumbnail", out var thumb) ? ArtworkProviders.Https(ArtworkProviders.Text(thumb, "src")) : null;
            Uri? original = null;
            int width = 0, height = 0;
            if (item.TryGetProperty("properties", out var properties))
            {
                original = ArtworkProviders.Https(ArtworkProviders.Text(properties, "url"));
                width = ArtworkProviders.Number(properties, "width");
                height = ArtworkProviders.Number(properties, "height");
            }
            found.Add(new BraveImage(ArtworkProviders.Text(item, "title"), page, ArtworkProviders.Text(item, "source"), thumbnail, original,
                width, height, ArtworkProviders.Text(item, "confidence")));
        }
        return found;
    }

    internal static void Reset() => Transient.Clear();
}

/// <summary>
/// Brave in the common provider list, so its key is entered, encrypted and checked like the others; it offers only the
/// record (a general image search with the words «vinyl record»), and the record search uses it for every web source.
/// </summary>
internal sealed class BraveImagesProvider : IArtworkProvider
{
    public string Id => "brave";
    public string Name => "Brave Search";
    public ProviderAccess Access => ProviderAccess.Credential;
    public bool Supports(ArtworkRequest request) => request.Music == MusicArt.Vinyl;
    public bool Serves(Uri image) => PublicWeb.Allowed(image);

    public async Task<IReadOnlyList<ArtworkCandidate>> SearchAsync(HttpClient client, ArtworkQuery query, ArtworkRequest request,
        string? credential, CancellationToken cancellation)
    {
        var found = await BraveImageSearch.SearchAsync(client, credential ?? "", string.Join(' ', new[] { query.Artist, query.Title, "vinyl record" }
            .Where(text => text.Trim().Length > 0)), 30, cancellation).ConfigureAwait(false);
        return new MusicReply(found.Count > 0, found.Where(item => item.Original is not null).Select(item =>
            new ArtworkCandidate(Id, item.Title.Length > 0 ? item.Title : item.Source, item.Thumbnail ?? item.Original!, item.Original!, item.Width, item.Height,
                "Web: derechos de sus titulares · rights of their owners", item.Page)
            { Variant = ArtworkVariant.Web, Region = item.Source, Review = true }));
    }
}
