using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>What a video is about. Gameplay is never one of them: it is excluded, also from automatic searches.</summary>
public enum VideoKind
{
    Trailer = 0,
    Advertisement = 1,
    Interview = 2,
    Documentary = 3,
    DevDiary = 4,
    Other = 5
}

/// <summary>
/// One of a game's videos. <see cref="Source"/> is <c>youtube:&lt;id&gt;</c> for a YouTube video, which streams until it is
/// downloaded, or the path of a local file, which the launcher only refers to. A downloaded YouTube video keeps its
/// picture and its sound as YouTube serves them, in two files when YouTube sends them apart (nothing is re-encoded).
/// </summary>
public sealed record GameVideo(long Id, long GameId, string Title, VideoKind Kind, string Source, string Channel, long DurationMs,
    string? VideoFile, string? AudioFile, byte[]? Thumbnail, long Added)
{
    public bool IsYouTube => YouTubeLinks.IsStream(Source);
    public string? YouTubeId => IsYouTube ? YouTubeLinks.VideoId(Source) : null;
    /// <summary>A YouTube video with its offline copy on disk.</summary>
    public bool Downloaded => VideoFile is not null && File.Exists(VideoFile) && (AudioFile is null || File.Exists(AudioFile));
    /// <summary>True when it plays without a connection: a local file, or a downloaded YouTube video.</summary>
    public bool Offline => IsYouTube ? Downloaded : File.Exists(Source);
}

/// <summary>A game's videos, shared by every interface. Removing one never touches files the launcher did not download.</summary>
public sealed class GameVideoStore
{
    public static readonly string[] Extensions = [".mp4", ".m4v", ".mkv", ".webm", ".avi", ".mov", ".wmv", ".mpg", ".mpeg", ".ts", ".flv", ".ogv"];
    public const int TitleLimit = 200;
    private readonly LauncherDatabase _database;

    internal GameVideoStore(LauncherDatabase database) => _database = database;

