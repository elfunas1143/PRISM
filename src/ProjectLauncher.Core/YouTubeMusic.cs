using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProjectLauncher.Core;

/// <summary>
/// YouTube links in the music library. A song that is only streamed is stored with the path <c>youtube:&lt;id&gt;</c>;
/// once downloaded, its path becomes the local file and it plays like any other.
/// </summary>
public static partial class YouTubeLinks
{
    public const string Scheme = "youtube:";

    public static bool IsStream(string path) => path.StartsWith(Scheme, StringComparison.Ordinal);

    public static string TrackPath(string videoId) => Scheme + videoId;

    public static string? VideoId(string path) =>
        IsStream(path) && VideoPattern().IsMatch(path[Scheme.Length..]) ? path[Scheme.Length..] : null;

    public static bool IsVideoId(string videoId) => VideoPattern().IsMatch(videoId);

    public static string WatchUrl(string videoId) => $"https://www.youtube.com/watch?v={videoId}";

    /// <summary>
    /// Accepts a playlist, album or video link from youtube.com, music.youtube.com or youtu.be, or a bare playlist id,
    /// and returns the canonical link to read. A watch link inside a playlist reads the whole playlist.
    /// </summary>
    public static bool TryNormalize(string text, out string url)
    {
        url = "";
        text = text.Trim().Trim('"');
        if (text.Length == 0 || text.Length > 2000)
            return false;
        if (PlaylistPattern().IsMatch(text) && !VideoPattern().IsMatch(text))
        {
            url = $"https://www.youtube.com/playlist?list={text}";
            return true;
        }
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return false;
        string host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal) || host.StartsWith("m.", StringComparison.Ordinal))
            host = host[(host.IndexOf('.') + 1)..];
        var query = Query(uri.Query);
        if (query.TryGetValue("list", out string? list) && PlaylistPattern().IsMatch(list) && host is "youtube.com" or "music.youtube.com" or "youtu.be")
        {
            url = $"https://www.youtube.com/playlist?list={list}";
            return true;
        }
        if (host == "music.youtube.com" && uri.AbsolutePath.StartsWith("/browse/MPREb_", StringComparison.Ordinal)
            && AlbumPattern().IsMatch(uri.AbsolutePath["/browse/".Length..]))
        {
            url = $"https://music.youtube.com/browse/{uri.AbsolutePath["/browse/".Length..]}";
            return true;
        }
        string? video = host switch
        {
            "youtu.be" => uri.AbsolutePath.Trim('/'),
            "youtube.com" or "music.youtube.com" when uri.AbsolutePath == "/watch" => query.GetValueOrDefault("v"),
            "youtube.com" when uri.AbsolutePath.StartsWith("/shorts/", StringComparison.Ordinal) => uri.AbsolutePath["/shorts/".Length..].Trim('/'),
            _ => null
        };
        if (video is null || !VideoPattern().IsMatch(video))
            return false;
        url = WatchUrl(video);
        return true;
    }

    private static Dictionary<string, string> Query(string query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = pair.IndexOf('=');
            if (equals > 0)
                values.TryAdd(Uri.UnescapeDataString(pair[..equals]), Uri.UnescapeDataString(pair[(equals + 1)..]));
        }
        return values;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex VideoPattern();

    [GeneratedRegex("^MPREb_[A-Za-z0-9_-]{8,40}$")]
    private static partial Regex AlbumPattern();

    /// <summary>The canonical link stored with an imported album, so the same list is not imported twice.</summary>
    public static string? SourceOf(string url) => TryNormalize(url, out string normalized) ? normalized : null;

    [GeneratedRegex("^(PL|OLAK5uy_|UU|LL|RD|FL|OL|UL)[A-Za-z0-9_-]{8,70}$")]
    private static partial Regex PlaylistPattern();
}

