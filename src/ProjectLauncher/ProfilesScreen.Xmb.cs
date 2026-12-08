using Godot;
using ProjectLauncher.Core;

/// <summary>
/// XMB: a horizontal row of console and collection icons with their names, the games of the selected category in a
/// vertical list, and after exactly three seconds on a game its background, its music and its 3D case or booklet.
/// </summary>
public partial class ProfilesScreen
{
    private const double XmbPresentationDelay = 3;
    private const float XmbSpinDegrees = 14;
    private readonly Dictionary<XmbIconKind, ImageTexture> _xmbIcons = [];

    private enum XmbIconKind { Disc, Cartridge, Handheld, Computer, Collection, AutomaticCollection, Music, Soundtrack, Video }

    private void ShowXmb(LauncherProfile active, string? category = null, long selected = 0)
    {
        var browser = BeginInterface(active, "XmbBrowser");
        var (tools, library, details) = AddInterfaceToolbar(browser, active, LauncherInterface.Xmb);
        var selector = new Button { Text = T("Interfaces", "Interfaces") };
        selector.Pressed += () => ShowInterfaceSelector(active, selector);
        tools.AddChild(selector);
        tools.MoveChild(selector, 1);
        var options = new Button { Name = "XmbOptionsButton", Text = T("Opciones", "Options") };
        tools.AddChild(options);
        var buttons = tools.GetChildren().OfType<Button>().ToArray();
        Control surface = BuildXmb(browser, active, active.Settings.Display, preview: false, category, selected, buttons, library, details, options);
        ConnectInterfaceToolbar(tools, surface);
        var hint = new Label
        {
            Name = "XmbHint", AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T($"Confirmar: jugar · {InspectShortcut()}: inspeccionar · ↑ desde el primer juego · Barra superior: {ToolbarShortcut()}",
                $"Confirm: play · {InspectShortcut()}: inspect · ↑ from the first game · Toolbar: {ToolbarShortcut()}")
        };
        hint.AddThemeFontSizeOverride("font_size", Math.Max(12, Theme.DefaultFontSize - 4));
        browser.AddChild(hint);
        // A compact window keeps the room for the categories and games; the tutorial already explains the controls.
        void FitHint() => hint.Visible = !XmbCompact();
        surface.Resized += FitHint;
        FitHint();
        surface.GrabFocus();
        ScheduleInterfaceTutorial(active, LauncherInterface.Xmb, browser, surface, "XmbTutorial",
            T("Confirma para jugar. Pulsa arriba desde el primer juego para enfocar Interfaces. Usa izquierda y derecha para recorrer la barra, donde Ficha abre los datos del juego. Pulsa abajo para regresar al juego o arriba para saltar al último.",
                "Confirm to play. Press up from the first game to focus Interfaces. Use left and right to move along the toolbar, where Details opens the game information. Press down to return to the game or up to jump to the last game."));
    }

