using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// What an album is. The first five are soundtracks of other media; the rest are conventional releases. Soundtracks
/// and albums stay apart in every view and statistic; changing the kind moves the album and its statistics.
/// </summary>
public enum MusicKind { Game, Movie, Series, Anime, OtherMedia, Album, Single, Ep, Compilation, Concert }

public enum MusicSection { Soundtracks, Albums }

public enum MusicArt { Cover, Back, Vinyl, Cd }

/// <summary>Where an album image came from: the user's choice (manual) or the automatic search, its provider and source.</summary>
public sealed record MusicArtOrigin(bool Manual, string? Provider, string? Image, string? Label);

public enum MusicRepeat { Off, All, One }

/// <summary>The turntable on the Shelf's record cabinet (R9): a wooden hi-fi deck, a metal DJ deck or a suitcase player.</summary>
public enum TurntableStyle { Classic, Dj, Retro }

/// <summary>
/// The XMB visualizers (exclusive to the XMB). The first six follow the PS3's own; Swirl and Magnetosphere (R10) are
/// inspired by the 2000s players (a MilkDrop-style warping plasma and an iTunes-style field of orbiting light).
/// </summary>
public enum MusicVisualizer { Waves, Spectrum, Tunnel, Particles, Geometry, Space, Swirl, Magnetosphere }

public static class MusicKinds
{
    public static MusicSection Section(this MusicKind kind) => kind <= MusicKind.OtherMedia ? MusicSection.Soundtracks : MusicSection.Albums;

    public static IEnumerable<MusicKind> In(MusicSection section) => Enum.GetValues<MusicKind>().Where(kind => kind.Section() == section);

    /// <summary>
    /// A proposal the user confirms or corrects when importing: words in the title, genre or folder first, then the
    /// number of tracks for singles and EPs.
    /// </summary>
    public static MusicKind Suggest(string title, string genre, string folder, int tracks)
    {
        string text = " " + string.Join(' ', title, genre, folder).ToLowerInvariant()
            .Replace('_', ' ').Replace('-', ' ').Replace('(', ' ').Replace(')', ' ').Replace('[', ' ').Replace(']', ' ').Replace('\\', ' ').Replace('/', ' ') + " ";
        bool Has(params string[] words) => words.Any(word => text.Contains(" " + word + " ", StringComparison.Ordinal));
        bool soundtrack = Has("soundtrack", "ost", "bso", "score", "original score", "banda sonora", "soundtracks", "vgm", "game music", "video game music");
        if (Has("anime"))
            return MusicKind.Anime;
        if (Has("videojuego", "videogame", "video game", "game", "games", "vgm", "game music"))
            return MusicKind.Game;
        if (Has("movie", "film", "película", "pelicula", "motion picture", "cine"))
            return MusicKind.Movie;
        if (Has("series", "serie", "tv", "season", "temporada", "television"))
            return MusicKind.Series;
        if (soundtrack)
            return MusicKind.OtherMedia;
        if (Has("live", "en vivo", "en directo", "concert", "concierto", "unplugged"))
            return MusicKind.Concert;
        if (Has("greatest hits", "best of", "grandes éxitos", "grandes exitos", "compilation", "recopilación", "recopilacion", "anthology", "antología", "essentials"))
            return MusicKind.Compilation;
        if (Has("single") || tracks is > 0 and <= 2)
            return MusicKind.Single;
        if (Has("ep") || tracks is > 2 and <= 6)
            return MusicKind.Ep;
        return MusicKind.Album;
    }
}

public sealed record MusicAlbum(long Id, string Title, string Artist, string Year, string Genre, MusicKind Kind,
    string? Cover, string? Back, string? Vinyl, string? Cd, int TrackCount, long DurationMs)
{
    public MusicSection Section => Kind.Section();
    /// <summary>The game whose soundtrack this is, when it was imported for a game; its versions are shown together.</summary>
    public string? GameTitle { get; init; }
    /// <summary>The platform of that game's version: a game can have another soundtrack on each console.</summary>
    public string? GamePlatform { get; init; }
    /// <summary>The key that puts together the soundtracks of one game's versions, or null.</summary>
    public string? GameKey => MusicStore.GameKey(GameTitle);
}

public sealed record MusicTrack(long Id, long AlbumId, string Title, string Artist, int Disc, int Number, long DurationMs, string Path);

/// <summary>Tags read from an audio file. Missing values are null or zero.</summary>
public sealed record AudioTags(string? Title, string? Artist, string? AlbumArtist, string? Album, string? Genre, string? Date,
    int Track, int Disc, long DurationMs, byte[]? Artwork = null, string? ArtworkExtension = null);

/// <summary>Reads the tags of a local audio file; implemented outside the core by the media engine.</summary>
public interface IAudioProbe
{
    AudioTags? Read(string path);
}

public sealed record MusicTrackProposal(string Path, string Title, string Artist, int Disc, int Number, long DurationMs);

/// <summary>An album found while scanning, waiting for the user to confirm its classification.</summary>
public sealed record MusicAlbumProposal(string Folder, string Title, string Artist, string Year, string Genre, MusicKind Suggested,
    IReadOnlyList<MusicTrackProposal> Tracks, string? Cover, string? Back, string? Vinyl, string? Cd, byte[]? EmbeddedCover = null,
    string? EmbeddedExtension = null, string? GameTitle = null, string? GamePlatform = null);

public sealed record MusicPlaylist(long Id, string Name, int TrackCount, string? Image = null);

public sealed record MusicPlayCount(string Name, string Detail, int Plays, long Seconds, long AlbumId = 0);

/// <summary>A profile's listening, kept apart for soundtracks and albums.</summary>
public sealed record MusicStatistics(MusicSection Section, int Plays, long Seconds, IReadOnlyList<MusicPlayCount> Tracks,
    IReadOnlyList<MusicPlayCount> Albums, IReadOnlyList<MusicPlayCount> Artists, int Songs = 0);

public sealed record MusicPreferences
{
    public int Volume { get; init; } = 80;
    public bool Shuffle { get; init; }
    public MusicRepeat Repeat { get; init; } = MusicRepeat.All;
    public MusicVisualizer Visualizer { get; init; } = MusicVisualizer.Waves;
    /// <summary>Changes the XMB visualizer by itself at every new song.</summary>
    public bool AutoVisualizer { get; init; }
    /// <summary>Proposal awaiting validation: pause the music while a game runs and resume it on return.</summary>
    public bool PauseForGames { get; init; } = true;
    /// <summary>The vinyl cabinet next to the Shelf.</summary>
    public ShelfSurface Cabinet { get; init; } = new("2f2a26", ShelfMaterial.Wood);
    /// <summary>The turntable model on the cabinet (R9).</summary>
    public TurntableStyle Turntable { get; init; } = TurntableStyle.Classic;
    /// <summary>
    /// The colour chosen for each album's record (instrucción del usuario, 2026-12-14), as six hexadecimal digits by
    /// album id; an album without one keeps the colour taken from its cover or its record art.
    /// </summary>
    public Dictionary<long, string> VinylColors { get; init; } = [];