/// <summary>What the launcher asks of the YouTube tool; the smoke regression replaces it with a local fake.</summary>
public interface IYouTubeBackend
{
    /// <summary>True when the tool is ready to run.</summary>
    bool Available { get; }
    /// <summary>The playlist or video as yt-dlp's JSON (flat playlist).</summary>
    Task<string> ReadAsync(string url, CancellationToken cancellation);
    /// <summary>The first <paramref name="limit"/> entries of a search or channel page, without reading each one.</summary>
    Task<string> ListAsync(string url, int limit, CancellationToken cancellation);
    /// <summary>A direct link to the best audio stream of a video, for LibVLC to play.</summary>
    Task<string> ResolveAudioAsync(string videoId, CancellationToken cancellation);
    /// <summary>Downloads the best audio of a video to <paramref name="target"/> plus its own extension; returns the file.</summary>
    Task<string> DownloadAsync(string videoId, string target, IProgress<double>? progress, CancellationToken cancellation);
    /// <summary>The bytes of an image link, or null.</summary>
    Task<byte[]?> ImageAsync(string url, CancellationToken cancellation);
    /// <summary>The picture and sound links of a video no taller than <paramref name="maxHeight"/>.</summary>
    Task<VideoStreams> ResolveVideoAsync(string videoId, int maxHeight, CancellationToken cancellation);
    /// <summary>
    /// Downloads a video no taller than <paramref name="maxHeight"/> as YouTube serves it: the picture to
    /// <paramref name="target"/>.video.ext and, when YouTube sends the sound apart, the sound to <paramref name="target"/>.audio.ext.
    /// </summary>
    Task<VideoStreams> DownloadVideoAsync(string videoId, string target, int maxHeight, IProgress<double>? progress, CancellationToken cancellation);
}

/// <summary>
/// A video's picture and, when YouTube serves it apart, its sound: links while streaming, files once downloaded.
/// <see cref="Audio"/> is null when the picture carries its own sound.
/// </summary>
public sealed record VideoStreams(string Video, string? Audio, int Height);

public sealed class YouTubeException(string message) : Exception(message);

/// <summary>
/// The YouTube side of the music library: reading playlists into albums waiting for classification, resolving the
/// audio of streamed songs and downloading songs or albums at the best audio quality offered, without re-encoding.
/// </summary>
public sealed class YouTubeMusic(MusicStore store, IYouTubeBackend backend, string downloadFolder)
{
    private static readonly TimeSpan DefaultLife = TimeSpan.FromHours(4);
    private readonly Dictionary<string, (string Url, DateTimeOffset Expires)> _streams = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _downloads = new(1, 1);

    public IYouTubeBackend Backend => backend;
    public string DownloadFolder => downloadFolder;

    public async Task<MusicAlbumProposal> ReadAsync(string link, CancellationToken cancellation = default)
    {
        if (!YouTubeLinks.TryNormalize(link, out string url))
            throw new YouTubeException("The link is not a YouTube playlist, album or video.");
        string json = await backend.ReadAsync(url, cancellation).ConfigureAwait(false);
        var (proposal, _) = Parse(json, url);
        return await WithCover(backend, proposal, Thumbnails(json), cancellation).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives the album the first cover that downloads: YouTube lists sizes it does not always serve (the 1200 px
    /// cover of a YouTube Music album can answer 404), so each one is tried from the largest down.
    /// </summary>
    public static async Task<MusicAlbumProposal> WithCover(IYouTubeBackend backend, MusicAlbumProposal proposal, IEnumerable<string> links,
        CancellationToken cancellation)
    {
        if (proposal.EmbeddedCover is not null)
            return proposal;
        return await FirstImageAsync(backend, links, cancellation).ConfigureAwait(false) is { } image
            ? proposal with { EmbeddedCover = image.Bytes, EmbeddedExtension = image.Extension }
            : proposal;
    }

    public static async Task<(byte[] Bytes, string Extension)?> FirstImageAsync(IYouTubeBackend backend, IEnumerable<string> links, CancellationToken cancellation)
    {
        foreach (string link in links.Distinct(StringComparer.Ordinal).Take(6))
            if (await backend.ImageAsync(link, cancellation).ConfigureAwait(false) is { } bytes && ImageExtension(bytes) is { } extension)
                return (bytes, extension);
        return null;
    }

    /// <summary>Every cover link of an answer, largest first, then the songs' own, then the first video's standard one.</summary>
    public static IReadOnlyList<string> Thumbnails(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var links = new List<string>(AllThumbnails(root));
            if (root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in entries.EnumerateArray().Take(3))
                    links.AddRange(AllThumbnails(entry));
                if (entries.EnumerateArray().Select(entry => Text(entry, "id")).FirstOrDefault(id => id is not null) is { } first)
                    links.Add($"https://i.ytimg.com/vi/{first}/hqdefault.jpg");
            }
            else if (Text(root, "id") is { } id)
                links.Add($"https://i.ytimg.com/vi/{id}/hqdefault.jpg");
            return links.Distinct(StringComparer.Ordinal).ToArray();
        }
        catch (JsonException) { return []; }
    }

