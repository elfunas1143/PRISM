using Godot;
using ProjectLauncher.Core;

/// <summary>
/// XMB (R6): the PS3 cross media bar. A horizontal bar of platform and collection icons (original logos when the user
/// has them) with the selected one fixed in place and named, the selected category's items in a vertical column whose
/// selection also stays fixed while the items slide past, and after exactly three seconds on a game its background,
/// logo, data, music and turning 3D case on the right. No cards or panels: text and icons over the waves, a band of
/// light behind the selection and its data and pills under its name (canvas approved 2026-12-23).
/// </summary>
public partial class ProfilesScreen
{
    private const double XmbPresentationDelay = 3;
    private readonly Dictionary<XmbIconKind, ImageTexture> _xmbIcons = [];
    private readonly Dictionary<string, ImageTexture?> _xmbLogos = [];
    /// <summary>The navigation sounds of the XMB on screen; while they play, the general click stays quiet.</summary>
    private XmbSounds? _xmbSounds;

    private enum XmbIconKind { Disc, Cartridge, Handheld, Computer, Collection, AutomaticCollection, Music, Soundtrack, Video, Download, Playlist, Folder }

    /// <summary>The games category shown while the library is empty (R16).</summary>
    private const string XmbEmptyGamesKey = "xmb:empty-games";

