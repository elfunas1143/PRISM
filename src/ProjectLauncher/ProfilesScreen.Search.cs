using Godot;
using ProjectLauncher.Core;
using System.IO;

/// <summary>
/// The global search (R13-01): a centred universal window over the interface, the field on top and, under it, the
/// results in grids of pictures, apart in video games, music (albums and songs) and applications. It searches as you
/// type, ignoring case and accents. A game returns to the interface with that game selected (R1); an album opens in
/// Music; a song plays at once; an application opens. Back closes it and leaves the interface as it was.
/// Over the Shelf and the XMB (2026-12-24) it takes theirs: brass and walnut, or the console's band.
/// Over the Grid (2026-12-20) it takes the Grid's look: a light window, a rounded field, filters changed with LB and RB,
/// game results as Grid icons and, before typing, the recent searches and the games played lately. With the controller
/// the keyboard no longer opens by itself: Confirm on the field, or the «Teclado» button, opens it.
/// </summary>
public partial class ProfilesScreen
{
    private const string SearchWindowName = "GlobalSearch";
    private const int SearchGameLimit = 12, SearchAlbumLimit = 12, SearchTrackLimit = 8, SearchAppLimit = 12;

    /// <summary>From the universal menu: the menu closes and the search opens over the interface.</summary>
    private void OpenSearchFromMenu(LauncherProfile profile)
    {
        var front = FrontInterface();
        ShowGlobalSearch(front?.Profile ?? profile, front is null ? null : GetViewport().GuiGetFocusOwner() ?? front.Surface, front?.Type ?? _lastInterfaceType);
    }