    private static IEnumerable<string> AllThumbnails(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return [];
        if (!element.TryGetProperty("thumbnails", out var list) || list.ValueKind != JsonValueKind.Array)
            return Text(element, "thumbnail") is { } single && Https(single) ? [single] : [];
        return list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object && Text(item, "url") is { } link && Https(link))
            .OrderByDescending(item => item.TryGetProperty("width", out var width) && width.TryGetInt32(out int pixels) ? pixels : 0)
            .Select(item => Text(item, "url")!).ToArray();
    }

    /// <summary>The playable location of a song: its file, or a fresh stream link for a streamed song.</summary>
    public async Task<string> LocationAsync(MusicTrack track, CancellationToken cancellation = default)
    {
        if (YouTubeLinks.VideoId(track.Path) is not { } id)
            return track.Path;
        lock (_streams)
        {
            if (_streams.TryGetValue(id, out var cached) && cached.Expires > DateTimeOffset.UtcNow.AddMinutes(5))
                return cached.Url;
        }
        string url = (await backend.ResolveAudioAsync(id, cancellation).ConfigureAwait(false)).Trim();
        lock (_streams)
            _streams[id] = (url, Expiry(url));
        return url;
    }

    /// <summary>Downloads the streamed songs of an album, one after another; returns how many were saved.</summary>
    public async Task<int> DownloadAlbumAsync(long albumId, IProgress<(int Done, int Total, double Current)>? progress = null,
        CancellationToken cancellation = default)
    {
        var album = store.Album(albumId) ?? throw new YouTubeException("The album no longer exists.");
        var pending = store.Tracks(albumId).Where(track => YouTubeLinks.IsStream(track.Path)).ToArray();
        int done = 0;
        foreach (var track in pending)
        {
            int index = done;
            await DownloadAsync(album, track, progress is null ? null : new Progress<double>(value => progress.Report((index, pending.Length, value))),
                cancellation).ConfigureAwait(false);
            done++;
            progress?.Report((done, pending.Length, 0));
        }
        return done;
    }

    /// <summary>
    /// Removes a downloaded song's file and makes it stream again from YouTube (R8). Only files inside the launcher's
    /// download folder are deleted; a song without a known video keeps its file. Returns whether it was undone.
    /// </summary>
    public bool RemoveDownload(long trackId)
    {
        if (store.Track(trackId) is not { } track || YouTubeLinks.IsStream(track.Path) || store.TrackSource(trackId) is not { Length: > 0 } video)
            return false;
        string root = Path.GetFullPath(downloadFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string file = Path.GetFullPath(track.Path);
        if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return false;
        store.SetTrackPath(trackId, YouTubeLinks.TrackPath(video));
        if (File.Exists(file))
            File.Delete(file);
        string? folder = Path.GetDirectoryName(file);
        if (folder is not null && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            Directory.Delete(folder);
        return true;
    }

    public async Task DownloadTrackAsync(long trackId, IProgress<double>? progress = null, CancellationToken cancellation = default)
    {
        var track = store.Track(trackId) ?? throw new YouTubeException("The song no longer exists.");
        var album = store.Album(track.AlbumId) ?? throw new YouTubeException("The album no longer exists.");
        if (YouTubeLinks.IsStream(track.Path))
            await DownloadAsync(album, track, progress, cancellation).ConfigureAwait(false);
    }

    private async Task DownloadAsync(MusicAlbum album, MusicTrack track, IProgress<double>? progress, CancellationToken cancellation)
    {
        string id = YouTubeLinks.VideoId(track.Path) ?? throw new YouTubeException("The song is not on YouTube.");
        await _downloads.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            string folder = Path.Combine(downloadFolder, SafeName(album.Artist.Length > 0 ? $"{album.Artist} - {album.Title}" : album.Title));
            Directory.CreateDirectory(folder);
            string name = (track.Number > 0 ? $"{track.Number:00} " : "") + track.Title;
            string file = await backend.DownloadAsync(id, Path.Combine(folder, SafeName(name)), progress, cancellation).ConfigureAwait(false);
            file = Path.GetFullPath(file.Trim());
            if (!File.Exists(file) || !file.StartsWith(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase))
                throw new YouTubeException("The download did not produce a file.");
            store.SetTrackPath(track.Id, file);
            lock (_streams)
                _streams.Remove(id);
        }
        finally
        {
            _downloads.Release();
        }
    }

    // ---- Parsing --------------------------------------------------------------------------------------------

    /// <summary>Turns yt-dlp's JSON into an album proposal and the link of its best thumbnail.</summary>
    public static (MusicAlbumProposal Proposal, string? Thumbnail) Parse(string json, string url)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(json); }
        catch (JsonException) { throw new YouTubeException("YouTube returned an unreadable answer."); }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new YouTubeException("YouTube returned an unreadable answer.");
            bool playlist = Text(root, "_type") == "playlist";
            var entries = playlist && root.TryGetProperty("entries", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToArray()
                : [root];
            string owner = Artist(root);
            var tracks = new List<MusicTrackProposal>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                string? id = Text(entry, "id");
                string title = Text(entry, "track") ?? Text(entry, "title") ?? "";
                if (id is null || YouTubeLinks.VideoId(YouTubeLinks.TrackPath(id)) is null || !seen.Add(id)
                    || title.Length == 0 || title is "[Deleted video]" or "[Private video]" or "[Unavailable video]")
                    continue;
                string artist = Artist(entry);
                tracks.Add(new MusicTrackProposal(YouTubeLinks.TrackPath(id), Clip(title, 300), Clip(artist.Length > 0 ? artist : owner, 200),
                    1, tracks.Count + 1, Duration(entry)));
            }
            if (tracks.Count == 0)
                throw new YouTubeException("The playlist has no playable videos.");
            string albumTitle = playlist ? Text(root, "title") ?? "" : Text(root, "album") ?? Text(root, "title") ?? "";
            foreach (string prefix in new[] { "Album - ", "Álbum - " })
                if (albumTitle.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    albumTitle = albumTitle[prefix.Length..];
            albumTitle = Clip(albumTitle.Trim().Length > 0 ? albumTitle.Trim() : "YouTube", 300);
            var artists = tracks.Select(track => track.Artist).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string albumArtist = owner.Length > 0 && artists.All(value => value.Equals(owner, StringComparison.OrdinalIgnoreCase)) ? owner
                : artists.Length == 1 ? artists[0] : artists.Length > 1 ? "Various Artists" : owner;
            string year = Text(root, "release_year") ?? ((Text(root, "release_date") ?? Text(root, "upload_date") ?? "") is { Length: >= 4 } date ? date[..4] : "");
            string genre = root.TryGetProperty("genres", out var genres) && genres.ValueKind == JsonValueKind.Array
                ? genres.EnumerateArray().Select(value => value.ValueKind == JsonValueKind.String ? value.GetString() : null).OfType<string>().FirstOrDefault() ?? ""
                : "";
            if (playlist && Text(root, "webpage_url") is { } page && YouTubeLinks.TryNormalize(page, out string canonical))
                url = canonical;
            var proposal = new MusicAlbumProposal(url, albumTitle, Clip(albumArtist, 200), year, Clip(genre, 120),
                MusicKinds.Suggest(albumTitle, genre, "", tracks.Count), tracks, null, null, null, null);
            string? thumbnail = Thumbnail(root) ?? entries.Select(Thumbnail).FirstOrDefault(link => link is not null)
                ?? $"https://i.ytimg.com/vi/{YouTubeLinks.VideoId(tracks[0].Path)}/hqdefault.jpg";
            return (proposal, thumbnail);
        }
    }

    private static string Artist(JsonElement element)
    {
        string value = Text(element, "artist") ?? Text(element, "creator") ?? Text(element, "channel") ?? Text(element, "uploader") ?? "";
        if (value.EndsWith(" - Topic", StringComparison.Ordinal))
            value = value[..^" - Topic".Length];
        return value.Trim();
    }

    private static long Duration(JsonElement element) =>
        element.TryGetProperty("duration", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double seconds)
            && seconds is > 0 and < 86400 ? (long)(seconds * 1000) : 0;

    private static string? Thumbnail(JsonElement element)
    {
        if (!element.TryGetProperty("thumbnails", out var list) || list.ValueKind != JsonValueKind.Array)
            return Text(element, "thumbnail") is { } single && Https(single) ? single : null;
        return list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object && Text(item, "url") is { } link && Https(link))
            .OrderByDescending(item => item.TryGetProperty("width", out var width) && width.TryGetInt32(out int pixels) ? pixels : 0)
            .Select(item => Text(item, "url")).FirstOrDefault();
    }

    private static bool Https(string link) => Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == "https";

    private static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? value.ValueKind switch
    {
        JsonValueKind.String when value.GetString() is { } text && text.Trim().Length > 0 => text.Trim(),
        JsonValueKind.Number => value.GetRawText(),
        _ => null
    } : null;

    private static string Clip(string value, int limit) => value.Length <= limit ? value : value[..limit];

    /// <summary>Stream links carry their own expiry; without one they are trusted for a few hours.</summary>
    public static DateTimeOffset Expiry(string url)
    {
        var match = Regex.Match(url, @"[?&/]expire[=/](\d{9,11})");
        return match.Success && long.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out long seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : DateTimeOffset.UtcNow + DefaultLife;
    }

    public static string SafeName(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (char character in name)
            builder.Append(Path.GetInvalidFileNameChars().Contains(character) || character is '%' ? '_' : character);
        string safe = builder.ToString().Trim().TrimEnd('.');
        if (safe.Length > 120)
            safe = safe[..120].TrimEnd();
        return safe.Length == 0 || safe is "." or ".." ? "_" : safe;
    }

    public static string? ImageExtension(byte[] bytes) => bytes switch
    {
        [0xFF, 0xD8, 0xFF, ..] => ".jpg",
        [0x89, 0x50, 0x4E, 0x47, ..] => ".png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => ".webp",
        _ => null
    };
}

