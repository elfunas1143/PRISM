using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The screenshots of the README (scripts/PhysicalGallery.ps1 -Set prisma-readme; PRISM_GALLERY_LANGUAGE=en for the
/// English ones). Invented profiles and music, and the public art of each game: nothing of the user's library.
/// </summary>
public partial class ProfilesScreen
{
    private static readonly (string Title, string Year, string Developer, string Genre, string GenreEn, int Hours, int Stars)[] ReadmeGames =
    [
        ("Hollow Knight", "2017", "Team Cherry", "Metroidvania", "Metroidvania", 9, 5),
        ("Celeste", "2018", "Extremely OK Games", "Plataformas", "Platformer", 6, 5),
        ("Hades", "2020", "Supergiant Games", "Roguelike", "Roguelike", 8, 5),
        ("Balatro", "2024", "LocalThunk", "Cartas", "Card game", 11, 4),
        ("Stardew Valley", "2016", "ConcernedApe", "Simulación", "Simulation", 7, 5),
        ("ELDEN RING", "2022", "FromSoftware", "Rol", "Role-playing", 10, 5),
        ("Outer Wilds", "2019", "Mobius Digital", "Aventura", "Adventure", 5, 5),
        ("Portal 2", "2011", "Valve", "Puzles", "Puzzle", 4, 5),
        ("Portal", "2007", "Valve", "Puzles", "Puzzle", 0, 0),
        ("Half-Life 2", "2004", "Valve", "Acción", "Action", 0, 0),
        ("Cuphead", "2017", "Studio MDHR", "Acción", "Action", 3, 4),
        ("Dead Cells", "2018", "Motion Twin", "Roguelike", "Roguelike", 3, 4),
        ("Slay the Spire", "2019", "Mega Crit", "Cartas", "Card game", 0, 0),
        ("Terraria", "2011", "Re-Logic", "Aventura", "Adventure", 0, 0),
        ("Baldur's Gate 3", "2023", "Larian Studios", "Rol", "Role-playing", 0, 0),
        ("Cyberpunk 2077", "2020", "CD PROJEKT RED", "Rol", "Role-playing", 0, 0),
        ("Red Dead Redemption 2", "2019", "Rockstar Games", "Aventura", "Adventure", 0, 0),
        ("God of War", "2022", "Santa Monica Studio", "Aventura", "Adventure", 0, 0),
        ("Vampire Survivors", "2022", "poncle", "Roguelike", "Roguelike", 0, 0),
        ("Marvel's Spider-Man Remastered", "2022", "Insomniac Games", "Aventura", "Adventure", 0, 0),
        ("DAVE THE DIVER", "2023", "MINTROCKET", "Aventura", "Adventure", 0, 0),
        ("Resident Evil 4", "2023", "Capcom", "Terror", "Horror", 0, 0),
        ("Rocket League", "2015", "Psyonix", "Deportes", "Sports", 0, 0),
        ("The Witcher 3: Wild Hunt", "2015", "CD PROJEKT RED", "Rol", "Role-playing", 0, 0),
        ("DARK SOULS III", "2016", "FromSoftware", "Rol", "Role-playing", 0, 0),
        ("The Elder Scrolls V: Skyrim Special Edition", "2016", "Bethesda Game Studios", "Rol", "Role-playing", 0, 0),
        ("Deep Rock Galactic", "2020", "Ghost Ship Games", "Acción", "Action", 0, 0),
        ("Sekiro: Shadows Die Twice", "2019", "FromSoftware", "Acción", "Action", 0, 0),
        ("Valheim", "2021", "Iron Gate", "Supervivencia", "Survival", 0, 0),
        ("Hogwarts Legacy", "2023", "Avalanche Software", "Rol", "Role-playing", 0, 0)
    ];

    /// <summary>The logos, facts, hours, ratings and collections of the invented profile; the trailer uses them too.</summary>
    private void PrepareReadmeGames(string art, LauncherProfile profile, Func<string, GameEntry> game, IReadOnlyCollection<string>? without = null)
    {
        bool Has(string title) => without?.Contains(title) != true;
        foreach (string folder in Directory.GetDirectories(art).Where(each => File.Exists(Path.Combine(each, "title.txt")) && File.Exists(Path.Combine(each, "logo.png")) && Has(File.ReadAllText(Path.Combine(each, "title.txt")).Trim())))
            _database.Resources.Import(game(File.ReadAllText(Path.Combine(folder, "title.txt")).Trim()).Id, ResourceKind.Logo, Path.Combine(folder, "logo.png"));
        int nth = 0;
        foreach (var item in ReadmeGames.Where(each => Has(each.Title)))
        {
            var entry = game(item.Title);
            _database.Metadata.SaveDetails(entry.Id, new GameDetails(ReleaseYear: item.Year, Developer: item.Developer, Genre: T(item.Genre, item.GenreEn),
                Description: item.Title != "Hollow Knight" ? "" : T("Un pequeño caballero explora un antiguo reino de insectos en ruinas. Hay que recorrer sus cavernas, aprender nuevas habilidades y enfrentarse a criaturas cada vez más peligrosas.",
                    "A little knight explores the ruins of an ancient kingdom of insects. Travel its caverns, learn new abilities and face ever more dangerous creatures.")));
            for (int play = 0; play < item.Hours; play++)
            {
                var from = DateTimeOffset.Now.AddHours(-2 - nth).AddDays(-play * (item.Title == "Hollow Knight" ? 1 : 23 + nth));
                long session = _database.Sessions.Begin(profile.Id, entry.Id, from);
                _database.Sessions.Observe(session, new SessionObservation(from, from.AddMinutes(48 + (play * 31 + nth * 17) % 70)));
                _database.Sessions.Close(session);
            }
            if (item.Stars > 0)
                _library.SavePersonalDetails(profile.Id, entry.Id, new PersonalGameDetails(item.Stars == 5 && nth < 5, item.Stars, nth % 3 == 0 ? GameStatus.Playing : GameStatus.Completed));
            nth++;
        }
        void Shelf(string name, params string[] titles)
        {
            long list = _database.UserCollections.Create(profile.Id, name, null);
            foreach (string title in titles.Where(Has))
                _database.UserCollections.Add(profile.Id, list, game(title).Id);
        }
        Shelf(T("Imprescindibles", "Must-plays"), "Celeste", "Hollow Knight", "Outer Wilds", "Portal 2", "Hades", "ELDEN RING", "Stardew Valley", "The Witcher 3: Wild Hunt", "Baldur's Gate 3", "Red Dead Redemption 2", "God of War", "Half-Life 2");
        Shelf(T("Partidas cortas", "Quick games"), "Balatro", "Dead Cells", "Slay the Spire", "Vampire Survivors", "Rocket League", "Cuphead", "Hades", "Deep Rock Galactic", "Terraria", "Portal");
    }

    private async Task RunReadmeGallery(string art, LauncherProfile profile, Func<string, GameEntry> game, Func<string, double, Task> shot, Func<double, Task> wait, Action<string> press)
    {
        PrepareReadmeGames(art, profile, game);
        var layouts = _database.GridLayouts;
        void Look(GridDistribution layout) => _database.Collections.SaveGridPreferences(profile.Id,
            _database.Collections.GetGridPreferences(profile.Id) with { Appearance = GridAppearance.Default with { Distribution = layout } });
        long chosen = game("Hollow Knight").Id;
        foreach (var layout in Enum.GetValues<GridDistribution>())
        {
            Look(layout);
            ShowGrid(profile, -1, chosen);
            await shot($"cuadricula-{layout}", 2.5);
        }

        // Widgets, on the page that shows only the grid.
        Look(GridDistribution.Full);
        int slot = 0;
        void Widget(GridWidgetKind kind, bool wide, GridClock? clock = null, GridPlayTime? time = null, GridWidgetLook? look = null)
        {
            long id = layouts.CreateWidget(profile.Id, kind, null, layouts.Arrange(profile.Id, []), slot, clock: clock, playTime: time, look: look);
            if (wide)
                layouts.ResizeWidget(profile.Id, id, 2, 1);
            slot += wide ? 2 : 1;
        }
        Widget(GridWidgetKind.Clock, true, clock: new GridClock { Style = GridClockStyle.Flip });
        Widget(GridWidgetKind.AnalogClock, false);
        Widget(GridWidgetKind.LastGame, true, look: new GridWidgetLook { Style = 9 });
        Widget(GridWidgetKind.PlayTime, true, time: new GridPlayTime());
        Widget(GridWidgetKind.RandomGame, true, look: new GridWidgetLook { Style = 1 });
        Widget(GridWidgetKind.Clock, true, clock: new GridClock { Style = GridClockStyle.Sky });
        Widget(GridWidgetKind.LastGame, true, look: new GridWidgetLook { Style = 1 });
        Widget(GridWidgetKind.Clock, false, clock: new GridClock { Style = GridClockStyle.StickyNote });
        ShowGrid(profile, slot: 0);
        await shot("widgets", 3);
        foreach (var widget in layouts.Widgets(profile.Id))
            layouts.DeleteWidget(profile.Id, widget.Id);

        // The game's own screens.
        ShowGrid(profile, -1, chosen);
        await wait(1);
        ShowMetadata(profile, game("Hollow Knight"), () => ShowGrid(profile));
        await shot("ficha", 2.5);
        _libraryGrid = true;
        ShowLibraryScreen(profile, new LibraryState("", 0, null, null, 0, null, 0, LibraryInstallFilter.All), null, chosen);
        await shot("biblioteca", 2);
        ShowGrid(profile, -1, chosen);
        await wait(1);
        _inspectionInfoShown = false;
        ShowInspection(profile, game("Hollow Knight"), null, siblings: [game("Celeste"), game("Hollow Knight"), game("Hades")]);
        await shot("inspeccion", 2.5);
        CloseInspection();
        byte[] Scene(string id) => File.ReadAllBytes(Path.Combine(art, id, "hero.jpg"));
        _database.Videos.Add(chosen, T("Tráiler de lanzamiento", "Release trailer"), VideoKind.Trailer, YouTubeLinks.TrackPath("galeria0001"), "", 81_000, Scene("367520"));
        _database.Videos.Add(game("Hades").Id, T("Tráiler", "Trailer"), VideoKind.Trailer, YouTubeLinks.TrackPath("galeria0002"), "", 95_000, Scene("1145360"));
        _database.Videos.Add(game("Celeste").Id, T("Tráiler", "Trailer"), VideoKind.Trailer, YouTubeLinks.TrackPath("galeria0003"), "", 72_000, Scene("504230"));
        ShowGridCinema(profile, game("Hollow Knight"), _gridSurface!, () => { }, _ => { });
        await shot("videos", 1.5);
        _back?.Invoke();
        await wait(0.5);

        ImportReadmeRecords();
        ShowMusic(profile, () => ShowGrid(profile));
        await shot("musica", 2);

        // PC games face outwards, so the shelves show their covers.
        _database.PhysicalFormats.PcDefault = PcPresentation.Booklet;
        ShowShelf(profile, "Windows", chosen);
        await wait(12);
        // One shelf down, so the three rows show.
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Down, PhysicalKeycode = Key.Down, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Down, PhysicalKeycode = Key.Down, Pressed = false });
        await shot("librero", 3);
        ShowXmb(profile, "Windows", chosen);
        await shot("xmb", 5);
        ShowStatistics(profile);
        await shot("estadisticas", 2);
        ShowProfileSelector();
        await shot("perfiles", 2);
    }

    /// <summary>The interfaces after a console (-Set prisma-readme-interfaces), with the same invented profile.</summary>
    private async Task RunReadmeInterfaces(string art, LauncherProfile profile, Func<string, GameEntry> game, Func<string, double, Task> shot)
    {
        PrepareReadmeGames(art, profile, game);
        _lastInput = InputKind.Controller;
        long chosen = game("Hollow Knight").Id;
        foreach (var type in Enum.GetValues<LauncherInterface>().Where(type => int.PopCount((int)type) == 1))
            _store.CompleteTutorial(profile.Id, type);
        ShowPanel(profile);
        await shot("panel", 3);
        ShowWii(profile, new([deck => new WiiMenu(deck)]));
        await shot("canales", 3);
        ShowSpiral(profile, new([deck => new SpiralMain(deck)]));
        await shot("espiral-menu", 3);
        ShowSpiral(profile, new([deck => new SpiralMain(deck), deck => new SpiralGames(deck)]));
        await shot("espiral-juegos", 3);
        foreach (var type in LauncherInterfaces.Consoles)
        {
            string slug = ConsoleSlug(type);
            ShowConsole(profile, type, new([deck => deck.Skin.Main()]));
            await shot(slug + "-menu", 3);
            ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => deck.Skin.Games(chosen)]));
            await shot(slug + "-juegos", 3);
            ShowConsole(profile, type, new([deck => deck.Skin.Main(), deck => deck.Skin.Main().Special() ?? deck.Skin.Games().Special()!]));
            await shot(slug + "-especial", 3);
        }
    }

    /// <summary>Invented records, with drawn covers.</summary>
    private void ImportReadmeRecords()
    {
        string audio = Directory.CreateDirectory(Path.Combine(_dataDirectory, "Musica")).FullName;
        var records = new[]
        {
            ("Marea nocturna", "Night Tide", "Faro Norte", "1b2a5c", "f4c95d", 9), ("Ciudad de cristal", "Glass City", "Los Satélites", "7a2e3b", "f0e2c8", 11),
            ("Bosque eléctrico", "Electric Forest", "Lumen", "14532d", "d9f26b", 8), ("Órbita", "Orbit", "Clara Vega", "40307a", "ff8fb1", 10),
            ("Verano en cinta", "Summer on Tape", "Casete 86", "b45309", "fbe3a2", 12), ("Lluvia de píxeles", "Pixel Rain", "Modo Arcade", "134e5e", "7fe0e8", 14),
            ("Después del eclipse", "After the Eclipse", "Faro Norte", "3b0764", "ffd36e", 9), ("Carretera azul", "Blue Road", "Los Satélites", "1e3a8a", "c8d2e0", 10)
        };
        var songs = new[] { ("Primera luz", "First Light"), ("Horizonte", "Horizon"), ("Señales", "Signals"), ("A la deriva", "Adrift"), ("Contraluz", "Backlight"), ("Eco", "Echo"), ("Mapa del cielo", "Sky Map"),
            ("Regreso", "Return"), ("Última estación", "Last Station"), ("Niebla", "Fog"), ("Reflejos", "Reflections"), ("Amanecer", "Dawn"), ("Interludio", "Interlude"), ("Final", "Finale") };
        for (int index = 0; index < records.Length; index++)
        {
            var (name, english, band, back, front, count) = records[index];
            string cover = Path.Combine(audio, $"portada-{index}.png");
            using (var drawn = Image.CreateEmpty(480, 480, false, Image.Format.Rgba8))
            {
                Color dark = new("#" + back), light = new("#" + front);
                for (int y = 0; y < 480; y++)
                    for (int x = 0; x < 480; x++)
                    {
                        float wave = 300 + index * 9 + 26 * MathF.Sin(x / (38f + index * 6)) + 12 * MathF.Sin(x / 17f + index);
                        bool sun = (x - 170 - index * 18) * (x - 170 - index * 18) + (y - 190) * (y - 190) < 9500;
                        drawn.SetPixel(x, y, y > wave ? light.Lerp(dark, Math.Clamp((y - wave) / 190, 0, 0.85f)) : sun ? light : dark.Lerp(light, y / 1500f));
                    }
                drawn.SavePng(cover);
            }
            _database.Music.Import(new MusicAlbumProposal(audio, T(name, english), band, (2016 + index).ToString(), T("Electrónica", "Electronic"), MusicKind.Album,
                [.. Enumerable.Range(1, count).Select(at => new MusicTrackProposal(Path.Combine(audio, $"{index}-{at}.flac"), T(songs[at - 1].Item1, songs[at - 1].Item2), "", 1, at, 150000 + (at * 37 + index * 13) % 110 * 1000))],
                cover, null, null, null), MusicKind.Album);
        }
    }
}
