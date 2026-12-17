using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>A game's focus music taken from YouTube: the song, its title and the album or list it was chosen from.</summary>
public sealed record GameThemeStream(long GameId, string VideoId, string Title, string Source, string AlbumTitle);

/// <summary>
/// The music a game plays while it is focused, when it comes from YouTube without being downloaded
/// (instrucción del usuario, 2026-12-17). A downloaded song is an ordinary music resource of the game instead; the
/// resource wins when both exist. Removing the game removes its link.
/// </summary>
public sealed class GameThemeStore
{
    public const int TitleLimit = 300;
    private readonly LauncherDatabase _database;

    internal GameThemeStore(LauncherDatabase database) => _database = database;

    public GameThemeStream? Get(long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT video_id, title, source, album FROM game_theme_streams WHERE game_id=$game;", connection);
        command.Parameters.AddWithValue("$game", gameId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new GameThemeStream(gameId, reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)) : null;
    }

    public void Set(long gameId, string videoId, string title, string source, string album)
    {
        if (!YouTubeLinks.IsVideoId(videoId))
            throw new ArgumentException("Not a YouTube video.", nameof(videoId));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO game_theme_streams(game_id, video_id, title, source, album, added) VALUES($game, $video, $title, $source, $album, $added)
            ON CONFLICT(game_id) DO UPDATE SET video_id=excluded.video_id, title=excluded.title, source=excluded.source, album=excluded.album, added=excluded.added;
            """, connection);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$video", videoId);
        command.Parameters.AddWithValue("$title", Clip(title));
        command.Parameters.AddWithValue("$source", source.Length <= 1000 ? source : "");
        command.Parameters.AddWithValue("$album", Clip(album));
        command.Parameters.AddWithValue("$added", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        command.ExecuteNonQuery();
    }

    public void Clear(long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM game_theme_streams WHERE game_id=$game;", connection);
        command.Parameters.AddWithValue("$game", gameId);
        command.ExecuteNonQuery();
    }

    private static string Clip(string text) => text.Trim().Length <= TitleLimit ? text.Trim() : text.Trim()[..TitleLimit];

    /// <summary>
    /// The song of a soundtrack that best fits a game's focus: the main or title theme, the menu or the opening; with
    /// none of those, the first song that is not an intro jingle or a very short sound.
    /// </summary>
    public static int Pick(IReadOnlyList<MusicTrackProposal> tracks)
    {
        if (tracks.Count == 0)
            return -1;
        string[][] wanted =
        [
            ["main theme", "メインテーマ"], ["title theme"], ["theme of"], ["title screen"], ["title"], ["main menu"], ["menu"], ["opening"], ["theme"], ["prologue"]
        ];
        for (int level = 0; level < wanted.Length; level++)
        {
            int found = Enumerable.Range(0, tracks.Count).FirstOrDefault(index => Usable(tracks[index]) && !Closing(tracks[index])
                && wanted[level].Any(word => $" {SoundtrackQueries.Normalize(tracks[index].Title)} ".Contains($" {word} ", StringComparison.Ordinal)), -1);
            if (found >= 0)
                return found;
        }
        int first = Enumerable.Range(0, tracks.Count).FirstOrDefault(index => Usable(tracks[index]) && !Closing(tracks[index]), -1);
        return first >= 0 ? first : 0;

        // The credits are the end of the game, not its welcome: «End Title», «Ending», «Staff Roll».
        static bool Closing(MusicTrackProposal track) => $" {SoundtrackQueries.Normalize(track.Title)} " is var text
            && new[] { " end ", " ending ", " credits ", " staff roll ", " epilogue ", " finale " }.Any(word => text.Contains(word, StringComparison.Ordinal));

        // A jingle of a few seconds is not focus music; an unknown length is accepted.
        static bool Usable(MusicTrackProposal track) => track.DurationMs is 0 or >= 45_000;
    }
}