/// <summary>
/// Runs yt-dlp. The launcher keeps its own copy in the data folder, downloaded from the project's releases and checked
/// against the published SHA-256 sums; no ffmpeg is needed because the audio is kept as YouTube serves it.
/// </summary>
public sealed class YtDlpBackend(string executable, HttpClient http, string? deno = null, IReadOnlyDictionary<string, string>? environment = null) : IYouTubeBackend
{
    public const string ReleaseApi = "https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest";
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMinutes(3);

    public string Executable => executable;
    public bool Available => File.Exists(executable);

    public static string ManagedPath(string dataFolder) => Path.Combine(dataFolder, "tools", "yt-dlp.exe");
    /// <summary>Deno lets yt-dlp solve YouTube's JavaScript challenges, so every format stays available. It is optional.</summary>
    public static string DenoPath(string dataFolder) => Path.Combine(dataFolder, "tools", "deno", "deno.exe");
    public bool HasDeno => deno is not null && File.Exists(deno);

    public static IReadOnlyList<string> ListArguments(string url, int limit) =>
        ["--flat-playlist", "--dump-single-json", "--no-warnings", "--ignore-errors", "--playlist-items", $"1:{Math.Clamp(limit, 1, 50)}", "--", url];

    public Task<string> ListAsync(string url, int limit, CancellationToken cancellation) => RunAsync(ListArguments(url, limit), null, cancellation);

