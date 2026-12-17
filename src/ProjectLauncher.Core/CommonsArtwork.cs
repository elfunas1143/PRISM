using System.Net;
using System.Text.Json;

namespace ProjectLauncher.Core;

public sealed record CommonsArtworkCandidate(string Name, string Extension, Uri Download, Uri Page, long Bytes, string Sha1);

public sealed class CommonsArtwork(HttpClient client)
{
    internal const string UserAgent = "ProjectLauncher/0.1 (personal desktop artwork; Wikimedia Commons)";
    public const string License = "CC0 1.0";
    private long _retryAt;

    public async Task<IReadOnlyList<CommonsArtworkCandidate>> FindAsync(string search, CancellationToken cancellation = default, int page = 0)
    {
        search = search.Trim();
        if (search.Length is < 1 or > 160)
            throw new ArgumentException("Enter a Commons file name or search phrase.", nameof(search));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TimeSpan remaining = DateTimeOffset.FromUnixTimeSeconds(Interlocked.Read(ref _retryAt)) - now;
        if (remaining > TimeSpan.Zero)
            throw new MetadataThrottledException(remaining);
        string term = Uri.EscapeDataString(search);
        string selector = search.StartsWith("File:", StringComparison.OrdinalIgnoreCase)
            ? $"titles={term}&redirects=1"
            : $"generator=search&gsrnamespace=6&gsrlimit=15&gsroffset={page * 15}&gsrsearch={term}";
        string url = "https://commons.wikimedia.org/w/api.php?action=query&format=json&formatversion=2&prop=imageinfo" +
            "&iiprop=url%7Cmime%7Csize%7Csha1%7Cextmetadata&iiextmetadatafilter=License%7CLicenseUrl%7CRestrictions%7CAttributionRequired&" + selector;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(UserAgent);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            TimeSpan retry = response.Headers.RetryAfter?.Delta
                ?? (response.Headers.RetryAfter?.Date is { } date ? date - now : TimeSpan.FromMinutes(1));
            retry = retry < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : retry;
            Interlocked.Exchange(ref _retryAt, now.Add(retry).ToUnixTimeSeconds());
            throw new MetadataThrottledException(retry);
        }
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(2 * 1024 * 1024, cancellation).ConfigureAwait(false);
        using var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellation).ConfigureAwait(false);
        var token = document.RootElement;
        if (token.TryGetProperty("error", out _))
            throw new InvalidDataException("Commons could not complete the query.");
        if (!token.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages))
            return [];
        return pages.EnumerateArray().OrderBy(page => page.TryGetProperty("index", out var index) && index.TryGetInt32(out int order) ? order : 0)
            .Select(ReadCandidate).OfType<CommonsArtworkCandidate>().DistinctBy(item => item.Sha1).ToArray();
    }

    private static CommonsArtworkCandidate? ReadCandidate(JsonElement page)
    {
        if (!page.TryGetProperty("imageinfo", out var info) || info.GetArrayLength() == 0)
            return null;
        JsonElement image = info[0];
        string name = Text(page, "title");
        if (!name.StartsWith("File:", StringComparison.Ordinal) || name.Length is <= 5 or > 255
            || !image.TryGetProperty("extmetadata", out var metadata)
            || !TextField(metadata, "License").Equals("cc0", StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(TextField(metadata, "LicenseUrl"), UriKind.Absolute, out var license)
            || license.IdnHost != "creativecommons.org" || !license.AbsolutePath.StartsWith("/publicdomain/zero/1.0/", StringComparison.Ordinal)
            || TextField(metadata, "Restrictions").Length != 0
            || TextField(metadata, "AttributionRequired") != "false"
            || !image.TryGetProperty("size", out var size) || !size.TryGetInt64(out long bytes)
            || bytes is <= 0 or > ResourceStore.MaxPresentationImageBytes)
            return null;

        string extension = Text(image, "mime") switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/webp" => ".webp",
            _ => ""
        };
        string sha1 = Text(image, "sha1");
        if (extension.Length == 0 || !IsSha1(sha1)
            || !Uri.TryCreate(Text(image, "url"), UriKind.Absolute, out var download) || !IsMediaUrl(download))
            return null;
        var source = new Uri("https://commons.wikimedia.org/wiki/File:" + Uri.EscapeDataString(name[5..].Replace(' ', '_')));
        return new CommonsArtworkCandidate(name[5..], extension, new UriBuilder(download) { Query = "", Fragment = "" }.Uri, source, bytes, sha1);
    }

    internal static bool IsMediaUrl(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && uri.UserInfo.Length == 0 && uri.IdnHost == "upload.wikimedia.org"
        && uri.AbsolutePath.StartsWith("/wikipedia/commons/", StringComparison.Ordinal);

    internal static bool IsFilePage(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && uri.UserInfo.Length == 0 && uri.IdnHost == "commons.wikimedia.org"
        && uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.Ordinal);

    internal static bool IsSha1(string value) => value.Length == 40 && value.All(Uri.IsHexDigit);

    private static string TextField(JsonElement root, string field) =>
        root.TryGetProperty(field, out var element) ? Text(element, "value") : "";

    private static string Text(JsonElement root, string field) =>
        root.TryGetProperty(field, out var element) && element.ValueKind == JsonValueKind.String ? element.GetString()! : "";
}
