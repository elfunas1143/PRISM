using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>The three depths of the record search: quick by default, then extended, then deep.</summary>
public enum VinylSearchLevel { Quick, Extended, Deep }

/// <summary>The kinds of record sources: the catalogues with an API of their own and the unofficial web search.</summary>
public enum VinylSourceGroup { Discogs, MusicBrainz, Unofficial }

/// <summary>One source of record photos.</summary>
public sealed record VinylSource(string Id, string Name, VinylSourceGroup Group);

public static class VinylSources
{
    /// <summary>Every source in its default order.</summary>
    public static IReadOnlyList<VinylSource> All { get; } =
    [
        new("discogs", "Discogs", VinylSourceGroup.Discogs),
        new("musicbrainz", "MusicBrainz · Cover Art Archive", VinylSourceGroup.MusicBrainz),
        // Off by default: reads Bing's public results page, which its terms do not allow (see docs/VINYL_SEARCH.md).
        new("bing", "Bing Imágenes (no oficial)", VinylSourceGroup.Unofficial)
    ];

    public static VinylSource? Find(string id) => All.FirstOrDefault(source => source.Id == id);

    /// <summary>Sources off until the user turns them on.</summary>
    public static bool OffByDefault(string id) => id == "bing";
}

/// <summary>One source's place and switch in the user's order.</summary>
public sealed record VinylSourceSetting(string Id, bool Enabled);

/// <summary>The settings of the record search, kept in the database with the backups. Keys are not here.</summary>
public sealed record VinylSearchSettings
{
    public VinylSearchLevel Level { get; init; } = VinylSearchLevel.Quick;
    /// <summary>A quick search that finds too little goes on as an extended one.</summary>
    public bool Escalate { get; init; } = true;
    public IReadOnlyList<VinylSourceSetting> Sources { get; init; } = Defaults();
    public bool ShowUncertain { get; init; }
    /// <summary>How many good records are enough to stop.</summary>
    public int Enough { get; init; } = 6;
    public int Downloads { get; init; } = 4;
    public int Analyses { get; init; } = 2;

    public static IReadOnlyList<VinylSourceSetting> Defaults() =>
        VinylSources.All.Select(source => new VinylSourceSetting(source.Id, !VinylSources.OffByDefault(source.Id))).ToArray();

    /// <summary>Every known source once, in the saved order, new ones in their default place (sources that no longer exist are dropped).</summary>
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

    public VinylSearchSettings Normalised() => this with
    {
        Sources = Ordered(),
        Enough = Math.Clamp(Enough, 1, 50),
        Downloads = Math.Clamp(Downloads, 1, 8),
        Analyses = Math.Clamp(Analyses, 1, 4)
    };
}

/// <summary>The settings of the record search, in the launcher's database.</summary>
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
}

/// <summary>An image found on the web: its title, the page it is on, the site and its links.</summary>
public sealed record WebImage(string Title, Uri Page, string Source, Uri? Thumbnail, Uri? Original);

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
}