    public static IReadOnlyList<string> ReadArguments(string url) =>
        ["--flat-playlist", "--dump-single-json", "--no-warnings", "--ignore-errors", "--", url];

    public static IReadOnlyList<string> ResolveArguments(string videoId) =>
        ["--format", "bestaudio/best", "--get-url", "--no-playlist", "--no-warnings", "--", YouTubeLinks.WatchUrl(videoId)];

    public static IReadOnlyList<string> DownloadArguments(string videoId, string target) =>
        ["--format", "bestaudio/best", "--no-playlist", "--no-warnings", "--no-part", "--force-overwrites", "--newline",
         "--output", target + ".%(ext)s", "--progress-template", "download:PL %(progress.downloaded_bytes)s %(progress.total_bytes,progress.total_bytes_estimate)s",
         "--print", "after_move:filepath", "--no-simulate", "--", YouTubeLinks.WatchUrl(videoId)];

    public Task<string> ReadAsync(string url, CancellationToken cancellation) => RunAsync(ReadArguments(url), null, cancellation);

    /// <summary>
    /// The picture and sound formats, preferring H.264 with AAC (the lightest to decode) and never re-encoding: separate
    /// streams are played or kept as two files instead of being merged, so FFmpeg is not needed.
    /// </summary>
    public static string VideoFormat(int maxHeight) =>
        $"bv[height<={maxHeight}][vcodec^=avc1]+ba[ext=m4a]/bv[height<={maxHeight}]+ba/b[height<={maxHeight}]/b";