    private void ShowXmb(LauncherProfile active, string? category = null, long selected = 0)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "XmbBrowser", LauncherInterface.Xmb);
        Control surface = BuildXmb(browser, active, active.Settings.Display, preview: false, category, selected);
        // Rebuilt under a window that previews on it (Editar interfaz), the window keeps the focus; it returns to the
        // XMB when the window closes.
        if (_windowLayer.Count == 0)
            surface.GrabFocus();
        else
            _windowLayer.Retarget(surface);
        ScheduleInterfaceTutorial(active, LauncherInterface.Xmb, browser, surface, "XmbTutorial", InterfaceTutorialText(LauncherInterface.Xmb));
    }

    private Control BuildXmb(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview,
        string? initialCategory = null, long initialGame = 0)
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
        var musicAlbums = new Dictionary<long, MusicAlbum>();
        var xmbVideos = new Dictionary<long, (GameVideo Video, GameEntry Game)>();
        // R16: an empty library still has its games category, with the XMB's own empty message.
        if (!preview && profile is not null && categories.Count == 0)
            categories = [new ShelfRow(XmbEmptyGamesKey, T("Juegos", "Games"), null, [])];
        if (!preview && profile is not null)
            categories = [.. categories, .. XmbExtraCategories(profileId, musicAlbums, xmbVideos)];
        var logos = preview ? new Dictionary<string, string>() : _database.Shelves.Logos();
        // Where the Music category stands: its top (the folders), a folder's albums or playlists, or their songs.
        long musicFolder = 0, openAlbum = 0, openPlaylist = 0;
        int albumReturn = 0, folderReturn = 0;
        var trackAlbums = new Dictionary<long, long>();
        var trackLengths = new Dictionary<long, long>();
        bool playerShown = false, hintedPlaying = false;
        // What the right side and the background show now: a game presented, and a trailer playing behind without sound.
        bool presenting = false, previewing = false;
        float previewShade = 0;

        var surface = new PanelContainer { Name = "XmbNavigation", FocusMode = FocusModeEnum.All, SizeFlagsVertical = SizeFlags.ExpandFill,
            AccessibilityName = T("Menú XMB", "XMB menu") };
        browser.AddChild(surface);
        // Nothing frames the waves: they fill the whole interface (R1).
        surface.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        Label? launchStatus = null;
        var (waveHex, backHex) = XmbThemes.Colors(preferences, DateTime.Now);
        var waves = new ColorRect { Name = "XmbWaves", MouseFilter = MouseFilterEnum.Ignore };
        using (var shader = new Shader { Code = XmbKit.WavesShader })
        using (var material = new ShaderMaterial { Shader = shader })
        {
            material.SetShaderParameter("motion", reduceMotion ? 0f : 1f);
            material.SetShaderParameter("contrast", display.HighContrast ? 1f : 0f);
            material.SetShaderParameter("brightness", preferences.Brightness / 100f);
            material.SetShaderParameter("wave", new Color("#" + waveHex));
            material.SetShaderParameter("base_color", new Color("#" + backHex));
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
        visualizerMaterial.SetShaderParameter("tint", display.HighContrast ? Colors.Yellow : new Color("#" + waveHex));
        visualizerMaterial.SetShaderParameter("base_color", display.HighContrast ? Colors.Black : new Color("#" + backHex));
        visualizer.Material = visualizerMaterial;
        surface.AddChild(visualizer);
        var levels = new float[VisualizerBands];
        double idle = 0;
        long visualizedTrack = 0;
        var musicSettings = profile is null || preview ? MusicPreferences.Default : _database.Music.GetPreferences(profileId);
        // The background of a game or a trailer (PS3 PIC1), under a shade that keeps the menu's side dark and readable.
        var background = new TextureRect
        {
            Name = "XmbBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(1, 1, 1, 0)
        };
        surface.AddChild(background);
        var night = new Color("#" + backHex);
        Color Shade(float alpha) => display.HighContrast ? new Color(0, 0, 0, Math.Max(alpha, 0.75f))
            : new Color(night.R * 0.32f, night.G * 0.32f, night.B * 0.32f, alpha);
        var shadeGame = XmbParts.Blend((0, Shade(0.88f)), (0.45f, Shade(0.6f)), (0.75f, Shade(0.15f)), (1, Shade(0.35f)));
        var shadeVideo = XmbParts.Blend((0, Shade(0.9f)), (0.55f, Shade(0.55f)), (1, Shade(0.25f)));
        var shadePlaying = XmbParts.Blend((0, Shade(0.92f)), (0.5f, Shade(0.6f)), (1, Shade(0.1f)));
        var shade = new TextureRect { Name = "XmbShade", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore };
        surface.AddChild(shade);
        // The menu fills the whole screen; its hints float over the bottom right corner (canvas approved 2026-12-23).
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            inset.AddThemeConstantOverride($"margin_{side}", 0);
        surface.AddChild(inset);
        // The menu layer: everything is placed by hand each frame, so nothing gives it a minimum size.
        var layer = new Control { Name = "XmbLayer", MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        inset.AddChild(layer);
        // The band of light behind the selection.
        var glow = new TextureRect
        {
            Name = "XmbGlow", Texture = XmbKit.Glow(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore
        };
        layer.AddChild(glow);
        if (!preview)
        {
            launchStatus = AddLaunchStatus(layer);
            launchStatus.HorizontalAlignment = HorizontalAlignment.Center;
        }

        // The right side: the game's logo, its 3D case or booklet and its data, after three seconds; or an album.
        var gameLogo = new TextureRect
        {
            Name = "XmbGameLogo", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false
        };
        layer.AddChild(gameLogo);
        var stage = new Control { Name = "XmbStage", MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(stage);
        // The record peeks out from behind the cover and turns while it plays.
        var record = new TextureRect
        {
            Name = "XmbArtRecord", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false, Material = XmbParts.Material(XmbParts.RecordShader)
        };
        stage.AddChild(record);
        var art = new TextureRect
        {
            Name = "XmbArt", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false
        };
        stage.AddChild(art);
        // The 3D presentation shares the shape of the inspection: the same model, centred and slowly turning.
        var view = new PresentationTurntable("Xmb")
        {
            MouseFilter = MouseFilterEnum.Stop, TooltipText = T("Inspeccionar", "Inspect")
        };
        stage.AddChild(view);
        var info = new VBoxContainer { Name = "XmbInfo", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        info.AddThemeConstantOverride("separation", 0);
        layer.AddChild(info);
        var infoTitle = XmbKit.Text("XmbInfoTitle", 24, medium: true);
        var infoLine = XmbKit.Text("XmbInfoLine", 14);
        infoLine.Modulate = new Color(1, 1, 1, 0.85f);
        foreach (var label in new[] { infoTitle, infoLine })
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            info.AddChild(label);
        }
        var infoGap = new Control { MouseFilter = MouseFilterEnum.Ignore };
        info.AddChild(infoGap);
        var infoPills = new HBoxContainer { Name = "XmbInfoPills", Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        info.AddChild(infoPills);
        var infoFacts = new List<string>();

        // The date and the time of the top right corner.
        var clockLabel = XmbKit.Text("XmbClock", 22);
        var dateLabel = XmbKit.Text("XmbClockDate", 22);
        clockLabel.HorizontalAlignment = dateLabel.HorizontalAlignment = HorizontalAlignment.Right;
        layer.AddChild(clockLabel);
        layer.AddChild(dateLabel);
        // The game's own music, named while it sounds.
        var nowPlaying = new Panel { Name = "XmbNowPlaying", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(nowPlaying);
        var nowDisc = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        nowDisc.AddThemeStyleboxOverride("panel", XmbParts.Box(Colors.White, 100));
        nowPlaying.AddChild(nowDisc);
        var nowNote = XmbKit.Text("Note", 12, medium: true);
        (nowNote.Text, nowNote.HorizontalAlignment, nowNote.VerticalAlignment) = ("♪", HorizontalAlignment.Center, VerticalAlignment.Center);
        nowNote.AddThemeColorOverride("font_color", new Color("1a0a10"));
        nowNote.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        nowDisc.AddChild(nowNote);
        var nowTitle = XmbKit.Text("XmbNowPlayingTitle", 13);
        nowTitle.VerticalAlignment = VerticalAlignment.Center;
        nowPlaying.AddChild(nowTitle);
        var nowBars = new XmbEqualizer { Playing = true, Still = reduceMotion };
        nowPlaying.AddChild(nowBars);

        // The column and what belongs to its selection.
        var column = new Control { Name = "XmbGames", MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(column);
        var halo = new Panel { Name = "XmbHalo", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        column.AddChild(halo);
        const int CategorySlots = 9, ItemSlots = 11;
        var categoryButtons = new Button[Math.Min(CategorySlots, Math.Max(1, categories.Count))];
        var categoryShown = new int[categoryButtons.Length];
        var categoryGlow = new TextureRect { Name = "XmbCategoryGlow", Texture = XmbKit.Glow(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(categoryGlow);
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            var button = FlatXmbButton($"XmbCategory{index}");
            button.ExpandIcon = true;
            button.IconAlignment = HorizontalAlignment.Center;
            button.VerticalIconAlignment = VerticalAlignment.Center;
            categoryButtons[index] = button;
            categoryShown[index] = -1;
            layer.AddChild(button);
        }
        var categoryName = XmbKit.Text("XmbCategoryName", 17, medium: true);
        categoryName.HorizontalAlignment = HorizontalAlignment.Center;
        layer.AddChild(categoryName);
        var itemButtons = new Button[ItemSlots];
        var itemIcons = new TextureRect[ItemSlots];
        var itemBadges = new TextureRect[ItemSlots];
        var itemTitles = new Label[ItemSlots];
        var itemNumbers = new Label[ItemSlots];
        var itemTimes = new Label[ItemSlots];
        var itemLengths = new Label[ItemSlots];
        var itemShown = new int[ItemSlots];
        var discMaterial = XmbParts.Material(XmbParts.RecordShader);
        for (int index = 0; index < ItemSlots; index++)
        {
            var button = FlatXmbButton($"XmbGame{index}");
            var icon = new TextureRect
            {
                Name = "Icon", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            };
            button.AddChild(icon);
            // A download mark on games that are not installed (R6-06.3).
            var badge = new TextureRect
            {
                Name = "XmbDownload", Texture = XmbIcon(XmbIconKind.Download), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore, Visible = false,
                TooltipText = T("No instalado", "Not installed")
            };
            button.AddChild(badge);
            var label = XmbKit.Text("Title", 22);
            button.AddChild(label);
            // A song has its number and its length instead of a picture; a trailer, its length on the picture.
            var number = XmbKit.Text("Number", 15);
            var time = XmbKit.Text("Time", 15);
            number.HorizontalAlignment = time.HorizontalAlignment = HorizontalAlignment.Right;
            number.Modulate = new Color(1, 1, 1, 0.6f);
            time.Modulate = new Color(1, 1, 1, 0.8f);
            number.TextOverrunBehavior = time.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            button.AddChild(number);
            button.AddChild(time);
            var length = XmbKit.Text("Length", 10, medium: true);
            length.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            length.AddThemeStyleboxOverride("normal", XmbParts.Box(new Color(0, 0, 0, 0.7f), 4, 6));
            button.AddChild(length);
            itemButtons[index] = button;
            itemIcons[index] = icon;
            itemBadges[index] = badge;
            itemTitles[index] = label;
            itemNumbers[index] = number;
            itemTimes[index] = time;
            itemLengths[index] = length;
            itemShown[index] = -1;
            column.AddChild(button);
        }
        // The selected folder of music fans out its last three covers.
        var fan = new Control { Name = "XmbFan", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        column.AddChild(fan);
        var fanCovers = new TextureRect[3];
        for (int index = 0; index < 3; index++)
        {
            fanCovers[index] = new TextureRect { Name = $"Cover{index}", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore };
            fan.AddChild(fanCovers[index]);
        }
        var songBars = new XmbEqualizer { Name = "XmbSongBars", Still = reduceMotion, Visible = false };
        column.AddChild(songBars);
        var title = XmbKit.Text("XmbSelectedTitle", 30, medium: true);
        layer.AddChild(title);
        var subtitle = XmbKit.Text("XmbSelectedPlatform", 15);
        subtitle.Modulate = new Color(1, 1, 1, 0.85f);
        layer.AddChild(subtitle);
        // The pills under the line: favourite, soundtracks, trailer…
        var pills = new HBoxContainer { Name = "XmbPills", MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(pills);
        var pillTexts = new List<string>();
        string pillsShown = "";
        // The line of the trailer that plays behind.
        var previewLine = new XmbTimeline { Name = "XmbPreviewProgress", Thickness = 3, Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(previewLine);
        var previewTime = XmbKit.Text("XmbPreviewTime", 13);
        previewTime.Visible = false;
        layer.AddChild(previewTime);
        XmbMusicView? musicView = null;
        // A screen reader describes the menu with the selected item and its platform.
        Callable.From(() =>
        {
            if (IsInstanceValid(surface) && surface.IsInsideTree())
                surface.AccessibilityDescribedByNodes = [surface.GetPathTo(title), surface.GetPathTo(subtitle)];
        }).CallDeferred();
        // The PS3 launch: the screen goes dark while the selected icon grows (R6-08.2).
        var launchFade = new ColorRect { Name = "XmbLaunchFade", Color = new Color(0, 0, 0, 0), MouseFilter = MouseFilterEnum.Ignore };
        surface.AddChild(launchFade);
        var music = new AudioStreamPlayer { Name = "XmbMusic", VolumeDb = -10 };
        surface.AddChild(music);
        var vlcMusic = new VlcStreamPlayer { Name = "XmbVlcMusic", VolumeDb = -10 };
        surface.AddChild(vlcMusic);
        XmbSounds? sounds = null;
        if (!preview)
        {
            sounds = new XmbSounds(XmbSoundFiles.Folder(_dataDirectory), 80)
            {
                Enabled = _controls.Sounds
            };
            surface.AddChild(sounds);
            _xmbSounds = sounds;
        }

        var timer = new Godot.Timer { Name = "XmbPresentationDelay", OneShot = true, WaitTime = XmbPresentationDelay };
        surface.AddChild(timer);
        IReadOnlyList<GameEntry> games = [];
        int category = 0;
        // A folder of the Music category can be opened directly (soundtracks, albums or playlists).
        long initialFolder = initialCategory switch
        {
            XmbSoundtracksKey => XmbFolderSoundtracks,
            XmbAlbumsKey => XmbFolderAlbums,
            XmbPlaylistsKey => XmbFolderPlaylists,
            _ => 0
        };
        if (initialFolder != 0)
            initialCategory = XmbMusicKey;
        if (initialCategory is not null)
        {
            int found = Enumerable.Range(0, categories.Count).FirstOrDefault(index => categories[index].Key == initialCategory
                || string.Equals(categories[index].Name, initialCategory, StringComparison.CurrentCultureIgnoreCase), -1);
            category = Math.Max(0, found);
        }
        else if (initialGame != 0)
        {
            // R13: the search returns with a game selected; its category is the first that holds it.
            int holding = Enumerable.Range(0, categories.Count).FirstOrDefault(index => categories[index].Games.Any(game => game.Id == initialGame), -1);
            category = Math.Max(0, holding);
        }
        int current = 0;
        // Where the bar and the column are drawn, easing towards the selection; the selection itself never moves.
        float categoryScroll = category, itemScroll = 0, columnFade = 1, launchZoom = 1, launchDim = 1, sideDim = 1, turn = 0;
        bool hasTrailer = false;
        var solid = new Dictionary<Texture2D, bool>();
        var icons = new Dictionary<string, Texture2D?>();
        Tween? fade = null, reveal = null, launching = null;
        // Each new focus cancels a YouTube song still being asked for.
        int themeRequest = 0;
        XmbOptionsView? sideMenu = null;
        for (int index = 0; index < categoryButtons.Length; index++)
        {
            int slot = index;
            categoryButtons[slot].Pressed += () =>
            {
                surface.GrabFocus();
                if (categoryShown[slot] >= 0 && categoryShown[slot] != category)
                {
                    sounds?.Play(XmbSoundCue.Category);
                    SelectCategory(categoryShown[slot]);
                }
                else
                    categoryButtons[slot].SetPressedNoSignal(true);
            };
        }
        for (int index = 0; index < ItemSlots; index++)
        {
            int slot = index;
            itemButtons[slot].Pressed += () =>
            {
                surface.GrabFocus();
                itemButtons[slot].SetPressedNoSignal(false);
                if (itemShown[slot] < 0)
                    return;
                if (itemShown[slot] == current)
                    OpenGame();
                else
                {
                    sounds?.Play(XmbSoundCue.Cursor);
                    SelectGame(itemShown[slot]);
                }
            };
        }
        var tree = GetTree();
        tree.ProcessFrame += Frame;
        surface.TreeExiting += () =>
        {
            tree.ProcessFrame -= Frame;
            if (_xmbSounds == sounds)
                _xmbSounds = null;
        };
        view.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                view.AcceptEvent();
                Inspect();
            }
        };
        timer.Timeout += Present;

        surface.GuiInput += input =>
        {
            if (playerShown && musicView is not null)
            {
                if (!musicView.Handle(input, out bool leave))
                    return;
                surface.AcceptEvent();
                if (leave)
                    ShowPlayer(false);
                return;
            }
            // Any input keeps the menu; without it, the player opens after a while.
            if (input is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true } or InputEventMouseButton { Pressed: true }
                || input is InputEventJoypadMotion { AxisValue: > 0.5f or < -0.5f })
                idle = 0;
            if (sideMenu is not null || categories.Count == 0)
                return;
            if ((input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } joy
                ? (joy.ButtonIndex == JoyButton.RightShoulder ? 1 : -1)
                : input is InputEventKey { Pressed: true, Keycode: Key.Q or Key.E } key ? (key.Keycode == Key.E ? 1 : -1) : 0) is int change and not 0)
            {
                if (change > 0 && !InMusic() && !InVideos())
                    ToggleTrailer();
                else
                    return;
                surface.AcceptEvent();
                return;
            }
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

        if (!preview)
        {
            musicView = new XmbMusicView(this, surface, visualizerMaterial, levels, () => musicSettings.Visualizer, chosen => SetVisualizer(chosen, save: true),
                toggle =>
                {
                    if (toggle && profile is not null)
                    {
                        musicSettings = _database.Music.GetPreferences(profileId) with { AutoVisualizer = !musicSettings.AutoVisualizer };
                        _database.Music.SavePreferences(profileId, musicSettings);
                    }
                    return musicSettings.AutoVisualizer;
                }, sounds, RefreshInputHints);
            surface.MoveChild(musicView.Root, launchFade.GetIndex());
        }

        if (categories.Count > 0)
        {
            SelectCategory(category, initialFolder != 0 ? 0 : initialGame);
            if (initialFolder != 0 && InMusic())
            {
                SelectGame(Math.Max(0, Enumerable.Range(0, games.Count).FirstOrDefault(index => games[index].Id == initialFolder, 0)), jump: true);
                OpenFolder(initialFolder, initialGame);
            }
        }
        else
        {
            title.Text = T("Biblioteca vacía", "Library is empty");
            subtitle.Text = T("Añade juegos en Menú › Biblioteca de juegos.", "Add games in Menu › Game library.");
            Pills([]);
        }
        if (!preview && profile is not null)
        {
            _inspect = SecondAction;
            _xmbHints = XmbMenuHints;
            var context = new InterfaceContext(profile, LauncherInterface.Xmb, surface,
                () => !InMusic() && !InVideos() && games.Count > 0 ? games[current] : null,
                () => !playerShown && ((InMusic() && MusicDepth() == 1 && CurrentAlbum() is not null) || (!InMusic() && !InVideos() && games.Count > 0)),
                OpenDetails, ReturnToSelection)
            {
                Play = OpenGame,
                Videos = opener =>
                {
                    if (games.Count > 0 && !InMusic() && !InVideos())
                        ShowVideoPicker(profile!, games[current], opener, WatchVideo, () => ShowGameVideos(profile!, games[current], ReturnToSelection()));
                },
                InterfaceActions = XmbActions,
                EditInterface = opener => EditInterface(opener),
                EditInterfaceAt = key => EditInterface(surface, Enum.Parse<XmbEditCategory>(key))
            };
            // Triangle opens the PS3 options menu at the side.
            context = context with
            {
                Options = _ => ToggleSideMenu(context),
            };
            RegisterInterface(context);
        }
        if (!preview)
        {
            // Back closes the options menu level by level, then the player, then an open album, before it leaves the XMB.
            var exit = _back;
            _back = () =>
            {
                if (sideMenu is not null)
                    sideMenu.Back();
                else if (playerShown)
                {
                    sounds?.Play(XmbSoundCue.Back);
                    if (musicView?.Back() != true)
                        ShowPlayer(false);
                }
                else if (InMusic() && MusicDepth() > 0 && IsInstanceValid(surface))
                {
                    sounds?.Play(XmbSoundCue.Back);
                    CloseLevel();
                }
                else
                    exit?.Invoke();
            };
            var clock = new Godot.Timer { Name = "XmbPlayerClock", WaitTime = 0.25, Autostart = true };
            surface.AddChild(clock);
            clock.Timeout += UpdatePlayer;
            _music.Changed += UpdatePlayer;
            _video.Changed += PreviewChanged;
            _video.Finished += PreviewEnded;
            surface.TreeExiting += () =>
            {
                _music.Changed -= UpdatePlayer;
                _video.Changed -= PreviewChanged;
                _video.Finished -= PreviewEnded;
                if (previewing)
                {
                    previewing = false;
                    _video.Stop();
                }
            };
            SetVisualizer(musicSettings.Visualizer, save: false);
            UpdatePlayer();
        }
        SetClock();
        return surface;

        bool InMusic() => categories.Count > 0 && categories[category].Key == XmbMusicKey;

        // 0: the folders; 1: a folder's albums or playlists; 2: the songs of an album or playlist.
        int MusicDepth() => openAlbum != 0 || openPlaylist != 0 ? 2 : musicFolder != 0 ? 1 : 0;

        string FolderName(long folder) => folder switch
        {
            XmbFolderSoundtracks => T("Bandas sonoras", "Soundtracks"),
            XmbFolderAlbums => T("Álbumes", "Albums"),
            _ => T("Playlists", "Playlists")
        };

        string PlaylistName(long id) => id switch
        {
            XmbFavoriteSongs => T("Canciones favoritas", "Favourite songs"),
            XmbDownloadedSongs => T("Descargadas", "Downloaded"),
            _ => _database.Music.Playlists(profileId).FirstOrDefault(list => list.Id == id)?.Name ?? ""
        };

        IReadOnlyList<MusicTrack> PlaylistSongs(long id) => id switch
        {
            XmbFavoriteSongs => [.. _database.Music.TracksById(_database.Music.FavoriteTracks(profileId)).Values
                .OrderBy(track => musicAlbums.GetValueOrDefault(track.AlbumId)?.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(track => track.Disc).ThenBy(track => track.Number)],
            XmbDownloadedSongs => _database.Music.DownloadedTracks(),
            _ => _database.Music.PlaylistTracks(id)
        };

        IReadOnlyList<GameEntry> FolderItems(long folder) => folder switch
        {
            XmbFolderSoundtracks or XmbFolderAlbums => [.. musicAlbums.Values
                .Where(album => album.Kind.Section() == (folder == XmbFolderSoundtracks ? MusicSection.Soundtracks : MusicSection.Albums))
                // One game's soundtracks on several consoles stay together, each with its console.
                .OrderBy(album => album.GameTitle ?? album.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(album => album.GamePlatform ?? "", StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
                .Select(album => new GameEntry(album.Id, GameSource.Rom, "", album.Title,
                    album.GamePlatform is { Length: > 0 } console ? (album.Artist.Length > 0 ? $"{console} · {album.Artist}" : console) : album.Artist, ""))],
            // The automatic playlists first, as in the music section (R8).
            _ => [new GameEntry(XmbFavoriteSongs, GameSource.Rom, "", PlaylistName(XmbFavoriteSongs), "", ""),
                  new GameEntry(XmbDownloadedSongs, GameSource.Rom, "", PlaylistName(XmbDownloadedSongs), "", ""),
                  .. _database.Music.Playlists(profileId).Select(list => new GameEntry(list.Id, GameSource.Rom, "", list.Name, "", ""))]
        };

        void OpenFolder(long folder, long select = 0)
        {
            musicFolder = folder;
            folderReturn = current;
            openAlbum = openPlaylist = 0;
            games = FolderItems(folder);
            columnFade = 0;
            SelectGame(Math.Max(0, Enumerable.Range(0, games.Count).FirstOrDefault(index => games[index].Id == select, 0)), jump: true);
        }

        void OpenPlaylist(long id)
        {
            openPlaylist = id;
            albumReturn = current;
            var songs = PlaylistSongs(id);
            trackAlbums.Clear();
            foreach (var song in songs)
                (trackAlbums[song.Id], trackLengths[song.Id]) = (song.AlbumId, song.DurationMs);
            games = [.. songs.Select(track => new GameEntry(track.Id, GameSource.Rom, "", track.Title, track.Artist, ""))];
            int playing = _music.Track is { } now ? Math.Max(0, songs.ToList().FindIndex(song => song.Id == now.Id)) : 0;
            columnFade = 0;
            SelectGame(playing, jump: true);
        }

        // Back inside the Music category: from the songs to their folder, from a folder to the folders.
        void CloseLevel()
        {
            if (openAlbum != 0 || openPlaylist != 0)
            {
                openAlbum = openPlaylist = 0;
                games = FolderItems(musicFolder);
                columnFade = 0;
                SelectGame(Math.Clamp(albumReturn, 0, Math.Max(0, games.Count - 1)), jump: true);
                return;
            }
            musicFolder = 0;
            games = MusicTop();
            columnFade = 0;
            SelectGame(Math.Clamp(folderReturn, 0, Math.Max(0, games.Count - 1)), jump: true);
        }

        bool InVideos() => categories.Count > 0 && categories[category].Key == XmbVideosKey;

        (GameVideo Video, GameEntry Game)? CurrentVideo() => InVideos() && games.Count > 0 && xmbVideos.TryGetValue(games[current].Id, out var item) ? item : null;

        void WatchVideo(GameVideo video)
        {
            // In the category the trailers follow one another as listed; for a game, its own.
            var owner = CurrentVideo()?.Game ?? (games.Count > 0 && !InMusic() && !InVideos() ? games[current] : _library.ListAll(profileId).FirstOrDefault(item => item.Id == video.GameId));
            if (owner is null)
                return;
            List<(GameVideo Video, GameEntry Game)> queue = InVideos() ? [.. games.Select(item => xmbVideos[item.Id])]
                : [.. _database.Videos.List(owner.Id).Select(item => (item, owner))];
            int start = Math.Max(0, queue.FindIndex(item => item.Video.Id == video.Id));
            StopPresentation();
            PlayXmbVideo(profile!, queue, start, surface, LaunchGame, GoToGame, () =>
            {
                RefreshInputHints();
                if (IsInstanceValid(surface) && games.Count > 0 && !InMusic())
                    timer.Start(XmbPresentationDelay);
            });
            RefreshInputHints();
        }

        // Selects a game in the first category that holds it.
        void GoToGame(GameEntry game)
        {
            int holding = Enumerable.Range(0, categories.Count).FirstOrDefault(index => categories[index].Key is not (XmbVideosKey or XmbMusicKey)
                && categories[index].Games.Any(item => item.Id == game.Id), -1);
            if (holding < 0)
                return;
            sounds?.Play(XmbSoundCue.Category);
            SelectCategory(holding, game.Id);
        }

        // The trailer behind the menu, without sound; the music goes on.
        void StartPreview(GameVideo video)
        {
            if (preview || reduceMotion || playerShown || (_video.Active && !previewing))
                return;
            previewing = true;
            _video.Play(video, _database.GetVideoPreferences(profileId).Height, silent: true);
        }

        void StopPreview()
        {
            if (!previewing)
                return;
            previewing = false;
            _video.Stop();
            previewLine.Visible = previewTime.Visible = false;
        }

        // The still picture returns: the game's background, or the trailer's thumbnail.
        void EndPreview()
        {
            StopPreview();
            background.Texture = CurrentVideo() is { } shown ? VideoPicture(shown.Video, shown.Game) : games.Count > 0 && presenting ? XmbPresentationBackground(games[current]) : null;
            background.Modulate = new Color(1, 1, 1, background.Texture is null ? 0 : 1);
            DescribeVideo();
        }

        void PreviewChanged()
        {
            if (!previewing || !IsInstanceValid(background))
                return;
            if (_video.Error is not null)
                EndPreview();
            else if (_video.Texture is { } picture && _video.FramesShown > 0 && background.Texture != picture)
            {
                background.Texture = picture;
                Reveal(background, 1);
                DescribeVideo();
            }
        }

        void PreviewEnded()
        {
            if (previewing && IsInstanceValid(background))
                EndPreview();
        }

        // RB on a game: its first trailer behind the menu, or back to its picture.
        void ToggleTrailer()
        {
            if (preview || games.Count == 0)
                return;
            if (previewing)
                EndPreview();
            else if (_database.Videos.List(games[current].Id).FirstOrDefault() is { } trailer)
            {
                sounds?.Play(XmbSoundCue.Confirm);
                if (!presenting)
                {
                    timer.Stop();
                    Present();
                }
                // The game's own music gives way to nothing: the trailer has no sound.
                StartPreview(trailer);
            }
        }

        Texture2D? VideoPicture(GameVideo video, GameEntry game) => (Texture2D?)VideoThumbnail(video.Thumbnail) ?? XmbPresentationBackground(game);

        // The line and the pills of the selected trailer: while it plays behind, how to see it large.
        void DescribeVideo()
        {
            if (CurrentVideo() is not { } shown)
                return;
            bool playing = previewing && background.Texture is not null && background.Texture == _video.Texture;
            title.Text = VideoHeading(shown.Video, shown.Game);
            subtitle.Text = playing ? T($"Se reproduce detrás · {ConfirmName()} para verlo en grande", $"Playing behind · {ConfirmName()} to see it large")
                : $"{VideoKindName(shown.Video.Kind)} · {VideoWhere(shown.Video)}";
            Pills(playing ? [] : reduceMotion ? [$"{ConfirmName()} · {T("Ver", "Watch")}"]
                : [T("Vista previa sin sonido", "Preview without sound"), $"{ConfirmName()} · {T("Ver", "Watch")}"]);
        }

        string ConfirmName() => preview ? "A" : XmbHint('A', "").Key;

        void Pills(IEnumerable<string> texts)
        {
            pillTexts.Clear();
            pillTexts.AddRange(texts);
        }

        MusicAlbum? CurrentAlbum() => games.Count == 0 && openAlbum == 0 ? null : AlbumAt(current);

        // The album an item of the Music category shows: the album itself, or the album of a song.
        MusicAlbum? AlbumAt(int index)
        {
            if (!InMusic())
                return null;
            if (openAlbum != 0)
                return musicAlbums.GetValueOrDefault(openAlbum);
            if (index < 0 || index >= games.Count)
                return null;
            if (openPlaylist != 0)
                return trackAlbums.TryGetValue(games[index].Id, out long album) ? musicAlbums.GetValueOrDefault(album) : null;
            return musicFolder is XmbFolderSoundtracks or XmbFolderAlbums ? musicAlbums.GetValueOrDefault(games[index].Id) : null;
        }

        void OpenAlbum(MusicAlbum album)
        {
            openAlbum = album.Id;
            openPlaylist = 0;
            albumReturn = current;
            var songs = _database.Music.Tracks(album.Id);
            foreach (var song in songs)
                trackLengths[song.Id] = song.DurationMs;
            games = [.. songs.Select(track => new GameEntry(track.Id, GameSource.Rom, "", track.Title, track.Artist, ""))];
            int playing = _music.Album?.Id == album.Id && _music.Track is { } track ? Math.Max(0, games.ToList().FindIndex(item => item.Id == track.Id)) : 0;
            columnFade = 0;
            SelectGame(playing, jump: true);
        }

        // The songs of a folder of the Music category, for playing it at random and for counting them.
        IReadOnlyList<long> FolderSongs(long folder) => folder == XmbFolderPlaylists
            ? [.. FolderItems(folder).SelectMany(list => PlaylistSongs(list.Id)).Select(song => song.Id).Distinct()]
            : [.. FolderAlbums(folder).SelectMany(album => _database.Music.Tracks(album.Id)).Select(song => song.Id)];

        IEnumerable<MusicAlbum> FolderAlbums(long folder) => musicAlbums.Values
            .Where(album => album.Kind.Section() == (folder == XmbFolderSoundtracks ? MusicSection.Soundtracks : MusicSection.Albums));

        string Songs(int count) => count == 1 ? T("1 canción", "1 song") : T($"{count} canciones", $"{count} songs");

        string FolderSummary(long folder)
        {
            if (folder == XmbFolderPlaylists)
            {
                int lists = FolderItems(folder).Count;
                return $"{lists} playlists · {Songs(FolderSongs(folder).Count)}";
            }
            var albums = FolderAlbums(folder).ToList();
            return $"{(albums.Count == 1 ? T("1 álbum", "1 album") : T($"{albums.Count} álbumes", $"{albums.Count} albums"))} · {Songs(albums.Sum(album => album.TrackCount))}";
        }

        // The covers the selected folder fans out: its last three albums, or those of its playlists' songs.
        List<Texture2D> FolderCovers(long folder)
        {
            var albums = folder == XmbFolderPlaylists
                ? _database.Music.TracksById(FolderSongs(folder).Take(60)).Values.Select(song => song.AlbumId).Distinct().Select(id => musicAlbums.GetValueOrDefault(id)).OfType<MusicAlbum>()
                : FolderAlbums(folder).OrderByDescending(album => album.Id);
            var covers = new List<Texture2D>();
            foreach (var album in albums.Take(12))
                if (covers.Count < 3 && LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0] is { } cover)
                    covers.Add(cover);
            return covers;
        }

        // The folders, with what is playing at the end.
        IReadOnlyList<GameEntry> MusicTop() => !preview && _music.Track is { } song
            ? [.. categories[category].Games, new GameEntry(XmbNowPlayingItem, GameSource.Rom, "", T($"Sonando ahora · {song.Title}", $"Now playing · {song.Title}"), "", "")]
            : categories[category].Games;

        // X in the Music category: the folder, the playlist or the album at random.
        void ShuffleHere()
        {
            if (games.Count == 0)
                return;
            IReadOnlyList<long> songs = MusicDepth() switch
            {
                0 when games[current].Id == XmbNowPlayingItem => [],
                0 => FolderSongs(games[current].Id),
                1 when musicFolder == XmbFolderPlaylists => [.. PlaylistSongs(games[current].Id).Select(song => song.Id)],
                1 => [.. _database.Music.Tracks(games[current].Id).Select(song => song.Id)],
                _ => [.. games.Select(song => song.Id)]
            };
            if (songs.Count == 0)
            {
                if (_music.Active && MusicDepth() == 0 && games[current].Id == XmbNowPlayingItem)
                    ShowPlayer(true);
                return;
            }
            sounds?.Play(XmbSoundCue.Confirm);
            StopPresentation();
            _xmbPlayer = true;
            _music.SetShuffle(true);
            _music.Play([.. songs], Random.Shared.Next(songs.Count));
            ShowPlayer(true);
        }

        // X (Square): inspect a game or a record, play at random in the folders and albums, go to a trailer's game.
        void SecondAction()
        {
            if (sideMenu is not null)
                return;
            if (playerShown)
                musicView?.Queue();
            else if (CurrentVideo() is { } shown)
                GoToGame(shown.Game);
            else if (InMusic() && !(MusicDepth() == 1 && musicFolder != XmbFolderPlaylists))
                ShuffleHere();
            else
                Inspect();
        }

        List<ControlHint> XmbMenuHints()
        {
            if (sideMenu is { } open)
                return [XmbHint('A', open.Choosing ? T("Cambiar", "Change") : T("Aceptar", "Accept")), XmbHint('B', T("Volver", "Back"), () => _back?.Invoke())];
            if (playerShown && musicView is not null)
                return musicView.Hints();
            var options = XmbHint('Y', T("Opciones", "Options"), () => _viewOptions?.Invoke(surface));
            if (InMusic())
            {
                var shuffle = XmbHint('X', T("Aleatorio", "Shuffle"), ShuffleHere);
                var back = XmbHint('B', T("Volver", "Back"), () => _back?.Invoke());
                if (MusicDepth() == 2)
                    return games.Count == 0 ? [options, back] : [XmbHint('A', T("Reproducir", "Play"), OpenGame), shuffle, options, back];
                if (games.Count == 0)
                    return MusicDepth() == 0 ? [options] : [options, back];
                var open_ = XmbHint('A', T("Abrir", "Open"), OpenGame);
                return MusicDepth() == 0 ? games[current].Id == XmbNowPlayingItem ? [open_, options] : [open_, options, shuffle]
                    : [open_, options, musicFolder == XmbFolderPlaylists ? shuffle : XmbHint('X', T("Inspeccionar", "Inspect"), Inspect), back];
            }
            if (InVideos())
                return games.Count == 0 ? [options] : [XmbHint('A', T("Ver", "Watch"), OpenGame), options, XmbHint('X', T("Ir al juego", "Go to the game"), SecondAction)];
            var menu = XmbHint('M', T("Menú", "Menu"), () =>
            {
                if (_store.GetActiveProfile() is { } user)
                    ShowUniversalMenu(user, surface);
            });
            if (games.Count == 0)
                return [options, menu];
            return [XmbHint('A', games[current].Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Jugar", "Play"), OpenGame), options,
                XmbHint('X', T("Inspeccionar", "Inspect"), Inspect),
                presenting && !reduceMotion && hasTrailer ? XmbHint('R', T("Tráiler", "Trailer"), ToggleTrailer) : menu];
        }

        void SetVisualizer(MusicVisualizer chosen, bool save)
        {
            musicSettings = musicSettings with { Visualizer = chosen };
            visualizerMaterial.SetShaderParameter("mode", (int)chosen);
            if (save && profile is not null)
                _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with { Visualizer = chosen });
        }

        // The PS3 player: the menu steps aside and the song's details float over the visualizer.
        void ShowPlayer(bool shown)
        {
            _xmbPlayer = playerShown = shown && _music.Active && InMusic();
            idle = 0;
            inset.Visible = !playerShown;
            musicView?.Show(playerShown);
            if (playerShown)
            {
                StopPresentation();
                surface.GrabFocus();
            }
            else if (InMusic())
                DescribeMusic(games.Count > 0 ? games[current] : null);
            UpdatePlayer();
            RefreshInputHints();
        }

        void SetClock()
        {
            (dateLabel.Text, clockLabel.Text) = XmbKit.Clock(DateTime.Now, _language == LauncherLanguage.Spanish);
        }

        void UpdatePlayer()
        {
            if (!IsInstanceValid(surface))
                return;
            SetClock();
            bool active = _music.Active;
            // The visualizer can change by itself at every song.
            if (_music.Track is { } song && song.Id != visualizedTrack)
            {
                bool first = visualizedTrack == 0;
                visualizedTrack = song.Id;
                if (!first && musicSettings.AutoVisualizer && InMusic())
                    SetVisualizer((MusicVisualizer)Wrap((int)musicSettings.Visualizer + 1, Enum.GetValues<MusicVisualizer>().Length), save: false);
            }
            if (playerShown && (!active || !InMusic()))
            {
                _xmbPlayer = playerShown = false;
                musicView?.Show(false);
                inset.Visible = true;
                RefreshInputHints();
            }
            // The visualizer belongs to the player; the menu keeps its waves.
            visualizer.Visible = active && playerShown;
            if (playerShown)
            {
                musicView?.Update();
                if (hintedPlaying != _music.Playing)
                    RefreshInputHints();
                hintedPlaying = _music.Playing;
            }
            // What is playing joins the folders, or leaves them.
            else if (InMusic() && MusicDepth() == 0)
            {
                string now = MusicTop() is { Count: > 0 } top ? top[^1].Title : "";
                if (games.Count == 0 || games[^1].Title != now)
                {
                    games = MusicTop();
                    icons.Clear();
                    foreach (var button in itemButtons)
                        button.SetMeta("index", -1);
                    if (current >= games.Count || games[current].Id == XmbNowPlayingItem)
                        SelectGame(Math.Min(current, games.Count - 1), jump: true);
                }
            }
        }

        void MoveCategory(int step)
        {
            if (categories.Count < 2)
                return;
            sounds?.Play(XmbSoundCue.Category);
            SelectCategory(Wrap(category + step, categories.Count));
        }

        void MoveGame(int step)
        {
            if (games.Count < 2)
                return;
            sounds?.Play(XmbSoundCue.Cursor);
            SelectGame(Wrap(current + step, games.Count));
        }

        void SelectCategory(int index, long restoreGame = 0)
        {
            // Wrapping from one end to the other jumps; neighbours slide.
            if (Math.Abs(index - category) > 1 || reduceMotion)
                categoryScroll = reduceMotion ? index : index + Math.Sign(category - index) * 0.5f;
            category = index;
            musicFolder = openAlbum = openPlaylist = 0;
            games = InMusic() ? MusicTop() : categories[category].Games;
            columnFade = reduceMotion ? 1 : 0;
            int restore = restoreGame == 0 ? 0 : Math.Max(0, Enumerable.Range(0, games.Count).FirstOrDefault(item => games[item].Id == restoreGame, 0));
            SelectGame(restore, jump: true);
        }

        void SelectGame(int index, bool jump = false)
        {
            StopPresentation();
            if (jump || reduceMotion)
                itemScroll = index;
            else if (Math.Abs(index - current) > 1)
                itemScroll = index + Math.Sign(current - index) * 0.5f;
            current = index;
            var game = games.Count > 0 ? games[current] : null;
            art.Visible = record.Visible = false;
            hasTrailer = false;
            Pills([]);
            fan.Visible = false;
            if (InMusic())
                DescribeMusic(game);
            else if (CurrentVideo() is { } shownVideo)
            {
                art.Texture = VideoPicture(shownVideo.Video, shownVideo.Game);
                // The trailer's own picture fills the screen at once; after three seconds it plays there without sound.
                background.Texture = art.Texture;
                if (background.Texture is not null)
                    Reveal(background, 1);
                DescribeVideo();
                if (!preview)
                    timer.Start(XmbPresentationDelay);
            }
            else
            {
                title.Text = game?.Title ?? (categories[category].Key == XmbEmptyGamesKey ? T("Biblioteca vacía", "Library is empty")
                    : T("Sin juegos en esta categoría", "No games in this category"));
                var shown = categories[category];
                subtitle.Text = samples ? T("Juegos de ejemplo", "Sample games")
                    : shown.Key == XmbEmptyGamesKey ? T("Añade juegos en Menú › Biblioteca de juegos.", "Add games in Menu › Game library.")
                    : game is null ? shown.Name : GameLine(game);
                // Every new selection starts its own three seconds; the previous presentation never carries over.
                if (game is not null)
                {
                    if (!samples && !preview)
                        GamePills(game);
                    timer.Start(XmbPresentationDelay);
                }
            }
            Arrange();
            if (!preview)
                RefreshInputHints();
        }

        string GameLine(GameEntry game)
        {
            var parts = new List<string> { game.Platform };
            if (!preview && profile is not null && _database.Sessions.Get(profileId, game.Id) is { Launches: > 0 } stats)
            {
                if (stats.Observed > TimeSpan.Zero)
                    parts.Add(T($"Jugado {FormatPlayTime(stats.Observed)}", $"Played {FormatPlayTime(stats.Observed)}"));
                if (XmbAgo(stats.LastLaunched) is { Length: > 0 } ago)
                    parts.Add(T($"Última vez {ago}", $"Last time {ago}"));
            }
            return string.Join(" · ", parts.Where(part => part.Length > 0));
        }

        void GamePills(GameEntry game)
        {
            hasTrailer = _database.Videos.List(game.Id).Count > 0;
            var texts = new List<string>();
            if (_library.GetPersonalDetails(profileId, game.Id).Favorite)
                texts.Add(T("★ Favorito", "★ Favourite"));
            string? key = MusicStore.GameKey(game.Title);
            int soundtracks = key is null ? 0 : musicAlbums.Values.Count(album => album.GameKey == key);
            if (soundtracks > 0)
                texts.Add(T($"Bandas sonoras: {soundtracks}", $"Soundtracks: {soundtracks}"));
            if (hasTrailer)
                texts.Add(presenting && !reduceMotion ? T($"▶ Tráiler en el fondo · {XmbHint('R', "").Key}", $"▶ Trailer behind · {XmbHint('R', "").Key}") : T("▶ Tráiler", "▶ Trailer"));
            Pills(texts);
        }

        void DescribeMusic(GameEntry? game)
        {
            var album = CurrentAlbum();
            title.Text = game?.Title ?? T("Sin música aquí · importa desde Música", "No music here · import from Music");
            subtitle.Text = game is null ? MusicDepth() == 2 ? "" : FolderName(musicFolder) : "";
            if (game is null)
                return;
            if (MusicDepth() == 0)
            {
                if (game.Id == XmbNowPlayingItem)
                {
                    title.Text = T("Sonando ahora", "Now playing");
                    subtitle.Text = _music.Track is { } song ? song.Artist.Length > 0 ? $"{song.Title} · {song.Artist}" : song.Title : "";
                    return;
                }
                subtitle.Text = FolderSummary(game.Id);
                var covers = FolderCovers(game.Id);
                for (int index = 0; index < 3; index++)
                    fanCovers[index].Texture = index < 3 - covers.Count ? null : covers[2 - index];
                fan.Visible = covers.Count > 0;
                if (game.Id != XmbFolderPlaylists && FolderAlbums(game.Id).MaxBy(item => item.Id) is { } newest)
                    Pills([T($"Recientes: {newest.Title}", $"Recent: {newest.Title}")]);
                return;
            }
            if (MusicDepth() == 1 && musicFolder == XmbFolderPlaylists)
            {
                subtitle.Text = Songs(PlaylistSongs(game.Id).Count);
                return;
            }
            if (album is null)
                return;
            string facts = string.Join(" · ", new[] { album.Artist, album.Year, Songs(album.TrackCount) }.Where(part => part.Length > 0));
            if (MusicDepth() == 1)
            {
                subtitle.Text = facts;
                var texts = new List<string>();
                if (album.GamePlatform is { Length: > 0 } console)
                    texts.Add(console);
                if (_database.Music.FavoriteAlbums(profileId).Contains(album.Id))
                    texts.Add(T("★ Favorito", "★ Favourite"));
                Pills(texts);
            }
            else
                subtitle.Text = string.Join(" · ", new[] { game.Platform, album.Title }.Where(part => part.Length > 0));
            art.Texture = LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];
            art.Visible = art.Texture is not null;
            record.Texture = art.Texture ?? XmbIcon(XmbIconKind.Music);
            record.Visible = true;
            infoTitle.Text = album.Title;
            infoLine.Text = facts;
            infoFacts.Clear();
            BuildInfoPills();
            info.Visible = true;
            info.Modulate = Colors.White;
            if (MusicDepth() == 1)
                timer.Start(XmbPresentationDelay);
        }

        void BuildInfoPills()
        {
            foreach (Node child in infoPills.GetChildren())
            {
                infoPills.RemoveChild(child);
                child.QueueFree();
            }
            float u = Math.Min(layer.Size.Y / 698f, layer.Size.X / 1240f), scale = Math.Max(1f, Theme.DefaultFontSize / 16f);
            infoPills.AddThemeConstantOverride("separation", (int)(8 * u));
            foreach (string text in infoFacts)
                infoPills.AddChild(XmbParts.Pill(text, Math.Max(10, (int)Math.Round(12 * u * scale)), u * scale));
        }

        // The layout of the bar and the column for the current scroll positions (canvas approved 2026-12-23): its
        // measures are those of a 1240 × 698 screen, and the right side keeps its distance to the right edge.
        void Arrange()
        {
            var size = layer.Size;
            if (size.X < 2 || size.Y < 2)
                return;
            float scale = Math.Max(1f, Theme.DefaultFontSize / 16f);
            float u = Math.Min(size.Y / 698f, size.X / 1240f), width = size.X;
            int Font(float points) => Math.Max(10, (int)Math.Round(points * u * scale));
            float Line(float points) => Font(points) * 1.36f;
            bool songs = InMusic() && MusicDepth() == 2, videos = InVideos(), covers = InMusic() && !songs;
            float dim = presenting ? 0.25f : 0.5f;

            // The bar: earlier categories to the left, later ones to the right of the fixed selection.
            float anchorX = 230 * u, barY = 140 * u, step = 150 * u;
            for (int slot = 0; slot < categoryButtons.Length; slot++)
                categoryShown[slot] = -1;
            if (categories.Count > 0)
            {
                for (int index = Math.Max(0, category - 2); index <= Math.Min(categories.Count - 1, category + 6); index++)
                {
                    int slot = index % categoryButtons.Length;
                    var button = categoryButtons[slot];
                    float offset = index - categoryScroll;
                    float near = Math.Max(0, 1 - Math.Abs(offset));
                    float side = 56 * u * (1 + 0.15f * near);
                    var box = new Vector2(side * 1.75f, side);
                    float x = anchorX + offset * step;
                    if ((int)button.GetMeta("index", -1) != index)
                    {
                        var row = categories[index];
                        button.Icon = CategoryTexture(row);
                        button.TooltipText = row.Name;
                        button.AccessibilityName = row.Name;
                        button.SetMeta("index", index);
                    }
                    categoryShown[slot] = index;
                    button.Position = new Vector2(x - box.X / 2, barY - box.Y / 2);
                    button.Size = box;
                    button.SetPressedNoSignal(index == category);
                    button.Modulate = new Color(1, 1, 1, index == category ? 1 : dim + (1 - dim) * near);
                    button.Visible = x > -box.X && x < width + box.X;
                }
            }
            for (int slot = 0; slot < categoryButtons.Length; slot++)
                if (categoryShown[slot] == -1)
                {
                    categoryButtons[slot].Visible = false;
                    categoryButtons[slot].SetMeta("index", -1);
                }
            float slide = (category - categoryScroll) * step, columnX = anchorX + slide;
            categoryGlow.Position = new Vector2(columnX - 75 * u, barY - 55 * u);
            categoryGlow.Size = new Vector2(150, 110) * u;
            categoryGlow.Modulate = new Color(1, 1, 1, 0.12f);
            categoryGlow.Visible = categories.Count > 0 && !display.HighContrast;
            // An open album or playlist takes the category's place.
            categoryName.Text = categories.Count == 0 ? "" : openPlaylist != 0 ? PlaylistName(openPlaylist)
                : openAlbum != 0 ? musicAlbums.GetValueOrDefault(openAlbum)?.Title ?? "" : musicFolder != 0 ? FolderName(musicFolder) : categories[category].Name;
            XmbKit.FontSize(categoryName, Font(17));
            categoryName.Position = new Vector2(columnX - (songs ? 200 : 74) * u, barY + 36 * u);
            categoryName.Size = new Vector2((songs ? 400 : 148) * u, Line(17));
            if (!songs && !covers)
            {
                // A long name keeps clear of the next category's icon, which has no name of its own.
                categoryName.Position = new Vector2(columnX - 200 * u, categoryName.Position.Y);
                categoryName.Size = new Vector2(400 * u, categoryName.Size.Y);
            }
            categoryName.Modulate = new Color(1, 1, 1, columnFade);

            // The column: the selection keeps its place, one earlier item above it and the rest below.
            float selectedY, belowY, itemStep, aboveY, left = 150 * u + slide, smallLeft = 182 * u + slide, textX, smallTextX;
            Vector2 big, small;
            if (songs)
            {
                (selectedY, belowY, itemStep, aboveY) = (352 * u, 440 * u, 66 * u, 278 * u);
                (big, small, textX, smallTextX) = (new Vector2(46, 60) * u, new Vector2(46, 28) * u, 276 * u + slide, 296 * u + slide);
                (left, smallLeft) = (230 * u + slide, 250 * u + slide);
            }
            else if (covers)
            {
                (selectedY, belowY, itemStep, aboveY) = (410 * u, 552 * u, 86 * u, 306 * u);
                (big, small, textX, smallTextX) = (new Vector2(132, 132) * u, new Vector2(76, 76) * u, 308 * u + slide, 288 * u + slide);
            }
            else if (videos)
            {
                (selectedY, belowY, itemStep, aboveY) = (401 * u, 541.5f * u, 80 * u, 293.5f * u);
                (big, small, textX, smallTextX) = (new Vector2(196, 110) * u, new Vector2(112, 63) * u, 372 * u + slide, 324 * u + slide);
            }
            else
            {
                (selectedY, belowY, itemStep, aboveY) = (393.5f * u, 521 * u, 78 * u, 289 * u);
                (big, small, textX, smallTextX) = (new Vector2(176, 99) * u, new Vector2(96, 54) * u, 352 * u + slide, 308 * u + slide);
            }
            float titlePoints = songs ? 28 : 30, linePoints = songs ? 14 : 15, smallPoints = songs ? 20 : 22, timePoints = songs ? 15 : 10;
            // Names end before the right side, when something is shown there.
            float textEnd = songs ? 0 : videos ? width - 60 * u : width - 385 * u;
            column.Position = new Vector2(0, 220 * u);
            column.Size = new Vector2(width, Math.Max(1, size.Y - column.Position.Y));
            for (int slot = 0; slot < ItemSlots; slot++)
                itemShown[slot] = -1;
            songBars.Visible = false;
            halo.Visible = false;
            for (int index = Math.Max(0, current - 2); index <= Math.Min(games.Count - 1, current + 8); index++)
            {
                int slot = index % ItemSlots;
                float offset = index - itemScroll;
                float near = Math.Max(0, 1 - Math.Abs(offset));
                var box = small.Lerp(big, near);
                float y = XmbKit.ItemY(offset, selectedY, belowY, itemStep, aboveY), x = Mathf.Lerp(smallLeft, left, near);
                var button = itemButtons[slot];
                var item = games[index];
                bool selected = index == current, playing = item.Id == XmbNowPlayingItem && covers;
                if ((int)button.GetMeta("index", -1) != index || (string)button.GetMeta("category", "") != ItemsKey())
                {
                    var picture = songs ? null : ItemIcon(index);
                    itemIcons[slot].Texture = picture;
                    itemIcons[slot].StretchMode = picture is not null && Covers(picture) ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered;
                    itemIcons[slot].Material = playing ? discMaterial : null;
                    itemTitles[slot].Text = videos && xmbVideos.TryGetValue(item.Id, out var shown) ? VideoHeading(shown.Video, shown.Game) : item.Title;
                    itemBadges[slot].Visible = !InMusic() && !videos && XmbNeedsDownload(item);
                    itemNumbers[slot].Visible = itemTimes[slot].Visible = songs;
                    itemNumbers[slot].Text = (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    itemTimes[slot].Text = songs && trackLengths.TryGetValue(item.Id, out long lasts) && lasts > 0 ? MusicTime(lasts) : "";
                    itemLengths[slot].Text = videos && xmbVideos.TryGetValue(item.Id, out var film) && film.Video.DurationMs > 0 ? MusicTime(film.Video.DurationMs) : "";
                    itemLengths[slot].Visible = itemLengths[slot].Text.Length > 0;
                    button.AccessibilityName = itemTitles[slot].Text;
                    button.SetMeta("index", index);
                    button.SetMeta("category", ItemsKey());
                }
                itemShown[slot] = index;
                float rest = offset < 0 ? videos || covers || songs ? 0.4f : 0.38f : videos ? offset > 1.5f ? 0.5f : previewing ? 0.6f : 1 : presenting && offset > 2.5f ? 0.25f : 0.9f;
                float alpha = Mathf.Lerp(rest, 1, near) * columnFade;
                // Only one earlier item is kept, under the bar.
                if (offset < -1)
                    alpha *= Math.Clamp(2 + offset * 1.0f + (offset > -1.5f ? 0 : -0.5f), 0, 1);
                if (offset <= -1.999f)
                    alpha = 0;
                // While a trailer plays behind, only the next one stays under it, clear of its line of time.
                if (videos)
                    alpha *= 1 - previewShade * Math.Clamp(offset < 0 ? -offset : offset - 1, 0, 1);
                float tall = Math.Max(box.Y, Line(Mathf.Lerp(smallPoints, titlePoints, near)));
                float rowEnd = songs ? Mathf.Lerp(810 * u, 790 * u, near) + slide : textEnd;
                button.Position = new Vector2(x, y - tall / 2 - column.Position.Y);
                button.Size = new Vector2(Math.Max(box.X, rowEnd - x), tall);
                button.Modulate = new Color(1, 1, 1, alpha);
                button.Visible = alpha > 0.01f;
                var picturePlace = new Vector2(0, (tall - box.Y) / 2);
                var zoomed = selected ? box * launchZoom : box;
                itemIcons[slot].Position = picturePlace + (box - zoomed) / 2;
                itemIcons[slot].Size = zoomed;
                itemIcons[slot].Visible = !(selected && fan.Visible && near > 0.5f);
                if (playing)
                {
                    discMaterial.SetShaderParameter("ring", 0.4f);
                    discMaterial.SetShaderParameter("label", Mathf.Lerp(0.14f, 0.3f, near));
                    discMaterial.SetShaderParameter("plain", 1 - near);
                }
                float badgeSide = Math.Max(14, 24 * u);
                itemBadges[slot].Position = new Vector2(box.X - badgeSide * 0.7f, picturePlace.Y + box.Y - badgeSide * 0.8f);
                itemBadges[slot].Size = new Vector2(badgeSide, badgeSide);
                var label = itemTitles[slot];
                XmbKit.FontSize(label, Font(smallPoints));
                float words = smallTextX - smallLeft;
                label.Position = new Vector2(words + (x - smallLeft) * -0.6f, (tall - Line(smallPoints)) / 2);
                label.Size = new Vector2(Math.Max(60, rowEnd - x - label.Position.X - (songs ? 70 * u * scale : 0)), Line(smallPoints));
                // The selected item's text is the named title and its line beside it, which carry the light.
                label.Visible = !(selected && near > 0.5f);
                if (songs)
                {
                    int count = Font(Mathf.Lerp(15, 18, near)), length = Font(Mathf.Lerp(15, 17, near));
                    XmbKit.FontSize(itemNumbers[slot], count);
                    itemNumbers[slot].Position = new Vector2(-20 * u, (tall - count * 1.36f) / 2);
                    itemNumbers[slot].Size = new Vector2(48 * u, count * 1.36f);
                    XmbKit.FontSize(itemTimes[slot], length);
                    float room = 80 * u * scale;
                    itemTimes[slot].Position = new Vector2(rowEnd - x - room, (tall - length * 1.36f) / 2);
                    itemTimes[slot].Size = new Vector2(room, length * 1.36f);
                    if (_music.Active && _music.Track?.Id == item.Id)
                    {
                        float written = itemTimes[slot].GetThemeFont("font").GetStringSize(itemTimes[slot].Text, fontSize: length).X;
                        songBars.Visible = true;
                        songBars.Playing = _music.Playing;
                        songBars.Modulate = new Color(1, 1, 1, alpha);
                        songBars.Size = new Vector2(18, 12) * u;
                        songBars.Position = new Vector2(rowEnd - written - 28 * u, y - 6 * u - column.Position.Y);
                    }
                }
                else if (itemLengths[slot].Visible)
                {
                    XmbKit.FontSize(itemLengths[slot], Font(Mathf.Lerp(timePoints, 12, near)));
                    var badge = itemLengths[slot].GetCombinedMinimumSize();
                    itemLengths[slot].Size = badge;
                    itemLengths[slot].Position = picturePlace + box - badge - new Vector2(5, 5) * u;
                }
                if (selected && !songs && !playing && !display.HighContrast && (fan.Visible || (itemIcons[slot].Texture is { } seen && ((Covers(seen) && Opaque(seen)) || (covers && MusicDepth() == 1 && AlbumAt(index)?.Cover is not null)))))
                {
                    var frame = fan.Visible ? new Rect2(0, 16 * u, 108 * u, 108 * u) : new Rect2(picturePlace, box);
                    halo.Visible = true;
                    halo.Position = button.Position + frame.Position;
                    halo.Size = frame.Size;
                    halo.Modulate = new Color(1, 1, 1, columnFade * near);
                    if ((float)halo.GetMeta("unit", 0f) != u)
                    {
                        halo.SetMeta("unit", u);
                        var light = XmbParts.Box(new Color(1, 1, 1, 0.12f), 3 * u);
                        (light.ShadowColor, light.ShadowSize) = (new Color(1, 1, 1, 0.24f), (int)Math.Round(22 * u));
                        halo.AddThemeStyleboxOverride("panel", light);
                    }
                }
                if (selected && fan.Visible)
                {
                    fan.Position = button.Position;
                    fan.Modulate = new Color(1, 1, 1, columnFade * Math.Clamp(near * 2 - 1, 0, 1));
                    for (int cover = 0; cover < 3; cover++)
                    {
                        fanCovers[cover].Position = new Vector2(24 - cover * 12, cover * 8) * u;
                        fanCovers[cover].Size = new Vector2(108, 108) * u;
                    }
                }
            }
            for (int slot = 0; slot < ItemSlots; slot++)
                if (itemShown[slot] == -1)
                {
                    itemButtons[slot].Visible = false;
                    itemButtons[slot].SetMeta("index", -1);
                }

            // The selection's words: its name, its line and its pills, centred on its picture.
            float centre = games.Count == 0 ? selectedY : XmbKit.ItemY(current - itemScroll, selectedY, belowY, itemStep, aboveY);
            XmbKit.FontSize(title, Font(titlePoints));
            XmbKit.FontSize(subtitle, Font(linePoints));
            BuildPills(u, scale);
            float gap = songs ? 0 : 3 * u, block = Line(titlePoints) + gap + Line(linePoints) + (pillTexts.Count > 0 ? (9 + 24 * scale) * u : 0);
            float words0 = games.Count == 0 ? 182 * u + slide : textX, end = songs ? 690 * u + slide : textEnd;
            title.Position = new Vector2(words0, centre - block / 2);
            title.Size = new Vector2(Math.Max(120, end - words0), Line(titlePoints));
            subtitle.Position = new Vector2(words0, title.Position.Y + Line(titlePoints) + gap);
            subtitle.Size = new Vector2(title.Size.X, Line(linePoints));
            pills.Position = new Vector2(words0, subtitle.Position.Y + Line(linePoints) + 9 * u);
            title.Modulate = new Color(1, 1, 1, Math.Max(columnFade, 0.25f));
            subtitle.Modulate = new Color(1, 1, 1, 0.85f * Math.Max(columnFade, 0.25f));
            pills.Modulate = title.Modulate;
            float bandHeight = (songs ? 110 : 150) * 0.7f * u, bandY = songs ? 367 * u : 405 * u;
            glow.Size = new Vector2(width * 0.77f, bandHeight);
            glow.Position = new Vector2(width * 0.32f, bandY) - glow.Size / 2;
            glow.Visible = games.Count > 0;

            // The right side: the logo, the case and the data of a game, or the cover and the record of an album.
            if (InMusic())
            {
                stage.Position = new Vector2(width - 410 * u, 170 * u);
                stage.Size = new Vector2(330, 260) * u;
                art.Position = new Vector2(40, 0) * u;
                art.Size = new Vector2(250, 250) * u;
                record.Position = new Vector2(110, 8) * u;
                record.Size = new Vector2(234, 234) * u;
                info.Position = new Vector2(width - 410 * u, 444 * u);
                info.Size = new Vector2(330 * u, 0);
                XmbKit.FontSize(infoTitle, Font(22));
            }
            else
            {
                stage.Position = new Vector2(width - 385 * u, 160 * u);
                stage.Size = new Vector2(360, 340) * u;
                info.Position = new Vector2(width - 352 * u, 500 * u);
                info.Size = new Vector2(300 * u, 0);
                XmbKit.FontSize(infoTitle, Font(24));
            }
            view.Position = Vector2.Zero;
            view.Size = stage.Size;
            XmbKit.FontSize(infoLine, Font(14));
            infoGap.CustomMinimumSize = new Vector2(0, 10 * u);
            gameLogo.Position = new Vector2(width - 345 * u, 74 * u);
            gameLogo.Size = new Vector2(280, 66) * u;
            XmbKit.FontSize(clockLabel, Font(22));
            XmbKit.FontSize(dateLabel, Font(22));
            clockLabel.Position = new Vector2(width * 0.5f, 34 * u);
            clockLabel.Size = new Vector2(width * 0.5f - 46 * u, Line(22));
            float hour = clockLabel.GetThemeFont("font").GetStringSize(clockLabel.Text, fontSize: Font(22)).X;
            dateLabel.Position = clockLabel.Position;
            dateLabel.Size = new Vector2(clockLabel.Size.X - hour - 14 * u, Line(22));

            if (nowPlaying.Visible)
            {
                XmbKit.FontSize(nowTitle, Font(13));
                XmbKit.FontSize(nowNote, Font(12));
                float written = Math.Min(340 * u, nowTitle.GetThemeFont("font").GetStringSize(nowTitle.Text, fontSize: Font(13)).X + 2), tall = Math.Max(36 * u, Line(13) + 12 * u);
                float across = 7 * u + 22 * u + 9 * u + written + 9 * u + 18 * u + 14 * u;
                nowPlaying.Size = new Vector2(across, tall);
                nowPlaying.Position = new Vector2(width - 52 * u - across, size.Y - 64 * u - tall);
                if ((float)nowPlaying.GetMeta("unit", 0f) != u)
                {
                    nowPlaying.SetMeta("unit", u);
                    nowPlaying.AddThemeStyleboxOverride("panel", XmbParts.Box(new Color(0, 0, 0, 0.35f), 18 * u));
                }
                nowDisc.Position = new Vector2(7 * u, tall / 2 - 11 * u);
                nowDisc.Size = nowNote.Size = new Vector2(22, 22) * u;
                nowTitle.Position = new Vector2(38 * u, 0);
                nowTitle.Size = new Vector2(written, tall);
                nowBars.Size = new Vector2(18, 12) * u;
                nowBars.Position = new Vector2(47 * u + written, tall / 2 - 6 * u);
            }
            bool line = previewing && videos && background.Texture is not null && background.Texture == _video.Texture;
            previewLine.Visible = previewTime.Visible = line;
            if (line)
            {
                long total = _video.LengthMs;
                previewLine.Position = new Vector2(150 * u, size.Y - 80 * u);
                previewLine.Size = new Vector2(520, 20) * u;
                previewLine.Value = total > 0 ? _video.PositionMs / (double)total : 0;
                XmbKit.FontSize(previewTime, Font(13));
                previewTime.Text = $"{MusicTime(_video.PositionMs)} / {MusicTime(total)} · {T("sin sonido", "no sound")}";
                previewTime.Position = new Vector2(150 * u, size.Y - 44 * u - Line(13) * 0.7f);
                previewTime.Size = new Vector2(520 * u, Line(13));
            }
            if (launchStatus is not null)
            {
                launchStatus.Position = new Vector2(width * 0.2f, size.Y - 62 * u * scale);
                launchStatus.Size = new Vector2(width * 0.35f, 32 * u * scale);
            }
        }

        // The pills are rebuilt only when they or the size of the screen change.
        void BuildPills(float u, float scale)
        {
            string key = $"{u}:{scale}:{string.Join("|", pillTexts)}";
            if (key == pillsShown)
                return;
            pillsShown = key;
            foreach (Node child in pills.GetChildren())
            {
                pills.RemoveChild(child);
                child.QueueFree();
            }
            pills.AddThemeConstantOverride("separation", (int)Math.Round(8 * u));
            foreach (string text in pillTexts)
                pills.AddChild(XmbParts.Pill(text, Math.Max(10, (int)Math.Round(12 * u * scale)), u * scale));
            pills.ResetSize();
        }

        // The light around a picture belongs to those that fill their frame, not to a cut-out logo.
        bool Opaque(Texture2D picture)
        {
            if (solid.TryGetValue(picture, out bool known))
                return known;
            if (solid.Count > 400)
                solid.Clear();
            using var image = picture.GetImage();
            return solid[picture] = image is not null && image.DetectAlpha() == Image.AlphaMode.None;
        }

        string ItemsKey() => categories.Count == 0 ? "" : InMusic() ? $"music:{musicFolder}:{openAlbum}:{openPlaylist}" : categories[category].Key;

        void Frame()
        {
            if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                return;
            double delta = GetProcessDeltaTime();
            float ease = reduceMotion ? 1 : 1 - Mathf.Exp(-(float)delta * 14);
            categoryScroll += (category - categoryScroll) * ease;
            itemScroll += (current - itemScroll) * ease;
            previewShade += ((previewing && background.Texture is not null && background.Texture == _video.Texture ? 1 : 0) - previewShade) * ease;
            columnFade += (1 - columnFade) * (reduceMotion ? 1 : 1 - Mathf.Exp(-(float)delta * 9));
            if (Math.Abs(category - categoryScroll) < 0.001f)
                categoryScroll = category;
            if (Math.Abs(current - itemScroll) < 0.001f)
                itemScroll = current;
            // The PS3 selection pulse: the light breathes slowly.
            float pulse = reduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin((float)(Time.GetTicksMsec() / 1000.0) * Mathf.Tau / 1.8f);
            glow.Modulate = new Color(1, 1, 1, (0.17f + 0.05f * pulse) * columnFade);
            if (!reduceMotion && _music.Playing)
                turn += (float)delta * 1.6f;
            ((ShaderMaterial)record.Material).SetShaderParameter("angle", turn);
            discMaterial.SetShaderParameter("angle", turn);
            // Behind the options the menu dims, more at their deeper levels; the clock stays a little clearer.
            float wanted = sideMenu is null ? 1 : sideMenu.Depth > 1 ? 0.25f : 0.5f;
            sideDim += (wanted - sideDim) * ease;
            layer.Modulate = new Color(1, 1, 1, sideDim * launchDim);
            clockLabel.Modulate = new Color(1, 1, 1, sideMenu is null ? 1 : Math.Min(1, 0.35f / sideDim));
            dateLabel.Modulate = clockLabel.Modulate with { A = clockLabel.Modulate.A * 0.75f };
            var cover = InVideos() ? previewing && background.Texture == _video.Texture ? shadePlaying : shadeVideo : shadeGame;
            if (shade.Texture != cover)
                shade.Texture = cover;
            shade.Modulate = new Color(1, 1, 1, background.Texture is null ? 0 : background.Modulate.A);
            Arrange();
            UpdateVisualizer(delta);
            musicView?.Tick(delta);
        }

        // Exactly three seconds on a game: its background, logo, data and music, and its 3D case or booklet.
        void Present()
        {
            if (games.Count == 0)
                return;
            var game = games[current];
            if (InMusic())
            {
                // An album presents its sleeve and record, turning like a game's case.
                if (playerShown || MusicDepth() != 1 || CurrentAlbum() is not { } album || profile is null || preferences.Representation == XmbRepresentation.None)
                    return;
                art.Visible = record.Visible = false;
                BuildVinyl(view.Pivot, album, display.HighContrast, "XmbVinyl");
                view.ShowModel(new Vector3(SleeveSize, SleeveSize, SleeveDepth), reduceMotion);
                return;
            }
            if (CurrentVideo() is { } trailer)
            {
                StartPreview(trailer.Video);
                return;
            }
            presenting = true;
            background.Texture = XmbPresentationBackground(game);
            Reveal(background, 1);
            if (preview || profile is null)
                return;
            GamePills(game);
            using (var logo = Art(game, ResourceKind.Logo))
                gameLogo.Texture = logo;
            gameLogo.Visible = gameLogo.Texture is not null;
            var details = _database.Metadata.GetDetails(game.Id);
            string year = details.ReleaseYear.Length > 0 ? details.ReleaseYear : details.ReleaseDate.Length >= 4 ? details.ReleaseDate[..4] : "";
            infoTitle.Text = game.Title;
            infoLine.Text = string.Join(" · ", new[] { game.Platform, year }.Where(part => part.Length > 0));
            infoFacts.Clear();
            if (_database.Sessions.Get(profileId, game.Id) is { } played && played.Observed > TimeSpan.Zero)
                infoFacts.Add(FormatPlayTime(played.Observed));
            if (_library.GetPersonalDetails(profileId, game.Id).Rating is { } stars)
                infoFacts.Add(new string('★', stars) + new string('☆', 5 - stars));
            if (game.Availability is GameAvailability.NotInstalled or GameAvailability.MissingFile)
                infoFacts.Add(XmbStatus(game));
            BuildInfoPills();
            info.Visible = true;
            Reveal(info, 1);
            Reveal(gameLogo, 1);
            RefreshInputHints();
            if (preferences.Music)
                PlayMusic(game);
            var representation = _database.Xmb.Effective(profileId, game.Id);
            if (representation == XmbRepresentation.None)
                return;
            var assignment = _database.PhysicalFormats.Assign(game);
            if (representation == XmbRepresentation.Booklet)
                assignment = assignment with { Format = PhysicalFormats.Find(PhysicalFormats.CodeCardKey)!, MediaCount = 0 };
            var built = BuildPhysicalModel(view.Pivot, "XmbModel", profile, game, assignment, details);
            view.ShowModel(built.Size, reduceMotion);
        }

        void Reveal(CanvasItem item, float alpha)
        {
            if (reduceMotion)
            {
                item.Modulate = item.Modulate with { A = alpha };
                return;
            }
            item.Modulate = item.Modulate with { A = 0 };
            reveal = surface.CreateTween();
            reveal.TweenProperty(item, "modulate:a", alpha, 0.5).SetTrans(Tween.TransitionType.Sine);
        }

        void StopPresentation()
        {
            timer.Stop();
            StopPreview();
            presenting = false;
            nowPlaying.Visible = false;
            background.Texture = null;
            background.Modulate = background.Modulate with { A = 0 };
            reveal?.Kill();
            reveal = null;
            gameLogo.Visible = false;
            gameLogo.Texture = null;
            info.Visible = false;
            fade?.Kill();
            fade = null;
            music.Stop();
            music.Stream = null;
            vlcMusic.Close();
            themeRequest++;
            view.ClearModel();
        }

        void UpdateVisualizer(double delta)
        {
            if (!IsInstanceValid(visualizer))
                return;
            // After a while without input the menu steps aside and the visualizer fills the screen.
            if (!playerShown && _music.Playing && InMusic() && !preview && (idle += delta) >= VisualizerIdleSeconds
                && GetViewport().GuiGetFocusOwner() == surface && sideMenu is null)
                ShowPlayer(true);
            if (!visualizer.Visible)
                return;
            // Reduced motion keeps a still picture instead of following the music.
            var heard = reduceMotion ? null : _music.Spectrum(VisualizerBands);
            for (int band = 0; band < VisualizerBands; band++)
                levels[band] = heard is null ? 0.3f : Math.Max(heard[band], levels[band] * 0.86f);
            visualizerMaterial.SetShaderParameter("bands", levels);
            float aspect = visualizer.Size.Y > 0 ? visualizer.Size.X / visualizer.Size.Y : 1.78f;
            visualizerMaterial.SetShaderParameter("aspect", aspect);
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
            else if (file is null)
            {
                // No music of its own: a song chosen on YouTube plays streamed, when there is one.
                if (_database.Themes.Get(game.Id) is { } theme && YouTube.Backend.Available)
                    StreamTheme(theme);
                return;
            }
            else if (!vlcMusic.Open(file, loop: true))
                return;
            else
                player = vlcMusic;
            FadeIn(player);
            NameMusic(game.Title, T("Banda sonora del juego", "Game soundtrack"));
        }

        void NameMusic(string name, string detail)
        {
            nowTitle.Text = T($"Suena: {name} · {detail}", $"Playing: {name} · {detail}");
            nowPlaying.Visible = true;
        }

        void FadeIn(AudioStreamPlayer player)
        {
            player.VolumeDb = -40;
            fade = surface.CreateTween();
            fade.TweenProperty(player, "volume_db", -10f, 1.5);
        }

        // The stream link is asked for after a short pause, so passing over games does not ask YouTube for each one.
        async void StreamTheme(GameThemeStream theme)
        {
            int request = ++themeRequest;
            try
            {
                await ToSignal(GetTree().CreateTimer(0.6), SceneTreeTimer.SignalName.Timeout);
                if (request != themeRequest || !IsInstanceValid(vlcMusic))
                    return;
                string location = await XmbThemeLocation(theme.VideoId);
                if (request != themeRequest || !IsInstanceValid(vlcMusic) || _music.Playing || !vlcMusic.Open(location, loop: true))
                    return;
                FadeIn(vlcMusic);
                NameMusic(theme.Title, theme.AlbumTitle is { Length: > 0 } album ? album : T("Banda sonora del juego", "Game soundtrack"));
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or OperationCanceledException
                or System.ComponentModel.Win32Exception)
            {
                GD.Print($"XMB theme stream unavailable: {error.GetType().Name}");
            }
        }

        void OpenGame()
        {
            if (!preview && CurrentVideo() is { } watched)
            {
                sounds?.Play(XmbSoundCue.Confirm);
                WatchVideo(watched.Video);
                return;
            }
            if (!preview && InMusic() && games.Count > 0)
            {
                sounds?.Play(XmbSoundCue.Confirm);
                switch (MusicDepth())
                {
                    case 0 when games[current].Id == XmbNowPlayingItem:
                        ShowPlayer(true);
                        break;
                    case 0:
                        OpenFolder(games[current].Id);
                        break;
                    case 1 when musicFolder == XmbFolderPlaylists:
                        OpenPlaylist(games[current].Id);
                        break;
                    case 1:
                        if (CurrentAlbum() is { } album)
                            OpenAlbum(album);
                        break;
                    default:
                        // A song plays with the PS3 player: the menu steps aside for the visualizer and the song's details.
                        PlaySongs(current);
                        break;
                }
                return;
            }
            if (preview || games.Count == 0)
                return;
            LaunchGame(games[current]);
        }

        void PlaySongs(int from)
        {
            if (games.Count == 0)
                return;
            _xmbPlayer = true;
            _music.Play([.. games.Select(track => track.Id)], from);
            ShowPlayer(true);
        }

        void LaunchGame(GameEntry game)
        {
            if (launchStatus is null)
                return;
            music.Stop();
            vlcMusic.Close();
            nowPlaying.Visible = false;
            if (previewing)
                EndPreview();
            sounds?.Play(XmbSoundCue.Launch);
            PlayGame(profile!, game, surface, launchStatus, () => { });
            AnimateLaunch();
        }

        // The selected icon grows while the screen darkens, then the XMB comes back as it was (the selection stays).
        void AnimateLaunch()
        {
            if (reduceMotion)
                return;
            launching?.Kill();
            launching = surface.CreateTween();
            launching.TweenMethod(Callable.From<float>(Darken), 0f, 1f, 0.5).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            launching.TweenInterval(0.9);
            launching.TweenMethod(Callable.From<float>(Darken), 1f, 0f, 0.45).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        }

        void Darken(float value)
        {
            launchZoom = 1 + value * 0.45f;
            launchFade.Color = new Color(0, 0, 0, value * 0.85f);
            launchDim = 1 - value * 0.7f;
            layer.Modulate = new Color(1, 1, 1, launchDim);
        }

        void Inspect()
        {
            if (!preview && profile is not null && CurrentAlbum() is { } album)
            {
                IReadOnlyList<MusicAlbum>? albums = openAlbum == 0 && openPlaylist == 0
                    ? [.. Enumerable.Range(0, games.Count).Select(AlbumAt).OfType<MusicAlbum>()] : null;
                ShowVinylInspection(profile, album, GetViewport().GuiGetFocusOwner() ?? surface, albums);
                return;
            }
            if (preview || games.Count == 0 || profile is null || InMusic() || InVideos())
                return;
            ShowInspection(profile, games[current], GetViewport().GuiGetFocusOwner() ?? surface, siblings: games);
        }

        void OpenDetails()
        {
            if (!preview && InMusic())
            {
                var album = CurrentAlbum();
                ShowMusic(profile!, ReturnToSelection(), musicFolder switch
                {
                    XmbFolderSoundtracks => MusicTab.Soundtracks,
                    XmbFolderPlaylists => MusicTab.Playlists,
                    _ => album?.Kind.Section() == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums
                }, album?.Id ?? 0);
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
            long selected = games.Count > 0 ? games[current].Id : 0;
            if (InMusic() && musicFolder != 0)
            {
                // Back into the same folder, on the album or playlist that was open.
                key = musicFolder == XmbFolderSoundtracks ? XmbSoundtracksKey : musicFolder == XmbFolderAlbums ? XmbAlbumsKey : XmbPlaylistsKey;
                selected = openAlbum != 0 ? openAlbum : openPlaylist != 0 ? openPlaylist : selected;
            }
            return () => ShowXmb(profile!, key, selected);
        }

        void Reload(string? key, long gameId) => ShowXmb(profile!, key, gameId);

        // The PS3 options menu (Triangle), sliding in from the right; Triangle closes it and Back goes up a level.
        void ToggleSideMenu(InterfaceContext context)
        {
            if (sideMenu is not null)
            {
                sounds?.Play(XmbSoundCue.Back);
                CloseSideMenu();
                return;
            }
            if (playerShown)
            {
                musicView?.Panel();
                return;
            }
            sounds?.Play(XmbSoundCue.Options);
            var page = InMusic() ? MusicPage(context) : InVideos() ? VideoPage(context) : GamePage(context);
            page = page with { Entries = [.. page.Entries.Select((entry, index) => entry.Name.Length > 0 ? entry : entry with { Name = $"XmbOption{index}" })] };
            sideMenu = new XmbOptionsView(this, surface, page, sounds, reduceMotion, CloseSideMenu);
            RefreshInputHints();
        }

        void CloseSideMenu()
        {
            var open = sideMenu;
            sideMenu = null;
            if (open is not null && IsInstanceValid(open.Root))
                open.Dispose();
            if (IsInstanceValid(surface) && surface.IsInsideTree())
                surface.GrabFocus();
            RefreshInputHints();
        }

        // The last lines of every first level.
        XmbEntry[] CommonEntries(InterfaceContext context) =>
        [
            new("XmbOptionEdit", "palette", T("Editar interfaz…", "Edit interface…")) { Run = () => EditInterface(surface) },
            new("XmbOptionSearch", "search", T("Buscar", "Search")) { Run = () => OpenSearch(context) }
        ];

        XmbPage GamePage(InterfaceContext context)
        {
            var shown = categories[category];
            if (games.Count == 0)
                return new XmbPage(T("Categoría", "Category"), shown.Name, CommonEntries(context)) { First = true };
            var game = games[current];
            bool ready = game.Availability is GameAvailability.Installed or GameAvailability.LocalFile or GameAvailability.SavedLink;
            string all = XmbRepresentationNames()[(int)preferences.Representation];
            return new XmbPage(game.Platform, game.Title,
            [
                new("XmbOptionPlay", ready ? "play" : "download", game.Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Jugar", "Play")) { Run = OpenGame },
                new("XmbOptionInspect", "inspect", T("Inspeccionar", "Inspect")) { Run = Inspect },
                new("XmbOptionGame", "options", T("Opciones del juego…", "Game options…"))
                    { Description = T("Ficha, tráilers, favorito y ajustes", "Details, trailers, favourite and settings"), Page = () => GameOptionsPage(context, game) },
                new("XmbOptionPresentation", "eye", T("Presentación de este juego…", "This game's presentation…"))
                {
                    Short = T("Presentación…", "Presentation…"),
                    Values = () =>
                    {
                        var own = _database.Xmb.GetException(profileId, game.Id);
                        return [new(T($"Como todos ({all.ToLower(System.Globalization.CultureInfo.CurrentCulture)})", $"As the rest ({all.ToLowerInvariant()})"), own is null, () => Choose(null)),
                            .. Enum.GetValues<XmbRepresentation>().Select(value => new XmbValue(XmbRepresentationNames()[(int)value], own == value, () => Choose(value)))];
                    }
                },
                .. CommonEntries(context)
            ]) { First = true, Picture = ItemIcon(current) };

            void Choose(XmbRepresentation? value)
            {
                _database.Xmb.SetException(profileId, game.Id, value);
                // It shows on the next presentation of the game.
                bool shownNow = presenting;
                StopPresentation();
                if (shownNow)
                    Present();
                else
                    timer.Start(XmbPresentationDelay);
            }
        }

        XmbPage GameOptionsPage(InterfaceContext context, GameEntry game) => new(T("Opciones del juego", "Game options"), game.Title,
        [
            new("XmbOptionDetails", "info", T("Ficha del juego", "Game details")) { Run = OpenDetails },
            new("XmbOptionTrailers", "video", T("Tráilers", "Trailers")) { Run = () => context.Videos!(surface) },
            new("XmbOptionSoundtracks", "disc", T("Bandas sonoras", "Soundtracks")) { Run = () => ShowGameSoundtracks(profile!, game, ReturnToSelection()) },
            new("XmbOptionResources", "image", T("Recursos", "Resources")) { Description = T("Portadas, discos, estante y modelos propios", "Covers, discs, shelf and own models"),
                Run = () => ShowResourceManager(context, profile!, game, surface) },
            new("XmbOptionFavorite", "star", T("Favorito", "Favourite"))
            {
                Switch = () => _library.GetPersonalDetails(profileId, game.Id).Favorite,
                Toggle = () =>
                {
                    var personal = _library.GetPersonalDetails(profileId, game.Id);
                    _library.SavePersonalDetails(profileId, game.Id, personal with { Favorite = !personal.Favorite });
                    if (games.Count > 0 && games[current].Id == game.Id)
                        GamePills(game);
                }
            },
            new("XmbOptionSettings", "settings", T("Ajustes del videojuego…", "Game settings…"))
                { Description = T("Título, metadatos, arte, emulador y organización", "Title, metadata, artwork, emulator and organisation"), Page = () => GameSettingsPage(context, game) },
            new("XmbOptionHide", "eye", _library.IsHidden(profileId, game.Id) ? T("Volver a mostrar", "Show again") : T("Ocultar", "Hide"))
            {
                Run = () =>
                {
                    _library.SetHidden(profileId, game.Id, !_library.IsHidden(profileId, game.Id));
                    ReturnToSelection()();
                }
            },
            new("XmbOptionRemove", "trash", T("Quitar de la biblioteca", "Remove from the library")) { Danger = true, Description = T("No desinstala el juego", "Does not uninstall the game"),
                Window = row => ConfirmRemoveGame(game, row, () => ReturnToSelection()()) }
        ]);

        XmbPage GameSettingsPage(InterfaceContext context, GameEntry game)
        {
            var entries = new List<XmbEntry>
            {
                new("XmbOptionTitle", "text", T("Título", "Title")) { Description = game.Title, Run = () => ShowTitleEditor(game, ReturnToSelection()) },
                new("XmbOptionMetadata", "document", T("Metadatos…", "Metadata…")) { Description = T("Género, fecha, desarrollador…", "Genre, date, developer…"),
                    Window = row => ShowMetadataEditor(game, row, () => { }) },
                new("XmbOptionPersonal", "user", T("Mis datos…", "My details…")) { Description = T("Favorito, valoración y estado", "Favourite, rating and status"),
                    Window = row => ShowPersonalGameDetails(profile!, game, row, _ => GamePills(game)) },
                new("XmbOptionRegion", "globe", T("Región del arte", "Artwork region"))
                {
                    Values = () =>
                    {
                        var region = _database.Preferences.GetArtworkRegion(game.Id);
                        return [new(T($"Como todos ({ArtworkRegionName(region.Global)})", $"As the rest ({ArtworkRegionName(region.Global)})"), region.GameOverride is null,
                                () => _database.Preferences.SetGameArtworkRegion(game.Id, null)),
                            .. Enum.GetValues<ArtworkRegion>().Select(value => new XmbValue(ArtworkRegionName(value), region.GameOverride == value,
                                () => _database.Preferences.SetGameArtworkRegion(game.Id, value)))];
                    }
                }
            };
            var emulators = game.Source == GameSource.Rom ? _database.Emulators.ForPlatform(game.Platform) : [];
            entries.Add(new("XmbOptionEmulator", "chip", T("Emulador", "Emulator"))
            {
                Disabled = emulators.Count == 0,
                Values = () =>
                {
                    long? chosen = _database.Emulators.GetGameEmulator(game.Id);
                    var usual = emulators.FirstOrDefault(item => item.Platforms.Any(platform => platform.IsDefault && LibraryStoreKey(platform.Platform) == LibraryStoreKey(game.Platform)));
                    void Use(long? id)
                    {
                        // The game's own arguments for that emulator stay as they are.
                        if ((id ?? usual?.Id ?? emulators[0].Id) is var target)
                            _database.Emulators.SaveGameSettings(game.Id, id, target, _database.Emulators.GetGameArguments(game.Id, target));
                    }
                    return [new(usual is null ? T("El de la plataforma", "The platform's") : T($"El de la plataforma ({usual.Name})", $"The platform's ({usual.Name})"), chosen is null, () => Use(null)),
                        .. emulators.Select(item => new XmbValue(item.Name, chosen == item.Id, () => Use(item.Id)))];
                }
            });
            if (emulators.Count > 0)
                entries.Add(new("XmbOptionArguments", "keyboard", T("Argumentos del emulador…", "Emulator arguments…")) { Window = row => ShowGameEmulator(game, row, new Label()) });
            entries.Add(new("XmbOptionBox", "layers", T("Caja", "Case"))
            {
                Values = () =>
                {
                    var assigned = _database.PhysicalFormats.Assign(game);
                    return [new(T($"Automática ({assigned.Proposed.Name(_language)})", $"Automatic ({assigned.Proposed.Name(_language)})"), !assigned.Manual, () => Use(null)),
                        .. PhysicalFormats.All.Select(format => new XmbValue(format.Name(_language), assigned.Manual && assigned.Format.Key == format.Key, () => Use(format.Key)))];
                    void Use(string? key)
                    {
                        _database.PhysicalFormats.Choose(game.Id, key);
                        bool shownNow = presenting;
                        StopPresentation();
                        if (shownNow)
                            Present();
                        else
                            timer.Start(XmbPresentationDelay);
                    }
                }
            });
            foreach (var (text, run) in GameOrganizeActions(context, game))
                entries.Add(new($"XmbOptionOrganize{entries.Count}", text == T("Quitar de esta colección", "Remove from this collection") ? "move" : "collection", text) { Run = run });
            return new XmbPage(T("Ajustes del videojuego", "Game settings"), game.Title, entries) { Wide = true };
        }

        XmbPage MusicPage(InterfaceContext context)
        {
            XmbEntry preferencesEntry = new("XmbOptionMusic", "settings", T("Preferencias de música…", "Music preferences…"))
            {
                Window = row => ShowMusicPreferences(profileId, row, () =>
                {
                    musicSettings = _database.Music.GetPreferences(profileId);
                    SetVisualizer(musicSettings.Visualizer, save: false);
                })
            };
            XmbEntry[] playerEntry = _music.Active ? [new("XmbOptionPlayer", "music", T("Reproductor de música", "Music player")) { Run = () => ShowPlayer(true) }] : [];
            if (CurrentAlbum() is not { } album)
            {
                var here = games.Count > 0 ? games[current] : null;
                XmbEntry[] item = here is null || here.Id == XmbNowPlayingItem ? []
                    : MusicDepth() == 2 ? [new("XmbOptionPlaySong", "play", T("Reproducir", "Play")) { Run = OpenGame }]
                    : [new("XmbOptionOpen", "folder", T("Abrir", "Open")) { Run = OpenGame }, new("XmbOptionShuffle", "shuffle", T("Aleatorio", "Shuffle")) { Run = ShuffleHere }];
                return new XmbPage(T("Música", "Music"), here?.Id == XmbNowPlayingItem ? T("Sonando ahora", "Now playing") : here?.Title ?? T("Música", "Music"),
                [
                    .. item, .. playerEntry,
                    new("XmbOptionLibrary", "library", T("Abrir en Música", "Open in Music")) { Run = OpenDetails },
                    preferencesEntry, .. CommonEntries(context)
                ]) { First = true };
            }
            var songs = _database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
            bool song = MusicDepth() == 2;
            long[] chosen = song && games.Count > 0 ? [games[current].Id] : songs;
            var owner = album.GameKey is { } key ? categories.Where(row => row.Key is not (XmbMusicKey or XmbVideosKey)).SelectMany(row => row.Games)
                .OrderByDescending(game => string.Equals(game.Platform, album.GamePlatform, StringComparison.CurrentCultureIgnoreCase))
                .FirstOrDefault(game => MusicStore.GameKey(game.Title) == key) : null;
            return new XmbPage(song ? T("Canción", "Song") : T("Álbum", "Album"), song && games.Count > 0 ? games[current].Title : album.Title,
            [
                new("XmbOptionPlayAlbum", "play", T("Reproducir", "Play"))
                {
                    Run = () =>
                    {
                        if (song)
                            PlaySongs(current);
                        else if (songs.Length > 0)
                        {
                            _xmbPlayer = true;
                            _music.Play(songs, 0);
                            ShowPlayer(true);
                        }
                    }
                },
                new("XmbOptionShuffle", "shuffle", T("Aleatorio", "Shuffle")) { Run = ShuffleHere },
                new("XmbOptionQueue", "queue", T("Añadir a la cola", "Add to the queue")) { Run = () => _music.Enqueue(chosen) },
                new("XmbOptionPlaylist", "plus", T("Añadir a una playlist…", "Add to a playlist…")) { Window = row => ShowAddToPlaylist(profileId, row, chosen, () => { }) },
                new("XmbOptionFavorite", "star", song ? T("Álbum favorito", "Favourite album") : T("Favorito", "Favourite"))
                {
                    Switch = () => _database.Music.FavoriteAlbums(profileId).Contains(album.Id),
                    Toggle = () => _database.Music.SetFavoriteAlbum(profileId, album.Id, !_database.Music.FavoriteAlbums(profileId).Contains(album.Id))
                },
                new("XmbOptionAlbum", "info", T("Ficha del álbum", "Album details")) { Run = OpenDetails },
                new("XmbOptionInspect", "inspect", T("Inspeccionar vinilo", "Inspect record")) { Run = Inspect },
                new("XmbOptionVinylColor", "palette", T("Cambiar color de vinilo", "Change record colour")) { Window = row => ShowVinylColor(album, row) },
                .. owner is null ? Array.Empty<XmbEntry>() : [new("XmbOptionGoToGame", "controller", T("Ir al juego", "Go to the game")) { Run = () => GoToGame(owner) }],
                .. playerEntry, preferencesEntry, .. CommonEntries(context)
            ]) { First = true, Picture = art.Texture };
        }

        XmbPage VideoPage(InterfaceContext context)
        {
            XmbEntry preferencesEntry = new("XmbOptionVideo", "settings", T("Preferencias de vídeo…", "Video preferences…")) { Window = row => ShowVideoPreferences(profile!, row, () => { }) };
            if (CurrentVideo() is not { } shown)
                return new XmbPage(T("Vídeos", "Videos"), T("Vídeos", "Videos"), [preferencesEntry, .. CommonEntries(context)]) { First = true };
            return new XmbPage(shown.Game.Platform, VideoHeading(shown.Video, shown.Game),
            [
                new("XmbOptionWatch", "play", T("Ver", "Watch")) { Run = () => WatchVideo(shown.Video) },
                new("XmbOptionGoToGame", "controller", T("Ir al juego", "Go to the game")) { Run = () => GoToGame(shown.Game) },
                new("XmbOptionVideos", "video", T($"Vídeos de «{shown.Game.Title}»…", $"\"{shown.Game.Title}\" videos…")) { Run = OpenDetails },
                preferencesEntry, .. CommonEntries(context)
            ]) { First = true, Picture = art.Texture };
        }

        // What other places of the program offer for the selected game: its collections.
        InterfaceActionSet XmbActions(Control opener)
        {
            var organize = new List<(string Text, Action Run)>();
            var game = !InMusic() && !InVideos() && games.Count > 0 ? games[current] : null;
            var shown = categories.Count > 0 ? categories[category] : null;
            string? key = shown?.Key;
            var manual = _database.UserCollections.List(profileId).Where(item => item.Id != shown?.Collection?.Id).ToArray();
            if (game is not null && manual.Length > 0)
                organize.Add((T("Añadir a una colección…", "Add to a collection…"), () => ShowAddToCollection(profileId, opener, game, manual, () => Reload(key, game.Id))));
            if (game is not null && shown?.Collection is { } from && _database.UserCollections.AddedGames(from.Id).Contains(game.Id))
                organize.Add((T("Quitar de esta colección", "Remove from this collection"), () =>
                {
                    _database.UserCollections.Remove(from.Id, game.Id);
                    Reload(key, 0);
                }));
            return new InterfaceActionSet([], organize);
        }

        // «Editar interfaz» (2026-12-16): the XMB's panel by categories, a PS3 band at the right edge.
        void EditInterface(Control? opener, XmbEditCategory start = XmbEditCategory.Theme)
        {
            if (sideMenu is not null)
                CloseSideMenu();
            var shown = categories.Count > 0 ? categories[category] : null;
            var back = ReturnToSelection();
            ShowXmbEditPanel(profile!, opener ?? surface, new XmbEditHooks(
                // Rebuilt in place only while the XMB is still the screen (the panel also puts things back on leaving it).
                Reload: () =>
                {
                    if (_interface?.Type == LauncherInterface.Xmb)
                        back();
                },
                Category: shown,
                Categories: [.. categories],
                NewCollection: () => ShowCollectionEditor(profileId, surface, null, id => Reload(ShelfStore.CollectionKey(id), 0)),
                EditCollection: shown?.Collection is { } collection
                    ? () => ShowCollectionEditor(profileId, surface, collection, id => Reload(ShelfStore.CollectionKey(id), 0)) : null,
                DeleteCollection: shown?.Collection is { } doomed ? () => ConfirmDeleteCollection(profileId, surface, doomed, () => Reload(null, 0)) : null,
                // The XMB in front, not this one: a live change rebuilds it and frees these sounds.
                Sound: cue =>
                {
                    if (_xmbSounds is { } current && IsInstanceValid(current) && current.IsInsideTree())
                        current.Play(cue);
                }), start);
        }

        // The category's icon, in white: the user's own logo, else the platform's original logo included with the program
        // (2026-12-17), else its family's glyph.
        Texture2D CategoryTexture(ShelfRow row)
        {
            if (!display.HighContrast && logos.TryGetValue(row.Key, out var media) && XmbLogo(media) is { } logo)
                return logo;
            if (!display.HighContrast && row.Collection is null && row.Key.StartsWith("platform:", StringComparison.Ordinal) && XmbIncludedLogo(row.Name) is { } included)
                return included;
            return XmbIcon(CategoryIcon(row));
        }

        // An item's icon: the game's icon or card, an album cover, a video thumbnail, or the category's glyph.
        Texture2D? ItemIcon(int index)
        {
            var item = games[index];
            string key = $"{ItemsKey()}:{item.Id}:{index}";
            if (icons.TryGetValue(key, out var cached))
                return cached;
            if (icons.Count > 400)
                icons.Clear();
            Texture2D? texture = null;
            if (InMusic())
            {
                if (MusicDepth() == 0)
                    texture = item.Id != XmbNowPlayingItem ? XmbIcon(XmbIconKind.Folder)
                        : LoadGridMedia(_music.Album?.Cover ?? _music.Album?.Cd, reduceMotion: true)?.Frames[0] ?? XmbIcon(XmbIconKind.Music);
                else if (MusicDepth() == 1 && musicFolder == XmbFolderPlaylists)
                {
                    // A playlist shows its own image, or the cover of its first song.
                    string? image = item.Id > 0 ? _database.Music.Playlists(profileId).FirstOrDefault(list => list.Id == item.Id)?.Image : null;
                    var first = image is null && item.Id > 0 ? PlaylistSongs(item.Id).FirstOrDefault() : null;
                    var firstAlbum = first is null ? null : musicAlbums.GetValueOrDefault(first.AlbumId);
                    texture = LoadGridMedia(image ?? firstAlbum?.Cover ?? firstAlbum?.Cd, reduceMotion: true)?.Frames[0] ?? XmbIcon(XmbIconKind.Playlist);
                }
                else
                {
                    var album = AlbumAt(index);
                    texture = album is null ? null : LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];
                    texture ??= XmbIcon(XmbIconKind.Music);
                }
            }
            else if (InVideos())
            {
                bool known = xmbVideos.TryGetValue(item.Id, out var video);
                texture = known ? VideoThumbnail(video.Video.Thumbnail) : null;
                if (texture is null && known)
                {
                    // A video without a thumbnail borrows a picture of its game.
                    icons[key] = XmbIcon(XmbIconKind.Video);
                    RequestXmbIcon(profile, video.Game.Id, key, icons, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover]);
                    return icons[key];
                }
                texture ??= XmbIcon(XmbIconKind.Video);
            }
            else
            {
                texture = XmbIcon(CategoryIcon(categories[category]));
                icons[key] = texture;
                // The artwork replaces the glyph when it arrives, possibly at once from the cache.
                if (!samples && item.Id > 0)
                    RequestXmbIcon(profile, item.Id, key, icons, [ResourceKind.Card, ResourceKind.Logo, ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Icon, ResourceKind.FrontCover]);
                return icons[key];
            }
            icons[key] = texture;
            return texture;
        }

        XmbIconKind CategoryIcon(ShelfRow row)
        {
            if (row.Key == XmbMusicKey)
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
                PhysicalMedia.Disc or PhysicalMedia.Umd => XmbIconKind.Disc,
                _ => XmbIconKind.Computer
            };
        }

        ImageTexture? Art(GameEntry game, ResourceKind kind) => samples ||
            (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind)) ? null : LoadPresentationArt(game.Id, kind);

        // R6-11: the game's presentation background. Today its background artwork; R11 can return a trailer frame.
        Texture2D? XmbPresentationBackground(GameEntry game) => Art(game, ResourceKind.Background);
    }

    /// <summary>
    /// R6-11, a point of extension for R10 and R11: the categories after the platforms and collections. Today the
    /// soundtracks and albums of the music library (albums are items, Confirm opens their songs) and, when there are
    /// any, the games' videos.
    /// </summary>
    private List<ShelfRow> XmbExtraCategories(long profileId, Dictionary<long, MusicAlbum> musicAlbums, Dictionary<long, (GameVideo Video, GameEntry Game)> videos)
    {
        var extra = new List<ShelfRow>();
        // R10: one Music category, as on the PS3, whose items are the folders of the library.
        foreach (var album in _database.Music.Albums())
            musicAlbums[album.Id] = album;
        extra.Add(new ShelfRow(XmbMusicKey, T("Música", "Music"), null,
        [
            new GameEntry(XmbFolderSoundtracks, GameSource.Rom, "", T("Bandas sonoras", "Soundtracks"), "", ""),
            new GameEntry(XmbFolderAlbums, GameSource.Rom, "", T("Álbumes", "Albums"), "", ""),
            new GameEntry(XmbFolderPlaylists, GameSource.Rom, "", T("Playlists", "Playlists"), "", "")
        ]));
        var counts = _database.Videos.Counts();
        if (counts.Count == 0)
            return extra;
        var items = new List<GameEntry>();
        foreach (var owner in _library.ListAll(profileId).Where(game => counts.ContainsKey(game.Id)).OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase))
            foreach (var video in _database.Videos.List(owner.Id))
            {
                videos[video.Id] = (video, owner);
                items.Add(new GameEntry(video.Id, GameSource.Rom, "", video.Title, owner.Title, ""));
            }
        if (items.Count > 0)
            extra.Add(new ShelfRow(XmbVideosKey, T("Vídeos", "Videos"), null, items));
        return extra;
    }

    /// <summary>Whether the XMB marks a game with the download icon: a store game that is not installed.</summary>
    private static bool XmbNeedsDownload(GameEntry game) => game.Availability == GameAvailability.NotInstalled;

    /// <summary>«ayer», «hace 3 días»: when the game was last played.</summary>
    private string XmbAgo(DateTimeOffset? when)
    {
        if (when is not { } at)
            return "";
        int days = (DateTime.Today - at.LocalDateTime.Date).Days;
        return days <= 0 ? T("hoy", "today") : days == 1 ? T("ayer", "yesterday") : days < 31 ? T($"hace {days} días", $"{days} days ago")
            : at.LocalDateTime.ToString("d", System.Globalization.CultureInfo.GetCultureInfo(_language == LauncherLanguage.Spanish ? "es-ES" : "en-US"));
    }

    private string XmbStatus(GameEntry game) => game.Availability switch
    {
        GameAvailability.Installed => T("Instalado", "Installed"),
        GameAvailability.NotInstalled => T("No instalado · se puede descargar", "Not installed · can be downloaded"),
        GameAvailability.MissingFile => T("Archivo no encontrado", "File not found"),
        GameAvailability.SavedLink => T("Enlace guardado", "Saved link"),
        _ => T("Listo para jugar", "Ready to play")
    };

    /// <summary>A button with nothing drawn around it: the XMB has no rectangles, only icons and text.</summary>
    private static Button FlatXmbButton(string name)
    {
        var button = new Button { Name = name, FocusMode = Control.FocusModeEnum.None, ToggleMode = true, Flat = true, ClipText = false };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
            button.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color", "icon_focus_color" })
            button.AddThemeColorOverride(state, Colors.White);
        button.SetMeta("index", -1);
        return button;
    }

    /// <summary>
    /// The picture of an item, wide as a trailer: the first of <paramref name="kinds"/> that fills its frame, with the
    /// game's logo over it when it has none of its own. A logo or an icon cut out on transparency is the last resort.
    /// </summary>
    private Image? ComposeXmbIcon(long game, IReadOnlyList<ResourceKind> kinds)
    {
        const int width = 512, height = 288;
        Image? logo = null, cutOut = null;
        try
        {
            foreach (var kind in kinds)
            {
                if (LoadPresentationImage(game, kind, kind is ResourceKind.Background or ResourceKind.Screenshot ? 1024 : 512) is not { } picture)
                    continue;
                if (picture.IsCompressed())
                    picture.Decompress();
                if (picture.DetectAlpha() != Image.AlphaMode.None)
                {
                    if (kind == ResourceKind.Logo && logo is null)
                        logo = picture;
                    else if (cutOut is null)
                        cutOut = picture;
                    else
                        picture.Dispose();
                    continue;
                }
                float shape = picture.GetWidth() / (float)Math.Max(1, picture.GetHeight());
                if (kind == ResourceKind.Icon || (kind == ResourceKind.Card && shape is > 1.25f and < 3f))
                    return picture;
                using (picture)
                {
                    picture.Convert(Image.Format.Rgba8);
                    float scale = Math.Max(width / (float)picture.GetWidth(), height / (float)picture.GetHeight());
                    picture.Resize(Math.Max(width, (int)(picture.GetWidth() * scale)), Math.Max(height, (int)(picture.GetHeight() * scale)), Image.Interpolation.Bilinear);
                    var tile = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
                    tile.BlitRect(picture, new Rect2I((picture.GetWidth() - width) / 2, (picture.GetHeight() - height) * 2 / 5, width, height), Vector2I.Zero);
                    if (logo is not null && (kind == ResourceKind.Background || kind == ResourceKind.Screenshot))
                    {
                        logo.Convert(Image.Format.Rgba8);
                        float fit = Math.Min(width * 0.72f / logo.GetWidth(), height * 0.5f / logo.GetHeight());
                        logo.Resize(Math.Max(1, (int)(logo.GetWidth() * fit)), Math.Max(1, (int)(logo.GetHeight() * fit)), Image.Interpolation.Lanczos);
                        tile.BlendRect(logo, new Rect2I(Vector2I.Zero, logo.GetSize()), (new Vector2I(width, height) - logo.GetSize()) / 2);
                    }
                    tile.Convert(Image.Format.Rgb8);
                    return tile;
                }
            }
            if (logo is not null)
            {
                (var whole, logo) = (logo, null);
                return whole;
            }
            (var last, cutOut) = (cutOut, null);
            return last;
        }
        finally
        {
            logo?.Dispose();
            cutOut?.Dispose();
        }
    }

    /// <summary>Loads the picture of an item off the main thread into the icon cache.</summary>
    private void RequestXmbIcon(LauncherProfile? profile, long game, string key, Dictionary<string, Texture2D?> icons, ResourceKind[] kinds)
    {
        var allowed = kinds.Where(kind => profile is null || profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind)).ToArray();
        if (allowed.Length == 0)
            return;
        GridServices().Art.Request($"{game}:xmb:{string.Join('-', allowed.Select(kind => (int)kind))}:{_database.Resources.Version}:{_database.Presentation.Generation}",
            () => ComposeXmbIcon(game, allowed), texture =>
            {
                if (texture is not null)
                    Show(texture);
            });

        void Show(Texture2D picture)
        {
            icons[key] = picture;
            // The slot showing this item picks the picture up on its next layout.
            if (_interfaceBrowser is { } browser && IsInstanceValid(browser))
                foreach (var button in FindChildrenIn<Button>(browser).Where(button => button.Name.ToString().StartsWith("XmbGame", StringComparison.Ordinal)))
                    if (button.HasMeta("index"))
                        button.SetMeta("index", -1);
        }
    }

    /// <summary>A stored logo as a white category icon, converted once per image.</summary>
    private ImageTexture? XmbLogo(string media)
    {
        if (_xmbLogos.TryGetValue(media, out var cached) && (cached is null || IsInstanceValid(cached)))
            return cached;
        ImageTexture? white = null;
        if (LoadGridMedia(media, reduceMotion: true) is { } loaded && loaded.Frames[0].GetImage() is { } image)
            using (image)
                white = XmbKit.WhiteLogo(image);
        _xmbLogos[media] = white;
        return white;
    }

    /// <summary>The original logo of a platform included with the program, as a white category icon.</summary>
    private ImageTexture? XmbIncludedLogo(string platform)
    {
        if (PlatformLogos.For(platform) is not { } original)
            return null;
        string key = "included:" + original.Aliases[0];
        if (_xmbLogos.TryGetValue(key, out var cached) && (cached is null || IsInstanceValid(cached)))
            return cached;
        ImageTexture? white = null;
        if (PlatformLogoAssets.For(platform)?.GetImage() is { } image)
            using (image)
                white = XmbKit.WhiteLogo(image);
        _xmbLogos[key] = white;
        return white;
    }

    private static readonly Dictionary<string, (string Url, DateTimeOffset Until)> XmbThemeLinks = new(StringComparer.Ordinal);

    /// <summary>A playable link for a game's YouTube song; YouTube's links expire, so each is kept for a while only.</summary>
    private async Task<string> XmbThemeLocation(string videoId)
    {
        if (XmbThemeLinks.TryGetValue(videoId, out var known) && known.Until > DateTimeOffset.UtcNow)
            return known.Url;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        string url = (await YouTube.Backend.ResolveAudioAsync(videoId, deadline.Token)).Trim();
        XmbThemeLinks[videoId] = (url, DateTimeOffset.UtcNow.AddHours(2));
        return url;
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

    /// <summary>A white glyph for a category without a logo, or for the download mark. Drawn once and cached.</summary>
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
                case XmbIconKind.Playlist:
                    // Three lines of a list and a note beside them.
                    return Box(point, 6, 12, 40, 17) || Box(point, 6, 26, 40, 31) || Box(point, 6, 40, 28, 45)
                        || new Vector2((point.X - 44) / 1.3f, point.Y - 50).Length() <= 6.5f || Box(point, 48.5f, 18, 52, 50)
                        || Geometry2D.IsPointInPolygon(point, [new(48.5f, 18), new(60, 22), new(60, 28), new(48.5f, 24)]);
                case XmbIconKind.Video:
                    // A screen with a play triangle.
                    return (Frame(point, 4, 10, 60, 50, 4) || Box(point, 22, 50, 42, 56))
                        || Geometry2D.IsPointInPolygon(point, [new(26, 20), new(42, 30), new(26, 40)]);
                case XmbIconKind.Folder:
                    return Box(point, 11, 22, 53, 47) || Geometry2D.IsPointInPolygon(point, [new(11, 18), new(25, 18), new(29.5f, 22.5f), new(11, 22.5f)]);
                case XmbIconKind.Download:
                {
                    // A round badge with an arrow down onto a tray, cut out of the disc.
                    float distance = point.DistanceTo(new Vector2(32, 32));
                    bool arrow = Box(point, 28, 13, 36, 34) || Geometry2D.IsPointInPolygon(point, [new(18, 30), new(46, 30), new(32, 45)])
                        || Box(point, 17, 46, 47, 51);
                    return distance <= 30 && !arrow;
                }
                default:
                    return Geometry2D.IsPointInPolygon(point, funnel);
            }
        }
    }

    private static int Wrap(int index, int count) => (index % count + count) % count;
}