    /// <summary>Adds a video to a game, or returns the one it already has from the same source (no duplicates).</summary>
    public long Add(long gameId, string title, VideoKind kind, string source, string channel = "", long durationMs = 0, byte[]? thumbnail = null)
    {
        if (source.Trim().Length == 0 || source.Length > 1000)
            throw new ArgumentException("A video needs a source.", nameof(source));
        string clean = Clip(title.Trim().Length > 0 ? title.Trim() : source, TitleLimit);
        using var connection = _database.Open();
        using (var existing = new SqliteCommand("SELECT id FROM game_videos WHERE game_id=$game AND source=$source;", connection))
        {
            existing.Parameters.AddWithValue("$game", gameId);
            existing.Parameters.AddWithValue("$source", source);
            if (existing.ExecuteScalar() is long found)
                return found;
        }
        // A YouTube video another game already downloaded shares its files.
        var (video, audio) = SharedDownload(connection, source);
        using var command = new SqliteCommand("""
            INSERT INTO game_videos(game_id, title, kind, source, channel, duration_ms, video_file, audio_file, thumbnail, added)
            VALUES($game, $title, $kind, $source, $channel, $duration, $video, $audio, $thumbnail, $added);
            SELECT last_insert_rowid();
            """, connection);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$title", clean);
        command.Parameters.AddWithValue("$kind", (int)kind);
        command.Parameters.AddWithValue("$source", source);
        command.Parameters.AddWithValue("$channel", Clip(channel.Trim(), 200));
        command.Parameters.AddWithValue("$duration", Math.Max(0, durationMs));
        command.Parameters.AddWithValue("$video", (object?)video ?? DBNull.Value);
        command.Parameters.AddWithValue("$audio", (object?)audio ?? DBNull.Value);
        command.Parameters.AddWithValue("$thumbnail", thumbnail is { Length: > 0 and <= 4_000_000 } ? thumbnail : DBNull.Value);
        command.Parameters.AddWithValue("$added", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return (long)command.ExecuteScalar()!;
    }

    /// <summary>Adds a local video file by reference; its name becomes the title.</summary>
    public long AddLocal(long gameId, string path, VideoKind? kind = null)
    {
        string full = Path.GetFullPath(path);
        if (!File.Exists(full))
            throw new FileNotFoundException("The video file does not exist.", full);
        if (!Extensions.Contains(Path.GetExtension(full).ToLowerInvariant()))
            throw new ArgumentException("That file is not a video the launcher plays.", nameof(path));
        string title = Path.GetFileNameWithoutExtension(full).Replace('_', ' ').Trim();
        return Add(gameId, title, kind ?? VideoClassifier.Kind(title), full);
    }

    public GameVideo? Get(long id) => Read("WHERE id=$id", ("$id", id)).FirstOrDefault();

    public IReadOnlyList<GameVideo> List(long gameId) => Read("WHERE game_id=$game ORDER BY kind, added, id", ("$game", gameId));

    /// <summary>Every video of every game, the most recently added first (the Shelf television's list).</summary>
    public IReadOnlyList<GameVideo> All() => Read("ORDER BY added DESC, id DESC");

    /// <summary>The games that have videos, with how many, for the XMB video category.</summary>
    public IReadOnlyDictionary<long, int> Counts()
    {
        var counts = new Dictionary<long, int>();
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, COUNT(*) FROM game_videos GROUP BY game_id;", connection);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            counts[reader.GetInt64(0)] = reader.GetInt32(1);
        return counts;
    }

    public void SetKind(long id, VideoKind kind) => Execute("UPDATE game_videos SET kind=$kind WHERE id=$id;", ("$kind", (int)kind), ("$id", id));

    public void Rename(long id, string title)
    {
        if (title.Trim().Length == 0)
            return;
        Execute("UPDATE game_videos SET title=$title WHERE id=$id;", ("$title", Clip(title.Trim(), TitleLimit)), ("$id", id));
    }

    /// <summary>Records the offline copy of a YouTube video, for every game that has it.</summary>
    public void SetDownload(string source, string videoFile, string? audioFile) =>
        Execute("UPDATE game_videos SET video_file=$video, audio_file=$audio WHERE source=$source;",
            ("$video", videoFile), ("$audio", (object?)audioFile ?? DBNull.Value), ("$source", source));

    /// <summary>
    /// Forgets the offline copy of a YouTube video for every game; returns the files to delete (the video streams again).
    /// </summary>
    public IReadOnlyList<string> RemoveDownload(string source)
    {
        var files = Read("WHERE source=$source", ("$source", source)).Take(1)
            .SelectMany(video => new[] { video.VideoFile, video.AudioFile }).OfType<string>().ToArray();
        Execute("UPDATE game_videos SET video_file=NULL, audio_file=NULL WHERE source=$source;", ("$source", source));
        return files;
    }

    /// <summary>
    /// Removes a video from its game. Returns the downloaded files no other game still uses, for the caller to delete;
    /// a local file is never returned, since the launcher only refers to it.
    /// </summary>
    public IReadOnlyList<string> Remove(long id)
    {
        if (Get(id) is not { } video)
            return [];
        Execute("DELETE FROM game_videos WHERE id=$id;", ("$id", id));
        if (!video.IsYouTube || Read("WHERE source=$source", ("$source", video.Source)).Count > 0)
            return [];
        return new[] { video.VideoFile, video.AudioFile }.OfType<string>().ToArray();
    }

    private static (string? Video, string? Audio) SharedDownload(SqliteConnection connection, string source)
    {
        using var command = new SqliteCommand("SELECT video_file, audio_file FROM game_videos WHERE source=$source AND video_file IS NOT NULL LIMIT 1;", connection);
        command.Parameters.AddWithValue("$source", source);
        using var reader = command.ExecuteReader();
        return reader.Read() ? (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1)) : (null, null);
    }