    private Control BuildXmb(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview,
        string? initialCategory = null, long initialGame = 0, Button[]? toolbar = null, Button? libraryButton = null, Button? detailsButton = null,
        Button? optionsButton = null)
    {
        long profileId = profile?.Id ?? 0;
        var preferences = profile is null || preview ? XmbPreferences.Default : _database.Xmb.GetPreferences(profileId);
        IReadOnlyList<ShelfRow> categories = profile is null ? [] : _database.Xmb.Categories(profileId);
        bool samples = preview && categories.Count == 0;
        if (samples)
            categories =
            [
                new("sample:console", T("Consola", "Console"), null,
                [
                    new(0, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                    new(0, GameSource.Rom, "", T("Carrera nocturna", "Night race"), T("Consola", "Console"), "")
                ]),
                new("sample:windows", "Windows", null, [new(0, GameSource.Windows, "", T("Ciudad en obras", "City at work"), "Windows", "")])
            ];
        bool reduceMotion = display.ReduceMotion;
        // The music library adds two categories after the games: albums are items, and Confirm opens their songs.
        var musicAlbums = new Dictionary<long, MusicAlbum>();
        var xmbVideos = new Dictionary<long, (GameVideo Video, GameEntry Game)>();
        if (!preview && profile is not null)
        {
            var extra = new List<ShelfRow>();
            foreach (var (key, name, section) in new[]
            {
                (XmbSoundtracksKey, T("Bandas sonoras", "Soundtracks"), MusicSection.Soundtracks),
                (XmbAlbumsKey, T("Álbumes", "Albums"), MusicSection.Albums)
            })
            {
                var albums = _database.Music.Albums(section);
                foreach (var album in albums)
                    musicAlbums[album.Id] = album;
                extra.Add(new ShelfRow(key, name, null, [.. albums.Select(album => new GameEntry(album.Id, GameSource.Rom, "", album.Title, album.Artist, ""))]));
            }
            categories = [.. categories, .. extra];
            // The videos category lists every game's videos, game by game; Confirm plays one inside the XMB.
            var counts = _database.Videos.Counts();
            if (counts.Count > 0)
            {
                var items = new List<GameEntry>();
                foreach (var owner in _library.ListAll(profileId).Where(game => counts.ContainsKey(game.Id)).OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase))
                    foreach (var video in _database.Videos.List(owner.Id))
                    {
                        xmbVideos[video.Id] = (video, owner);
                        items.Add(new GameEntry(video.Id, GameSource.Rom, "", video.Title, owner.Title, ""));
                    }
                if (items.Count > 0)
                    categories = [.. categories, new ShelfRow(XmbVideosKey, T("Vídeos", "Videos"), null, items)];
            }
        }
        long openAlbum = 0;
        int albumReturn = 0;

        var surface = new PanelContainer { Name = "XmbNavigation", FocusMode = FocusModeEnum.All, SizeFlagsVertical = SizeFlags.ExpandFill,
            AccessibilityName = T("Menú XMB", "XMB menu") };
        browser.AddChild(surface);
        Label? launchStatus = preview ? null : AddLaunchStatus(browser);
        var waves = new ColorRect { Name = "XmbWaves", MouseFilter = MouseFilterEnum.Ignore };
        using (var shader = new Shader { Code = XmbWaves })
        using (var material = new ShaderMaterial { Shader = shader })
        {
            material.SetShaderParameter("motion", reduceMotion ? 0f : 1f);
            material.SetShaderParameter("contrast", display.HighContrast ? 1f : 0f);
            material.SetShaderParameter("wave", new Color("#" + preferences.WaveColor));
            material.SetShaderParameter("base_color", new Color("#" + preferences.BackgroundColor));
            waves.Material = material;
        }
        surface.AddChild(waves);
        // The user's own background sits on the waves; the game's background covers both after three seconds.
        var custom = new TextureRect
        {
            Name = "XmbCustomBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Visible = false,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(0.6f, 0.6f, 0.6f, 0.85f)
        };
        if (!display.HighContrast && LoadGridMedia(preferences.BackgroundImage, reduceMotion: true) is { } own)
        {
            custom.Texture = own.Frames[0];
            custom.Visible = true;
        }
        surface.AddChild(custom);
        var visualizer = new ColorRect { Name = "XmbVisualizer", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        var visualizerMaterial = new ShaderMaterial();
        using (var shader = new Shader { Code = XmbVisualizerShader })
            visualizerMaterial.Shader = shader;
        visualizerMaterial.SetShaderParameter("motion", reduceMotion ? 0f : 1f);
        visualizerMaterial.SetShaderParameter("tint", display.HighContrast ? Colors.Yellow : new Color("#" + preferences.WaveColor));
        visualizerMaterial.SetShaderParameter("base_color", display.HighContrast ? Colors.Black : new Color("#" + preferences.BackgroundColor));
        visualizer.Material = visualizerMaterial;
        surface.AddChild(visualizer);
        var levels = new float[VisualizerBands];
        double idle = 0, shownFor = 0;
        var musicSettings = profile is null || preview ? MusicPreferences.Default : _database.Music.GetPreferences(profileId);
        var background = new TextureRect
        {
            Name = "XmbBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(0.35f, 0.35f, 0.35f)
        };
        surface.AddChild(background);
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            inset.AddThemeConstantOverride($"margin_{side}", 10);
        surface.AddChild(inset);
        var frame = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        inset.AddChild(frame);
        var categoryRow = new HBoxContainer { Name = "XmbPlatforms", MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(categoryRow);
        var categorySlots = MakeSlots(categoryRow, Math.Min(5, categories.Count), "XmbCategory");
        foreach (var slot in categorySlots)
        {
            slot.VerticalIconAlignment = VerticalAlignment.Top;
            slot.IconAlignment = HorizontalAlignment.Center;
            slot.AddThemeConstantOverride("icon_max_width", 28);
        }
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(columns);
        var playlist = new VBoxContainer { Name = "XmbGames", SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore };
        columns.AddChild(playlist);
        var gameSlots = MakeSlots(playlist, 5, "XmbGame");
        var presentation = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore };
        columns.AddChild(presentation);
        var stage = new Control { Name = "XmbStage", SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        presentation.AddChild(stage);
        var art = new TextureRect
        {
            Name = "XmbArt", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false
        };
        art.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.AddChild(art);
        // The 3D presentation shares the shape of the inspection: the same model, centred and slowly turning.
        var view = new SubViewportContainer
        {
            Name = "XmbPresentation", Stretch = true, Visible = false, MouseFilter = MouseFilterEnum.Stop,
            TooltipText = T("Inspeccionar", "Inspect")
        };
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.AddChild(view);
        var viewport = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible
        };
        view.AddChild(viewport);
        var scene = new Node3D { Name = "XmbScene" };
        viewport.AddChild(scene);
        var camera = new Camera3D { Name = "XmbCamera", Fov = 32, Current = true };
        scene.AddChild(camera);
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-38, -28, 0), LightEnergy = 1.1f });
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, 150, 0), LightEnergy = 0.35f });
        var environment = new WorldEnvironment();
        using (var settings = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("e8edf5"), AmbientLightEnergy = 0.6f
        })
            environment.Environment = settings;
        scene.AddChild(environment);
        var turntable = new Node3D { Name = "XmbTurntable" };
        scene.AddChild(turntable);
        var title = new Label { Name = "XmbSelectedTitle", HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        presentation.AddChild(title);
        var subtitle = new Label { Name = "XmbSelectedPlatform", HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
        presentation.AddChild(subtitle);
        // A screen reader describes the menu with the selected item and its platform.
        Callable.From(() =>
        {
            if (IsInstanceValid(surface) && surface.IsInsideTree())
                surface.AccessibilityDescribedByNodes = [surface.GetPathTo(title), surface.GetPathTo(subtitle)];
        }).CallDeferred();
        // The PS3-style player line: what plays, where it comes from and how far it has gone.
        var nowPlaying = new VBoxContainer { Name = "XmbNowPlaying", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        presentation.AddChild(nowPlaying);
        var nowTitle = new Label { Name = "XmbNowPlayingTitle", HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
        nowPlaying.AddChild(nowTitle);
        var nowProgress = new ProgressBar { Name = "XmbNowPlayingProgress", MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 6), MouseFilter = MouseFilterEnum.Ignore };
        nowPlaying.AddChild(nowProgress);
        var nowTime = new Label { Name = "XmbNowPlayingTime", HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        nowTime.AddThemeFontSizeOverride("font_size", Math.Max(12, Theme.DefaultFontSize - 4));
        nowPlaying.AddChild(nowTime);
        var music = new AudioStreamPlayer { Name = "XmbMusic", VolumeDb = -10 };
        surface.AddChild(music);
        var vlcMusic = new VlcStreamPlayer { Name = "XmbVlcMusic", VolumeDb = -10 };
        surface.AddChild(vlcMusic);

        var timer = new Godot.Timer { Name = "XmbPresentationDelay", OneShot = true, WaitTime = XmbPresentationDelay };
        surface.AddChild(timer);
        IReadOnlyList<GameEntry> games = [];
        int category = 0;
        if (initialCategory is not null)
        {
            int found = Enumerable.Range(0, categories.Count).FirstOrDefault(index => categories[index].Key == initialCategory
                || string.Equals(categories[index].Name, initialCategory, StringComparison.CurrentCultureIgnoreCase), -1);
            category = Math.Max(0, found);
        }
        int current = 0;
        // Five games fit in a roomy window; a compact one shows three around the selection.
        int capacity = XmbCompact() ? 3 : 5;
        bool spinning = false;
        Tween? entrance = null, fade = null;
        var categoryIndexes = new int[categorySlots.Length];
        var gameIndexes = new int[gameSlots.Length];
        var tree = GetTree();
        tree.ProcessFrame += Spin;
        surface.TreeExiting += () => tree.ProcessFrame -= Spin;
        if (libraryButton is not null)
            libraryButton.Pressed += () => ShowLibrary(profile!, returnTo: ReturnToSelection());
        if (toolbar is not null)
        {
            using var outline = new StyleBoxFlat
            {
                DrawCenter = false, BorderColor = display.HighContrast ? Colors.Yellow : Colors.LightSkyBlue,
                BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2
            };
            foreach (var button in toolbar)
            {
                button.AddThemeStyleboxOverride("focus", outline);
                button.GuiInput += input =>
                {
                    if (!input.IsActionPressed("ui_up", exactMatch: true))
                        return;
                    button.AcceptEvent();
                    if (games.Count > 0 && current != games.Count - 1)
                        SelectGame(games.Count - 1);
                    surface.GrabFocus();
                };
            }
        }
        if (optionsButton is not null)
            optionsButton.Pressed += () => ShowXmbOptions(optionsButton);

        for (int index = 0; index < categorySlots.Length; index++)
        {
            int slot = index;
            categorySlots[index].Pressed += () =>
            {
                surface.GrabFocus();
                if (categoryIndexes[slot] != category)
                    SelectCategory(categoryIndexes[slot]);
                else
                    categorySlots[slot].SetPressedNoSignal(true);
            };
        }
        for (int index = 0; index < gameSlots.Length; index++)
        {
            int slot = index;
            gameSlots[index].Pressed += () =>
            {
                surface.GrabFocus();
                if (current == gameIndexes[slot])
                {
                    gameSlots[slot].SetPressedNoSignal(true);
                    OpenGame();
                }
                else
                    SelectGame(gameIndexes[slot]);
            };
        }
        view.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                view.AcceptEvent();
                Inspect();
            }
        };

        timer.Timeout += Present;
        surface.Resized += () =>
        {
            // Measured on the window, not on the list, so showing more games can never keep itself from shrinking back.
            int fits = XmbCompact() ? 3 : 5;
            if (fits == capacity)
                return;
            capacity = fits;
            if (games.Count > 0)
                RenderSlots(gameSlots, gameIndexes, current, games.Count, item => games[item].Title, capacity);
        };

        surface.GuiInput += input =>
        {
            // While the visualizer fills the screen, the first press only brings the menu back.
            if (input is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true } or InputEventMouseButton { Pressed: true }
                || input is InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f })
            {
                bool hidden = inset.Modulate.A < 0.5f;
                idle = 0;
                if (hidden)
                {
                    inset.Modulate = Colors.White;
                    surface.AcceptEvent();
                    return;
                }
            }
            if (InMusic() && visualizer.Visible && (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } joy
                ? (joy.ButtonIndex == JoyButton.RightShoulder ? 1 : -1)
                : input is InputEventKey { Pressed: true, Keycode: Key.Q or Key.E } key ? (key.Keycode == Key.E ? 1 : -1) : 0) is int change and not 0)
            {
                surface.AcceptEvent();
                SetVisualizer((MusicVisualizer)Wrap((int)musicSettings.Visualizer + change, Enum.GetValues<MusicVisualizer>().Length), save: true);
                return;
            }
            if (toolbar is not null && current == 0 && input.IsActionPressed("ui_up", exactMatch: true))
            {
                surface.AcceptEvent();
                toolbar[0].GrabFocus();
                return;
            }
            if (categories.Count == 0)
                return;
            if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                MoveCategory(-1);
            else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                MoveCategory(1);
            else if (input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true))
                MoveGame(-1);
            else if (input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true))
                MoveGame(1);
            else if (input.IsActionPressed("ui_accept"))
            {
                surface.AcceptEvent();
                OpenGame();
                return;
            }
            else
                return;
            surface.AcceptEvent();
        };

        if (categories.Count > 0)
            SelectCategory(category, initialGame);
        else
        {
            foreach (var button in gameSlots)
                button.Hide();
            title.Text = T("Biblioteca vacía", "Library is empty");
            subtitle.Text = T("Importa juegos desde Biblioteca.", "Import games from Library.");
        }
        if (detailsButton is not null)
        {
            detailsButton.Disabled = categories.Count == 0;
            detailsButton.Pressed += () => OpenDetails();
            _inspect = Inspect;
        }
        if (!preview)
        {
            // Back leaves an open album before it leaves the XMB.
            var exit = _back;
            _back = () =>
            {
                if (inset.Modulate.A < 0.5f)
                {
                    inset.Modulate = Colors.White;
                    idle = 0;
                }
                else if (openAlbum != 0 && IsInstanceValid(surface))
                    CloseAlbum();
                else
                    exit?.Invoke();
            };
            var clock = new Godot.Timer { Name = "XmbPlayerClock", WaitTime = 0.25, Autostart = true };
            surface.AddChild(clock);
            clock.Timeout += UpdatePlayer;
            _music.Changed += UpdatePlayer;
            surface.TreeExiting += () => _music.Changed -= UpdatePlayer;
            SetVisualizer(musicSettings.Visualizer, save: false);
            UpdatePlayer();
        }
        return surface;

        bool InMusic() => categories.Count > 0 && categories[category].Key is XmbSoundtracksKey or XmbAlbumsKey;

        bool InVideos() => categories.Count > 0 && categories[category].Key == XmbVideosKey;

        (GameVideo Video, GameEntry Game)? CurrentVideo() => InVideos() && games.Count > 0 && xmbVideos.TryGetValue(games[current].Id, out var item) ? item : null;

        void WatchVideo(GameVideo video)
        {
            StopPresentation();
            music.Stop();
            vlcMusic.Close();
            bool fullScreen = _database.GetVideoPreferences(profileId).XmbFullScreen;
            // The presentation side of the layout, at the full height of the game column.
            Rect2 Region()
            {
                var side = stage.GetGlobalRect();
                var column = columns.GetGlobalRect();
                return new Rect2(side.Position.X, column.Position.Y, Math.Max(side.Size.X, column.End.X - side.Position.X), column.Size.Y);
            }
            PlayVideo(profile!, video, fullScreen ? VideoSurface.FullScreen : VideoSurface.Embedded, surface, region: Region,
                closed: () =>
                {
                    if (IsInstanceValid(surface) && surface.IsInsideTree())
                        surface.GrabFocus();
                });
        }

        MusicAlbum? CurrentAlbum() => !InMusic() ? null
            : openAlbum != 0 ? musicAlbums.GetValueOrDefault(openAlbum)
            : games.Count > 0 ? musicAlbums.GetValueOrDefault(games[current].Id) : null;

        void OpenAlbum(MusicAlbum album)
        {
            openAlbum = album.Id;
            albumReturn = current;
            games = [.. _database.Music.Tracks(album.Id).Select(track => new GameEntry(track.Id, GameSource.Rom, "", track.Title, track.Artist, ""))];
            int playing = _music.Album?.Id == album.Id && _music.Track is { } track ? Math.Max(0, games.ToList().FindIndex(item => item.Id == track.Id)) : 0;
            SelectGame(playing);
        }

        void CloseAlbum()
        {
            openAlbum = 0;
            games = categories[category].Games;
            SelectGame(Math.Clamp(albumReturn, 0, Math.Max(0, games.Count - 1)));
        }

        void SetVisualizer(MusicVisualizer chosen, bool save)
        {
            musicSettings = musicSettings with { Visualizer = chosen };
            visualizerMaterial.SetShaderParameter("mode", (int)chosen);
            shownFor = 0;
            if (save && profile is not null)
                _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with { Visualizer = chosen });
        }

        void UpdatePlayer()
        {
            if (!IsInstanceValid(surface))
                return;
            bool active = _music.Active;
            nowPlaying.Visible = active;
            visualizer.Visible = active && _music.Playing && InMusic();
            if (!visualizer.Visible)
                inset.Modulate = Colors.White;
            if (!active)
                return;
            var track = _music.Track!;
            nowTitle.Text = $"{(_music.Playing ? "▶" : "⏸")} {track.Title}{(track.Artist.Length > 0 ? " — " + track.Artist : "")}";
            long length = _music.LengthMs;
            nowProgress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            nowTime.Text = $"{_music.Album?.Title} · {MusicTime(_music.PositionMs)} / {MusicTime(length)}";
        }

        void MoveCategory(int step)
        {
            if (categories.Count > 1)
                SelectCategory(Wrap(category + step, categories.Count));
        }

        void MoveGame(int step)
        {
            if (games.Count > 1)
                SelectGame(Wrap(current + step, games.Count));
        }

        void SelectCategory(int index, long restoreGame = 0)
        {
            category = index;
            openAlbum = 0;
            games = categories[category].Games;
            RenderSlots(categorySlots, categoryIndexes, category, categories.Count, item => categories[item].Name);
            foreach (var (slot, item) in categorySlots.Zip(categoryIndexes))
                if (slot.Visible)
                    slot.Icon = XmbIcon(CategoryIcon(categories[item]));
            int restore = restoreGame == 0 ? 0 : Math.Max(0, Enumerable.Range(0, games.Count).FirstOrDefault(item => games[item].Id == restoreGame, 0));
            SelectGame(restore);
        }

        void SelectGame(int index)
        {
            StopPresentation();
            current = index;
            foreach (var button in gameSlots)
                button.Show();
            RenderSlots(gameSlots, gameIndexes, current, games.Count, item => games[item].Title, capacity);
            var game = games.Count > 0 ? games[current] : null;
            if (InMusic())
            {
                var album = CurrentAlbum();
                title.Text = game?.Title ?? T("Sin música en esta categoría · importa desde Música", "No music in this category · import from Music");
                subtitle.Text = album is null ? categories[category].Name
                    : openAlbum != 0 ? $"{album.Title} · {current + 1}/{games.Count}"
                    : $"{categories[category].Name} · {MusicKindName(album.Kind)}{(album.Artist.Length > 0 ? " · " + album.Artist : "")}";
                art.Texture = album is null ? null : LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];
                art.Visible = art.Texture is not null;
                visualizer.Visible = _music.Playing;
                if (album is not null)
                    timer.Start(XmbPresentationDelay);
                return;
            }
            visualizer.Visible = false;
            if (CurrentVideo() is { } shownVideo)
            {
                // A video shows its thumbnail; it plays only on Confirm, never by itself.
                title.Text = shownVideo.Video.Title;
                subtitle.Text = $"{shownVideo.Game.Title} · {VideoKindName(shownVideo.Video.Kind)}"
                    + (shownVideo.Video.DurationMs > 0 ? " · " + MusicTime(shownVideo.Video.DurationMs) : "") + " · " + VideoWhere(shownVideo.Video);
                art.Texture = VideoThumbnail(shownVideo.Video.Thumbnail);
                art.Visible = art.Texture is not null;
                return;
            }
            title.Text = game?.Title ?? T("Sin juegos en esta categoría", "No games in this category");
            var shown = categories[category];
            subtitle.Text = samples ? T("Juegos de ejemplo", "Sample games")
                : shown.Collection is null ? shown.Name
                : shown.Collection.Automatic ? T($"Colección automática · {shown.Name}", $"Automatic collection · {shown.Name}")
                : T($"Colección · {shown.Name}", $"Collection · {shown.Name}");
            using var image = game is null ? null : Art(game, ResourceKind.Logo) ?? Art(game, ResourceKind.Card);
            art.Texture = image;
            art.Visible = image is not null;
            // Every new selection starts its own three seconds; the previous presentation never carries over.
            if (game is not null)
                timer.Start(XmbPresentationDelay);
        }

        // Exactly three seconds on a game: its background, its music if it has any, and its 3D case or booklet.
        void Present()
        {
            if (games.Count == 0)
                return;
            var game = games[current];
            if (InMusic())
            {
                // An album presents its sleeve and record, turning like a game's case.
                if (CurrentAlbum() is not { } album || profile is null || preferences.Representation == XmbRepresentation.None)
                    return;
                var vinyl = BuildVinyl(turntable, album, display.HighContrast, "XmbVinyl");
                ShowModel(new Vector3(SleeveSize, SleeveSize, SleeveDepth));
                _ = vinyl;
                return;
            }
            using (var texture = Art(game, ResourceKind.Background))
                background.Texture = texture;
            if (preview || profile is null)
                return;
            if (preferences.Music)
                PlayMusic(game);
            var representation = _database.Xmb.Effective(profileId, game.Id);
            if (representation == XmbRepresentation.None)
                return;
            var assignment = _database.PhysicalFormats.Assign(game);
            if (representation == XmbRepresentation.Booklet)
                assignment = assignment with { Format = PhysicalFormats.Find(PhysicalFormats.CodeCardKey)!, MediaCount = 0 };
            var built = BuildPhysicalModel(turntable, "XmbModel", profile, game, assignment, _database.Metadata.GetDetails(game.Id));
            ShowModel(built.Size);
        }

        void ShowModel(Vector3 size)
        {
            // Closer than the inspection: the presentation has less room and shows the whole object at a glance.
            float distance = Math.Max(size.X, size.Y) * 2.1f + size.Z;
            camera.Position = new Vector3(0, 0, distance);
            art.Visible = false;
            view.Visible = true;
            if (reduceMotion)
            {
                turntable.Position = Vector3.Zero;
                turntable.RotationDegrees = new Vector3(0, -20, 0);
                return;
            }
            // The model enters from the right turning towards the viewer, then keeps turning slowly until inspected.
            turntable.Position = new Vector3(distance * 0.55f, 0, 0);
            turntable.RotationDegrees = new Vector3(0, -110, 0);
            entrance = surface.CreateTween().SetParallel();
            entrance.TweenProperty(turntable, "position", Vector3.Zero, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            entrance.TweenProperty(turntable, "rotation_degrees", new Vector3(0, -20, 0), 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            entrance.Chain().TweenCallback(Callable.From(() => spinning = true));
        }

        void StopPresentation()
        {
            timer.Stop();
            background.Texture = null;
            entrance?.Kill();
            entrance = null;
            spinning = false;
            fade?.Kill();
            fade = null;
            music.Stop();
            music.Stream = null;
            vlcMusic.Close();
            foreach (var node in turntable.GetChildren())
            {
                turntable.RemoveChild(node);
                node.QueueFree();
            }
            turntable.Position = Vector3.Zero;
            turntable.Rotation = Vector3.Zero;
            view.Visible = false;
        }

        void Spin()
        {
            if (spinning && view.Visible && IsInstanceValid(turntable))
                turntable.RotateY(Mathf.DegToRad(XmbSpinDegrees) * (float)GetProcessDeltaTime());
            if (!IsInstanceValid(visualizer) || !visualizer.Visible)
                return;
            double delta = GetProcessDeltaTime();
            // Reduced motion keeps a still picture instead of following the music.
            var heard = reduceMotion ? null : _music.Spectrum(VisualizerBands);
            for (int band = 0; band < VisualizerBands; band++)
                levels[band] = heard is null ? 0.3f : Math.Max(heard[band], levels[band] * 0.86f);
            visualizerMaterial.SetShaderParameter("bands", levels);
            float aspect = visualizer.Size.Y > 0 ? visualizer.Size.X / visualizer.Size.Y : 1.78f;
            visualizerMaterial.SetShaderParameter("aspect", aspect);
            shownFor += delta;
            if (musicSettings.AutoVisualizer && shownFor >= VisualizerAutoSeconds)
                SetVisualizer((MusicVisualizer)Wrap((int)musicSettings.Visualizer + 1, Enum.GetValues<MusicVisualizer>().Length), save: false);
            // After a while without input the menu steps aside and the visualizer fills the screen.
            idle += delta;
            if (idle >= VisualizerIdleSeconds && inset.Modulate.A > 0.5f && GetViewport().GuiGetFocusOwner() == surface)
                inset.Modulate = new Color(1, 1, 1, 0);
        }

        void PlayMusic(GameEntry game)
        {
            // The music library has priority: a game's own music never plays over it.
            if (_music.Playing || !profile!.Settings.Resources.Allows(LauncherInterface.Xmb, ResourceKind.Music))
                return;
            var (stream, file) = XmbMusicSource(game.Id);
            AudioStreamPlayer player = music;
            if (stream is not null)
            {
                music.Stream = stream;
                music.Play();
            }
            else if (file is null || !vlcMusic.Open(file, loop: true))
                return;
            else
                player = vlcMusic;
            player.VolumeDb = -40;
            fade = surface.CreateTween();
            fade.TweenProperty(player, "volume_db", -10f, 1.5);
        }

        void OpenGame()
        {
            if (!preview && CurrentVideo() is { } watched)
            {
                WatchVideo(watched.Video);
                return;
            }
            if (!preview && InMusic() && games.Count > 0)
            {
                if (openAlbum == 0)
                {
                    if (CurrentAlbum() is { } album)
                        OpenAlbum(album);
                }
                else
                {
                    StopPresentation();
                    _music.Play([.. games.Select(track => track.Id)], current);
                    UpdatePlayer();
                    timer.Start(XmbPresentationDelay);
                }
                return;
            }
            if (preview || games.Count == 0 || launchStatus is null)
                return;
            music.Stop();
            vlcMusic.Close();
            PlayGame(profile!, games[current], surface, launchStatus, () => { });
        }

        void Inspect()
        {
            if (!preview && profile is not null && CurrentAlbum() is { } album)
            {
                ShowVinylInspection(profile, album, GetViewport().GuiGetFocusOwner() ?? surface);
                return;
            }
            if (preview || games.Count == 0 || profile is null || InMusic() || InVideos())
                return;
            ShowInspection(profile, games[current], GetViewport().GuiGetFocusOwner() ?? surface);
        }

        void OpenDetails()
        {
            if (!preview && InMusic())
            {
                var album = CurrentAlbum();
                ShowMusic(profile!, ReturnToSelection(), categories[category].Key == XmbSoundtracksKey ? MusicTab.Soundtracks : MusicTab.Albums, album?.Id ?? 0);
                return;
            }
            if (!preview && CurrentVideo() is { } owned)
            {
                ShowGameVideos(profile!, owned.Game, ReturnToSelection(), owned.Video.Id);
                return;
            }
            if (preview || games.Count == 0)
                return;
            ShowMetadata(profile!, games[current], ReturnToSelection());
        }

        Action ReturnToSelection()
        {
            string? key = categories.Count > 0 ? categories[category].Key : null;
            long selected = openAlbum != 0 ? openAlbum : games.Count > 0 ? games[current].Id : 0;
            return () => ShowXmb(profile!, key, selected);
        }

        void Reload(string? key, long gameId) => ShowXmb(profile!, key, gameId);

        void ShowXmbOptions(Control opener)
        {
            var actions = new List<(string Text, Action Run)>();
            if (InMusic())
            {
                if (CurrentAlbum() is { } album)
                {
                    actions.Add((T("Inspeccionar vinilo", "Inspect record"), Inspect));
                    actions.Add((T("Abrir en Música", "Open in Music"), OpenDetails));
                }
                actions.Add((T("Preferencias de música…", "Music preferences…"), () => ShowMusicPreferences(profileId, opener, () =>
                {
                    musicSettings = _database.Music.GetPreferences(profileId);
                    SetVisualizer(musicSettings.Visualizer, save: false);
                })));
                if (_music.Playing)
                    actions.Add((T("Visualizador a pantalla completa", "Full-screen visualizer"), () =>
                    {
                        inset.Modulate = new Color(1, 1, 1, 0);
                        surface.GrabFocus();
                    }));
                actions.Add((T("Apariencia…", "Appearance…"), () => ShowAppearance(opener)));
                ShowShelfActionList(opener, actions, "XmbOptions", T("Opciones de la XMB", "XMB options"));
                return;
            }
            if (InVideos())
            {
                if (CurrentVideo() is { } selectedVideo)
                {
                    actions.Add((T("Ver vídeo", "Watch video"), () => WatchVideo(selectedVideo.Video)));
                    actions.Add((T($"Vídeos de «{selectedVideo.Game.Title}»…", $"\"{selectedVideo.Game.Title}\" videos…"), OpenDetails));
                }
                actions.Add((T("Preferencias de vídeo…", "Video preferences…"), () => ShowVideoPreferences(profile!, opener, () => { })));
                actions.Add((T("Apariencia…", "Appearance…"), () => ShowAppearance(opener)));
                ShowShelfActionList(opener, actions, "XmbOptions", T("Opciones de la XMB", "XMB options"));
                return;
            }
            var game = games.Count > 0 ? games[current] : null;
            var shown = categories.Count > 0 ? categories[category] : null;
            string? key = shown?.Key;
            if (game is not null)
                actions.Add((T("Inspeccionar caja", "Inspect case"), Inspect));
            if (game is not null && !samples)
                actions.Add((T("Vídeos…", "Videos…"), () => ShowVideoPicker(profile!, game, opener, WatchVideo,
                    () => ShowGameVideos(profile!, game, ReturnToSelection()))));
            actions.Add((T("Apariencia…", "Appearance…"), () => ShowAppearance(opener)));
            actions.Add((T("Presentación…", "Presentation…"), () => ShowPresentation(opener)));
            if (game is not null)
                actions.Add((T("Presentación de este juego…", "This game's presentation…"), () => ShowGamePresentation(opener, game)));
            var manual = _database.UserCollections.List(profileId).Where(item => !item.Automatic && item.Id != shown?.Collection?.Id).ToArray();
            if (game is not null && manual.Length > 0)
                actions.Add((T("Añadir a una colección…", "Add to a collection…"), () => ShowAddToCollection(profileId, opener, game, manual, () => Reload(key, game.Id))));
            if (game is not null && shown?.Collection is { Automatic: false } from)
                actions.Add((T("Quitar de esta colección", "Remove from this collection"), () =>
                {
                    _database.UserCollections.Remove(from.Id, game.Id);
                    Reload(key, 0);
                }));
            actions.Add((T("Nueva colección…", "New collection…"), () => ShowCollectionEditor(profileId, opener, null, id => Reload(ShelfStore.CollectionKey(id), 0))));
            if (shown?.Collection is { } collection)
            {
                actions.Add((T("Editar colección…", "Edit collection…"), () => ShowCollectionEditor(profileId, opener, collection, id => Reload(ShelfStore.CollectionKey(id), 0))));
                actions.Add((T("Eliminar colección…", "Delete collection…"), () => ConfirmDeleteCollection(profileId, opener, collection, () => Reload(null, 0))));
            }
            ShowShelfActionList(opener, actions, "XmbOptions", T("Opciones de la XMB", "XMB options"));
        }

        void ShowAppearance(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbAppearance", T("Apariencia de la XMB", "XMB appearance"), opener);
            body.AddChild(new Label { Text = T("Color de las ondas", "Wave colour") });
            var wave = new ColorPickerButton { Name = "XmbWaveColor", Color = new Color("#" + preferences.WaveColor), EditAlpha = false,
                CustomMinimumSize = new Vector2(120, 36), AccessibilityName = T("Color de las ondas", "Wave colour") };
            body.AddChild(wave);
            body.AddChild(new Label { Text = T("Color del fondo", "Background colour") });
            var back = new ColorPickerButton { Name = "XmbBackgroundColor", Color = new Color("#" + preferences.BackgroundColor), EditAlpha = false,
                CustomMinimumSize = new Vector2(120, 36), AccessibilityName = T("Color del fondo", "Background colour") };
            body.AddChild(back);
            var image = new LineEdit { Name = "XmbBackgroundImage", SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = T("Imagen de fondo propia (opcional): PNG, JPEG, WebP, BMP o GIF", "Own background image (optional): PNG, JPEG, WebP, BMP or GIF") };
            var imageRow = new HBoxContainer();
            imageRow.AddChild(image);
            var browse = new Button { Name = "XmbBackgroundBrowse", Text = T("Explorar…", "Browse…") };
            browse.Pressed += () => SelectPath(image, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
            imageRow.AddChild(browse);
            body.AddChild(imageRow);
            var clear = new CheckBox { Name = "XmbClearBackground", Text = T("Sin imagen de fondo propia", "No own background image"),
                ButtonPressed = preferences.BackgroundImage is null };
            body.AddChild(clear);
            image.TextChanged += _ => clear.ButtonPressed = image.Text.Trim().Length == 0 && preferences.BackgroundImage is null;
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = display.HighContrast
                    ? T("Con alto contraste activado, el fondo se muestra negro.", "With high contrast on, the background is black.")
                    : T("La XMB solo admite colores y fondo: no tiene widgets ni decoraciones.", "The XMB only takes colours and a background: it has no widgets or decorations.")
            });
            var restore = new Button { Name = "XmbAppearanceDefaults", Text = T("Restablecer apariencia", "Restore appearance") };
            body.AddChild(restore);
            var status = new Label { Name = "XmbAppearanceStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            body.AddChild(status);
            restore.Pressed += () => Save(preferences with
            {
                WaveColor = XmbPreferences.Default.WaveColor, BackgroundColor = XmbPreferences.Default.BackgroundColor, BackgroundImage = null
            });
            apply.Pressed += () =>
            {
                try
                {
                    // A path written in the field always wins over the checkbox, which only clears the image already in use.
                    string? own = image.Text.Trim().Length > 0 ? _database.GridMedia.Import(image.Text.Trim())
                        : clear.ButtonPressed ? null : preferences.BackgroundImage;
                    Save(preferences with { WaveColor = wave.Color.ToHtml(false), BackgroundColor = back.Color.ToHtml(false), BackgroundImage = own });
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    GD.Print($"XMB background rejected: {error.GetType().Name}");
                    status.Text = error is FileNotFoundException ? T("No se encontró el archivo.", "The file was not found.")
                        : T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.");
                }
            };
            SetPreferencesFocus(apply, cancel, wave, back, browse, clear, restore);
            OpenPreferencesDialog(dialog, new Vector2I(600, 560), wave);

            void Save(XmbPreferences changed)
            {
                _database.Xmb.SavePreferences(profileId, changed);
                dialog.Hide();
                ReturnToSelection()();
            }
        }

        void ShowPresentation(Control opener)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbPresentationSettings", T("Presentación de los juegos", "Game presentation"), opener);
            var representation = ShelfChoice(body, "XmbRepresentation", T("Tras tres segundos", "After three seconds"), (int)preferences.Representation,
                RepresentationNames());
            var withMusic = new CheckBox { Name = "XmbMusicEnabled", Text = T("Reproducir la música del juego", "Play the game's music"), ButtonPressed = preferences.Music };
            body.AddChild(withMusic);
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("Cada juego puede tener su propia excepción desde «Presentación de este juego». Los juegos sin música quedan en silencio. La música de la biblioteca tiene prioridad.",
                    "Each game can have its own exception from \"This game's presentation\". Games without music stay silent. The music library takes priority.")
            });
            apply.Pressed += () =>
            {
                _database.Xmb.SavePreferences(profileId, preferences with { Representation = (XmbRepresentation)representation.Selected, Music = withMusic.ButtonPressed });
                dialog.Hide();
                ReturnToSelection()();
            };
            SetPreferencesFocus(apply, cancel, representation, withMusic);
            OpenPreferencesDialog(dialog, new Vector2I(560, 360), representation);
        }

        void ShowGamePresentation(Control opener, GameEntry game)
        {
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("XmbGamePresentation", T("Presentación de este juego", "This game's presentation"), opener);
            body.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            var exception = _database.Xmb.GetException(profileId, game.Id);
            string global = RepresentationNames()[(int)preferences.Representation];
            var choice = ShelfChoice(body, "XmbGameRepresentation", T("Mostrar", "Show"), exception is { } value ? (int)value + 1 : 0,
                [T($"Como la opción global ({global})", $"As the global choice ({global})"), .. RepresentationNames()]);
            apply.Pressed += () =>
            {
                _database.Xmb.SetException(profileId, game.Id, choice.Selected == 0 ? null : (XmbRepresentation)(choice.Selected - 1));
                dialog.Hide();
                ReturnToSelection()();
            };
            SetPreferencesFocus(apply, cancel, choice);
            OpenPreferencesDialog(dialog, new Vector2I(560, 300), choice);
        }

        string[] RepresentationNames() =>
        [
            T("Caja o formato físico", "Case or physical format"), T("Folleto digital", "Digital booklet"), T("Solo fondo y música", "Background and music only")
        ];

        XmbIconKind CategoryIcon(ShelfRow row)
        {
            if (row.Key == XmbSoundtracksKey)
                return XmbIconKind.Soundtrack;
            if (row.Key == XmbAlbumsKey)
                return XmbIconKind.Music;
            if (row.Key == XmbVideosKey)
                return XmbIconKind.Video;
            if (row.Collection is not null)
                return row.Collection.Automatic ? XmbIconKind.AutomaticCollection : XmbIconKind.Collection;
            string name = row.Name.Trim().ToLowerInvariant();
            if (new[] { "ds", "3ds", "switch", "game boy", "gameboy", "gba", "gbc", "psp", "vita", "game gear", "lynx", "pocket", "wonderswan" }
                .Any(word => name == word || name.Contains(word + " ", StringComparison.Ordinal) || name.EndsWith(" " + word, StringComparison.Ordinal)
                    || (word.Length > 3 && name.Contains(word, StringComparison.Ordinal))))
                return XmbIconKind.Handheld;
            if (new[] { "windows", "pc", "steam", "epic", "gog", "dos", "linux", "mac" }.Any(word => name == word || name.StartsWith(word + " ", StringComparison.Ordinal)))
                return XmbIconKind.Computer;
            if (samples || row.Games.Count == 0)
                return XmbIconKind.Disc;
            return _database.PhysicalFormats.Assign(row.Games[0]).Format.Media switch
            {
                PhysicalMedia.Cartridge => XmbIconKind.Cartridge,
                PhysicalMedia.Disc => XmbIconKind.Disc,
                _ => XmbIconKind.Computer
            };
        }

        ImageTexture? Art(GameEntry game, ResourceKind kind) => samples ||
            (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind)) ? null : LoadPresentationArt(game.Id, kind);
    }

    /// <summary>
    /// The game's music: a looping Godot stream for OGG, MP3 and WAV, or a cached file LibVLC plays for the other
    /// formats. Both are null when the game has no music.
    /// </summary>
    private (AudioStream? Stream, string? File) XmbMusicSource(long gameId)
    {
        try
        {
            if (_database.Resources.ReadMusic(gameId) is not var (extension, bytes))
                return (null, null);
            switch (extension)
            {
                case ".ogg":
                    var ogg = AudioStreamOggVorbis.LoadFromBuffer(bytes);
                    if (ogg is not null)
                        ogg.Loop = true;
                    return (ogg, null);
                case ".mp3":
                    return (new AudioStreamMP3 { Data = bytes, Loop = true }, null);
                case ".wav":
                    return (AudioStreamWav.LoadFromBuffer(bytes), null);
                default:
                    // Managed resources may be stored compressed, so LibVLC gets a plain copy named by its content.
                    string folder = Path.Combine(_dataDirectory, "cache", "music-v1");
                    Directory.CreateDirectory(folder);
                    string file = Path.Combine(folder, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)) + extension);
                    if (!File.Exists(file))
                        File.WriteAllBytes(file, bytes);
                    return (null, file);
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.Print($"XMB music unavailable: {error.GetType().Name}");
            return (null, null);
        }
    }

    /// <summary>A white glyph for a category: the family of the console, or a collection. Drawn once and cached.</summary>
    private ImageTexture XmbIcon(XmbIconKind kind)
    {
        if (_xmbIcons.TryGetValue(kind, out var cached) && IsInstanceValid(cached))
            return cached;
        const int size = 64, samples = 4;
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        Vector2[] star = Enumerable.Range(0, 10).Select(index =>
        {
            float angle = Mathf.Pi * index / 5 - Mathf.Pi / 2;
            float radius = index % 2 == 0 ? 22 : 9.5f;
            return new Vector2(32 + Mathf.Cos(angle) * radius, 33 + Mathf.Sin(angle) * radius);
        }).ToArray();
        Vector2[] funnel = [new(10, 12), new(54, 12), new(37, 34), new(37, 52), new(27, 58), new(27, 34)];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                        if (Inside(new Vector2(x + (sx + 0.5f) / samples, y + (sy + 0.5f) / samples)))
                            hits++;
                if (hits > 0)
                    image.SetPixel(x, y, new Color(1, 1, 1, hits / (float)(samples * samples)));
            }
        }
        var texture = ImageTexture.CreateFromImage(image);
        _xmbIcons[kind] = texture;
        return texture;

        bool Inside(Vector2 point)
        {
            static bool Box(Vector2 p, float left, float top, float right, float bottom) => p.X >= left && p.X <= right && p.Y >= top && p.Y <= bottom;
            static bool Frame(Vector2 p, float left, float top, float right, float bottom, float line) =>
                Box(p, left, top, right, bottom) && !Box(p, left + line, top + line, right - line, bottom - line);
            switch (kind)
            {
                case XmbIconKind.Disc:
                {
                    float distance = point.DistanceTo(new Vector2(32, 32));
                    return distance <= 27 && distance >= 7 && !(distance > 11 && distance < 13);
                }
                case XmbIconKind.Cartridge:
                    return Box(point, 14, 8, 50, 56) && !Box(point, 19, 14, 45, 38) && !Box(point, 14, 8, 20, 14) && !Box(point, 22, 50, 42, 56);
                case XmbIconKind.Handheld:
                    return Frame(point, 16, 4, 48, 60, 3) || Frame(point, 21, 9, 43, 31, 2)
                        || Box(point, 22, 40, 30, 43) || Box(point, 24.5f, 37.5f, 27.5f, 45.5f)
                        || point.DistanceTo(new Vector2(40, 39)) <= 2.5f || point.DistanceTo(new Vector2(36, 44)) <= 2.5f;
                case XmbIconKind.Computer:
                    return Frame(point, 6, 8, 58, 44, 4) || Box(point, 28, 44, 36, 52) || Box(point, 18, 52, 46, 56);
                case XmbIconKind.Collection:
                    return Geometry2D.IsPointInPolygon(point, star) || Frame(point, 6, 50, 58, 58, 2.5f);
                case XmbIconKind.Music:
                case XmbIconKind.Soundtrack:
                {
                    // Two beamed notes; the soundtrack one stands on a strip of film.
                    float bottom = kind == XmbIconKind.Soundtrack ? 38 : 46;
                    bool notes = new Vector2((point.X - 22) / 1.3f, point.Y - bottom).Length() <= 6.5f || new Vector2((point.X - 46) / 1.3f, point.Y - bottom + 6).Length() <= 6.5f
                        || Box(point, 26.5f, 8, 30, bottom) || Box(point, 50.5f, 4, 54, bottom - 6)
                        || Geometry2D.IsPointInPolygon(point, [new(26.5f, 8), new(54, 4), new(54, 11), new(26.5f, 15)]);
                    bool film = kind == XmbIconKind.Soundtrack && Box(point, 4, 50, 60, 62)
                        && !(point.Y > 53 && point.Y < 59 && ((int)(point.X - 4) % 8) < 4);
                    return notes || film;
                }
                case XmbIconKind.Video:
                    // A screen with a play triangle.
                    return (Frame(point, 4, 10, 60, 50, 4) || Box(point, 22, 50, 42, 56))
                        || Geometry2D.IsPointInPolygon(point, [new(26, 20), new(42, 30), new(26, 40)]);
                default:
                    return Geometry2D.IsPointInPolygon(point, funnel);
            }
        }
    }

    /// <summary>A window too short for five games, the control hint and the category icons at the current text size.</summary>
    private bool XmbCompact() => GetViewport().GetVisibleRect().Size.Y < 500 * Math.Max(1f, Theme.DefaultFontSize / 16f);

    private static Button[] MakeSlots(Container parent, int count, string name)
    {
        var slots = new Button[count];
        for (int index = 0; index < count; index++)
        {
            var button = new Button { Name = name + index, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ToggleMode = true };
            slots[index] = button;
            parent.AddChild(button);
        }
        return slots;
    }

    private static void RenderSlots(Button[] buttons, int[] indexes, int selected, int count, Func<int, string> text, int limit = int.MaxValue)
    {
        int visible = Math.Min(Math.Min(count, buttons.Length), limit);
        for (int slot = 0; slot < buttons.Length; slot++)
        {
            var button = buttons[slot];
            button.Visible = slot < visible;
            if (!button.Visible)
                continue;
            int item = Wrap(selected + slot - (visible - 1) / 2, count);
            indexes[slot] = item;
            button.Text = text(item);
            button.SetPressedNoSignal(item == selected);
        }
    }

    private static int Wrap(int index, int count) => (index % count + count) % count;

    // PS3-style ribbons: two slow sine bands with a soft glow over a vertical gradient of the background colour.
    private const string XmbWaves = """
        shader_type canvas_item;
        uniform float motion = 1.0;
        uniform float contrast = 0.0;
        uniform vec4 wave : source_color = vec4(0.37, 0.77, 0.91, 1.0);
        uniform vec4 base_color : source_color = vec4(0.043, 0.114, 0.18, 1.0);
        void fragment() {
            vec3 base = mix(base_color.rgb * 0.55, min(base_color.rgb * 1.6 + 0.02, vec3(1.0)), UV.y);
            float t = TIME * motion;
            float first = UV.y - 0.6 - sin(UV.x * 5.0 + t * 0.48) * 0.10 - sin(UV.x * 2.3 + t * 0.21) * 0.03;
            float second = UV.y - 0.66 - sin(UV.x * 4.2 + t * 0.37 + 1.3) * 0.08;
            float lines = exp(-abs(first) * 130.0) + exp(-abs(first + 0.04) * 115.0) * 0.5 + exp(-abs(second) * 95.0) * 0.55;
            float glow = exp(-abs(first) * 12.0) * 0.16;
            COLOR = vec4(mix(base + (lines + glow) * wave.rgb, vec3(0.0), contrast), 1.0);
        }
        """;
}