    public static IReadOnlyList<string> ResolveVideoArguments(string videoId, int maxHeight) =>
        ["--format", VideoFormat(maxHeight), "--print", "%(height)s", "--print", "urls", "--no-playlist", "--no-warnings", "--", YouTubeLinks.WatchUrl(videoId)];

    public static IReadOnlyList<string> DownloadFormatArguments(string videoId, string format, string output) =>
        ["--format", format, "--no-playlist", "--no-warnings", "--no-part", "--force-overwrites", "--newline",
         "--output", output, "--progress-template", "download:PL %(progress.downloaded_bytes)s %(progress.total_bytes,progress.total_bytes_estimate)s",
         "--print", "after_move:%(acodec)s|%(height)s|%(filepath)s", "--no-simulate", "--", YouTubeLinks.WatchUrl(videoId)];

    public async Task<VideoStreams> ResolveVideoAsync(string videoId, int maxHeight, CancellationToken cancellation)
    {
        string output = await RunAsync(ResolveVideoArguments(videoId, maxHeight), null, cancellation).ConfigureAwait(false);
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var links = lines.Where(line => line.StartsWith("https://", StringComparison.Ordinal)).ToArray();
        int height = lines.Select(line => int.TryParse(line, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0).FirstOrDefault(value => value > 0);
        if (links.Length == 0)
            throw new YouTubeException("YouTube did not offer a video stream.");
        return new VideoStreams(links[0], links.Length > 1 ? links[1] : null, height);
    }

    public async Task<VideoStreams> DownloadVideoAsync(string videoId, string target, int maxHeight, IProgress<double>? progress, CancellationToken cancellation)
    {
        var picture = await DownloadFormatAsync(videoId, $"bv[height<={maxHeight}][vcodec^=avc1]/bv[height<={maxHeight}]/b[height<={maxHeight}]/b",
            target + ".video.%(ext)s", value => progress?.Report(value * 0.85), cancellation).ConfigureAwait(false);
        if (picture.Audio)
        {
            progress?.Report(1);
            return new VideoStreams(picture.File, null, picture.Height);
        }
        var sound = await DownloadFormatAsync(videoId, "ba[ext=m4a]/ba", target + ".audio.%(ext)s",
            value => progress?.Report(0.85 + value * 0.15), cancellation).ConfigureAwait(false);
        return new VideoStreams(picture.File, sound.File, picture.Height);
    }

    private async Task<(string File, bool Audio, int Height)> DownloadFormatAsync(string videoId, string format, string output, Action<double> progress,
        CancellationToken cancellation)
    {
        (string File, bool Audio, int Height)? result = null;
        await RunAsync(DownloadFormatArguments(videoId, format, output), line =>
        {
            if (line.StartsWith("PL ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ');
                if (parts.Length >= 3 && double.TryParse(parts[1], CultureInfo.InvariantCulture, out double done)
                    && double.TryParse(parts[2], CultureInfo.InvariantCulture, out double total) && total > 0)
                    progress(Math.Clamp(done / total, 0, 1));
            }
            else if (line.Split('|', 3) is [var codec, var height, var file] && Path.IsPathFullyQualified(file))
                result = (file, codec is not ("none" or "NA" or ""), int.TryParse(height, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0);
        }, cancellation, TimeSpan.FromHours(2)).ConfigureAwait(false);
        return result ?? throw new YouTubeException("The download did not produce a file.");
    }

    public async Task<string> ResolveAudioAsync(string videoId, CancellationToken cancellation)
    {
        string output = await RunAsync(ResolveArguments(videoId), null, cancellation).ConfigureAwait(false);
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.StartsWith("https://", StringComparison.Ordinal))
            ?? throw new YouTubeException("YouTube did not offer an audio stream.");
    }

    public async Task<string> DownloadAsync(string videoId, string target, IProgress<double>? progress, CancellationToken cancellation)
    {
        string? file = null;
        await RunAsync(DownloadArguments(videoId, target), line =>
        {
            if (line.StartsWith("PL ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ');
                if (parts.Length >= 3 && double.TryParse(parts[1], CultureInfo.InvariantCulture, out double done)
                    && double.TryParse(parts[2], CultureInfo.InvariantCulture, out double total) && total > 0)
                    progress?.Report(Math.Clamp(done / total, 0, 1));
            }
            else if (line.Length > 0 && Path.IsPathFullyQualified(line))
                file = line;
        }, cancellation, TimeSpan.FromHours(1)).ConfigureAwait(false);
        return file ?? throw new YouTubeException("The download did not produce a file.");
    }

    public async Task<byte[]?> ImageAsync(string url, CancellationToken cancellation)
    {
        try
        {
            using var response = await http.GetAsync(url, cancellation).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 20_000_000)
                return null;
            return await response.Content.ReadAsByteArrayAsync(cancellation).ConfigureAwait(false);
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) when (!cancellation.IsCancellationRequested) { return null; }
    }

    /// <summary>The audio-only formats YouTube offers for a video, and the one yt-dlp picks as the best.</summary>
    public async Task<(string Chosen, IReadOnlyList<(string Id, string Extension, double Bitrate, long Size)> Formats)> AudioFormatsAsync(string videoId,
        CancellationToken cancellation = default)
    {
        string json = await RunAsync(["--dump-single-json", "--format", "bestaudio/best", "--no-playlist", "--no-warnings", "--", YouTubeLinks.WatchUrl(videoId)],
            null, cancellation).ConfigureAwait(false);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        string chosen = root.TryGetProperty("format_id", out var id) ? id.GetString() ?? "" : "";
        var formats = new List<(string, string, double, long)>();
        foreach (var format in root.GetProperty("formats").EnumerateArray())
        {
            string Text(string name) => format.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
            double Number(string name) => format.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
            if (Text("vcodec") != "none" || Text("acodec") is "" or "none")
                continue;
            formats.Add((Text("format_id"), Text("ext"), Number("abr"), (long)Math.Max(Number("filesize"), Number("filesize_approx"))));
        }
        return (chosen, formats);
    }

    public async Task<string> VersionAsync(CancellationToken cancellation = default) =>
        (await RunAsync(["--version"], null, cancellation).ConfigureAwait(false)).Trim();

    private async Task<string> RunAsync(IReadOnlyList<string> arguments, Action<string>? line, CancellationToken cancellation, TimeSpan? timeout = null)
    {
        if (!Available)
            throw new YouTubeException("yt-dlp is not installed.");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        start.Environment["PYTHONUTF8"] = "1";
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
            start.Environment[name] = value;
        if (HasDeno)
        {
            start.ArgumentList.Add("--js-runtimes");
            start.ArgumentList.Add("deno:" + deno);
        }
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new YouTubeException("yt-dlp could not be started.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(timeout ?? ReadTimeout);
        var output = new StringBuilder();
        var error = new StringBuilder();
        var reading = Task.Run(async () =>
        {
            while (await process.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } text)
            {
                if (line is null)
                    output.AppendLine(text);
                else
                    line(text.Trim());
            }
        });
        var errors = Task.Run(async () =>
        {
            while (await process.StandardError.ReadLineAsync().ConfigureAwait(false) is { } text)
                if (error.Length < 4000)
                    error.AppendLine(text);
        });
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            await Task.WhenAll(reading, errors).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }
        // With --ignore-errors a list with some unavailable videos still exits with an error but returns its JSON;
        // without JSON (no connection, private or removed list) yt-dlp's own error is reported.
        string text = output.ToString().TrimStart();
        bool empty = process.ExitCode != 0 && text.StartsWith('{') && !HasEntries(text);
        if (process.ExitCode != 0 && (line is not null || !text.StartsWith('{') || empty))
            throw new YouTubeException(Summary(error.ToString()));
        return output.ToString();
    }

    /// <summary>True for a video, or for a list with at least one readable entry (failed entries come as null).</summary>
    private static bool HasEntries(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return !document.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array
                || entries.EnumerateArray().Any(entry => entry.ValueKind == JsonValueKind.Object);
        }
        catch (JsonException) { return false; }
    }