    private IReadOnlyList<GameVideo> Read(string where, params (string Name, object Value)[] parameters)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(
            $"SELECT id, game_id, title, kind, source, channel, duration_ms, video_file, audio_file, thumbnail, added FROM game_videos {where};", connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        using var reader = command.ExecuteReader();
        var videos = new List<GameVideo>();
        while (reader.Read())
            videos.Add(new GameVideo(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
                Enum.IsDefined(typeof(VideoKind), reader.GetInt32(3)) ? (VideoKind)reader.GetInt32(3) : VideoKind.Other,
                reader.GetString(4), reader.GetString(5), reader.GetInt64(6), reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8), reader.IsDBNull(9) ? null : (byte[])reader[9], reader.GetInt64(10)));
        return videos;
    }

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }

    private static string Clip(string text, int limit) => text.Length <= limit ? text : text[..limit];
}

/// <summary>Sorts video titles into kinds and recognises gameplay, which the launcher leaves out.</summary>
public static class VideoClassifier
{
    private static readonly (VideoKind Kind, string[] Words)[] KindWords =
    [
        (VideoKind.DevDiary, ["developer diary", "dev diary", "diario de desarrollo", "diario del desarrollador", "behind the scenes", "making of",
            "detras de las camaras", "developer commentary", "dev commentary", "devlog", "the making"]),
        (VideoKind.Interview, ["interview", "entrevista", "q&a", "in conversation", "talks about", "habla de"]),
        (VideoKind.Documentary, ["documentary", "documental", "the story of", "la historia de", "retrospective", "retrospectiva", "history of"]),
        (VideoKind.Advertisement, ["commercial", "tv spot", "tv ad", "anuncio", "spot de tv", "spot tv", "advert", "comercial", "commercials"]),
        (VideoKind.Trailer, ["trailer", "trailers", "trailer oficial", "teaser", "reveal", "announcement", "launch", "tráiler", "avance", "presentacion"])
    ];

    private static readonly string[] GameplayWords =
    [
        "gameplay", "walkthrough", "let's play", "lets play", "let s play", "playthrough", "longplay", "long play", "no commentary",
        "sin comentarios", "speedrun", "speed run", "guia", "guide", "full game", "juego completo", "all bosses", "todos los jefes",
        "boss fight", "100%", "partida", "jugando", "en directo", "livestream", "live stream", "stream", "reaccion", "reaction",
        "first look gameplay", "primeros minutos", "first minutes", "first hour", "primera hora", "tutorial",
        "tips", "trucos", "mods", "modded", "glitch", "funny moments", "momentos graciosos"
    ];