    private void ShowGlobalSearch(LauncherProfile profile, Control? opener, LauncherInterface? origin, string initial = "")
    {
        GridServices();
        profile = FreshProfile(profile);
        // Over the Wii menu, the light search of the Grid in the console's colours.
        bool gridLook = (origin is LauncherInterface.Grid or LauncherInterface.Wii or LauncherInterface.Spiral || origin?.IsConsole() == true) && !_display.HighContrast;
        var skin = gridLook ? EditSkin.Grid : SkinOver(origin);
        bool shelf = skin == EditSkin.Shelf, xmb = skin is EditSkin.Xmb or EditSkin.Panel, own = skin is not null;
        var window = gridLook ? CreateGridWindow(SearchWindowName, T("Buscar", "Search"), opener) : CreateOwnWindow(skin, SearchWindowName, T("Buscar", "Search"), opener);
        window.Dialog.RemoveMeta(WindowSideRightMeta);
        if (xmb)
            window.Dialog.Theme.SetStylebox("panel", "UniversalPanel", new StyleBoxFlat
            {
                BgColor = new Color(0.01f, 0.02f, 0.05f, 0.92f), BorderColor = new Color(1, 1, 1, 0.22f), BorderWidthTop = 1, BorderWidthBottom = 1,
                ShadowColor = new Color(0, 0, 0, 0.4f), ShadowSize = 28
            });
        window.Actions.Visible = false;
        // Over the Panel X it is the keyboard screen of the first Xbox: the plate, with the same search inside.
        var plate = skin == EditSkin.Panel ? new PanelPlate(this, profile, T("BUSCAR", "SEARCH"), window.Dialog) : null;
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        // The plate fills the screen, so its words grow with it.
        if (plate is not null)
            unit = Math.Clamp(unit * 1.45f * Math.Min(GetWindow().Size.X / 1920f, GetWindow().Size.Y / 1080f), 1, 2.4f);
        int Px(float value) => (int)Math.Round(value * unit);
        int filter = 0;
        var recent = own ? _database.Collections.GetGridPreferences(profile.Id).Appearance.RecentSearches : [];

        var row = new HBoxContainer { Name = "GlobalSearchRow" };
        row.AddThemeConstantOverride("separation", Px(10));
        var field = new LineEdit
        {
            Name = "GlobalSearchField", Text = initial, MaxLength = 160, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = T("Busca juegos, música y aplicaciones", "Search games, music and applications"),
            CustomMinimumSize = new Vector2(0, Px(50)), ClearButtonEnabled = true
        };
        field.AddThemeFontSizeOverride("font_size", Px(20));
        row.AddChild(field);
        var count = new Label { Name = "GlobalSearchCount", ThemeTypeVariation = "UniversalCaption", VerticalAlignment = VerticalAlignment.Center };
        if (gridLook)
        {
            var box = GridKit.Box(GridKit.Card, 40, 1, GridKit.Line, Px(18), 4);
            field.AddThemeStyleboxOverride("normal", box);
            field.AddThemeStyleboxOverride("read_only", box);
            var focused = GridKit.Box(GridKit.Card, 40, 3, GridKit.Glow, Px(18), 4);
            field.AddThemeStyleboxOverride("focus", focused);
            field.AddThemeFontOverride("font", GridFont(700));
        }
        if (own)
            row.AddChild(count);
        // The lamp and the light only around the field, so what is typed stays easy to read.
        if (shelf)
            field.AddThemeStyleboxOverride("focus", EditKit.Box(new Color(EditKit.ShelfAmber, 0.06f), 8, 2, EditKit.ShelfAmber, Px(6)));
        else if (xmb)
            field.AddThemeStyleboxOverride("focus", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.06f), BorderColor = Colors.White, BorderWidthBottom = 2 });
        // The keyboard on request (2026-12-20): it no longer opens by itself when the controller reaches the field.
        var keyboard = new Button
        {
            Name = "GlobalSearchKeyboard", Text = "⌨  " + T("Teclado", "Keyboard"), AccessibilityName = T("Teclado en pantalla", "On-screen keyboard"),
            FocusMode = FocusModeEnum.All
        };
        keyboard.Pressed += () => TextEntry.Host?.Invoke(field, keyboard);
        window.Header.AddChild(keyboard);
        // The header holds the field, so it stays on top while the results scroll under it.
        window.Frame.AddChild(row);
        window.Frame.MoveChild(row, window.Header.GetIndex() + 1);

        var games = _library.ListAll(profile.Id);
        var albums = _database.Music.Albums();
        var apps = _database.Apps.List();
        TextEntry.SetSuggestions(field, () => games.Select(game => game.Title)
            .Concat(albums.Select(album => album.Title)).Concat(albums.Select(album => album.Artist)).Concat(apps.Select(app => app.Name)));
        var status = new Label { Name = "GlobalSearchStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        window.Body.AddChild(status);
        var results = new VBoxContainer { Name = "GlobalSearchResults", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        results.AddThemeConstantOverride("separation", Px(18));
        window.Body.AddChild(results);

        // LB and RB change the filter (Todo, Videojuegos, Música, Aplicaciones), over the Grid.
        BoxContainer filters = plate is null ? new HBoxContainer { Name = "GlobalSearchFilters" } : new VBoxContainer { Name = "GlobalSearchFilters" };
        filters.AddThemeConstantOverride("separation", Px(8));
        var filterButtons = new List<Button>();
        string[] filterNames = [T("Todo", "All"), T("Videojuegos", "Video games"), T("Música", "Music"), T("Aplicaciones", "Applications")];
        if (own)
        {
            for (int index = 0; index < filterNames.Length; index++)
            {
                var chip = new Button { Name = $"GlobalSearchFilter{index}", ToggleMode = true, FocusMode = FocusModeEnum.None, Text = filterNames[index] };
                chip.AddThemeFontOverride("font", shelf ? EditKit.ShelfSerif : xmb ? XmbKit.Regular : GridFont(800));
                chip.AddThemeFontSizeOverride("font_size", Px(gridLook ? 14 : 15));
                int chosen = index;
                chip.Pressed += () => SetFilter(chosen);
                filters.AddChild(chip);
                filterButtons.Add(chip);
            }
            filters.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill });
            filters.AddChild(new Label { Name = "GlobalSearchFilterHint", ThemeTypeVariation = "UniversalCaption", VerticalAlignment = VerticalAlignment.Center,
                Text = (_lastInput == InputKind.Controller ? "LB RB  " : "Q E  ") + T("Filtro", "Filter") });
            window.Frame.AddChild(filters);
            window.Frame.MoveChild(filters, row.GetIndex() + 1);
            window.Dialog.WindowInput += input =>
            {
                int step = input switch
                {
                    InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
                    InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
                    InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q } when window.Dialog.GuiGetFocusOwner() is not LineEdit => -1,
                    InputEventKey { Pressed: true, Echo: false, Keycode: Key.E } when window.Dialog.GuiGetFocusOwner() is not LineEdit => 1,
                    _ => 0
                };
                if (step == 0)
                    return;
                window.Dialog.SetInputAsHandled();
                SetFilter((filter + step + filterNames.Length) % filterNames.Length);
            };
        }

        if (plate is not null)
        {
            window.Header.RemoveChild(keyboard);
            filters.AddChild(keyboard);
            filters.MoveChild(keyboard, filterButtons.Count);
            foreach (var word in filterButtons.Append(keyboard))
            {
                PanelKeyLook(word, Px(19), left: true);
                word.CustomMinimumSize = new Vector2(0, Px(46));
                word.ClipText = true;
            }
            keyboard.Text = T("TECLADO", "KEYBOARD");
            PanelFieldLook(field, Px(26));
            foreach (var label in FindChildrenIn<Label>(filters).Append(count).Append(status))
                label.AddThemeFontSizeOverride("font_size", Px(18));
            row.Reparent(plate.Entry, false);
            filters.Reparent(plate.Left, false);
            window.Scroll.Reparent(plate.Right, false);
        }

        void SetFilter(int value)
        {
            filter = value;
            if (gridLook)
                _gridSounds?.Play(GridSounds.Cue.Page);
            Render();
        }

        void PaintFilters(int[] counts)
        {
            for (int index = 0; index < filterButtons.Count; index++)
            {
                bool on = index == filter;
                var chip = filterButtons[index];
                chip.Text = counts[index] > 0 ? $"{filterNames[index]}  {counts[index]}" : filterNames[index];
                chip.SetPressedNoSignal(on);
                if (plate is not null)
                {
                    chip.Text = chip.Text.ToUpper(PlayCulture());
                    foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                        chip.AddThemeColorOverride(colour, plate.Ink(on ? "#eaf03a" : "#a6cf6a"));
                    continue;
                }
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                    chip.AddThemeStyleboxOverride(state, shelf ? EditKit.Box(on ? EditKit.ShelfBrass : new Color(0.17f, 0.12f, 0.085f, 0.92f), 6, 1, on ? EditKit.ShelfAmber : new Color(EditKit.ShelfBrass, 0.4f), Px(7))
                        : xmb ? new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Colors.White, BorderWidthBottom = on ? 2 : 0,
                            ContentMarginLeft = Px(10), ContentMarginRight = Px(10), ContentMarginTop = Px(5), ContentMarginBottom = Px(7) }
                        : GridKit.Box(on ? GridKit.Accent : GridKit.Card, 40, on ? 0 : 1, GridKit.Line, Px(14), Px(5)));
                foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                    chip.AddThemeColorOverride(colour, shelf ? on ? EditKit.ShelfWalnut : EditKit.ShelfCream : xmb ? new Color(1, 1, 1, on ? 1 : 0.55f) : on ? GridKit.OnAccent : GridKit.Ink);
            }
        }

        void Remember(string query)
        {
            if (!own || query.Trim().Length < 2)
                return;
            var preferences = _database.Collections.GetGridPreferences(profile.Id);
            var list = preferences.Appearance.RecentSearches.Where(item => !string.Equals(item, query.Trim(), StringComparison.CurrentCultureIgnoreCase))
                .Prepend(query.Trim()).Take(6).ToList();
            _database.Collections.SaveGridPreferences(profile.Id, preferences with { Appearance = preferences.Appearance with { RecentSearches = list } });
            recent = list;
        }


        var debounce = new Godot.Timer { OneShot = true, WaitTime = 0.15 };
        window.Dialog.AddChild(debounce);
        debounce.Timeout += Render;
        field.TextChanged += _ => debounce.Start();
        field.TextSubmitted += _ =>
        {
            Remember(field.Text);
            Render();
            if (FindChildrenIn<Button>(results).FirstOrDefault() is { } first)
                first.GrabFocus();
        };
        Render();
        if (plate is null)
            OpenPreferencesDialog(window.Dialog, new Vector2I(Px(1120), Px(780)), field);
        else
            OpenFullScreenWindow(window.Dialog, field);

        void Render()
        {
            if (!IsInstanceValid(results))
                return;
            bool focusInResults = results.IsAncestorOf(GetViewport().GuiGetFocusOwner());
            foreach (Node old in results.GetChildren())
            {
                results.RemoveChild(old);
                old.QueueFree();
            }
            string query = field.Text.Trim();
            if (query.Length == 0)
            {
                status.Text = T("Escribe para buscar en toda la biblioteca: juegos, álbumes, canciones y aplicaciones.",
                    "Type to search the whole library: games, albums, songs and applications.");
                count.Text = "";
                PaintFilters([0, 0, 0, 0]);
                if (own)
                    RenderStart();
                return;
            }
            var foundGames = SearchText.Rank(games, query, game => [game.Title, game.Edition], SearchGameLimit);
            var foundAlbums = SearchText.Rank(albums, query, album => [album.Title, album.Artist], SearchAlbumLimit);
            var foundTracks = SearchText.Rank(_database.Music.SearchTracks(query, 60), query, track => [track.Title, track.Artist], SearchTrackLimit);
            var foundApps = SearchText.Rank(apps, query, app => [app.Name], SearchAppLimit);
            int total = foundGames.Count + foundAlbums.Count + foundTracks.Count + foundApps.Count;
            status.Text = total == 0
                ? T($"Nada coincide con «{query}».", $"Nothing matches “{query}”.")
                : T($"{total} resultados para «{query}».", $"{total} results for “{query}”.");
            count.Text = total == 1 ? T("1 resultado", "1 result") : T($"{total} resultados", $"{total} results");
            PaintFilters([total, foundGames.Count, foundAlbums.Count + foundTracks.Count, foundApps.Count]);
            if (own)
            {
                status.Visible = total == 0;
                if (filter is 2 or 3)
                    foundGames = [];
                if (filter is 1 or 3)
                    (foundAlbums, foundTracks) = ([], []);
                if (filter is 1 or 2)
                    foundApps = [];
            }

            if (foundGames.Count > 0)
            {
                var grid = Section("GlobalSearchGames", T("Videojuegos", "Video games"), foundGames.Count);
                foreach (var game in foundGames)
                {
                    var tile = own ? OwnSearchIcon(skin!.Value, grid, $"SearchGame{game.Id}", game.Title, game.Platform, Px)
                        : SearchTile(grid, $"SearchGame{game.Id}", game.Title, game.Platform, Px, wide: false);
                    var picture = TilePicture(tile);
                    var shown = game;
                    RequestGameArt(profile, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 320, (texture, _) =>
                    {
                        if (IsInstanceValid(picture))
                            picture.Texture = texture ?? UniversalIcons.Get("controller", Px(96));
                    });
                    tile.Pressed += () => ChooseGame(shown);
                }
            }
            if (foundAlbums.Count + foundTracks.Count > 0)
            {
                var grid = Section("GlobalSearchMusic", T("Música", "Music"), foundAlbums.Count + foundTracks.Count);
                foreach (var album in foundAlbums)
                {
                    var tile = own ? OwnSearchRow(skin!.Value, grid, $"SearchAlbum{album.Id}", album.Title, T("Álbum · ", "Album · ") + album.Artist, Px)
                        : SearchTile(grid, $"SearchAlbum{album.Id}", album.Title, album.Artist, Px, wide: true);
                    TilePicture(tile).Texture = MusicEntryArt(new MusicEntry(MusicEntryKind.Album, $"album:{album.Id}", album.Title, album.Artist, album));
                    var shown = album;
                    tile.Pressed += () =>
                    {
                        window.Dialog.Hide();
                        var back = SearchReturn(profile, origin);
                        ShowMusic(profile, back, shown.Section == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums, shown.Id);
                    };
                }
                var trackAlbums = _database.Music.TracksById(foundTracks.Select(track => track.Id)).Values.Select(track => track.AlbumId).Distinct()
                    .Select(id => _database.Music.Album(id)).OfType<MusicAlbum>().ToDictionary(album => album.Id);
                foreach (var track in foundTracks)
                {
                    trackAlbums.TryGetValue(track.AlbumId, out var album);
                    var tile = own ? OwnSearchRow(skin!.Value, grid, $"SearchTrack{track.Id}", track.Title, (track.Artist.Length > 0 ? T("Canción · ", "Song · ") + track.Artist : T("Canción", "Song")), Px)
                        : SearchTile(grid, $"SearchTrack{track.Id}", track.Title, (track.Artist.Length > 0 ? T("Canción · ", "Song · ") + track.Artist : T("Canción", "Song")), Px, wide: true);
                    if (album is not null)
                        TilePicture(tile).Texture = MusicEntryArt(new MusicEntry(MusicEntryKind.Album, $"album:{album.Id}", album.Title, album.Artist, album));
                    var shown = track;
                    tile.Pressed += () =>
                    {
                        var tracks = _database.Music.Tracks(shown.AlbumId);
                        int start = Math.Max(0, tracks.ToList().FindIndex(item => item.Id == shown.Id));
                        _music.Play(tracks.Select(item => item.Id).ToList(), start);
                        status.Visible = true;
                        status.Text = T($"Reproduciendo «{shown.Title}».", $"Playing “{shown.Title}”.");
                    };
                }
            }
            if (foundApps.Count > 0)
            {
                var grid = Section("GlobalSearchApps", T("Aplicaciones", "Applications"), foundApps.Count);
                foreach (var app in foundApps)
                {
                    var tile = own ? OwnSearchRow(skin!.Value, grid, $"SearchApp{app.Id}", app.Name, T("Aplicación", "Application"), Px)
                        : SearchTile(grid, $"SearchApp{app.Id}", app.Name, T("Aplicación", "Application"), Px, wide: true);
                    TilePicture(tile).Texture = AppIconTexture(app) ?? UniversalIcons.Get("apps", Px(96));
                    var shown = app;
                    tile.Pressed += () =>
                    {
                        status.Visible = true;
                        status.Text = LaunchExternalApp(shown) ?? T($"Se abrió {shown.Name}.", $"{shown.Name} opened.");
                    };
                }
            }
            if (focusInResults)
                field.GrabFocus();
        }

        // Before typing, over the Grid: the recent searches and the games played lately.
        void RenderStart()
        {
            if (recent.Count > 0)
            {
                var grid = Section("GlobalSearchRecent", T("Búsquedas recientes", "Recent searches"), recent.Count);
                foreach (var (text, index) in recent.Select((text, index) => (text, index)))
                {
                    var chip = new Button { Name = $"SearchRecent{index}", Text = "◷  " + text, FocusMode = FocusModeEnum.All };
                    if (gridLook)
                    {
                        chip.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Card, 40, 1, GridKit.Line, Px(14), Px(5)));
                        chip.AddThemeStyleboxOverride("hover", GridKit.Box(GridKit.Hover, 40, 1, GridKit.Line, Px(14), Px(5)));
                        chip.AddThemeStyleboxOverride("focus", GridKit.Focus(40, Px(14)));
                        chip.AddThemeColorOverride("font_color", GridKit.Ink);
                        chip.AddThemeFontOverride("font", GridFont(700));
                    }
                    string chosen = text;
                    chip.Pressed += () =>
                    {
                        field.Text = chosen;
                        Render();
                        if (FindChildrenIn<Button>(results).FirstOrDefault() is { } first)
                            first.GrabFocus();
                    };
                    grid.AddChild(chip);
                }
            }
            var launches = _database.Collections.LastLaunches(profile.Id);
            var played = games.Where(game => launches.ContainsKey(game.Id)).OrderByDescending(game => launches[game.Id]).Take(7).ToList();
            if (played.Count > 0)
            {
                var grid = Section("GlobalSearchPlayed", T("Jugados hace poco", "Played lately"), played.Count);
                foreach (var game in played)
                {
                    var tile = OwnSearchIcon(skin!.Value, grid, $"SearchPlayed{game.Id}", game.Title, game.Platform, Px);
                    var picture = TilePicture(tile);
                    var shown = game;
                    RequestGameArt(profile, game.Id, [ResourceKind.Icon, ResourceKind.Card, ResourceKind.FrontCover], 320, (texture, _) =>
                    {
                        if (IsInstanceValid(picture))
                            picture.Texture = texture ?? UniversalIcons.Get("controller", Px(96));
                    });
                    tile.Pressed += () => ChooseGame(shown);
                }
            }
        }

        HFlowContainer Section(string name, string title, int count)
        {
            var section = new VBoxContainer { Name = name };
            section.AddThemeConstantOverride("separation", Px(8));
            results.AddChild(section);
            if (shelf || xmb)
            {
                var line = OwnHeading(skin, "Heading", $"{title}  {count}");
                if (plate is not null)
                    foreach (var word in FindChildrenIn<Label>(line).Concat(line is Label self ? [self] : []))
                    {
                        word.AddThemeFontSizeOverride("font_size", Px(18));
                        word.AddThemeColorOverride("font_color", plate.Ink("#a6d83a"));
                    }
                section.AddChild(line);
            }
            var heading = new Label { Name = "Heading", Text = gridLook ? $"{title}  {count}" : $"{title} · {count}", ThemeTypeVariation = "UniversalHeader" };
            heading.AddThemeFontSizeOverride("font_size", Px(gridLook ? 17 : 20));
            if (gridLook)
            {
                heading.AddThemeFontOverride("font", GridFont(800));
                heading.AddThemeColorOverride("font_color", GridKit.Ink);
            }
            if (shelf || xmb)
                heading.Free();
            else
                section.AddChild(heading);
            var grid = new HFlowContainer { Name = "Tiles", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", Px(12));
            grid.AddThemeConstantOverride("v_separation", Px(12));
            section.AddChild(grid);
            return grid;
        }

        void ChooseGame(GameEntry game)
        {
            Remember(field.Text);
            window.Dialog.Hide();
            if (origin is { } type)
                ShowInterfaceAt(profile, type, game.Id);
            else
                ShowMetadata(profile, game, SearchReturn(profile, origin));
        }
    }

    /// <summary>A result: the picture on top (a cover is portrait, an album or an icon square) and two lines of text.</summary>
    private Button SearchTile(HFlowContainer parent, string name, string title, string caption, Func<float, int> px, bool wide)
    {
        float width = px(wide ? 150 : 136), height = wide ? width : px(184);
        var tile = new Button
        {
            Name = name, CustomMinimumSize = new Vector2(width + px(16), height + px(74)), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{title}. {caption}", TooltipText = title
        };
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        column.OffsetLeft = column.OffsetTop = px(8);
        column.OffsetRight = column.OffsetBottom = -px(8);
        column.AddThemeConstantOverride("separation", px(4));
        tile.AddChild(column);
        var picture = new TextureRect
        {
            Name = "Picture", CustomMinimumSize = new Vector2(width, height), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        column.AddChild(picture);
        var label = new Label
        {
            Name = "Title", Text = title, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", px(15));
        column.AddChild(label);
        var second = new Label
        {
            Name = "Caption", Text = caption, ThemeTypeVariation = "UniversalCaption", ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore
        };
        second.AddThemeFontSizeOverride("font_size", px(13));
        column.AddChild(second);
        parent.AddChild(tile);
        return tile;
    }

    private static TextureRect TilePicture(Button tile) => (TextureRect)tile.FindChild("Picture", true, false);

    private static readonly string[] TileStates = ["normal", "hover", "pressed", "hover_pressed"];

    /// <summary>A game in the search in the look of the interface: a Grid icon, a boxed game on its brass shelf label, or a console icon.</summary>
    private Button OwnSearchIcon(EditSkin skin, HFlowContainer parent, string name, string title, string caption, Func<float, int> px)
    {
        if (skin == EditSkin.Grid)
            return GridSearchIcon(parent, name, title, caption, px);
        bool shelf = skin == EditSkin.Shelf;
        if (skin == EditSkin.Panel)
        {
            var key = SearchTile(parent, name, title, caption, px, wide: false);
            PanelKeyLook(key, px(15), left: false);
            OwnWords(skin, key);
            return key;
        }
        var tile = SearchTile(parent, name, title, caption, px, wide: false);
        foreach (string state in TileStates)
            tile.AddThemeStyleboxOverride(state, shelf ? EditKit.Box(new Color(1, 0.9f, 0.75f, state == "normal" ? 0.05f : 0.11f), 6, 1, new Color(EditKit.ShelfBrass, 0.4f), 0) : new StyleBoxEmpty());
        tile.AddThemeStyleboxOverride("focus", shelf ? Lamp() : new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.14f), ShadowColor = new Color(1, 1, 1, 0.2f), ShadowSize = 12 });
        OwnWords(skin, tile);
        return tile;
    }

    /// <summary>A song, album or application in the look of the interface: its picture at the left and two lines.</summary>
    private Button OwnSearchRow(EditSkin skin, HFlowContainer parent, string name, string title, string caption, Func<float, int> px)
    {
        var tile = GridSearchRow(parent, name, title, caption, px);
        if (skin == EditSkin.Grid)
            return tile;
        if (skin == EditSkin.Panel)
        {
            PanelKeyLook(tile, px(15), left: true);
            TilePicture(tile).Material = null;
            OwnWords(skin, tile);
            return tile;
        }
        bool shelf = skin == EditSkin.Shelf;
        foreach (string state in TileStates)
            tile.AddThemeStyleboxOverride(state, shelf ? EditKit.ShelfSpine(state == "normal" ? 0.05f : 0.11f, state == "normal" ? 0.45f : 0.8f) : EditKit.XmbLine(state == "normal" ? 0 : 0.06f));
        tile.AddThemeStyleboxOverride("focus", shelf ? Lamp() : EditKit.XmbLight());
        TilePicture(tile).Material = null;
        OwnWords(skin, tile);
        return tile;
    }

    private static StyleBoxFlat Lamp()
    {
        var lamp = EditKit.Box(new Color(EditKit.ShelfAmber, 0.12f), 7, 2, EditKit.ShelfAmber, 0);
        lamp.ShadowColor = new Color(EditKit.ShelfAmber, 0.3f);
        lamp.ShadowSize = 8;
        return lamp;
    }

    private void OwnWords(EditSkin skin, Button tile)
    {
        bool first = true;
        foreach (var label in FindChildrenIn<Label>(tile))
        {
            label.AddThemeFontOverride("font", skin == EditSkin.Shelf ? first ? EditKit.ShelfSerif : ThemeDB.FallbackFont : skin == EditSkin.Panel ? PanelKit.Font : first ? XmbKit.Medium : XmbKit.Regular);
            if (skin == EditSkin.Shelf && !first)
                label.RemoveThemeFontOverride("font");
            label.AddThemeColorOverride("font_color", skin == EditSkin.Shelf ? first ? EditKit.ShelfCream : EditKit.ShelfDim : new Color(1, 1, 1, first ? 1 : 0.62f));
            first = false;
        }
    }

    /// <summary>A game result over the Grid: its icon as on the Grid (rounded, white frame) with the name and platform.</summary>
    private Button GridSearchIcon(HFlowContainer parent, string name, string title, string caption, Func<float, int> px)
    {
        float side = px(118);
        var tile = new Button
        {
            Name = name, CustomMinimumSize = new Vector2(side + px(12), side + px(58)), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{title}. {caption}", TooltipText = title
        };
        var none = new StyleBoxEmpty();
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            tile.AddThemeStyleboxOverride(state, none);
        tile.AddThemeStyleboxOverride("focus", GridKit.Focus(22, 0));
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        column.OffsetLeft = column.OffsetTop = px(6);
        column.OffsetRight = column.OffsetBottom = -px(6);
        column.AddThemeConstantOverride("separation", px(4));
        tile.AddChild(column);
        var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(side, side) };
        var box = GridKit.Box(GridKit.Card, px(20), 0, null, px(4), 6);
        frame.AddThemeStyleboxOverride("panel", box);
        var picture = new TextureRect
        {
            Name = "Picture", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Material = GridTile.MaskFor(new Vector2(side - px(8), side - px(8)), px(16))
        };
        frame.AddChild(picture);
        column.AddChild(frame);
        foreach (var (text, size, weight, soft) in new[] { (title, 14, 800, false), (caption, 12, 600, true) })
        {
            var label = new Label { Text = text, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font", GridFont(weight));
            label.AddThemeFontSizeOverride("font_size", px(size));
            label.AddThemeColorOverride("font_color", soft ? new Color(GridKit.Ink, 0.6f) : GridKit.Ink);
            column.AddChild(label);
        }
        parent.AddChild(tile);
        return tile;
    }

    /// <summary>A song, album or application over the Grid: a white card with its picture at the left and two lines.</summary>
    private Button GridSearchRow(HFlowContainer parent, string name, string title, string caption, Func<float, int> px)
    {
        var tile = new Button
        {
            Name = name, CustomMinimumSize = new Vector2(px(300), px(64)), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{title}. {caption}", TooltipText = title
        };
        tile.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Card, px(14), 1, GridKit.Line, px(8), 2));
        tile.AddThemeStyleboxOverride("hover", GridKit.Box(GridKit.Hover, px(14), 1, GridKit.Line, px(8), 2));
        tile.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Pressed, px(14), 1, GridKit.Line, px(8), 2));
        tile.AddThemeStyleboxOverride("focus", GridKit.Focus(px(14), px(8)));
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = row.OffsetTop = px(8);
        row.OffsetRight = row.OffsetBottom = -px(8);
        row.AddThemeConstantOverride("separation", px(10));
        tile.AddChild(row);
        var picture = new TextureRect
        {
            Name = "Picture", CustomMinimumSize = new Vector2(px(48), px(48)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
            Material = GridTile.MaskFor(new Vector2(px(48), px(48)), px(10))
        };
        row.AddChild(picture);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        foreach (var (text, size, weight, soft) in new[] { (title, 14, 800, false), (caption, 12, 600, true) })
        {
            var label = new Label { Text = text, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
            label.AddThemeFontOverride("font", GridFont(weight));
            label.AddThemeFontSizeOverride("font_size", px(size));
            label.AddThemeColorOverride("font_color", soft ? new Color(GridKit.Ink, 0.6f) : GridKit.Ink);
            column.AddChild(label);
        }
        row.AddChild(column);
        parent.AddChild(tile);
        return tile;
    }

    /// <summary>The way back from a screen opened by the search: the interface it was opened over.</summary>
    private Action SearchReturn(LauncherProfile profile, LauncherInterface? origin)
    {
        var restore = FrontInterface()?.ReturnToSelection() ?? _lastInterfaceReturn;
        return () =>
        {
            if (restore is not null)
                restore();
            else if (origin is { } type)
                ShowInterface(FreshProfile(profile), type);
            else
                ShowStartupInterface(FreshProfile(profile));
        };
    }

    /// <summary>Opens an interface with a game selected, as the search does (R1, R13 §5).</summary>
    private void ShowInterfaceAt(LauncherProfile profile, LauncherInterface type, long game)
    {
        profile = FreshProfile(profile);
        switch (type)
        {
            case LauncherInterface.Grid: _gridEditing = false; ShowGrid(profile, -1, game); break;
            case LauncherInterface.Shelf: ShowShelf(profile, null, game); break;
            case LauncherInterface.Xmb: ShowXmb(profile, null, game); break;
            case LauncherInterface.Panel: ShowPanel(profile, PanelLibraryAt(game)); break;
            case LauncherInterface.Wii: ShowWii(profile, WiiMenuAt(game)); break;
            case LauncherInterface.Spiral: ShowSpiral(profile, SpiralGamesAt(game)); break;
            default: ShowConsole(profile, type, ConsoleGamesAt(type, game)); break;
        }
    }

    // --- Original icons of the external applications (R13-06) ----------------------------------------------------

    private readonly Dictionary<string, Texture2D?> _appIcons = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The application's own icon, as Windows shows it, read once and kept as a PNG in the cache (the program's
    /// file and date are its key, so an update of the program gives its new icon). Null when Windows has none.
    /// </summary>
    private Texture2D? AppIconTexture(ExternalApp app)
    {
        string stamp;
        try
        {
            stamp = File.Exists(app.Path) ? File.GetLastWriteTimeUtc(app.Path).Ticks.ToString() : Directory.Exists(app.Path) ? "folder" : "";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            stamp = "";
        }
        if (stamp.Length == 0)
            return null;
        string key = app.Path + "|" + stamp;
        if (_appIcons.TryGetValue(key, out var known))
            return known;
        Texture2D? texture = null;
        try
        {
            string folder = Path.Combine(_dataDirectory, "cache", "app-icons");
            string file = Path.Combine(folder, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)))[..24] + ".png");
            Image? image = null;
            if (File.Exists(file))
                image = Image.LoadFromFile(file);
            else if (AppIcons.Extract(app.Path) is { } pixels)
            {
                image = Image.CreateFromData(pixels.Width, pixels.Height, false, Image.Format.Rgba8, pixels.Rgba);
                Directory.CreateDirectory(folder);
                image.SavePng(file);
            }
            if (image is not null && !image.IsEmpty())
                texture = ImageTexture.CreateFromImage(image);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GD.PushWarning($"Application icon unavailable ({error.GetType().Name}).");
        }
        _appIcons[key] = texture;
        return texture;
    }
}
