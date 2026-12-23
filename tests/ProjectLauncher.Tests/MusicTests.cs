using ProjectLauncher.Core;
using ProjectLauncher.Vlc;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class MusicTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-music-test-");

    [Theory]
    [InlineData("Final Fantasy VII Original Soundtrack", "", "", 20, MusicKind.OtherMedia)]
    [InlineData("Final Fantasy VII Original Soundtrack", "Video Game", "", 20, MusicKind.Game)]
    [InlineData("Cowboy Bebop OST", "Anime", "", 18, MusicKind.Anime)]
    [InlineData("Interstellar (Original Motion Picture Soundtrack)", "", "", 16, MusicKind.Movie)]
    [InlineData("Stranger Things Season 1", "Soundtrack", "", 30, MusicKind.Series)]
    [InlineData("Some Musical OST", "", "", 12, MusicKind.OtherMedia)]
    [InlineData("Live at Wembley", "Rock", "", 15, MusicKind.Concert)]
    [InlineData("Greatest Hits", "Pop", "", 18, MusicKind.Compilation)]
    [InlineData("Song", "Pop", "", 1, MusicKind.Single)]
    [InlineData("Four Songs", "Pop", "", 4, MusicKind.Ep)]
    [InlineData("Abbey Road", "Rock", "", 17, MusicKind.Album)]
    [InlineData("Untitled", "", @"D:\Music\Video Game Music\Zelda", 10, MusicKind.Game)]
    public void KindsAreSuggestedFromWordsAndTrackCount(string title, string genre, string folder, int tracks, MusicKind expected)
    {
        Assert.Equal(expected, MusicKinds.Suggest(title, genre, folder, tracks));
        Assert.Equal(expected <= MusicKind.OtherMedia ? MusicSection.Soundtracks : MusicSection.Albums, expected.Section());
    }

    [Fact]
    public void ScanningGroupsAlbumsFindsArtAndLeavesKnownFilesOut()
    {
        var (database, _) = Library();
        string root = Folder("Music");
        string game = Folder(@"Music\Chrono Trigger OST");
        Touch(Path.Combine(game, "01 - Prelude.mp3"));
        Touch(Path.Combine(game, "02. Main Theme.flac"));
        File.WriteAllBytes(Path.Combine(game, "Cover.png"), Png());
        File.WriteAllBytes(Path.Combine(game, "back.png"), Png());
        File.WriteAllBytes(Path.Combine(game, "vinyl.png"), Png());
        string set = Folder(@"Music\Double Album");
        Touch(Path.Combine(Folder(@"Music\Double Album\CD1"), "01 One.ogg"));
        Touch(Path.Combine(Folder(@"Music\Double Album\CD2"), "01 Two.ogg"));
        Touch(Path.Combine(root, "notes.txt"));
        var probe = new FakeProbe
        {
            [Path.Combine(game, "02. Main Theme.flac")] = new("Chrono Trigger", "Yasunori Mitsuda", null, "Chrono Trigger OST", "Game", "1995-03-11", 2, 0, 180_000)
        };

        var proposals = database.Music.Scan(root, subfolders: true, probe);
        Assert.Equal(2, proposals.Count);
        var chrono = proposals.Single(item => item.Title == "Chrono Trigger OST");
        Assert.Equal(MusicKind.Game, chrono.Suggested);
        Assert.Equal(("Yasunori Mitsuda", "1995"), (chrono.Artist, chrono.Year));
        Assert.Equal(["Prelude", "Chrono Trigger"], chrono.Tracks.Select(track => track.Title).ToArray());
        Assert.Equal([1, 2], chrono.Tracks.Select(track => track.Number).ToArray());
        Assert.NotNull(chrono.Cover);
        Assert.NotNull(chrono.Back);
        Assert.NotNull(chrono.Vinyl);
        Assert.Null(chrono.Cd);
        var both = proposals.Single(item => item.Title == "Double Album");
        Assert.Equal([1, 2], both.Tracks.Select(track => track.Disc).ToArray());
        Assert.Equal(set, both.Folder);

        long album = database.Music.Import(chrono, MusicKind.Game);
        Assert.Throws<ArgumentOutOfRangeException>(() => database.Music.Import(both, (MusicKind)42));
        var stored = database.Music.Album(album)!;
        Assert.Equal((MusicKind.Game, 2, 180_000L), (stored.Kind, stored.TrackCount, stored.DurationMs));
        Assert.NotNull(database.GridMedia.PathOf(stored.Cover!));
        // A second scan only proposes what is not yet in the library.
        Assert.Equal(["Double Album"], database.Music.Scan(root, true, probe).Select(item => item.Title).ToArray());
        Assert.Throws<DirectoryNotFoundException>(() => database.Music.Scan(Path.Combine(root, "missing"), true, probe));
    }

    [Fact]
    public void ReclassifyingMovesStatisticsAndPlaylistsMixSections()
    {
        var (database, profile) = Library();
        var music = database.Music;
        long ost = Import(database, "Halo OST", "Marty O'Donnell", MusicKind.Game, "Halo", "Truth and Reconciliation");
        long rock = Import(database, "Nevermind", "Nirvana", MusicKind.Album, "Breed", "Lithium");
        var ostTracks = music.Tracks(ost);
        var rockTracks = music.Tracks(rock);

        music.RecordListening(profile, ostTracks[0].Id, 200, counted: true);
        music.RecordListening(profile, ostTracks[0].Id, 100, counted: true);
        music.RecordListening(profile, rockTracks[1].Id, 40, counted: true);
        music.RecordListening(profile, rockTracks[0].Id, 10, counted: false);
        var soundtracks = music.Statistics(profile, MusicSection.Soundtracks);
        var albums = music.Statistics(profile, MusicSection.Albums);
        Assert.Equal((2, 300L), (soundtracks.Plays, soundtracks.Seconds));
        Assert.Equal((1, 50L), (albums.Plays, albums.Seconds));
        Assert.Equal("Halo", soundtracks.Tracks.Single().Name);
        Assert.Equal(["Lithium", "Breed"], albums.Tracks.Select(item => item.Name).ToArray());
        Assert.Equal("Nirvana", albums.Artists.Single().Name);

        // A song heard from a playlist counts in its album's section; a playlist mixes both sections.
        long mix = music.CreatePlaylist(profile, "Mezcla");
        Assert.Throws<InvalidPlaylistNameException>(() => music.CreatePlaylist(profile, "mezcla"));
        Assert.Throws<InvalidPlaylistNameException>(() => music.CreatePlaylist(profile, " "));
        music.AddToPlaylist(mix, [rockTracks[0].Id, ostTracks[1].Id, rockTracks[0].Id]);
        Assert.Equal([rockTracks[0].Id, ostTracks[1].Id, rockTracks[0].Id], music.PlaylistTracks(mix).Select(track => track.Id).ToArray());
        music.MoveInPlaylist(mix, 2, 0);
        music.RemoveFromPlaylist(mix, 1);
        Assert.Equal([rockTracks[0].Id, ostTracks[1].Id], music.PlaylistTracks(mix).Select(track => track.Id).ToArray());
        Assert.Equal(2, music.Playlists(profile).Single().TrackCount);

        // Reclassifying an album moves its statistics to the other section.
        var album = music.Album(rock)!;
        music.UpdateAlbum(rock, album.Title, album.Artist, "1991", "Grunge", MusicKind.Movie);
        Assert.Equal((3, 350L), (music.Statistics(profile, MusicSection.Soundtracks).Plays, music.Statistics(profile, MusicSection.Soundtracks).Seconds));
        Assert.Equal(0, music.Statistics(profile, MusicSection.Albums).Plays);
        Assert.Equal([ost, rock], music.Albums(MusicSection.Soundtracks).Select(item => item.Id).Order().ToArray());
        Assert.Empty(music.Albums(MusicSection.Albums));
        Assert.Equal([rock], music.Albums(search: "lith").Select(item => item.Id).ToArray());
        Assert.Equal(["Lithium"], music.SearchTracks("lith").Select(track => track.Title).ToArray());

        // Favourites belong to the profile.
        long other = database.Profiles.CreateAndActivate("Other", Settings);
        music.SetFavoriteAlbum(profile, ost, true);
        music.SetFavoriteTrack(profile, rockTracks[1].Id, true);
        Assert.Equal([ost], music.FavoriteAlbums(profile).ToArray());
        Assert.Empty(music.FavoriteAlbums(other));
        music.SetFavoriteTrack(profile, rockTracks[1].Id, false);
        Assert.Empty(music.FavoriteTracks(profile));
        Assert.Equal(0, music.Statistics(other, MusicSection.Soundtracks).Plays);

        Assert.True(MusicStore.CountsAsPlay(30_000, 600_000));
        Assert.True(MusicStore.CountsAsPlay(10_000, 20_000));
        Assert.False(MusicStore.CountsAsPlay(9_000, 20_000));

        // Deleting an album keeps the files and removes its songs from playlists and statistics.
        music.DeleteAlbum(rock);
        Assert.Single(music.PlaylistTracks(mix));
        Assert.Equal(2, music.Statistics(profile, MusicSection.Soundtracks).Plays);
        Assert.True(File.Exists(rockTracks[0].Path));
    }

    [Fact]
    public void ArtAndPreferencesAreValidatedBackedUpAndReset()
    {
        var (database, profile) = Library();
        var music = database.Music;
        long album = Import(database, "Album", "Artist", MusicKind.Album, "Song");
        string image = Path.Combine(_temp.FullName, "front.png");
        File.WriteAllBytes(image, Png());
        music.SetArt(album, MusicArt.Cover, image);
        string cover = music.Album(album)!.Cover!;
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.NotNull(database.GridMedia.PathOf(cover));

        Assert.Equal(MusicPreferences.Default, music.GetPreferences(profile));
        Assert.Throws<ArgumentException>(() => music.SavePreferences(profile, MusicPreferences.Default with { Volume = 101 }));
        Assert.Throws<ArgumentException>(() => music.SavePreferences(profile, MusicPreferences.Default with { Cabinet = new("123456", ShelfMaterial.Wood, "missing.png") }));
        music.SavePreferences(profile, MusicPreferences.Default with
        {
            Volume = 40, Shuffle = true, Repeat = MusicRepeat.One, Visualizer = MusicVisualizer.Tunnel, AutoVisualizer = true, PauseForGames = false
        });
        // The cabinet texture is kept by the media cleanup while the preferences use it.
        string wood = database.GridMedia.Import(image);
        music.SavePreferences(profile, music.GetPreferences(profile) with { Cabinet = new("123456", ShelfMaterial.Metal, wood) });
        Assert.NotNull(database.GridMedia.PathOf(wood));
        Assert.Equal(ShelfMaterial.Metal, music.GetPreferences(profile).Cabinet.Material);
        music.SavePreferences(profile, music.GetPreferences(profile) with { Cabinet = MusicPreferences.Default.Cabinet });
        Assert.True(wood == cover || database.GridMedia.PathOf(wood) is null);
        Assert.Equal((40, MusicRepeat.One, MusicVisualizer.Tunnel), (music.GetPreferences(profile).Volume, music.GetPreferences(profile).Repeat, music.GetPreferences(profile).Visualizer));
        // 2026-12-14: the colour chosen for each album's record, kept as six lowercase hexadecimal digits.
        music.SavePreferences(profile, music.GetPreferences(profile) with { VinylColors = new() { [album] = "#A01E2B", [album + 99] = "#fc0" } });
        Assert.Equal("a01e2b", music.GetPreferences(profile).VinylColors[album]);
        Assert.Equal("ffcc00", music.GetPreferences(profile).VinylColors[album + 99]);
        Assert.Equal(40, music.GetPreferences(profile).Volume);
        Assert.Throws<ArgumentException>(() => music.SavePreferences(profile, music.GetPreferences(profile) with { VinylColors = new() { [album] = "red" } }));
        Assert.Null(MusicPreferences.NormalizeHex("#12345"));

        string backup = Path.Combine(_temp.FullName, "music" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        music.SetArt(album, MusicArt.Cover, null);
        Assert.Null(database.GridMedia.PathOf(cover));
        database.Backups.Restore(backup);
        Assert.Equal(cover, music.Album(album)!.Cover);
        database.Backups.Reset();
        Assert.Empty(music.Albums());
    }

    [Fact]
    public void TheQueueShufflesRepeatsAndKeepsTheOrderItWasGiven()
    {
        var queue = new MusicQueue(seed: 7);
        queue.Play([10, 20, 30, 40], start: 1);
        Assert.Equal(20, queue.CurrentTrack);
        Assert.True(queue.Next());
        Assert.Equal(30, queue.CurrentTrack);
        queue.Repeat = MusicRepeat.Off;
        Assert.True(queue.Next());
        Assert.False(queue.Next());
        queue.Repeat = MusicRepeat.All;
        Assert.True(queue.Next());
        Assert.Equal(10, queue.CurrentTrack);
        Assert.True(queue.Previous());
        Assert.Equal(40, queue.CurrentTrack);

        queue.Repeat = MusicRepeat.One;
        Assert.True(queue.Next(automatic: true));
        Assert.Equal(40, queue.CurrentTrack);
        Assert.True(queue.Next());
        Assert.Equal(10, queue.CurrentTrack);

        queue.Repeat = MusicRepeat.All;
        queue.SetShuffle(true);
        Assert.Equal(10, queue.CurrentTrack);
        var heard = new List<long> { queue.CurrentTrack!.Value };
        for (int step = 0; step < 3; step++)
        {
            queue.Next();
            heard.Add(queue.CurrentTrack!.Value);
        }
        Assert.Equal([10, 20, 30, 40], heard.Order().ToArray());
        // The Grid's queue lists the order of play: choosing a song there moves along it, not along the album.
        queue.JumpTo(0);
        if (queue.Upcoming.Count > 2)
        {
            long chosen = queue.Upcoming[2];
            queue.JumpAhead(2);
            Assert.Equal(chosen, queue.CurrentTrack);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.JumpAhead(queue.Upcoming.Count));
        queue.SetShuffle(false);
        Assert.Equal([10, 20, 30, 40], queue.Tracks.ToArray());

        queue.JumpTo(1);
        queue.PlayNext(99);
        queue.Next();
        Assert.Equal(99, queue.CurrentTrack);
        queue.Enqueue([50]);
        Assert.Equal(50, queue.Tracks[^1]);
        queue.RemoveAt(queue.Current);
        Assert.Equal(30, queue.CurrentTrack);
        queue.Clear();
        Assert.Null(queue.CurrentTrack);
        Assert.False(queue.Next());
    }

    [Fact]
    public async Task LibVlcReadsLengthAndDecodesStereoSamples()
    {
        string path = Path.Combine(_temp.FullName, "tone.wav");
        WriteTone(path, seconds: 1);
        var tags = new VlcAudioProbe().Read(path);
        Assert.NotNull(tags);
        Assert.InRange(tags.DurationMs, 900, 1100);
        // An untagged file has no title of its own: the scan derives one from the file name.
        Assert.Null(tags.Title);

        using var decoder = new VlcAudioDecoder();
        Assert.True(decoder.Open(path));
        var left = new float[4096];
        var right = new float[4096];
        int frames = 0;
        float peak = 0;
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!decoder.Ended && DateTime.UtcNow < deadline)
        {
            int read = decoder.Read(left, right, left.Length);
            for (int index = 0; index < read; index++)
                peak = Math.Max(peak, Math.Abs(left[index]));
            frames += read;
            if (read == 0)
                await Task.Delay(20);
        }
        Assert.False(decoder.Failed);
        Assert.InRange(frames, VlcAudioDecoder.SampleRate * 9 / 10, VlcAudioDecoder.SampleRate * 11 / 10);
        Assert.InRange(peak, 0.1f, 0.2f);
    }

    internal static void WriteTone(string path, int seconds)
    {
        const int rate = 16000;
        int size = rate * seconds * sizeof(short);
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + size);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(size);
        for (int index = 0; index < rate * seconds; index++)
            writer.Write((short)(Math.Sin(2 * Math.PI * 440 * index / rate) * 5000));
    }

    [Fact]
    public void PlaylistsHaveTheirOwnImageOrAMosaicOfTheirCovers()
    {
        var (database, profile) = Library();
        var music = database.Music;
        var albums = Enumerable.Range(0, 5).Select(index => Import(database, $"Album {index}", "Artist", MusicKind.Album, "One", "Two")).ToArray();
        string image = Path.Combine(_temp.FullName, "cover.png");
        File.WriteAllBytes(image, Png());
        foreach (long album in albums[..4])
            music.SetArt(album, MusicArt.Cover, image);
        long playlist = music.CreatePlaylist(profile, "Mix");
        // Two songs of the first album, then one of each other: the mosaic takes each album once, in order, up to four.
        music.AddToPlaylist(playlist, music.Tracks(albums[0]).Select(track => track.Id));
        music.AddToPlaylist(playlist, albums[1..].Select(album => music.Tracks(album)[0].Id));
        var covers = music.MosaicCovers(music.PlaylistTracks(playlist));
        // The same image imported four times is one stored file, so the mosaic has it once.
        Assert.Single(covers);
        Assert.Empty(music.MosaicCovers([]));

        Assert.Null(music.Playlists(profile).Single().Image);
        music.SetPlaylistImage(profile, playlist, image);
        string own = music.Playlists(profile).Single().Image!;
        Assert.NotNull(database.GridMedia.PathOf(own));
        Assert.Equal(0, database.GridMedia.PruneUnused());
        music.SetPlaylistImage(profile, playlist, null);
        Assert.Null(music.Playlists(profile).Single().Image);
    }

    [Fact]
    public void TheTurntableModelIsSavedAndValidated()
    {
        var (database, profile) = Library();
        var music = database.Music;
        Assert.Equal(TurntableStyle.Classic, music.GetPreferences(profile).Turntable);
        Assert.Equal(3, Enum.GetValues<TurntableStyle>().Length);
        music.SavePreferences(profile, MusicPreferences.Default with { Turntable = TurntableStyle.Retro });
        Assert.Equal(TurntableStyle.Retro, music.GetPreferences(profile).Turntable);
        Assert.Throws<ArgumentException>(() => music.SavePreferences(profile, MusicPreferences.Default with { Turntable = (TurntableStyle)7 }));
        Assert.Equal(TurntableStyle.Retro, music.GetPreferences(profile).Turntable);
    }

    [Fact]
    public void ThePlayerColoursComeFromTheCover()
    {
        // A cover half deep red, half black: a dark red background and a light red accent that reads on it.
        const int side = 40;
        var pixels = new byte[side * side * 4];
        for (int index = 0; index < side * side; index++)
        {
            bool red = index % side < side / 2;
            pixels[index * 4] = (byte)(red ? 200 : 5);
            pixels[index * 4 + 1] = (byte)(red ? 20 : 5);
            pixels[index * 4 + 2] = (byte)(red ? 30 : 5);
            pixels[index * 4 + 3] = 255;
        }
        var palette = CoverPalette.From(pixels, side, side);
        Assert.True(palette.Accent.R > palette.Accent.G + 0.2f && palette.Accent.Luminance >= 0.3f);
        Assert.True(palette.Background.Luminance <= 0.23f && palette.Background.R > palette.Background.B);
        Assert.True(palette.Deep.Luminance < palette.Background.Luminance);
        Assert.Equal(CoverPalette.Neutral, CoverPalette.From(new byte[16], 2, 2));
        Assert.Equal(CoverPalette.Neutral, CoverPalette.From([], 0, 0));
    }

    [Fact]
    public void CoverSwatchesGiveTheDistinctColoursOfACoverMostFrequentFirst()
    {
        const int side = 40;
        var pixels = new byte[side * side * 4];
        for (int index = 0; index < side * side; index++)
        {
            int column = index % side;
            // Half red, a quarter blue, a quarter near-red that must not count as another colour.
            (byte r, byte g, byte b) = column < 20 ? ((byte)200, (byte)20, (byte)30) : column < 30 ? ((byte)20, (byte)40, (byte)210) : ((byte)205, (byte)24, (byte)36);
            (pixels[index * 4], pixels[index * 4 + 1], pixels[index * 4 + 2], pixels[index * 4 + 3]) = (r, g, b, 255);
        }
        var swatches = CoverPalette.Swatches(pixels, side, side);
        Assert.Equal(2, swatches.Count);
        Assert.True(swatches[0].R > 0.7f && swatches[1].B > 0.7f);
        Assert.Empty(CoverPalette.Swatches([], 0, 0));
    }

    private long Import(LauncherDatabase database, string title, string artist, MusicKind kind, params string[] songs)
    {
        string folder = Folder(Path.Combine("lib", title));
        var tracks = songs.Select((song, index) =>
        {
            string path = Path.Combine(folder, $"{index + 1:00} {song}.mp3");
            Touch(path);
            return new MusicTrackProposal(path, song, artist, 1, index + 1, 200_000);
        }).ToArray();
        return database.Music.Import(new MusicAlbumProposal(folder, title, artist, "", "", kind, tracks, null, null, null, null), kind);
    }

    private static readonly ProfileSettings Settings = new(LauncherLanguage.Spanish, LauncherInterface.All, LauncherInterface.Grid);

    private (LauncherDatabase Database, long Profile) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        return (database, database.Profiles.CreateAndActivate("Main", Settings));
    }

    private string Folder(string relative) => Directory.CreateDirectory(Path.Combine(_temp.FullName, relative)).FullName;

    private static void Touch(string path) => File.WriteAllText(path, "audio");

    private static byte[] Png() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed class FakeProbe : Dictionary<string, AudioTags>, IAudioProbe
    {
        public FakeProbe() : base(StringComparer.OrdinalIgnoreCase) { }
        public AudioTags? Read(string path) => TryGetValue(path, out var tags) ? tags : null;
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