    private static readonly Regex Episode = new(@"\b(part|parte|episode|episodio|ep|cap|capitulo|chapter)\s*\.?\s*\d+\b|#\d+\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static VideoKind Kind(string title)
    {
        string text = " " + SoundtrackQueries.Normalize(title.Replace("&", " & ")) + " ";
        foreach (var (kind, words) in KindWords)
            if (words.Any(word => text.Contains(" " + SoundtrackQueries.Normalize(word) + " ", StringComparison.Ordinal)))
                return kind;
        return VideoKind.Other;
    }

    /// <summary>
    /// True for gameplay and other footage of someone playing (walkthroughs, let's plays, streams, guides, reviews). A
    /// trailer with "gameplay trailer" in its name is a trailer, not gameplay.
    /// </summary>
    public static bool IsGameplay(string title, long durationMs = 0)
    {
        string text = " " + SoundtrackQueries.Normalize(title) + " ";
        bool trailer = Kind(title) is VideoKind.Trailer or VideoKind.Advertisement;
        if (trailer && !text.Contains(" walkthrough ", StringComparison.Ordinal) && !text.Contains(" longplay ", StringComparison.Ordinal)
            && !text.Contains(" full game ", StringComparison.Ordinal) && durationMs is 0 or < 15 * 60_000)
            return false;
        if (GameplayWords.Any(word => text.Contains(" " + SoundtrackQueries.Normalize(word) + " ", StringComparison.Ordinal)
            || (word == "100%" && title.Contains("100%", StringComparison.Ordinal))))
            return true;
        if (Episode.IsMatch(title))
            return true;
        // An hour or more without being a documentary or an interview is a playthrough.
        return durationMs >= 60 * 60_000 && Kind(title) is not (VideoKind.Documentary or VideoKind.Interview);
    }
}

/// <summary>A video a search found, before it is added to a game.</summary>
public sealed record VideoCandidate(string Id, string Title, string Channel, long? DurationMs, string? Thumbnail, VideoKind Kind, string Query)
{
    public string Source => YouTubeLinks.TrackPath(Id);
    public string Url => YouTubeLinks.WatchUrl(Id);
}

public sealed record VideoSearchResult(IReadOnlyList<VideoCandidate> Candidates, int ExcludedGameplay);

public static class VideoQueries
{
    /// <summary>
    /// The searches for a game's videos, in the program's language first: trailers, then announcements, interviews,
    /// documentaries and developer diaries. None asks for gameplay.
    /// </summary>
    public static IReadOnlyList<string> For(GameEntry game, GameDetails details, LauncherLanguage language)
    {
        var queries = new List<string>();
        void Add(string query)
        {
            query = Regex.Replace(query, @"\s+", " ").Trim();
            if (query.Length > 0 && !queries.Contains(query, StringComparer.OrdinalIgnoreCase))
                queries.Add(query);
        }
        string title = game.Title.Trim();
        // Without the edition, and without a bracketed note such as "(DS Edition)" or "[PAL]".
        string baseTitle = Regex.Replace(SoundtrackQueries.WithoutEdition(title), @"\s*[\(\[][^\)\]]*[\)\]]\s*$", "").Trim();
        if (baseTitle.Length == 0)
            baseTitle = title;
        if (language == LauncherLanguage.Spanish)
        {
            Add($"{title} tráiler oficial español");
            Add($"{title} tráiler");
        }
        Add($"{title} official trailer");
        if (!baseTitle.Equals(title, StringComparison.OrdinalIgnoreCase))
            Add($"{baseTitle} trailer");
        if (details.OriginalTitle.Trim().Length > 0 && !details.OriginalTitle.Trim().Equals(title, StringComparison.OrdinalIgnoreCase))
            Add($"{details.OriginalTitle.Trim()} {(HasCjk(details.OriginalTitle) ? "PV" : "trailer")}");
        Add(language == LauncherLanguage.Spanish ? $"{title} anuncio comercial" : $"{title} TV commercial");
        Add(language == LauncherLanguage.Spanish ? $"{title} entrevista desarrolladores" : $"{title} developer interview");
        Add($"{baseTitle} documentary");
        Add($"{baseTitle} developer diary");
        return queries;
    }

    private static bool HasCjk(string text) => text.Any(c => c is >= '぀' and <= 'ヿ' or >= '一' and <= '鿿' or >= '가' and <= '힯');
}

/// <summary>Finds a game's videos on YouTube with yt-dlp, without an API key, leaving gameplay out.</summary>
public sealed class VideoSearch(IYouTubeBackend backend)
{
    public static string SearchUrl(string query, int limit) => $"ytsearch{Math.Clamp(limit, 1, 50)}:{query}";

    public async Task<VideoSearchResult> SearchAsync(string query, LauncherLanguage language, int limit = 20,
        CancellationToken cancellation = default)
    {
        if (query.Trim().Length == 0)
            throw new ArgumentException("A search needs words.", nameof(query));
        string json = await backend.ListAsync(SearchUrl(query.Trim(), limit), limit, cancellation).ConfigureAwait(false);
        return Parse(json, query.Trim(), language);
    }

