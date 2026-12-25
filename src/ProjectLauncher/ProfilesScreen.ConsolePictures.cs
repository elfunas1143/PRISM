using Godot;
using ProjectLauncher.Core;

/// <summary>The pictures of the interfaces after a console, for the visual review («console-spectrum», «console-towers»…).</summary>
public partial class ProfilesScreen
{
    private async Task ConsolePictures(LauncherProfile profile, Dictionary<string, long> ids, string folder, string generated, string set,
        Func<string, double, Task> shot, Func<double, Task> wait)
    {
        var type = LauncherInterfaces.Consoles.First(item => ConsoleSlug(item) == set["console-".Length..]);
        foreach (var (_, id) in ids)
            _database.Resources.Import(id, ResourceKind.Background, Path.Combine(folder, "hero.jpg"));
        string trailer = Path.Combine(generated, "console-trailer.avi");
        SyntheticVideo.WriteAvi(trailer, 320, 180, 12, 20, audio: true, paint: (frame, x, y) => (x * 255 / 320) << 16 | (y * 255 / 180) << 8 | frame);
        foreach (string key in new[] { "ps2-05", "switch-01", "switch-02", "gamecube-01", "gamecube-02" })
            _database.Videos.AddLocal(ids[key], trailer, VideoKind.Trailer);
        // Some hours played, on several days and of several lengths.
        int turn = 0;
        foreach (var game in _library.ListAll(profile.Id).Take(14))
        {
            var start = DateTimeOffset.Now.AddDays(-turn * 1.7 - 0.2);
            long session = _database.Sessions.Begin(profile.Id, game.Id, start);
            _database.Sessions.Observe(session, new(start, start.AddMinutes(35 + turn * 53 % 400)));
            _database.Sessions.Close(session);
            turn++;
        }
        _store.CompleteTutorial(profile.Id, type);
        CloseAllWindows();
        _lastInput = InputKind.Controller;
        var chosen = _library.ListAll(profile.Id)[2];

        async Task Screen(string name, Func<ConsoleDeck, ConsolePage>? page, ConsolePreferences? look = null, double delay = 2, Func<ConsoleDeck, Task>? then = null)
        {
            _database.Consoles.SavePreferences(profile.Id, type, look ?? ConsolePreferences.Default);
            ShowConsole(profile, type, new([deck => deck.Skin.Main(), .. page is null ? Array.Empty<Func<ConsoleDeck, ConsolePage>>() : [page]]));
            await wait(delay);
            if (then is not null)
                await then(_consoleDeck!);
            await shot(name, 0.4);
        }

        await Screen("menu", null);
        await Screen("menu-2", null, new() { Scene = 1, Tone = 1, Detail = 1 });
        await Screen("juegos", deck => deck.Skin.Games(chosen.Id));
        var album = _database.Music.Albums().MaxBy(item => item.TrackCount)!;
        _music.Play([.. _database.Music.Tracks(album.Id).Select(track => track.Id)], 1);
        await Screen("musica", deck => deck.Skin.Music());
        await Screen("especial", deck => deck.Skin.Main().Special() ?? deck.Skin.Games().Special()!, delay: 3);
        if (type is LauncherInterface.Plaza or LauncherInterface.Bubbles)
            await Screen("especial-2", deck => type == LauncherInterface.Plaza ? new PlazaQuick(deck) : new BubblesGame(deck, chosen));
        await Screen("opciones", deck => ConsoleSheet.Of(deck, chosen));
        await Screen("ajustes", deck => new ConsoleSettings(deck));
        _music.Stop();
        long video = _database.Videos.List(ids["switch-01"])[0].Id;
        await Screen("traileres", deck => deck.Skin.Films(video, play: true));
        ShowConsole(profile, type);
        await wait(1);
        ShowUniversalMenu(profile, null);
        await shot("menu-lateral", 1);
        CloseUniversalMenu(instant: true);
        _store.UpdateSettings(profile.Id, profile.Settings with { Display = profile.Settings.Display with { HighContrast = true, TextPercent = 130 } });
        await Screen("contraste-menu", null);
        await Screen("contraste-juegos", deck => deck.Skin.Games(chosen.Id));
        await Screen("contraste-musica", deck => deck.Skin.Music());
        await Screen("contraste-especial", deck => deck.Skin.Main().Special() ?? deck.Skin.Games().Special()!);
    }
}