    public static MusicPreferences Default { get; } = new();

    public MusicPreferences Validated()
    {
        string color = Cabinet?.Color?.Trim().TrimStart('#').ToLowerInvariant() ?? "";
        if (Volume is < 0 or > 100 || !Enum.IsDefined(Repeat) || !Enum.IsDefined(Visualizer) || !Enum.IsDefined(Turntable) || Cabinet is null
            || color.Length != 6 || !int.TryParse(color, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
            || !Enum.IsDefined(Cabinet.Material) || Cabinet.Texture is { Length: 0 or > 200 })
            throw new ArgumentException("Invalid music preferences.");
        var vinyls = new Dictionary<long, string>();
        foreach (var (album, value) in VinylColors ?? [])
        {
            string hex = NormalizeHex(value) ?? throw new ArgumentException("Invalid record colour.");
            vinyls[album] = hex;
        }
        return this with { Cabinet = Cabinet with { Color = color }, VinylColors = vinyls };
    }

    /// <summary>Six lowercase hexadecimal digits from «#RRGGBB», «RRGGBB» or «#RGB»; null when it is not a colour.</summary>
    public static string? NormalizeHex(string? value)
    {
        string hex = value?.Trim().TrimStart('#').ToLowerInvariant() ?? "";
        if (hex.Length == 3)
            hex = string.Concat(hex.Select(digit => new string(digit, 2)));
        return hex.Length == 6 && hex.All(Uri.IsHexDigit) ? hex : null;
    }
}

public sealed class InvalidPlaylistNameException(string reason) : Exception(reason);

public sealed class MusicStore
{
    public static readonly string[] Extensions = [".mp3", ".ogg", ".oga", ".opus", ".flac", ".wav", ".m4a", ".aac", ".wma", ".aiff", ".aif", ".ape", ".wv"];
    public const int NameLimit = 80, PlaylistLimit = 500;
    /// <summary>A listen counts as a play after half the song or 30 seconds, whichever comes first.</summary>
    public const int PlayThresholdSeconds = 30;
    private static readonly string[] CoverNames = ["cover", "folder", "front", "frontcover", "album", "albumart", "portada"];
    private static readonly string[] BackNames = ["back", "backcover", "rear", "reverso", "contraportada"];
    private static readonly string[] VinylNames = ["vinyl", "record", "lp", "vinilo"];
    private static readonly string[] CdNames = ["cd", "disc", "disk", "disco", "cdart"];
    private readonly LauncherDatabase _database;

    internal MusicStore(LauncherDatabase database) => _database = database;

    // ---- Import ----------------------------------------------------------------------------------------------

    /// <summary>
    /// Finds the albums in a folder: files are grouped by their album tag, or by folder when untagged. Files already in
    /// the library are left out. Nothing is stored until <see cref="Import"/> confirms each album's kind.
    /// </summary>
    public IReadOnlyList<MusicAlbumProposal> Scan(string folder, bool subfolders, IAudioProbe probe, CancellationToken cancellation = default)
    {
        folder = Path.GetFullPath(folder.Trim().Trim('"'));
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException("The music folder was not found.");
        var known = KnownPaths();
        var files = Directory.EnumerateFiles(folder, "*", new EnumerationOptions
        {
            RecurseSubdirectories = subfolders, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System
        }).Where(path => Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()) && !known.Contains(Path.GetFullPath(path)))
            .Order(StringComparer.OrdinalIgnoreCase).ToList();

        // Files are grouped by album folder ("CD1", "Disc 2" subfolders belong to their parent). A folder holding
        // several differently tagged albums is split by tag; its untagged files join the most common album.
        var byFolder = new Dictionary<string, List<(string Path, AudioTags Tags)>>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            cancellation.ThrowIfCancellationRequested();
            var tags = probe.Read(file) ?? new AudioTags(null, null, null, null, null, null, 0, 0, 0);
            string directory = Path.GetDirectoryName(file)!;
            string albumFolder = DiscFolder(directory) ? Path.GetDirectoryName(directory) ?? directory : directory;
            if (!byFolder.TryGetValue(albumFolder, out var list))
                byFolder[albumFolder] = list = [];
            list.Add((file, tags));
        }
        var groups = new List<List<(string Path, AudioTags Tags)>>();
        foreach (var items in byFolder.Values)
        {
            var tagged = items.Where(item => Clean(item.Tags.Album) is not null)
                .GroupBy(item => Clean(item.Tags.Album)!, StringComparer.OrdinalIgnoreCase).OrderByDescending(group => group.Count()).ToList();
            if (tagged.Count <= 1)
            {
                groups.Add(items);
                continue;
            }
            var split = tagged.Select(group => group.ToList()).ToList();
            split[0].AddRange(items.Where(item => Clean(item.Tags.Album) is null));
            groups.AddRange(split);
        }

