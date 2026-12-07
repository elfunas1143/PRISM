using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Real YouTube verification, run on request with <c>scripts/YouTubeLive.ps1</c> (never by the regular tests, which
/// must not depend on the network). It drives the launcher's own code against YouTube with Creative Commons music by
/// Kevin MacLeod (CC BY), and only searches, without importing, a commercial game's soundtrack.
/// </summary>
public partial class ProfilesScreen
{
    private const string LiveVideo = "https://www.youtube.com/watch?v=NWqSeeMntTg";
    private const string LivePlaylist = "https://www.youtube.com/playlist?list=PLMT1u81EaOi0M5Sspw0ZR3lJVKr4Cl3Dr";

    private async Task RunYouTubeLiveCheck()
    {
        static void Ok(string text) => GD.Print($"LIVE OK: {text}");
        static void Need(bool passed, string text)
        {
            if (!passed)
                throw new InvalidOperationException("LIVE FAIL: " + text);
            Ok(text);
        }
        async Task Until(Func<bool> condition, double seconds)
        {
            for (double waited = 0; waited < seconds && !condition(); waited += 0.1)
                await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
        }
        async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        float Loudest() => _music.Spectrum().Max();

        try
        {
            if (_store.GetActiveProfile() is null)
                _store.CreateAndActivate("Live",
                new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid | LauncherInterface.Shelf | LauncherInterface.Xmb, LauncherInterface.Grid));
            var profile = _store.GetActiveProfile()!;
            _library.Import(new GameImport(GameSource.Cloud, "https://example.test/live-fixture", "Cloud", Title: "Action Cuts"));
            var game = _library.ListAll(profile.Id).Single(entry => entry.Title == "Action Cuts");

            // Tools, installed and updated through the launcher's own installer.
            string tool = YtDlpBackend.ManagedPath(_dataDirectory);
            string first = await YtDlpBackend.InstallAsync(YouTubeHttp, tool);
            Need(File.Exists(tool), $"yt-dlp {first} downloaded from GitHub and accepted after its SHA-256 check");
            string updated = await YtDlpBackend.InstallAsync(YouTubeHttp, tool);
            var backend = (YtDlpBackend)YouTube.Backend;
            Need(await backend.VersionAsync() == updated, $"the update replaces yt-dlp and the new copy runs ({updated})");
            string deno = await YtDlpBackend.InstallDenoAsync(YouTubeHttp, YtDlpBackend.DenoPath(_dataDirectory));
            Need(backend.HasDeno, $"Deno {deno} downloaded from GitHub, checked and used by yt-dlp");

            // Reading a video, a playlist and a YouTube Music album, with metadata and covers.
            var video = await YouTube.ReadAsync(LiveVideo);
            Need(video.Tracks.Count == 1 && video.EmbeddedCover is { Length: > 1000 }, $"single video read: \"{video.Title}\" by {video.Artist}, {video.Tracks[0].DurationMs / 1000} s, cover {video.EmbeddedExtension}");
            long videoAlbum = _database.Music.Import(video, MusicKind.Single);
            var playlist = await YouTube.ReadAsync(LivePlaylist);
            Need(playlist.Tracks.Count >= 10 && playlist.EmbeddedCover is not null && playlist.Tracks.All(track => track.DurationMs > 0),
                $"public playlist read: \"{playlist.Title}\", {playlist.Tracks.Count} songs, cover {playlist.EmbeddedExtension}");
            long playlistAlbum = _database.Music.Import(playlist, MusicKind.Album);
            Need(_database.Music.Album(playlistAlbum)!.Cover is not null && _database.Music.Album(videoAlbum)!.Cover is not null, "covers are stored with the albums");

            var found = await Soundtracks.SearchAsync("Kevin MacLeod Action Cuts", game.Title);
            var album = found.FirstOrDefault(candidate => candidate.Source == SoundtrackSource.YouTubeMusicAlbum && candidate.Title.Contains("Action Cuts", StringComparison.OrdinalIgnoreCase));
            Need(album is { TrackCount: > 10, Official: true }, $"YouTube Music album found by the soundtrack search: \"{album?.Title}\", {album?.TrackCount} songs, {album?.DurationMs / 60000} min, official={album?.Official}");
            // The search's preview plays a song of a result before anything is imported.
            string previewId = YouTubeLinks.VideoId(album!.Album!.Tracks[0].Path)!;
            _soundtrackPreview ??= CreatePreviewPlayer();
            string previewUrl = await YouTube.Backend.ResolveAudioAsync(previewId, CancellationToken.None);
            bool previewOpened = _soundtrackPreview.Open(previewUrl, loop: false);
            await Wait(3);
            Need(previewOpened && _soundtrackPreview.Active && _database.Music.Albums().All(item => !item.Title.Contains("Action Cuts", StringComparison.Ordinal)),
                $"a search result is previewed from YouTube before importing: \"{album.Album.Tracks[0].Title}\" (opened={previewOpened}, active={_soundtrackPreview.Active})");
            StopSoundtrackPreview();
            var albumProposal = await Soundtracks.Providers[0].ReadAsync(album!, CancellationToken.None);
            long musicAlbum = _database.Music.Import(albumProposal with { Suggested = MusicKind.Game }, MusicKind.Game);
            _database.Music.LinkGame(game.Id, musicAlbum);
            Need(_database.Music.GameAlbums(game.Id).Single().Id == musicAlbum && _database.Music.Album(musicAlbum)!.Cover is not null,
                "the chosen YouTube Music album is imported with its cover and associated with the game");
            Need(_database.Music.Import(albumProposal, MusicKind.Game) == musicAlbum && _database.Music.Tracks(musicAlbum).Count == album!.TrackCount,
                "importing the same album again does not duplicate it");

            // YouTube Music songs ("- Topic" art tracks) stream in the library too, at the first attempt.
            _music.Play(_database.Music.Tracks(musicAlbum).Take(2).Select(track => track.Id).ToArray());
            await Until(() => _music.Playing && _music.PositionMs > 3000 || _music.Error is not null, 40);
            Need(_music.Playing && _music.Error is null && _music.PositionMs > 3000 && _music.Track?.Id == _database.Music.Tracks(musicAlbum)[0].Id,
                $"the imported YouTube Music album streams in the library: \"{_music.Track?.Title}\" at {_music.PositionMs / 1000} s");
            _music.Stop();
            var chrono = await Soundtracks.SearchAsync("Chrono Trigger original soundtrack", "Chrono Trigger");
            Need(chrono.Count >= 5 && chrono.Any(candidate => candidate.Source == SoundtrackSource.YouTubeMusicAlbum) && chrono.Any(candidate => candidate.Source == SoundtrackSource.YouTubePlaylist),
                $"a commercial game's search lists {chrono.Count} candidates (search only, nothing imported); first: \"{chrono[0].Title}\" ({chrono[0].Source}, official={chrono[0].Official}); "
                + $"official albums: {chrono.Count(candidate => candidate.Official)}; alternative versions marked: {chrono.Count(candidate => candidate.Variants.Count > 0)}");
            for (int index = 0; index < Math.Min(6, chrono.Count); index++)
                GD.Print($"LIVE INFO: {index + 1}. {chrono[index].Title} — {chrono[index].Artist} · {chrono[index].Source} · official={chrono[index].Official} · score {chrono[index].Score}");

            // Streaming without a visible player, song changes, pause, resume and seeking.
            var songs = _database.Music.Tracks(playlistAlbum);
            _music.Play(songs.Select(track => track.Id).ToArray());
            await Until(() => _music.Playing, 60);
            Need(_music.Playing && YouTubeLinks.IsStream(_music.Track!.Path), $"streaming starts: \"{_music.Track?.Title}\"");
            await Until(() => _music.PositionMs > 4000, 30);
            float loudest = 0;
            for (int sample = 0; sample < 20; sample++)
            {
                loudest = Math.Max(loudest, Loudest());
                await Wait(0.1);
            }
            Need(_music.PositionMs > 4000 && loudest > 0.05f, $"the stream is decoded and feeds the visualizers (position {_music.PositionMs / 1000} s, loudest band {loudest:0.00})");
            string firstSong = _music.Track!.Title;
            _music.Next();
            await Until(() => _music.Playing && _music.Track?.Title != firstSong && _music.PositionMs > 1000, 60);
            Need(_music.Playing && _music.Track?.Title != firstSong, $"the next song streams: \"{_music.Track?.Title}\"");
            _music.Pause();
            long paused = _music.PositionMs;
            await Wait(1.5);
            Need(!_music.Playing && Math.Abs(_music.PositionMs - paused) < 300, "pause holds the position");
            _music.Resume();
            await Wait(2);
            Need(_music.Playing && _music.PositionMs > paused + 1000, "resume continues the stream");
            _music.Seek(60_000);
            await Wait(3);
            Need(_music.Playing && _music.PositionMs is > 60_000 and < 70_000, $"seeking jumps within the stream ({_music.PositionMs / 1000} s)");

            // The three interfaces, the turntable, the visualizer and the quick menu while a stream plays.
            ShowGrid(profile);
            await Wait(0.5);
            Need(_music.Playing, "the stream keeps playing in the Grid");
            ShowShelf(profile);
            await Wait(1);
            Need(_music.Playing && FindChildrenIn<Node3D>(_interfaceBrowser!).Any(node => node.Name == "ShelfTurntable")
                && FindChildrenIn<Node3D>(_interfaceBrowser!).Any(node => node.Name.ToString().StartsWith("ShelfSleeve", StringComparison.Ordinal)),
                "the Shelf shows the turntable and the YouTube albums as records while the stream plays");
            ShowXmb(profile, XmbAlbumsKey);
            await Wait(1);
            var now = FindChildrenIn<Control>(_interfaceBrowser!).Single(node => node.Name == "XmbNowPlaying");
            Need(_music.Playing && now.Visible && FindChildrenIn<Control>(_interfaceBrowser!).Single(node => node.Name == "XmbVisualizer").Visible,
                $"the XMB shows the player line and the visualizer: {string.Join(" ", FindChildrenIn<Label>(now).Select(label => label.Text).Prepend((now as Label)?.Text ?? ""))}");
            ShowMusicQuickMenu(profile);
            await Wait(0.3);
            var quick = GetChildren().OfType<PopupPanel>().Single(panel => panel.Name == "MusicQuickMenu");
            var toggle = FindChildrenIn<Button>(quick).Single(button => button.Name == "MusicToggle");
            toggle.EmitSignal(BaseButton.SignalName.Pressed);
            Need(!_music.Playing, "the quick menu pauses the stream");
            toggle.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(1);
            Need(_music.Playing, "the quick menu resumes the stream");
            quick.Hide();
            _music.Stop();

            // Downloads keep YouTube's best audio as it is.
            var videoTrack = _database.Music.Tracks(videoAlbum).Single();
            var formats = await backend.AudioFormatsAsync(YouTubeLinks.VideoId(videoTrack.Path)!);
            await YouTube.DownloadTrackAsync(videoTrack.Id);
            string file = _database.Music.Track(videoTrack.Id)!.Path;
            var best = formats.Formats.MaxBy(format => format.Bitrate);
            long size = new FileInfo(file).Length;
            Need(File.Exists(file) && formats.Chosen == best.Id && Path.GetExtension(file).TrimStart('.') == best.Extension && (best.Size == 0 || best.Size == size),
                $"one song downloaded at the best audio offered without re-encoding: format {best.Id} ({best.Extension}, {best.Bitrate:0} kbps), {size} bytes"
                + $"{(best.Size == size ? " = YouTube's size for that format" : "")}; offered: {string.Join(", ", formats.Formats.Select(format => $"{format.Id} {format.Extension} {format.Bitrate:0}"))}");
            int saved = await YouTube.DownloadAlbumAsync(playlistAlbum);
            var downloaded = _database.Music.Tracks(playlistAlbum);
            Need(saved == songs.Count && downloaded.All(track => !YouTubeLinks.IsStream(track.Path) && File.Exists(track.Path)),
                $"the whole playlist downloaded: {saved} songs, {downloaded.Sum(track => new FileInfo(track.Path).Length) / 1_048_576.0:0.0} MB in {Path.GetDirectoryName(downloaded[0].Path)}");

            // Without a connection: downloads play, streams and searches explain the problem.
            var offline = new Dictionary<string, string> { ["HTTPS_PROXY"] = "http://127.0.0.1:9", ["HTTP_PROXY"] = "http://127.0.0.1:9", ["ALL_PROXY"] = "http://127.0.0.1:9" };
            YouTubeBackendOverride = new YtDlpBackend(tool, YouTubeHttp, YtDlpBackend.DenoPath(_dataDirectory), offline);
            _music.Play(downloaded.Select(track => track.Id).ToArray());
            await Until(() => _music.Playing && _music.PositionMs > 2000, 20);
            Need(_music.Playing && !YouTubeLinks.IsStream(_music.Track!.Path), "downloaded songs play without a connection");
            _music.Play(_database.Music.Tracks(musicAlbum).Take(1).Select(track => track.Id).ToArray());
            await Until(() => _music.Error is not null, 120);
            Need(_music.Error is not null && !_music.Playing, "a streamed song without a connection is reported and skipped");
            string offlineError = "";
            try { await YouTube.ReadAsync(LivePlaylist); }
            catch (YouTubeException error) { offlineError = error.Message; }
            Need(offlineError.Length > 0, $"reading without a connection explains the problem: {offlineError}");
            string searchError = "";
            try { await Soundtracks.SearchAsync("Chrono Trigger", "Chrono Trigger"); }
            catch (YouTubeException error) { searchError = error.Message; }
            Need(searchError.Length > 0, $"searching without a connection explains the problem: {searchError}");
            YouTubeBackendOverride = null;
            _music.Stop();

            string unavailable = "";
            try { await YouTube.ReadAsync("https://www.youtube.com/watch?v=aaaaaaaaaaa"); }
            catch (YouTubeException error) { unavailable = error.Message; }
            Need(unavailable.Contains("unavailable", StringComparison.OrdinalIgnoreCase) || unavailable.Contains("not available", StringComparison.OrdinalIgnoreCase)
                || unavailable.Contains("does not exist", StringComparison.OrdinalIgnoreCase), $"an unavailable video is explained (with the connection back): {unavailable}");

            GD.Print("PROJECT_LAUNCHER_YOUTUBE_LIVE_OK");
        }
        catch (Exception error)
        {
            GD.PrintErr($"LIVE ERROR: {error}");
        }
        finally
        {
            YouTubeBackendOverride = null;
            GetTree().Quit();
        }
    }
}
