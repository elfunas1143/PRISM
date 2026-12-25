using Godot;
using ProjectLauncher.Core;

/// <summary>The pictures of the Wii menu for the visual review.</summary>
public partial class ProfilesScreen
{
    private async Task WiiPictures(LauncherProfile profile, Dictionary<string, long> ids, string folder, string generated, string set,
        Func<string, double, Task> shot, Func<double, Task> wait)
    {
        foreach (var (_, id) in ids)
            _database.Resources.Import(id, ResourceKind.Background, Path.Combine(folder, "hero.jpg"));
        string trailer = Path.Combine(generated, "wii-trailer.avi");
        SyntheticVideo.WriteAvi(trailer, 320, 180, 12, 20, audio: true, paint: (frame, x, y) => (x * 255 / 320) << 16 | (y * 255 / 180) << 8 | frame);
        foreach (string key in new[] { "ps2-05", "switch-01", "switch-02", "gamecube-01", "gamecube-02", "ps5-01", "n64-01" })
            _database.Videos.AddLocal(ids[key], trailer, VideoKind.Trailer);
        _store.CompleteTutorial(profile.Id, LauncherInterface.Wii);
        CloseAllWindows();
        _lastInput = InputKind.Mouse;
        var games = _library.ListAll(profile.Id);
        var chosen = games[0];
        // Only the first has a logo, so both ways are seen: with it and with the title in its place.
        string logo = Path.Combine(ProjectSettings.GlobalizePath("res://"), "Branding", "prism-icon.png");
        _database.Resources.Import(chosen.Id, ResourceKind.Logo, logo);

        async Task Screen(string name, Func<WiiDeck, WiiPage>? page, double delay = 2.5, Func<WiiDeck, Task>? then = null)
        {
            ShowWii(profile, page is null ? null : new([deck => new WiiMenu(deck), page]));
            await wait(delay);
            if (then is not null)
                await then(_wii!);
            await shot(name, 0.5);
        }

        switch (set)
        {
            case "wii":
                _database.Wii.SavePreferences(profile.Id, WiiPreferences.Default with { Names = false });
                await Screen("escaparate", null, 10);
                _database.Wii.SavePreferences(profile.Id, WiiPreferences.Default);
                await Screen("menu", null, 1);
                await Screen("canal", deck => new WiiInside(deck, "g" + chosen.Id), 7);
                await Screen("canal-prism", deck => new WiiInside(deck, "g" + games[12].Id), 4);
                await Screen("disco", deck => new WiiInside(deck, "disc"));
                await Screen("juego", deck => new WiiGame(deck, chosen));
                break;
            case "wiichannels":
                await Screen("icono", deck => new WiiAdjust(deck, chosen), 4);
                await Screen("presentacion", deck => new WiiAdjust(deck, chosen, 1), 5);
                await Screen("logo", deck => new WiiAdjust(deck, chosen, 2), 5);
                foreach (var show in Enum.GetValues<WiiShow>().Skip(1))
                {
                    _database.Wii.SavePreferences(profile.Id, WiiPreferences.Default with { IconShows = show, BannerShows = show });
                    await Screen("menu-" + show.ToString().ToLowerInvariant(), null, 3);
                    await Screen("canal-" + show.ToString().ToLowerInvariant(), deck => new WiiInside(deck, "g" + chosen.Id), 4);
                }
                break;
            case "wiimedia":
                await Screen("musica", deck => new WiiRecords(deck));
                await Screen("musica-listas", deck => new WiiRecords(deck, lists: true));
                var album = _database.Music.Albums().MaxBy(item => item.TrackCount)!;
                WiiRecord Whole() => new("album" + album.Id, album.Title, "", () => _database.Music.Tracks(album.Id), album.Cover ?? album.Cd);
                _database.Music.SetFavoriteTrack(profile.Id, _database.Music.Tracks(album.Id)[^1].Id, true);
                await Screen("canciones", deck => new WiiSongs(deck, Whole()));
                _music.Play([.. _database.Music.Tracks(album.Id).Select(track => track.Id)], 1);
                await Screen("cola", deck => new WiiSongs(deck, Whole(), queue: true));
                _music.Stop();
                await Screen("cancion", deck => new WiiSong(deck, _database.Music.Tracks(album.Id)[^1], () => { }, (T("Quitar de la cola", "Remove from queue"), () => { })));
                await Screen("videos", deck => new WiiFilms(deck));
                await Screen("pelicula", deck => new WiiFilm(deck, [(_database.Videos.List(ids["ps2-05"])[0], games.First(game => game.Id == ids["ps2-05"]))], 0), 4);
                await Screen("colecciones", deck => new WiiCollections(deck));
                await Screen("tablon", deck => new WiiBoard(deck));
                break;
            default:
                await Screen("opciones", deck => new WiiOptions(deck));
                await Screen("ajustes", deck => new WiiSettings(deck));
                await Screen("ajustes-icono", deck => new WiiSettings(deck), 1, async deck => { deck.Page.Turn(1); await wait(2); });
                await Screen("ajustes-presentacion", deck => new WiiSettings(deck), 1, async deck => { deck.Page.Turn(1); deck.Canvas.Choose("row5"); await wait(4); });
                ShowWii(profile);
                await wait(4);
                ShowUniversalMenu(profile, null);
                await shot("menu-lateral", 1);
                CloseUniversalMenu(instant: true);
                ShowGlobalSearch(profile, _wii!.Canvas, LauncherInterface.Wii, "hades");
                await shot("buscar", 1.5);
                CloseAllWindows();
                await wait(1);
                ShowEditor(editing: profile, previous: profile, onlyInterfaces: true);
                await shot("interfaces", 1.5);
                break;
        }
    }
}