        var proposals = new List<MusicAlbumProposal>();
        foreach (var items in groups)
        {
            items.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path));
            string albumFolder = Path.GetDirectoryName(items[0].Path)!;
            if (DiscFolder(albumFolder))
                albumFolder = Path.GetDirectoryName(albumFolder) ?? albumFolder;
            var first = items.Select(item => item.Tags).FirstOrDefault(tags => Clean(tags.Album) is not null) ?? items[0].Tags;
            string title = Clean(first.Album) ?? Path.GetFileName(albumFolder);
            var artists = items.Select(item => Clean(item.Tags.Artist)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string artist = Clean(first.AlbumArtist) ?? (artists.Length == 1 ? artists[0] : artists.Length > 1 ? "Various Artists" : "");
            string year = Year(items.Select(item => item.Tags.Date).FirstOrDefault(date => Clean(date) is not null));
            string genre = items.Select(item => Clean(item.Tags.Genre)).OfType<string>().FirstOrDefault() ?? "";
            var tracks = items.Select(item =>
            {
                var (number, name) = FromFileName(Path.GetFileNameWithoutExtension(item.Path));
                int disc = item.Tags.Disc > 0 ? item.Tags.Disc : DiscNumber(Path.GetDirectoryName(item.Path)!);
                return new MusicTrackProposal(item.Path, Clip(Clean(item.Tags.Title) ?? name), Clip(Clean(item.Tags.Artist) ?? artist),
                    Math.Clamp(disc, 1, 99), Math.Clamp(item.Tags.Track > 0 ? item.Tags.Track : number, 0, 9999), Math.Max(0, item.Tags.DurationMs));
            }).OrderBy(track => track.Disc).ThenBy(track => track.Number == 0 ? int.MaxValue : track.Number)
                .ThenBy(track => track.Path, StringComparer.OrdinalIgnoreCase).ToArray();
            var embedded = items.Select(item => item.Tags).FirstOrDefault(tags => tags.Artwork is { Length: > 0 } && tags.ArtworkExtension is not null);
            proposals.Add(new MusicAlbumProposal(albumFolder, Clip(title), Clip(artist), year, Clip(genre, 120),
                MusicKinds.Suggest(title, genre, albumFolder, tracks.Length), tracks,
                Art(albumFolder, CoverNames), Art(albumFolder, BackNames), Art(albumFolder, VinylNames), Art(albumFolder, CdNames),
                embedded?.Artwork, embedded?.ArtworkExtension));
        }
        return proposals.OrderBy(proposal => proposal.Artist, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(proposal => proposal.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>
    /// Stores an album with the kind the user confirmed. An album with the same title and artist receives the new
    /// tracks. Artwork is copied to managed storage; the audio files stay where they are.
    /// </summary>
    public long Import(MusicAlbumProposal proposal, MusicKind kind)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (proposal.Tracks.Count == 0)
            throw new ArgumentException("The album has no tracks.", nameof(proposal));
        string? cover = TryImport(proposal.Cover);
        if (cover is null && proposal.EmbeddedCover is { } bytes && proposal.EmbeddedExtension is { } extension)
        {
            try { cover = _database.GridMedia.ImportBytes(bytes, extension); }
            catch (InvalidDataException) { }
        }
        string? back = TryImport(proposal.Back), vinyl = TryImport(proposal.Vinyl), cd = TryImport(proposal.Cd);
        string title = Required(proposal.Title, 300), artist = Clip(proposal.Artist.Trim());

        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        long id;
        // An album imported from a link is recognised by that link, so importing it again only adds what is missing.
        string? source = YouTubeLinks.SourceOf(proposal.Folder);
        using (var find = new SqliteCommand("""
            SELECT id FROM music_albums WHERE ($source IS NOT NULL AND source=$source)
                OR (title=$title COLLATE NOCASE AND artist=$artist COLLATE NOCASE AND ($source IS NULL OR source IS NULL))
            ORDER BY source=$source DESC LIMIT 1;
            """, connection, transaction))
        {
            find.Parameters.AddWithValue("$title", title);
            find.Parameters.AddWithValue("$artist", artist);
            find.Parameters.AddWithValue("$source", (object?)source ?? DBNull.Value);
            id = find.ExecuteScalar() is long existing ? existing : 0;
        }
        if (id == 0)
        {
            using var insert = new SqliteCommand("""
                INSERT INTO music_albums(title, artist, year, genre, kind, cover, back, vinyl, cd, added, source, game_title, game_platform)
                VALUES($title, $artist, $year, $genre, $kind, $cover, $back, $vinyl, $cd, $added, $source, $gameTitle, $gamePlatform) RETURNING id;
                """, connection, transaction);
            AddGame(insert);
            insert.Parameters.AddWithValue("$source", (object?)source ?? DBNull.Value);
            insert.Parameters.AddWithValue("$title", title);
            insert.Parameters.AddWithValue("$artist", artist);
            insert.Parameters.AddWithValue("$year", Clip(proposal.Year.Trim(), 20));
            insert.Parameters.AddWithValue("$genre", Clip(proposal.Genre.Trim(), 120));
            insert.Parameters.AddWithValue("$kind", (int)kind);
            insert.Parameters.AddWithValue("$cover", (object?)cover ?? DBNull.Value);
            insert.Parameters.AddWithValue("$back", (object?)back ?? DBNull.Value);
            insert.Parameters.AddWithValue("$vinyl", (object?)vinyl ?? DBNull.Value);
            insert.Parameters.AddWithValue("$cd", (object?)cd ?? DBNull.Value);
            insert.Parameters.AddWithValue("$added", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            id = (long)insert.ExecuteScalar()!;
        }
        else
        {
            // Art found now fills only what the existing album lacks.
            using var update = new SqliteCommand("""
                UPDATE music_albums SET kind=$kind, source=COALESCE(source, $source), cover=COALESCE(cover, $cover), back=COALESCE(back, $back),
                    vinyl=COALESCE(vinyl, $vinyl), cd=COALESCE(cd, $cd), game_title=COALESCE($gameTitle, game_title),
                    game_platform=CASE WHEN $gameTitle IS NULL THEN game_platform ELSE $gamePlatform END WHERE id=$id;
                """, connection, transaction);
            AddGame(update);
            update.Parameters.AddWithValue("$id", id);
            update.Parameters.AddWithValue("$source", (object?)source ?? DBNull.Value);
            update.Parameters.AddWithValue("$kind", (int)kind);
            update.Parameters.AddWithValue("$cover", (object?)cover ?? DBNull.Value);
            update.Parameters.AddWithValue("$back", (object?)back ?? DBNull.Value);
            update.Parameters.AddWithValue("$vinyl", (object?)vinyl ?? DBNull.Value);
            update.Parameters.AddWithValue("$cd", (object?)cd ?? DBNull.Value);
            update.ExecuteNonQuery();
        }
        foreach (var track in proposal.Tracks)
        {
            using var insert = new SqliteCommand("""
                INSERT INTO music_tracks(album_id, title, artist, disc, number, duration_ms, path, source)
                VALUES($album, $title, $artist, $disc, $number, $duration, $path, $source) ON CONFLICT(path) DO NOTHING;
                """, connection, transaction);
            insert.Parameters.AddWithValue("$album", id);
            insert.Parameters.AddWithValue("$title", Required(track.Title, 300));
            insert.Parameters.AddWithValue("$artist", Clip(track.Artist.Trim()));
            insert.Parameters.AddWithValue("$disc", Math.Clamp(track.Disc, 1, 99));
            insert.Parameters.AddWithValue("$number", Math.Clamp(track.Number, 0, 9999));
            insert.Parameters.AddWithValue("$duration", Math.Max(0, track.DurationMs));
            insert.Parameters.AddWithValue("$source", (object?)YouTubeLinks.VideoId(track.Path) ?? DBNull.Value);
            insert.Parameters.AddWithValue("$path", YouTubeLinks.IsStream(track.Path) ? track.Path : Path.GetFullPath(track.Path));
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
        return id;

        void AddGame(SqliteCommand command)
        {
            string? game = proposal.GameTitle?.Trim() is { Length: > 0 } named ? Clip(named) : null;
            command.Parameters.AddWithValue("$gameTitle", (object?)game ?? DBNull.Value);
            command.Parameters.AddWithValue("$gamePlatform", game is not null && proposal.GamePlatform?.Trim() is { Length: > 0 } platform
                ? (object)Clip(platform, 120) : DBNull.Value);
        }
    }

    /// <summary>Lower-case game name without accents or symbols, so «Persona 5» and «PERSONA 5» are one game.</summary>
    public static string? GameKey(string? gameTitle) =>
        gameTitle is null ? null : SoundtrackQueries.Normalize(gameTitle) is { Length: > 0 } key ? key : null;

    /// <summary>Records which game, and which version of it, an album is the soundtrack of; null clears it.</summary>
    public void SetGame(long albumId, string? gameTitle, string? platform)
    {
        string? game = gameTitle?.Trim() is { Length: > 0 } named ? Clip(named) : null;
        Execute("UPDATE music_albums SET game_title=$title, game_platform=$platform WHERE id=$id;", ("$id", albumId),
            ("$title", (object?)game ?? DBNull.Value), ("$platform", game is not null && platform?.Trim() is { Length: > 0 } value ? (object)Clip(value, 120) : DBNull.Value));
    }

    // ---- Reading -----------------------------------------------------------------------------------------------

    public IReadOnlyList<MusicAlbum> Albums(MusicSection? section = null, string search = "")
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand($"""
            SELECT a.id, a.title, a.artist, a.year, a.genre, a.kind, a.cover, a.back, a.vinyl, a.cd,
                (SELECT COUNT(*) FROM music_tracks t WHERE t.album_id=a.id), (SELECT COALESCE(SUM(duration_ms), 0) FROM music_tracks t WHERE t.album_id=a.id), a.game_title, a.game_platform
            FROM music_albums a
            WHERE ($section < 0 OR (a.kind <= 4) = ($section = 0))
              AND ($search = '' OR a.title LIKE $like ESCAPE '\' OR a.artist LIKE $like ESCAPE '\' OR a.genre LIKE $like ESCAPE '\'
                   OR EXISTS(SELECT 1 FROM music_tracks t WHERE t.album_id=a.id AND (t.title LIKE $like ESCAPE '\' OR t.artist LIKE $like ESCAPE '\')))
            ORDER BY a.artist COLLATE NOCASE, a.title COLLATE NOCASE, a.id;
            """, connection);
        command.Parameters.AddWithValue("$section", section is null ? -1 : (int)section);
        command.Parameters.AddWithValue("$search", search.Trim());
        command.Parameters.AddWithValue("$like", Like(search));
        return ReadAlbums(command);
    }

    public MusicAlbum? Album(long id)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT a.id, a.title, a.artist, a.year, a.genre, a.kind, a.cover, a.back, a.vinyl, a.cd,
                (SELECT COUNT(*) FROM music_tracks t WHERE t.album_id=a.id), (SELECT COALESCE(SUM(duration_ms), 0) FROM music_tracks t WHERE t.album_id=a.id), a.game_title, a.game_platform
            FROM music_albums a WHERE a.id=$id;
            """, connection);
        command.Parameters.AddWithValue("$id", id);
        return ReadAlbums(command).SingleOrDefault();
    }

    public IReadOnlyList<MusicTrack> Tracks(long albumId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(
            "SELECT id, album_id, title, artist, disc, number, duration_ms, path FROM music_tracks WHERE album_id=$album ORDER BY disc, number = 0, number, id;", connection);
        command.Parameters.AddWithValue("$album", albumId);
        return ReadTracks(command);
    }

    public MusicTrack? Track(long id) => TracksById([id]).GetValueOrDefault(id);

    public IReadOnlyDictionary<long, MusicTrack> TracksById(IEnumerable<long> ids)
    {
        var result = new Dictionary<long, MusicTrack>();
        using var connection = _database.Open();
        foreach (var chunk in ids.Distinct().Chunk(500))
        {
            using var command = new SqliteCommand(
                $"SELECT id, album_id, title, artist, disc, number, duration_ms, path FROM music_tracks WHERE id IN ({string.Join(',', chunk)});", connection);
            foreach (var track in ReadTracks(command))
                result[track.Id] = track;
        }
        return result;
    }

    /// <summary>Every song of the library by title, for choosing one (the Grid's music widget).</summary>
    public IReadOnlyList<MusicTrack> AllTracks()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(
            "SELECT id, album_id, title, artist, disc, number, duration_ms, path FROM music_tracks ORDER BY title COLLATE NOCASE, id;", connection);
        return ReadTracks(command);
    }

    /// <summary>Songs whose title, artist or album matches, soundtracks and albums together, for the search box.</summary>
    public IReadOnlyList<MusicTrack> SearchTracks(string search, int limit = 200)
    {
        if (search.Trim().Length == 0)
            return [];
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT t.id, t.album_id, t.title, t.artist, t.disc, t.number, t.duration_ms, t.path FROM music_tracks t JOIN music_albums a ON a.id=t.album_id
            WHERE t.title LIKE $like ESCAPE '\' OR t.artist LIKE $like ESCAPE '\' OR a.title LIKE $like ESCAPE '\'
            ORDER BY t.title COLLATE NOCASE, t.id LIMIT $limit;
            """, connection);
        command.Parameters.AddWithValue("$like", Like(search));
        command.Parameters.AddWithValue("$limit", limit);
        return ReadTracks(command);
    }

    // ---- Editing -----------------------------------------------------------------------------------------------

    /// <summary>Edits an album; a new kind reclassifies it, and its statistics follow because they are read by kind.</summary>
    public void UpdateAlbum(long id, string title, string artist, string year, string genre, MusicKind kind)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        Execute("UPDATE music_albums SET title=$title, artist=$artist, year=$year, genre=$genre, kind=$kind WHERE id=$id;",
            ("$id", id), ("$title", Required(title, 300)), ("$artist", Clip(artist.Trim())), ("$year", Clip(year.Trim(), 20)),
            ("$genre", Clip(genre.Trim(), 120)), ("$kind", (int)kind));
    }

    public void UpdateTrack(long id, string title, string artist, int disc, int number) =>
        Execute("UPDATE music_tracks SET title=$title, artist=$artist, disc=$disc, number=$number WHERE id=$id;",
            ("$id", id), ("$title", Required(title, 300)), ("$artist", Clip(artist.Trim())), ("$disc", Math.Clamp(disc, 1, 99)), ("$number", Math.Clamp(number, 0, 9999)));

    /// <summary>
    /// A title without a text: as whole words, whatever its capitals, and without the separators and empty brackets it
    /// leaves behind. A title that would be left with nothing stays as it was.
    /// </summary>
    public static string WithoutText(string title, string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return title;
        string pattern = (char.IsLetterOrDigit(text[0]) ? @"(?<![\p{L}\p{N}])" : "") + System.Text.RegularExpressions.Regex.Escape(text)
            + (char.IsLetterOrDigit(text[^1]) ? @"(?![\p{L}\p{N}])" : "");
        const System.Text.RegularExpressions.RegexOptions any = System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant;
        if (!System.Text.RegularExpressions.Regex.IsMatch(title, pattern, any))
            return title;
        string left = System.Text.RegularExpressions.Regex.Replace(title, pattern, " ", any);
        left = System.Text.RegularExpressions.Regex.Replace(left, @"\(\s*\)|\[\s*\]|\{\s*\}", " ");
        left = System.Text.RegularExpressions.Regex.Replace(left, @"\s+", " ");
        left = System.Text.RegularExpressions.Regex.Replace(left, @"([-–—|:·~,])(\s*[-–—|:·~,])+", "$1");
        left = System.Text.RegularExpressions.Regex.Replace(left, @"([(\[{])\s+|\s+([)\]}])", "$1$2").Trim(' ', '-', '–', '—', '|', ':', '·', '~', ',', '_');
        return left.Length == 0 ? title : left;
    }

    /// <summary>Writes the new titles of several songs, all or none.</summary>
    public void RenameTracks(IEnumerable<(long Id, string Title)> titles)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        foreach (var (id, title) in titles)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "UPDATE music_tracks SET title=$title WHERE id=$id;";
            command.Parameters.AddWithValue("$title", Required(title, 300));
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>The measured length, learnt when a song plays if its file did not declare one.</summary>
    // ---- Sources and games -------------------------------------------------------------------------------------

    /// <summary>The albums already imported from these links, by link.</summary>
    public IReadOnlyDictionary<string, long> AlbumsBySource(IEnumerable<string> links)
    {
        var wanted = links.Select(YouTubeLinks.SourceOf).OfType<string>().Distinct().ToArray();
        var found = new Dictionary<string, long>(StringComparer.Ordinal);
        if (wanted.Length == 0)
            return found;
        using var connection = _database.Open();
        foreach (string link in wanted)
        {
            using var command = new SqliteCommand("SELECT id FROM music_albums WHERE source=$source;", connection);
            command.Parameters.AddWithValue("$source", link);
            if (command.ExecuteScalar() is long id)
                found[link] = id;
        }
        return found;
    }

    public string? SourceOf(long albumId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT source FROM music_albums WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", albumId);
        return command.ExecuteScalar() as string;
    }

    /// <summary>Associates an album with a game; associating it twice changes nothing.</summary>
    public void LinkGame(long gameId, long albumId) => Execute(
        "INSERT INTO game_soundtracks(game_id, album_id, added) VALUES($game, $album, $added) ON CONFLICT DO NOTHING;",
        ("$game", gameId), ("$album", albumId), ("$added", DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

    /// <summary>Removes only the association: the album stays in the music library.</summary>
    public void UnlinkGame(long gameId, long albumId) =>
        Execute("DELETE FROM game_soundtracks WHERE game_id=$game AND album_id=$album;", ("$game", gameId), ("$album", albumId));

    /// <summary>Moves an association to another game, to correct a wrong match.</summary>
    public void MoveGameLink(long fromGame, long albumId, long toGame)
    {
        LinkGame(toGame, albumId);
        if (fromGame != toGame)
            UnlinkGame(fromGame, albumId);
    }

    public IReadOnlyList<MusicAlbum> GameAlbums(long gameId)
    {
        var ids = new List<long>();
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("SELECT album_id FROM game_soundtracks WHERE game_id=$game ORDER BY added, album_id;", connection))
        {
            command.Parameters.AddWithValue("$game", gameId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                ids.Add(reader.GetInt64(0));
        }
        return ids.Select(Album).OfType<MusicAlbum>().ToArray();
    }

    public IReadOnlyList<long> AlbumGames(long albumId)
    {
        var ids = new List<long>();
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id FROM game_soundtracks WHERE album_id=$album ORDER BY game_id;", connection);
        command.Parameters.AddWithValue("$album", albumId);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            ids.Add(reader.GetInt64(0));
        return ids;
    }

    /// <summary>Points a song at its new file, for example once a streamed song has been downloaded.</summary>
    public void SetTrackPath(long trackId, string path)
    {
        if (!YouTubeLinks.IsStream(path))
            path = Path.GetFullPath(path);
        Execute("UPDATE music_tracks SET path=$path WHERE id=$id;", ("$path", path), ("$id", trackId));
    }

    public void SetDuration(long trackId, long milliseconds) =>
        Execute("UPDATE music_tracks SET duration_ms=$duration WHERE id=$id AND duration_ms=0;", ("$id", trackId), ("$duration", Math.Max(0, milliseconds)));

    /// <summary>
    /// Replaces one artwork of an album with a local image, or removes it with null. The front, back and record remember
    /// where they came from: without <paramref name="origin"/> the image is the user's own choice, which the automatic
    /// search never replaces.
    /// </summary>
    public void SetArt(long albumId, MusicArt art, string? source, MusicArtOrigin? origin = null)
    {
        string? name = source is null ? null : _database.GridMedia.Import(source);
        string column = art switch { MusicArt.Cover => "cover", MusicArt.Back => "back", MusicArt.Vinyl => "vinyl", _ => "cd" };
        Execute($"UPDATE music_albums SET {column}=$name WHERE id=$id;", ("$id", albumId), ("$name", (object?)name ?? DBNull.Value));
        if (art != MusicArt.Cd)
        {
            Execute("DELETE FROM music_art_origins WHERE album_id=$id AND art=$art;", ("$id", albumId), ("$art", (int)art));
            if (name is not null)
            {
                origin ??= new MusicArtOrigin(true, null, null, null);
                Execute("""
                    INSERT INTO music_art_origins(album_id, art, manual, provider, image, label)
                    SELECT $id, $art, $manual, $provider, $image, $label WHERE EXISTS(SELECT 1 FROM music_albums WHERE id=$id);
                    """, ("$id", albumId), ("$art", (int)art), ("$manual", origin.Manual ? 1 : 0),
                    ("$provider", Clip(origin.Provider, 40)), ("$image", Clip(origin.Image, 2048)), ("$label", Clip(origin.Label, 300)));
            }
        }
        _database.GridMedia.PruneUnused();

        static object Clip(string? text, int length) => string.IsNullOrEmpty(text) ? DBNull.Value : text.Length <= length ? text : text[..length];
    }

    /// <summary>
    /// Where an album's front, back or record came from. An image stored before origins were kept (or imported with the
    /// album's folder) counts as the user's own: the automatic search only fills what is empty or was filled by itself.
    /// </summary>
    public MusicArtOrigin? ArtOrigin(long albumId, MusicArt art)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT manual, provider, image, label FROM music_art_origins WHERE album_id=$id AND art=$art;", connection);
        command.Parameters.AddWithValue("$id", albumId);
        command.Parameters.AddWithValue("$art", (int)art);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        string? Text(int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
        return new MusicArtOrigin(reader.GetInt64(0) == 1, Text(1), Text(2), Text(3));
    }

    /// <summary>Whether the automatic search may set this part: it is empty, or it was set by the automatic search.</summary>
    public bool AutomaticMay(long albumId, MusicArt art)
    {
        var album = Album(albumId);
        string? stored = art switch { MusicArt.Cover => album?.Cover, MusicArt.Back => album?.Back, MusicArt.Vinyl => album?.Vinyl, _ => album?.Cd };
        return album is not null && art != MusicArt.Cd && (stored is null || ArtOrigin(albumId, art) is { Manual: false });
    }

    /// <summary>
    /// «Restore the automatic choice»: the part stops being the user's choice, so the next automatic search may replace
    /// it (the image stays until then).
    /// </summary>
    public void ReleaseArt(long albumId, MusicArt art)
    {
        if (art == MusicArt.Cd)
            return;
        Execute("""
            INSERT INTO music_art_origins(album_id, art, manual) SELECT $id, $art, 0 WHERE EXISTS(SELECT 1 FROM music_albums WHERE id=$id)
            ON CONFLICT(album_id, art) DO UPDATE SET manual=0;
            """, ("$id", albumId), ("$art", (int)art));
    }

    /// <summary>Removes an album from the library; its audio files are not touched.</summary>
    public void DeleteAlbum(long id)
    {
        Execute("DELETE FROM music_albums WHERE id=$id;", ("$id", id));
        _database.GridMedia.PruneUnused();
    }

    // ---- Favourites --------------------------------------------------------------------------------------------

    public void SetFavoriteAlbum(long profileId, long albumId, bool favorite) => Execute(favorite
        ? "INSERT OR IGNORE INTO music_favorite_albums(profile_id, album_id) VALUES($profile, $item);"
        : "DELETE FROM music_favorite_albums WHERE profile_id=$profile AND album_id=$item;", ("$profile", profileId), ("$item", albumId));

    public void SetFavoriteTrack(long profileId, long trackId, bool favorite) => Execute(favorite
        ? "INSERT OR IGNORE INTO music_favorite_tracks(profile_id, track_id) VALUES($profile, $item);"
        : "DELETE FROM music_favorite_tracks WHERE profile_id=$profile AND track_id=$item;", ("$profile", profileId), ("$item", trackId));

    public IReadOnlySet<long> FavoriteAlbums(long profileId) => Ids("SELECT album_id FROM music_favorite_albums WHERE profile_id=$profile;", profileId);

    public IReadOnlySet<long> FavoriteTracks(long profileId) => Ids("SELECT track_id FROM music_favorite_tracks WHERE profile_id=$profile;", profileId);

    // ---- Playlists ---------------------------------------------------------------------------------------------

    public IReadOnlyList<MusicPlaylist> Playlists(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT p.id, p.name, (SELECT COUNT(*) FROM music_playlist_tracks t WHERE t.playlist_id=p.id), p.image
            FROM music_playlists p WHERE p.profile_id=$profile ORDER BY p.name COLLATE NOCASE;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var result = new List<MusicPlaylist>();
        while (reader.Read())
            result.Add(new MusicPlaylist(reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        return result;
    }

    /// <summary>A playlist's own image (a local image file), or null to go back to the generated mosaic (R8).</summary>
    public void SetPlaylistImage(long profileId, long playlistId, string? source)
    {
        string? name = source is null ? null : _database.GridMedia.Import(source);
        Execute("UPDATE music_playlists SET image=$name WHERE id=$id AND profile_id=$profile;",
            ("$id", playlistId), ("$profile", profileId), ("$name", (object?)name ?? DBNull.Value));
        _database.GridMedia.PruneUnused();
    }

    /// <summary>
    /// The covers of a generated playlist image: the first <paramref name="count"/> different album covers in the order
    /// of the songs (R8). Fewer covers make a smaller mosaic; none leaves the plain generated tile.
    /// </summary>
    public IReadOnlyList<string> MosaicCovers(IEnumerable<MusicTrack> tracks, int count = 4)
    {
        var result = new List<string>();
        var seen = new HashSet<long>();
        foreach (var track in tracks)
        {
            if (result.Count >= count || !seen.Add(track.AlbumId))
                continue;
            if (Album(track.AlbumId) is { } album && (album.Cover ?? album.Cd) is { } cover && !result.Contains(cover, StringComparer.OrdinalIgnoreCase))
                result.Add(cover);
        }
        return result;
    }

    /// <summary>
    /// The automatic «Downloaded» playlist (R8, as automatic as the favourite songs): every song that came from the
    /// internet and now has its file on this computer, by album and track order. It updates by itself when a song is
    /// downloaded or its download removed.
    /// </summary>
    public IReadOnlyList<MusicTrack> DownloadedTracks()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT t.id, t.album_id, t.title, t.artist, t.disc, t.number, t.duration_ms, t.path FROM music_tracks t JOIN music_albums a ON a.id=t.album_id
            WHERE t.path NOT LIKE 'youtube:%' AND (t.source IS NOT NULL OR a.source IS NOT NULL)
            ORDER BY a.title COLLATE NOCASE, a.id, t.disc, t.number = 0, t.number, t.id;
            """, connection);
        return ReadTracks(command);
    }

    /// <summary>The YouTube video a song came from, kept after it is downloaded so the download can be removed.</summary>
    public string? TrackSource(long trackId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT source FROM music_tracks WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", trackId);
        return command.ExecuteScalar() as string;
    }

    /// <summary>How many songs of each album still stream from the internet (albums fully on the computer are absent).</summary>
    public IReadOnlyDictionary<long, int> StreamingTracksByAlbum()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT album_id, COUNT(*) FROM music_tracks WHERE path LIKE 'youtube:%' GROUP BY album_id;", connection);
        using var reader = command.ExecuteReader();
        var result = new Dictionary<long, int>();
        while (reader.Read())
            result[reader.GetInt64(0)] = reader.GetInt32(1);
        return result;
    }

    /// <summary>Whether a song plays without a connection: its audio is a file, not a stream.</summary>
    public static bool IsOffline(MusicTrack track) => !YouTubeLinks.IsStream(track.Path);

    public long CreatePlaylist(long profileId, string name)
    {
        name = PlaylistName(name);
        using var connection = _database.Open();
        using (var count = new SqliteCommand("SELECT COUNT(*) FROM music_playlists WHERE profile_id=$profile;", connection))
        {
            count.Parameters.AddWithValue("$profile", profileId);
            if ((long)count.ExecuteScalar()! >= PlaylistLimit)
                throw new InvalidPlaylistNameException("limit");
        }
        try
        {
            using var insert = new SqliteCommand("INSERT INTO music_playlists(profile_id, name) VALUES($profile, $name) RETURNING id;", connection);
            insert.Parameters.AddWithValue("$profile", profileId);
            insert.Parameters.AddWithValue("$name", name);
            return (long)insert.ExecuteScalar()!;
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19)
        {
            throw new InvalidPlaylistNameException("duplicate");
        }
    }

    public void RenamePlaylist(long profileId, long playlistId, string name)
    {
        try
        {
            Execute("UPDATE music_playlists SET name=$name WHERE id=$id AND profile_id=$profile;",
                ("$id", playlistId), ("$profile", profileId), ("$name", PlaylistName(name)));
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19)
        {
            throw new InvalidPlaylistNameException("duplicate");
        }
    }

    public void DeletePlaylist(long profileId, long playlistId) =>
        Execute("DELETE FROM music_playlists WHERE id=$id AND profile_id=$profile;", ("$id", playlistId), ("$profile", profileId));

    /// <summary>The songs of a playlist in order; a song may appear more than once and may come from either section.</summary>
    public IReadOnlyList<MusicTrack> PlaylistTracks(long playlistId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT t.id, t.album_id, t.title, t.artist, t.disc, t.number, t.duration_ms, t.path
            FROM music_playlist_tracks p JOIN music_tracks t ON t.id=p.track_id WHERE p.playlist_id=$playlist ORDER BY p.position;
            """, connection);
        command.Parameters.AddWithValue("$playlist", playlistId);
        return ReadTracks(command);
    }

    public void AddToPlaylist(long playlistId, IEnumerable<long> trackIds)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        long next;
        using (var max = new SqliteCommand("SELECT COALESCE(MAX(position) + 1, 0) FROM music_playlist_tracks WHERE playlist_id=$playlist;", connection, transaction))
        {
            max.Parameters.AddWithValue("$playlist", playlistId);
            next = (long)max.ExecuteScalar()!;
        }
        foreach (long track in trackIds)
        {
            using var insert = new SqliteCommand("INSERT INTO music_playlist_tracks(playlist_id, position, track_id) VALUES($playlist, $position, $track);", connection, transaction);
            insert.Parameters.AddWithValue("$playlist", playlistId);
            insert.Parameters.AddWithValue("$position", next++);
            insert.Parameters.AddWithValue("$track", track);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>Removes the song at one position and closes the gap.</summary>
    public void RemoveFromPlaylist(long playlistId, int position) => Reorder(playlistId, tracks => tracks.RemoveAt(position));

    public void MoveInPlaylist(long playlistId, int from, int to) => Reorder(playlistId, tracks =>
    {
        long track = tracks[from];
        tracks.RemoveAt(from);
        tracks.Insert(to, track);
    });

    // ---- Statistics --------------------------------------------------------------------------------------------

    /// <summary>
    /// Records listening time for a profile. <paramref name="counted"/> adds one play: the player passes it once per
    /// song when the listen crosses half the song or <see cref="PlayThresholdSeconds"/>.
    /// </summary>
    public void RecordListening(long profileId, long trackId, long seconds, bool counted, DateTimeOffset? at = null) =>
        Execute("""
            INSERT INTO music_plays(profile_id, track_id, plays, seconds, last_played) VALUES($profile, $track, $plays, $seconds, $at)
            ON CONFLICT(profile_id, track_id) DO UPDATE SET plays=plays+excluded.plays, seconds=seconds+excluded.seconds,
                last_played=MAX(last_played, excluded.last_played);
            """, ("$profile", profileId), ("$track", trackId), ("$plays", counted ? 1 : 0), ("$seconds", Math.Max(0, seconds)),
            ("$at", (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds()));

    public static bool CountsAsPlay(long listenedMs, long durationMs) =>
        listenedMs >= PlayThresholdSeconds * 1000L || (durationMs > 0 && listenedMs * 2 >= durationMs);

    /// <summary>Statistics of one section. Each song counts in the section of its album, even when heard from a playlist.</summary>
    public MusicStatistics Statistics(long profileId, MusicSection section, int top = 10)
    {
        using var connection = _database.Open();
        IReadOnlyList<MusicPlayCount> Query(string select, string group)
        {
            using var command = new SqliteCommand($"""
                SELECT {select}, SUM(p.plays), SUM(p.seconds), MIN(a.id)
                FROM music_plays p JOIN music_tracks t ON t.id=p.track_id JOIN music_albums a ON a.id=t.album_id
                WHERE p.profile_id=$profile AND (a.kind <= 4) = ($section = 0)
                GROUP BY {group} HAVING SUM(p.plays) > 0 OR SUM(p.seconds) > 0
                ORDER BY SUM(p.plays) DESC, SUM(p.seconds) DESC, 1 COLLATE NOCASE LIMIT $top;
                """, connection);
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$section", (int)section);
            command.Parameters.AddWithValue("$top", top);
            using var reader = command.ExecuteReader();
            var rows = new List<MusicPlayCount>();
            while (reader.Read())
                rows.Add(new MusicPlayCount(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt64(3), reader.GetInt64(4)));
            return rows;
        }
        var tracks = Query("t.title, a.title", "t.id");
        var albums = Query("a.title, a.artist", "a.id");
        var artists = Query("CASE WHEN t.artist = '' THEN a.artist ELSE t.artist END, ''", "CASE WHEN t.artist = '' THEN a.artist ELSE t.artist END COLLATE NOCASE");
        using var totals = new SqliteCommand("""
            SELECT COALESCE(SUM(p.plays), 0), COALESCE(SUM(p.seconds), 0), COUNT(DISTINCT CASE WHEN p.plays > 0 OR p.seconds > 0 THEN t.id END)
            FROM music_plays p JOIN music_tracks t ON t.id=p.track_id JOIN music_albums a ON a.id=t.album_id
            WHERE p.profile_id=$profile AND (a.kind <= 4) = ($section = 0);
            """, connection);
        totals.Parameters.AddWithValue("$profile", profileId);
        totals.Parameters.AddWithValue("$section", (int)section);
        using var reader = totals.ExecuteReader();
        reader.Read();
        return new MusicStatistics(section, reader.GetInt32(0), reader.GetInt64(1), tracks, albums, artists, reader.GetInt32(2));
    }

    // ---- Preferences -------------------------------------------------------------------------------------------

    public MusicPreferences GetPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM music_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return MusicPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<MusicPreferences>(json) ?? MusicPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return MusicPreferences.Default;
        }
    }

    public void SavePreferences(long profileId, MusicPreferences preferences)
    {
        preferences = preferences.Validated();
        if (preferences.Cabinet.Texture is { } texture && _database.GridMedia.PathOf(texture) is null)
            throw new ArgumentException("Unknown texture.", nameof(preferences));
        Execute("""
            INSERT INTO music_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, ("$profile", profileId), ("$settings", JsonSerializer.Serialize(preferences)));
        _database.GridMedia.PruneUnused();
    }

    // ---- Helpers -----------------------------------------------------------------------------------------------

    private HashSet<string> KnownPaths()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT path FROM music_tracks;", connection);
        using var reader = command.ExecuteReader();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            paths.Add(reader.GetString(0));
        return paths;
    }

    private void Reorder(long playlistId, Action<List<long>> change)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        var tracks = new List<long>();
        using (var read = new SqliteCommand("SELECT track_id FROM music_playlist_tracks WHERE playlist_id=$playlist ORDER BY position;", connection, transaction))
        {
            read.Parameters.AddWithValue("$playlist", playlistId);
            using var reader = read.ExecuteReader();
            while (reader.Read())
                tracks.Add(reader.GetInt64(0));
        }
        change(tracks);
        using (var clear = new SqliteCommand("DELETE FROM music_playlist_tracks WHERE playlist_id=$playlist;", connection, transaction))
        {
            clear.Parameters.AddWithValue("$playlist", playlistId);
            clear.ExecuteNonQuery();
        }
        for (int position = 0; position < tracks.Count; position++)
        {
            using var insert = new SqliteCommand("INSERT INTO music_playlist_tracks(playlist_id, position, track_id) VALUES($playlist, $position, $track);", connection, transaction);
            insert.Parameters.AddWithValue("$playlist", playlistId);
            insert.Parameters.AddWithValue("$position", position);
            insert.Parameters.AddWithValue("$track", tracks[position]);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private IReadOnlySet<long> Ids(string sql, long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var ids = new HashSet<long>();
        while (reader.Read())
            ids.Add(reader.GetInt64(0));
        return ids;
    }

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        command.ExecuteNonQuery();
    }

    private static IReadOnlyList<MusicAlbum> ReadAlbums(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var albums = new List<MusicAlbum>();
        string? Text(int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
        while (reader.Read())
            albums.Add(new MusicAlbum(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
                (MusicKind)reader.GetInt32(5), Text(6), Text(7), Text(8), Text(9), reader.GetInt32(10), reader.GetInt64(11))
            {
                GameTitle = Text(12), GamePlatform = Text(13)
            });
        return albums;
    }

    private static IReadOnlyList<MusicTrack> ReadTracks(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var tracks = new List<MusicTrack>();
        while (reader.Read())
            tracks.Add(new MusicTrack(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3), reader.GetInt32(4),
                reader.GetInt32(5), reader.GetInt64(6), reader.GetString(7)));
        return tracks;
    }

    private string? TryImport(string? path)
    {
        if (path is null)
            return null;
        try { return _database.GridMedia.Import(path); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    private static string? Art(string folder, string[] names)
    {
        try
        {
            return Directory.EnumerateFiles(folder).Where(file => GridMedia.Extensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
                .Select(file => (File: file, Rank: Array.IndexOf(names, Path.GetFileNameWithoutExtension(file).ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", ""))))
                .Where(item => item.Rank >= 0).OrderBy(item => item.Rank).Select(item => item.File).FirstOrDefault();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    private static bool DiscFolder(string directory) => DiscNumber(directory) > 0 && DiscLabel(Path.GetFileName(directory));

    private static bool DiscLabel(string name)
    {
        string folded = name.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
        return new[] { "cd", "disc", "disk", "disco" }.Any(prefix => folded.StartsWith(prefix, StringComparison.Ordinal)
            && folded.Length > prefix.Length && folded[prefix.Length..].All(char.IsDigit));
    }

    private static int DiscNumber(string directory)
    {
        string name = Path.GetFileName(directory);
        if (!DiscLabel(name))
            return 1;
        string digits = new(name.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int disc) && disc is > 0 and < 100 ? disc : 1;
    }

    /// <summary>"03 - Title", "03. Title" or "03 Title" give the track number and the title.</summary>
    internal static (int Number, string Title) FromFileName(string name)
    {
        int index = 0;
        while (index < name.Length && char.IsDigit(name[index]))
            index++;
        if (index is 0 or > 4)
            return (0, name.Trim());
        int number = int.Parse(name.AsSpan(0, index), CultureInfo.InvariantCulture);
        string rest = name[index..].TrimStart(' ', '.', '-', '_', ')').Trim();
        return rest.Length == 0 ? (0, name.Trim()) : (number, rest);
    }

    private static string Year(string? date)
    {
        if (Clean(date) is not { } text)
            return "";
        for (int index = 0; index + 4 <= text.Length; index++)
            if (int.TryParse(text.AsSpan(index, 4), NumberStyles.None, CultureInfo.InvariantCulture, out int year) && year is >= 1900 and <= 2200)
                return year.ToString(CultureInfo.InvariantCulture);
        return "";
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Clip(string value, int limit = 300) => value.Length <= limit ? value : value[..limit];

    private static string Required(string value, int limit)
    {
        value = value.Trim();
        if (value.Length == 0)
            throw new ArgumentException("A name is required.");
        return Clip(value, limit);
    }

    private static string PlaylistName(string name)
    {
        name = name.Trim();
        if (name.Length is 0 or > NameLimit)
            throw new InvalidPlaylistNameException("name");
        return name;
    }

    private static string Like(string search) =>
        "%" + search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}
