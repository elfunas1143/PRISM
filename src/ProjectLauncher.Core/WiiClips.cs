using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

public enum WiiSource { SteamGridDb, Steam, TrailerEnd, Bing, Own }

/// <summary>An animation found for a channel: what the list says of it, a still or small picture of it, and the file.</summary>
public sealed record WiiClip(WiiSource Source, string Title, Uri? Thumbnail, Uri Media, int Width, int Height)
{
    /// <summary>These animations usually carry the name of the game.</summary>
    public bool Named { get; init; }
    /// <summary>For the images, the result they come from, downloaded by its own rules.</summary>
    public ArtworkCandidate? Image { get; init; }
}

public sealed record WiiClipSearch(IReadOnlyList<WiiClip> Clips, IReadOnlyList<ProviderOutcome> Outcomes);

/// <summary>
/// Looks for the two animations of a channel: moving pictures of SteamGridDB (first), the six-second clips of the Steam
/// store, the end of each trailer, where the title of the game comes, and moving pictures of the web.
/// </summary>
public static class WiiClips
{
    /// <summary>How much of the end of a trailer is taken.</summary>
    public const double TrailerSeconds = 12;
    private const string Videos = "https://video.akamai.steamstatic.com/store_trailers/";
    private const string Pictures = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/";

    public static async Task<WiiClipSearch> SearchAsync(HttpClient client, IReadOnlyList<IArtworkProvider> enabled, ArtworkQuery query, WiiPart part,
        Func<string, string?> credential, CancellationToken cancellation = default)
    {
        query = query with { Animated = true };
        var grids = ArtworkRequest.For(ResourceKind.Card);
        var from = enabled.Where(provider => provider.Id == "steamgriddb").ToArray();
        var web = enabled.Where(provider => provider.Id == "bing").ToArray();
        var images = Pictured(from, query, part == WiiPart.Icon ? [grids] : [grids, ArtworkRequest.For(ResourceKind.Background)]);
        var trailers = Trailers();
        var bing = Pictured(web, query with { Part = "game gif" }, [ArtworkRequest.For(ResourceKind.Background)]);
        var clips = new List<WiiClip>();
        var outcomes = new List<ProviderOutcome>();
        foreach (var (found, told) in new[] { await images.ConfigureAwait(false), await trailers.ConfigureAwait(false), await bing.ConfigureAwait(false) })
        {
            clips.AddRange(found);
            outcomes.AddRange(told);
        }
        // The presentation prefers what carries the name; the order of the sources is kept inside each half.
        return new(part == WiiPart.Banner ? [.. clips.OrderByDescending(clip => clip.Named)] : clips, outcomes);

        async Task<(List<WiiClip>, List<ProviderOutcome>)> Pictured(IReadOnlyList<IArtworkProvider> providers, ArtworkQuery terms, IReadOnlyList<ArtworkRequest> requests)
        {
            var found = new List<WiiClip>();
            var told = new List<ProviderOutcome>();
            foreach (var request in requests)
            {
                if (providers.Count == 0)
                    break;
                // SearchAsync drops the shapes that do not suit a card, and here the square ones are welcome too.
                var provider = providers[0];
                string? secret = provider.Access == ProviderAccess.Credential ? credential(provider.Id) : null;
                if (provider.Access == ProviderAccess.Credential && string.IsNullOrWhiteSpace(secret))
                {
                    told.Add(new(provider.Id, ProviderOutcomeKind.NeedsCredential, 0));
                    break;
                }
                try
                {
                    var results = await provider.SearchAsync(client, terms, request, secret, cancellation).ConfigureAwait(false);
                    bool own = provider.Id == "steamgriddb";
                    var good = results.Where(item => provider.Serves(item.Image) && provider.Serves(item.Thumbnail) && Suits(item, part)).DistinctBy(item => item.Image)
                        .Select(item => new WiiClip(own ? WiiSource.SteamGridDb : WiiSource.Bing, item.Title, item.Thumbnail, item.Image, item.Width, item.Height)
                        {
                            // Heroes are backgrounds without the title; grids are covers with it.
                            Named = own && request.Kind == ResourceKind.Card, Image = item
                        }).Take(40).ToArray();
                    found.AddRange(good);
                    told.Add(new(provider.Id, good.Length > 0 ? ProviderOutcomeKind.Found : ProviderOutcomeKind.Empty, good.Length));
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { throw; }
                catch (Exception error)
                {
                    told.Add(new(provider.Id, ArtworkProviders.Classify(error), 0));
                }
            }
            return (found, told);
        }

        async Task<(List<WiiClip>, List<ProviderOutcome>)> Trailers()
        {
            try
            {
                uint? app = query.SteamAppId ?? await FindAppAsync(client, query.Title, cancellation).ConfigureAwait(false);
                var found = app is { } id ? await SteamAsync(client, id, part, cancellation).ConfigureAwait(false) : [];
                return ([.. found], [new("steam", found.Count > 0 ? ProviderOutcomeKind.Found : ProviderOutcomeKind.Empty, found.Count)]);
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                return ([], [new("steam", ArtworkProviders.Classify(error), 0)]);
            }
        }
    }

    /// <summary>Square or wide, and for the presentation only wide; a result of unknown shape passes.</summary>
    internal static bool Suits(ArtworkCandidate item, WiiPart part) => item.Aspect <= 0 || item.Aspect >= (part == WiiPart.Banner ? 1.3f : 0.9f);

    /// <summary>The Steam game of a title that did not come from Steam, only when the name is clearly the same.</summary>
    internal static async Task<uint?> FindAppAsync(HttpClient client, string title, CancellationToken cancellation)
    {
        using var found = await ArtworkProviders.GetJsonAsync(client, "https://store.steampowered.com/api/storesearch/?cc=us&l=en&term=" + Uri.EscapeDataString(title), cancellation).ConfigureAwait(false);
        if (!found.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            return null;
        var best = items.EnumerateArray().Where(item => ArtworkProviders.Text(item, "type") == "app")
            .Select((item, index) => (Id: ArtworkProviders.Number(item, "id"), Score: GameTitleMatch.Score(title, ArtworkProviders.Text(item, "name")), index))
            .OrderByDescending(item => item.Score).ThenBy(item => item.index).FirstOrDefault();
        return best is { Id: > 0, Score: >= 80 } ? (uint)best.Id : null;
    }

    internal static async Task<IReadOnlyList<WiiClip>> SteamAsync(HttpClient client, uint app, WiiPart part, CancellationToken cancellation)
    {
        string number = app.ToString(CultureInfo.InvariantCulture);
        string input = $$$"""{"ids":[{"appid":{{{number}}}}],"context":{"language":"english","country_code":"US"},"data_request":{"include_trailers":true}}""";
        using var answer = await ArtworkProviders.GetJsonAsync(client, "https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(input), cancellation).ConfigureAwait(false);
        var clips = new List<WiiClip>();
        var ends = new List<WiiClip>();
        if (!answer.RootElement.TryGetProperty("response", out var response) || !response.TryGetProperty("store_items", out var items) || items.ValueKind != JsonValueKind.Array)
            return clips;
        foreach (var item in items.EnumerateArray())
        {
            if (!item.TryGetProperty("trailers", out var trailers) || trailers.ValueKind != JsonValueKind.Object)
                continue;
            foreach (var trailer in trailers.EnumerateObject().Where(group => group.Value.ValueKind == JsonValueKind.Array).SelectMany(group => group.Value.EnumerateArray()))
            {
                string name = ArtworkProviders.Text(trailer, "trailer_name"), still = ArtworkProviders.Text(trailer, "screenshot_medium");
                var picture = Under(Pictures, still);
                if (Pick(trailer, "microtrailer", "filename", file => file.EndsWith(".webm", StringComparison.Ordinal)) is { } small)
                    clips.Add(new(WiiSource.Steam, name, picture, small, 0, 0));
                if (Pick(trailer, "adaptive_trailers", "cdn_path", file => file.EndsWith("hls_264_master.m3u8", StringComparison.Ordinal)) is { } whole)
                    ends.Add(new(WiiSource.TrailerEnd, name, picture, whole, 0, 0) { Named = true });
            }
        }
        return part == WiiPart.Banner ? [.. ends.Take(12), .. clips.Take(12)] : [.. clips.Take(12), .. ends.Take(12)];

        static Uri? Pick(JsonElement trailer, string list, string property, Func<string, bool> wanted) =>
            trailer.TryGetProperty(list, out var files) && files.ValueKind == JsonValueKind.Array
                && files.EnumerateArray().Select(file => ArtworkProviders.Text(file, property)).FirstOrDefault(wanted) is { } found ? Under(Videos, found) : null;
    }

    /// <summary>An address inside a known folder of Steam, or null when the text would leave it.</summary>
    private static Uri? Under(string folder, string file) => file.Length > 0 && Uri.TryCreate(new Uri(folder), file, out var uri)
        && uri.AbsoluteUri.StartsWith(folder, StringComparison.Ordinal) ? uri : null;

    /// <summary>The file of a clip, ready for the managed folder.</summary>
    public static async Task<byte[]> DownloadAsync(HttpClient client, WiiClip clip, CancellationToken cancellation = default)
    {
        byte[] bytes = clip.Source switch
        {
            WiiSource.TrailerEnd => await TrailerEndAsync(client, clip.Media, cancellation).ConfigureAwait(false),
            WiiSource.Steam => await GetAsync(client, clip.Media, cancellation).ConfigureAwait(false),
            _ when clip.Image is { } image && ArtworkProviders.Find(image.Provider) is { } provider && provider.Serves(clip.Media) =>
                await GetAsync(client, clip.Media, cancellation).ConfigureAwait(false),
            _ => throw new ArgumentException("This clip cannot be downloaded.", nameof(clip))
        };
        return WiiStore.Extension(bytes) is not null ? bytes : throw new InvalidDataException("Not an animation.");
    }

    /// <summary>The picture of the list: a still, or a small moving one.</summary>
    public static Task<byte[]> ThumbnailAsync(HttpClient client, WiiClip clip, CancellationToken cancellation = default) =>
        clip.Thumbnail is { } picture ? GetAsync(client, picture, cancellation, 12 * 1024 * 1024) : Task.FromResult(Array.Empty<byte>());

    private static async Task<byte[]> GetAsync(HttpClient client, Uri uri, CancellationToken cancellation, long limit = WiiStore.SizeLimit)
    {
        if (uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0)
            throw new ArgumentException("Only HTTPS addresses.", nameof(uri));
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd(ArtworkProviders.UserAgent);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        ArtworkProviders.ThrowForStatus(response);
        if (response.Content.Headers.ContentLength > limit)
            throw new InvalidDataException("The animation is too large.");
        await response.Content.LoadIntoBufferAsync(limit, cancellation).ConfigureAwait(false);
        return await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);
    }

    /// <summary>
    /// The last seconds of a trailer as one MP4: the store serves it in pieces of three seconds, so only the last ones are
    /// downloaded, joined after their common beginning and set to start at zero.
    /// </summary>
    internal static async Task<byte[]> TrailerEndAsync(HttpClient client, Uri master, CancellationToken cancellation)
    {
        string text = await TextAsync(master).ConfigureAwait(false);
        var choices = new List<(int Height, string File)>();
        string[] lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for (int index = 0; index + 1 < lines.Length; index++)
            if (lines[index].StartsWith("#EXT-X-STREAM-INF", StringComparison.Ordinal) && !lines[index + 1].StartsWith('#')
                && lines[index].Split("RESOLUTION=") is [_, var size, ..] && int.TryParse(size.Split('x', ',').ElementAtOrDefault(1), out int height))
                choices.Add((height, lines[index + 1]));
        if (choices.Count == 0)
            throw new InvalidDataException("The trailer has no pictures.");
        // 720 lines fill the presentation; a bigger one only weighs more.
        string chosen = choices.OrderBy(choice => choice.Height <= 720 ? 0 : 1).ThenBy(choice => Math.Abs(choice.Height - 720)).First().File;
        var list = Inside(chosen, master);
        lines = (await TextAsync(list).ConfigureAwait(false)).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        string? start = lines.FirstOrDefault(line => line.StartsWith("#EXT-X-MAP:", StringComparison.Ordinal))?.Split('"').ElementAtOrDefault(1);
        var pieces = new List<(double Seconds, string File)>();
        for (int index = 0; index + 1 < lines.Length; index++)
            if (lines[index].StartsWith("#EXTINF:", StringComparison.Ordinal) && !lines[index + 1].StartsWith('#')
                && double.TryParse(lines[index][8..].TrimEnd(',').Split(',')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
                pieces.Add((seconds, lines[index + 1]));
        if (start is null || pieces.Count == 0)
            throw new InvalidDataException("The trailer cannot be cut.");
        var last = new List<string>();
        double length = 0;
        foreach (var (seconds, file) in Enumerable.Reverse(pieces))
        {
            if (length >= TrailerSeconds - 0.5 || last.Count >= 12)
                break;
            last.Insert(0, file);
            length += seconds;
        }
        using var whole = new MemoryStream();
        whole.Write(await GetAsync(client, Inside(start, list), cancellation).ConfigureAwait(false));
        ulong? zero = null;
        foreach (string file in last)
        {
            byte[] piece = await GetAsync(client, Inside(file, list), cancellation, 16 * 1024 * 1024).ConfigureAwait(false);
            Rebase(piece, 0, piece.Length, ref zero);
            whole.Write(piece);
        }
        return whole.ToArray();

        async Task<string> TextAsync(Uri uri) => System.Text.Encoding.UTF8.GetString(await GetAsync(client, uri, cancellation, 1024 * 1024).ConfigureAwait(false));
        static Uri Inside(string file, Uri list)
        {
            var uri = new Uri(list, file);
            return uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == list.IdnHost ? uri : throw new InvalidDataException("The trailer points elsewhere.");
        }
    }

    /// <summary>Takes the time of the first piece off every piece (their «tfdt» boxes), so the clip starts at zero.</summary>
    internal static void Rebase(byte[] data, int at, int end, ref ulong? zero)
    {
        while (at + 8 <= end)
        {
            uint size = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
            if (size < 8 || size > (uint)(end - at))
                return;
            var kind = data.AsSpan(at + 4, 4);
            if (kind.SequenceEqual("moof"u8) || kind.SequenceEqual("traf"u8))
                Rebase(data, at + 8, at + (int)size, ref zero);
            else if (kind.SequenceEqual("tfdt"u8) && size >= 16)
            {
                var time = data.AsSpan(at + 12);
                bool wide = data[at + 8] == 1 && size >= 20;
                ulong own = wide ? BinaryPrimitives.ReadUInt64BigEndian(time) : BinaryPrimitives.ReadUInt32BigEndian(time);
                zero ??= own;
                ulong moved = own >= zero ? own - zero.Value : 0;
                if (wide)
                    BinaryPrimitives.WriteUInt64BigEndian(time, moved);
                else
                    BinaryPrimitives.WriteUInt32BigEndian(time, (uint)moved);
            }
            at += (int)size;
        }
    }
}