    /// <summary>The first error line of yt-dlp, which says what went wrong (private video, region, network…).</summary>
    private static string Summary(string errors)
    {
        string? first = errors.Split('\n', StringSplitOptions.TrimEntries).FirstOrDefault(text => text.StartsWith("ERROR:", StringComparison.Ordinal));
        first ??= errors.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return first is null ? "yt-dlp failed." : first.Length > 300 ? first[..300] : first;
    }

    /// <summary>
    /// Installs or updates the launcher's yt-dlp from the latest release: the executable is accepted only when its
    /// SHA-256 matches the release's published sums, then replaces the previous copy. Returns the release tag.
    /// </summary>
    public static async Task<string> InstallAsync(HttpClient http, string target, CancellationToken cancellation = default)
    {
        using var release = JsonDocument.Parse(await http.GetStringAsync(ReleaseApi, cancellation).ConfigureAwait(false));
        string tag = release.RootElement.GetProperty("tag_name").GetString() ?? throw new YouTubeException("The release has no version.");
        string? Asset(string name) => release.RootElement.GetProperty("assets").EnumerateArray()
            .Where(asset => asset.GetProperty("name").GetString() == name).Select(asset => asset.GetProperty("browser_download_url").GetString()).FirstOrDefault();
        string executableUrl = Asset("yt-dlp.exe") ?? throw new YouTubeException("The release has no Windows executable.");
        string sumsUrl = Asset("SHA2-256SUMS") ?? throw new YouTubeException("The release has no checksums.");
        foreach (string link in new[] { executableUrl, sumsUrl })
            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "github.com")
                throw new YouTubeException("The release links are not from GitHub.");
        string sums = await http.GetStringAsync(sumsUrl, cancellation).ConfigureAwait(false);
        string expected = ExpectedSum(sums, "yt-dlp.exe") ?? throw new YouTubeException("The checksums do not list yt-dlp.exe.");
        byte[] bytes = await http.GetByteArrayAsync(executableUrl, cancellation).ConfigureAwait(false);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new YouTubeException("The downloaded yt-dlp does not match its published checksum.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string part = target + ".part";
        await File.WriteAllBytesAsync(part, bytes, cancellation).ConfigureAwait(false);
        File.Move(part, target, overwrite: true);
        return tag;
    }

