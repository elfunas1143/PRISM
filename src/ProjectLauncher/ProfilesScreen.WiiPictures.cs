using Godot;
using ProjectLauncher.Core;

/// <summary>The pictures of the Wii menu for the visual review. Its animations are real ones, searched and downloaded as the user would.</summary>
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
        // The first games of the menu get the moving clips of six known games of the Steam store.
        var games = _library.ListAll(profile.Id);
        uint[] known = [1145360, 1174180, 367520, 504230, 1245620, 1086940, 1091500, 588650];
        var hades = new ArtworkQuery("Hades", "Windows", 1145360);
        await Task.WhenAll(known.Select(async (app, index) =>
        {
            try
            {
                var found = await WiiClips.SearchAsync(DownloadClient, [], new ArtworkQuery("", "Windows", app), WiiPart.Icon, _ => null);
                if (found.Clips.FirstOrDefault(clip => clip.Source == WiiSource.Steam) is { } small)
                    Keep(games[index].Id, WiiPart.Icon, small, await WiiClips.DownloadAsync(DownloadClient, small));
                if (index == 0 && found.Clips.FirstOrDefault(clip => clip.Source == WiiSource.TrailerEnd) is { } end)
                    Keep(games[index].Id, WiiPart.Banner, end, await WiiClips.DownloadAsync(DownloadClient, end));
            }
            catch (Exception error)
            {
                GD.Print($"Wii gallery: no clip for {app}: {error.GetType().Name} {error.Message}");
            }
        }));
        void Keep(long game, WiiPart part, WiiClip clip, byte[] bytes)
        {
            _database.Wii.SaveChannel(new(game, part, _database.Wii.Import(bytes), clip.Source.ToString(), WiiLook.Default with { Logo = part == WiiPart.Banner }));
            GD.Print($"Wii gallery: {part} of {game}: {clip.Source}, {bytes.Length / 1024} KB.");
        }
        var chosen = games[0];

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
            case "wiiclips":
                var found = new Dictionary<WiiPart, WiiClipSearch>();
                foreach (var part in new[] { WiiPart.Icon, WiiPart.Banner })
                    found[part] = await WiiClips.SearchAsync(DownloadClient, _database.Providers.Enabled(), hades, part, _database.Credentials.Get);
                foreach (var outcome in found[WiiPart.Banner].Outcomes)
                    GD.Print($"Wii gallery: {outcome}");
                _wiiSearchOverride = (_, part) => found[part];
                await Screen("animaciones", deck => new WiiGallery(deck, chosen), 9);
                await Screen("presentaciones", deck => new WiiGallery(deck, chosen, WiiPart.Banner), 9);
                _wiiSearchOverride = null;
                await Screen("encuadre", deck => new WiiAdjust(deck, chosen, _database.Wii.Channel(chosen.Id, WiiPart.Icon)!), 5);
                await Screen("logo", deck => new WiiAdjust(deck, chosen, _database.Wii.Channel(chosen.Id, WiiPart.Banner)!, logo: true), 6);
                break;
            case "wiimedia":
                await Screen("musica", deck => new WiiRecords(deck));
                await Screen("videos", deck => new WiiFilms(deck));
                await Screen("pelicula", deck => new WiiFilm(deck, [(_database.Videos.List(ids["ps2-05"])[0], games.First(game => game.Id == ids["ps2-05"]))], 0), 4);
                await Screen("colecciones", deck => new WiiCollections(deck));
                await Screen("tablon", deck => new WiiBoard(deck));
                break;
            default:
                await Screen("opciones", deck => new WiiOptions(deck));
                await Screen("ajustes", deck => new WiiSettings(deck));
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