    public static VideoSearchResult Parse(string json, string query, LauncherLanguage language)
    {
        var found = new List<VideoCandidate>();
        int excluded = 0;
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            return new VideoSearchResult([], 0);
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object || Text(entry, "id") is not { } id || !Regex.IsMatch(id, "^[A-Za-z0-9_-]{11}$"))
                continue;
            string title = Text(entry, "title") ?? id;
            long? duration = entry.TryGetProperty("duration", out var seconds) && seconds.ValueKind == JsonValueKind.Number
                && seconds.TryGetDouble(out double value) && value > 0 ? (long)(value * 1000) : null;
            // Live broadcasts and shorts are not trailers.
            if (Text(entry, "live_status") is "is_live" or "is_upcoming" || (Text(entry, "url") ?? "").Contains("/shorts/", StringComparison.Ordinal))
                continue;
            if (VideoClassifier.IsGameplay(title, duration ?? 0))
            {
                excluded++;
                continue;
            }
            string channel = Text(entry, "channel") ?? Text(entry, "uploader") ?? "";
            string? thumbnail = $"https://i.ytimg.com/vi/{id}/hqdefault.jpg";
            found.Add(new VideoCandidate(id, title, channel, duration, thumbnail, VideoClassifier.Kind(title), query));
        }
        // Videos in the program's language first, keeping YouTube's order otherwise.
        var ordered = found.Select((candidate, index) => (candidate, index))
            .OrderByDescending(item => InLanguage(item.candidate.Title, language))
            .ThenBy(item => item.index).Select(item => item.candidate).ToArray();
        return new VideoSearchResult(ordered, excluded);
    }

    /// <summary>Merges several searches, dropping repeats, in the order the searches were made.</summary>
    public static VideoSearchResult Merge(IEnumerable<VideoSearchResult> results)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var merged = new List<VideoCandidate>();
        int excluded = 0;
        foreach (var result in results)
        {
            excluded += result.ExcludedGameplay;
            merged.AddRange(result.Candidates.Where(candidate => seen.Add(candidate.Id)));
        }
        return new VideoSearchResult(merged, excluded);
    }

    public static bool InLanguage(string title, LauncherLanguage language)
    {
        string text = " " + SoundtrackQueries.Normalize(title) + " ";
        return language == LauncherLanguage.Spanish
            ? new[] { "espanol", "castellano", "latino", "subtitulado", "doblado", "trailer oficial", "anuncio", "avance" }
                .Any(word => text.Contains(" " + word + " ", StringComparison.Ordinal))
            : new[] { "official trailer", "english", "launch trailer" }.Any(word => text.Contains(" " + word + " ", StringComparison.Ordinal));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.Trim().Length > 0
            ? text.Trim() : null;
}

/// <summary>Automatic video quality: the tallest picture the measured connection carries smoothly.</summary>
public static class VideoQuality
{
    public static readonly int[] Heights = [360, 480, 720, 1080];
    /// <summary>The height used before any measurement.</summary>
    public const int Default = 720;

    /// <summary>
    /// The height for a measured download speed, keeping a margin over YouTube's usual bitrates for H.264 plus audio
    /// (about 1, 1.5, 3 and 5.5 Mbit/s for 360p, 480p, 720p and 1080p).
    /// </summary>
    public static int ForBandwidth(double bitsPerSecond) => bitsPerSecond switch
    {
        <= 0 => Default,
        >= 9_000_000 => 1080,
        >= 5_000_000 => 720,
        >= 2_500_000 => 480,
        _ => 360
    };

    /// <summary>The height to ask for: a fixed choice, or the automatic one from the last measured speed.</summary>
    public static int Choose(int preferred, double measuredBitsPerSecond) =>
        Heights.Contains(preferred) ? preferred : ForBandwidth(measuredBitsPerSecond);

    public static string Describe(int height) => height.ToString(CultureInfo.InvariantCulture) + "p";
}

/// <summary>
/// The Shelf television's model (R11). The widescreen CRT is the default; Modern is a thin OLED panel. The numbers are
/// stored, so they never change.
/// </summary>
public enum TelevisionStyle
{
    Modern = 0,
    Lcd = 1,
    Crt = 2,
    Wood = 3,
    CrtWide = 4
}

public static class TelevisionStyles
{
    /// <summary>The models in the order the user sees them, the default first.</summary>
    public static IReadOnlyList<TelevisionStyle> Ordered { get; } =
        [TelevisionStyle.CrtWide, TelevisionStyle.Crt, TelevisionStyle.Wood, TelevisionStyle.Lcd, TelevisionStyle.Modern];

