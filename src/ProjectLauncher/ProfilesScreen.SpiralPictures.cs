using Godot;
using ProjectLauncher.Core;

/// <summary>The pictures of «Espiral» for the visual review.</summary>
public partial class ProfilesScreen
{
    private async Task SpiralPictures(LauncherProfile profile, Dictionary<string, long> ids, string folder, string generated, string set,
        Func<string, double, Task> shot, Func<double, Task> wait)
    {
        foreach (var (_, id) in ids)
            _database.Resources.Import(id, ResourceKind.Background, Path.Combine(folder, "hero.jpg"));
        string trailer = Path.Combine(generated, "spiral-trailer.avi");
        SyntheticVideo.WriteAvi(trailer, 320, 180, 12, 20, audio: true, paint: (frame, x, y) => (x * 255 / 320) << 16 | (y * 255 / 180) << 8 | frame);
        foreach (string key in new[] { "ps2-05", "switch-01", "switch-02", "gamecube-01", "gamecube-02" })
            _database.Videos.AddLocal(ids[key], trailer, VideoKind.Trailer);
        _store.CompleteTutorial(profile.Id, LauncherInterface.Spiral);
        CloseAllWindows();
        _lastInput = InputKind.Controller;
        var chosen = _library.ListAll(profile.Id)[1];

        async Task Screen(string name, Func<SpiralDeck, SpiralPage>? page, SpiralPreferences? look = null, double delay = 2.5, Func<SpiralDeck, Task>? then = null)
        {
            _database.Spiral.SavePreferences(profile.Id, look ?? SpiralPreferences.Default);
            ShowSpiral(profile, new([deck => new SpiralMain(deck), .. page is null ? Array.Empty<Func<SpiralDeck, SpiralPage>>() : [page]]));
            await wait(delay);
            if (then is not null)
                await then(_spiral!);
            await shot(name, 0.5);
        }

        switch (set)
        {
            case "spiral":
                await Screen("menu", null);
                await Screen("juegos", deck => new SpiralGames(deck, chosen.Id), new() { Mode = SpiralCardMode.Pet });
                await Screen("opciones", deck => SpiralSheet.Of(deck, chosen, ""), new() { Mode = SpiralCardMode.Minigame });
                await Screen("archivo", deck => new SpiralFile(deck, chosen.Id));
                await Screen("tarjeta", null, new() { Mode = SpiralCardMode.Minigame }, 1, async deck =>
                {
                    deck.OpenCard();
                    deck.Card.Press();
                    await wait(0.6);
                });
                break;
            case "spiralmedia":
                var album = _database.Music.Albums().MaxBy(item => item.TrackCount)!;
                _music.Play([.. _database.Music.Tracks(album.Id).Select(track => track.Id)], 1);
                await Screen("musica", deck => new SpiralMusic(deck), new() { Mode = SpiralCardMode.Music });
                await Screen("playlists", deck => new SpiralMusic(deck, new("playlists")), new() { Mode = SpiralCardMode.Music });
                _music.Stop();
                long video = _database.Videos.List(ids["switch-01"])[0].Id;
                await Screen("traileres", deck => new SpiralFilms(deck, video, play: true), null, 3);
                await Screen("pantalla-completa", deck => new SpiralFilms(deck, video, play: true), null, 2, async deck =>
                {
                    deck.Canvas.Choose("full");
                    await wait(0.2);
                    deck.Canvas.Press();
                    await wait(0.3);
                });
                _store.UpdateSettings(profile.Id, profile.Settings with { Display = profile.Settings.Display with { HighContrast = true, TextPercent = 130 } });
                await Screen("contraste", deck => new SpiralMusic(deck), new() { Mode = SpiralCardMode.Clock });
                break;
            default:
                await Screen("ajustes", deck => new SpiralSettings(deck));
                await Screen("espiral-izquierda", deck => new SpiralGames(deck, chosen.Id), new() { Colour = SpiralColour.Pink, Backdrop = SpiralBackdrop.Spiral, Corner = SpiralCorner.Left, Card = SpiralCardColour.Yellow });
                await Screen("noche", null, new() { Colour = SpiralColour.Night, Backdrop = SpiralBackdrop.Spiral, Card = SpiralCardColour.Red });
                ShowSpiral(profile);
                await wait(2);
                ShowUniversalMenu(profile, null);
                await shot("menu-lateral", 1);
                CloseUniversalMenu(instant: true);
                ShowEditor(editing: profile, previous: profile, onlyInterfaces: true);
                await shot("interfaces", 1.5);
                break;
        }
    }
}