    /// <summary>Installs or updates Deno from its latest release, checked against the published SHA-256; returns the tag.</summary>
    public static async Task<string> InstallDenoAsync(HttpClient http, string target, CancellationToken cancellation = default)
    {
        const string asset = "deno-x86_64-pc-windows-msvc.zip";
        using var release = JsonDocument.Parse(await http.GetStringAsync("https://api.github.com/repos/denoland/deno/releases/latest", cancellation).ConfigureAwait(false));
        string tag = release.RootElement.GetProperty("tag_name").GetString() ?? throw new YouTubeException("The release has no version.");
        string? Asset(string name) => release.RootElement.GetProperty("assets").EnumerateArray()
            .Where(item => item.GetProperty("name").GetString() == name).Select(item => item.GetProperty("browser_download_url").GetString()).FirstOrDefault();
        string zipUrl = Asset(asset) ?? throw new YouTubeException("The release has no Windows build.");
        string sumUrl = Asset(asset + ".sha256sum") ?? throw new YouTubeException("The release has no checksum.");
        foreach (string link in new[] { zipUrl, sumUrl })
            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "github.com")
                throw new YouTubeException("The release links are not from GitHub.");
        string expected = FirstSum(await http.GetStringAsync(sumUrl, cancellation).ConfigureAwait(false)) ?? throw new YouTubeException("The checksum is unreadable.");
        byte[] bytes = await http.GetByteArrayAsync(zipUrl, cancellation).ConfigureAwait(false);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new YouTubeException("The downloaded Deno does not match its published checksum.");
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(bytes));
        var entry = archive.GetEntry("deno.exe") ?? throw new YouTubeException("The archive has no deno.exe.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string part = target + ".part";
        using (var output = File.Create(part))
        using (var input = entry.Open())
            await input.CopyToAsync(output, cancellation).ConfigureAwait(false);
        File.Move(part, target, overwrite: true);
        return tag;
    }

    /// <summary>The first SHA-256 in a checksum file, in the sha256sum or the PowerShell Get-FileHash layout.</summary>
    public static string? FirstSum(string text) => Regex.Match(text, @"\b[0-9A-Fa-f]{64}\b") is { Success: true } match ? match.Value : null;

    public static string? ExpectedSum(string sums, string name) => sums.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Split(' ', 2, StringSplitOptions.TrimEntries))
        .Where(parts => parts.Length == 2 && parts[1].TrimStart('*') == name && parts[0].Length == 64)
        .Select(parts => parts[0]).FirstOrDefault();
}
