using Godot;
using ProjectLauncher.Core;

/// <summary>The captures of the panel (2026-12-24), to compare with its canvas, with test art, albums and a generated trailer.</summary>
public partial class ProfilesScreen
{
    private async Task PanelGallery(LauncherProfile profile, Dictionary<string, long> ids, string folder, string generated, string set,
        Func<string, double, Task> shot, Func<double, Task> wait)
    {
        foreach (var (_, id) in ids.Where(item => item.Key.StartsWith("ps2-") || item.Key.StartsWith("switch-") || item.Key.StartsWith("gamecube-")))
        {
            _database.Resources.Import(id, ResourceKind.Icon, Path.Combine(folder, "header.jpg"));
            _database.Resources.Import(id, ResourceKind.Background, Path.Combine(folder, "hero.jpg"));
        }
        long chosen = ids["ps2-05"];
        string trailer = Path.Combine(generated, "panel-trailer.avi");
        SyntheticVideo.WriteAvi(trailer, 320, 180, 12, 20, audio: true, paint: (frame, x, y) => (x * 255 / 320) << 16 | (y * 255 / 180) << 8 | frame);
        foreach (string key in new[] { "ps2-05", "switch-01", "switch-02", "gamecube-01", "gamecube-02", "ps5-01", "n64-01" })
            _database.Videos.AddLocal(ids[key], trailer, VideoKind.Trailer);
        var began = DateTimeOffset.Now.AddDays(-1).AddHours(-1);
        long session = _database.Sessions.Begin(profile.Id, chosen, began);
        _database.Sessions.Observe(session, new SessionObservation(began, began.AddMinutes(140)));
        _database.Sessions.Close(session);
        _store.CompleteTutorial(profile.Id, LauncherInterface.Panel);
        CloseAllWindows();
        _lastInput = InputKind.Controller;

        async Task Screen(string name, PanelPlace? place, Action<PanelDeck>? then = null, double delay = 0.5)
        {
            ShowPanel(profile, place);
            var limit = Time.GetTicksMsec() + 30_000;
            while (!_panel!.Settled && Time.GetTicksMsec() < limit)
                await wait(0.1);
            if (then is not null)
            {
                then(_panel);
                await wait(0.3);
                while (!_panel.Settled && Time.GetTicksMsec() < limit)
                    await wait(0.1);
            }
            await shot(name, delay);
            float Peak(string bus) => AudioServer.GetBusPeakVolumeLeftDb(AudioServer.GetBusIndex(bus), 0);
            GD.Print($"Panel sound in {name}: ambience {(_panel.Sounds!.Sounding ? "on" : "off")}, {Peak(AmbientMusic.Bus):0} dB; focus {GetWindow().HasFocus()}.");
        }

        if (set == "panel")
        {
            await Screen("menu", null);
            await Screen("juegos", new([deck => new PanelMain(deck), deck => new PanelGames(deck, 0)]));
            await Screen("biblioteca", PanelLibraryAt(chosen), delay: 1.2);
            var game = _library.ListAll(profile.Id).Single(item => item.Id == chosen);
            await Screen("opciones", new([deck => new PanelMain(deck), deck => new PanelOptions(deck, game)]), delay: 1.2);
            await Screen("buscar", new([deck => new PanelMain(deck), deck => new PanelSearch(deck, "ps2-1")]));
            return;
        }
        if (set == "panelmenus")
        {
            await Menus();
            return;
        }
        await Screen("musica", new([deck => new PanelMain(deck), deck => new PanelMusic(deck, PanelMusicList.Soundtracks)]));
        var album = _database.Music.Albums().First(item => item.TrackCount > 3);
        _music.Play([.. _database.Music.Tracks(album.Id).Select(track => track.Id)], 1);
        await wait(1.5);
        await Screen("reproductor", new([deck => new PanelMain(deck), deck => new PanelPlayer(deck)]));
        _music.Stop();
        await Screen("videos", new([deck => new PanelMain(deck), deck => new PanelVideos(deck)]), delay: 1);
        await Screen("trailer", new([deck => new PanelMain(deck), deck => new PanelVideos(deck)]), deck => deck.Accept(), 1);
        await Screen("personalizar", new([deck => new PanelMain(deck), deck => new PanelSettings(deck, 5)]), deck =>
        {
            deck.Accept();
            deck.Page.Move(1, 0);
            deck.Page.Move(1, 0);
        });

        async Task Menus()
        {
            await Screen("ajustes", new([deck => new PanelMain(deck), deck => new PanelSettings(deck, 1)]));
            // What the rest of the launcher draws over the panel takes its look.
            ShowPanel(profile, PanelLibraryAt(chosen));
            await wait(3);
            ShowUniversalMenu(profile, null);
            await shot("menu-lateral-abierto", 1);
            CloseUniversalMenu(instant: true);
            ShowGameOptions(FrontInterface()!, _library.ListAll(profile.Id).Single(item => item.Id == chosen), _panel!.Canvas);
            await shot("menu-opciones", 1);
        }
    }
}