    /// <summary>A tube television: it switches on from a line and off into a dot, and takes the CRT effects.</summary>
    public static bool IsTube(this TelevisionStyle style) => style is TelevisionStyle.CrtWide or TelevisionStyle.Crt or TelevisionStyle.Wood;
}

/// <summary>How the picture fills the television: as recorded, stretched to 16:9 or boxed in 4:3.</summary>
public enum TelevisionAspect
{
    Fit = 0,
    Wide = 1,
    Classic = 2
}

/// <summary>Per profile video settings: quality, where videos open and the Shelf television.</summary>
public sealed record VideoPreferences
{
    /// <summary>0 chooses the quality from the connection; otherwise a fixed height of <see cref="VideoQuality.Heights"/>.</summary>
    public int Quality { get; init; }
    /// <summary>The last download speed measured while streaming, in bits per second (0 before the first video).</summary>
    public double MeasuredBitsPerSecond { get; init; }
    public int Volume { get; init; } = 90;
    /// <summary>The Grid opens videos in a window over the interface, or full screen.</summary>
    public bool GridFullScreen { get; init; }
    /// <summary>The XMB plays videos inside its layout, or full screen.</summary>
    public bool XmbFullScreen { get; init; }
    public TelevisionStyle Television { get; init; } = TelevisionStyle.CrtWide;
    /// <summary>CRT effects (R11): the curved glass, the scanlines, the phosphor mask and the darker corners.</summary>
    public bool Curvature { get; init; } = true;
    public bool Scanlines { get; init; }
    public bool Phosphor { get; init; }
    public bool Vignette { get; init; } = true;
    /// <summary>Effects of the modern panels (R11): a sharper picture and the reflection on the glass.</summary>
    public bool Sharpness { get; init; }
    public bool Reflection { get; init; } = true;
    /// <summary>The low wooden unit under the television (R11), with its colour, material and own texture.</summary>
    public ShelfSurface Stand { get; init; } = new("5c3d24", ShelfMaterial.Wood);
    public TelevisionAspect Aspect { get; init; } = TelevisionAspect.Fit;
    /// <summary>The television switches on and off with a short animation.</summary>
    public bool PowerAnimation { get; init; } = true;

    public static VideoPreferences Default { get; } = new();

    public VideoPreferences Validated() => this with
    {
        Quality = VideoQuality.Heights.Contains(Quality) ? Quality : 0,
        MeasuredBitsPerSecond = double.IsFinite(MeasuredBitsPerSecond) ? Math.Clamp(MeasuredBitsPerSecond, 0, 10_000_000_000) : 0,
        Volume = Math.Clamp(Volume, 0, 100),
        Television = Enum.IsDefined(Television) ? Television : TelevisionStyle.CrtWide,
        Aspect = Enum.IsDefined(Aspect) ? Aspect : TelevisionAspect.Fit,
        Stand = ValidStand(Stand)
    };

    private static ShelfSurface ValidStand(ShelfSurface? stand)
    {
        string color = stand?.Color?.Trim().TrimStart('#').ToLowerInvariant() ?? "";
        if (stand is null || color.Length != 6 || !color.All(Uri.IsHexDigit) || !Enum.IsDefined(stand.Material) || stand.Texture is { Length: 0 or > 200 })
            return Default.Stand;
        return stand with { Color = color };
    }

    /// <summary>The height to ask YouTube for.</summary>
    public int Height => VideoQuality.Choose(Quality, MeasuredBitsPerSecond);
}

public static class VideoPreferenceStore
{
    public static VideoPreferences GetVideoPreferences(this LauncherDatabase database, long profileId)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT settings FROM video_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return VideoPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<VideoPreferences>(json) ?? VideoPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return VideoPreferences.Default;
        }
    }

    public static void SaveVideoPreferences(this LauncherDatabase database, long profileId, VideoPreferences preferences)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO video_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(preferences.Validated()));
        command.ExecuteNonQuery();
    }
}
