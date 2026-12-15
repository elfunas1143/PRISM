using Godot;
using ProjectLauncher.Core;

/// <summary>
/// XMB (R6): the PS3 cross media bar. A horizontal bar of platform and collection icons (original logos when the user
/// has them) with the selected one fixed in place and named, the selected category's items in a vertical column whose
/// selection also stays fixed while the items slide past, and after exactly three seconds on a game its background,
/// logo, data, music and turning 3D case on the right. No buttons, cards or panels: text and icons over the waves.
/// </summary>
public partial class ProfilesScreen
{
    private const double XmbPresentationDelay = 3;
    private const float XmbSpinDegrees = 14;
    private readonly Dictionary<XmbIconKind, ImageTexture> _xmbIcons = [];
    private readonly Dictionary<string, ImageTexture?> _xmbLogos = [];
    /// <summary>The navigation sounds of the XMB on screen; while they play, the general click stays quiet.</summary>
    private XmbSounds? _xmbSounds;

    private enum XmbIconKind { Disc, Cartridge, Handheld, Computer, Collection, AutomaticCollection, Music, Soundtrack, Video, Download, Playlist }

    /// <summary>The games category shown while the library is empty (R16).</summary>
    private const string XmbEmptyGamesKey = "xmb:empty-games";

    private void ShowXmb(LauncherProfile active, string? category = null, long selected = 0)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "XmbBrowser", LauncherInterface.Xmb);
        Control surface = BuildXmb(browser, active, active.Settings.Display, preview: false, category, selected);
        surface.GrabFocus();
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
        var design = preview ? new InterfaceDesign() : _design;
        if (!preview) categories = DesignRows(categories,true);
        var logos = preview ? new Dictionary<string, string>() : _database.Shelves.Logos();
        // Where the Music category stands: its top (the folders), a folder's albums or playlists, or their songs.
        long musicFolder = 0, openAlbum = 0, openPlaylist = 0;
        int albumReturn = 0, folderReturn = 0;
        var trackAlbums = new Dictionary<long, long>();
        bool playerShown = false;

        var surface = new PanelContainer { Name = "XmbNavigation", FocusMode = FocusModeEnum.All, SizeFlagsVertical = SizeFlags.ExpandFill,
            AccessibilityName = T("Menú XMB", "XMB menu") };
        browser.AddChild(surface);
        // Nothing frames the waves: they fill the whole interface (R1).
        surface.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        Label? launchStatus = null;
        var (waveHex, backHex) = XmbThemes.Colors(preferences, DateTime.Now);
        bool night = DateTime.Now.Hour is < 7 or >= 19;
        Color waveColor = Color.FromString(design.Text("waves.tint"),new Color(waveHex));
        waveColor = Color.FromString(design.Text("clock.month"+DateTime.Now.Month),waveColor);
        if (night) waveColor=Color.FromString(design.Text("clock.tint"),waveColor);
        var waves = new ColorRect { Name = "XmbWaves", MouseFilter = MouseFilterEnum.Ignore };
        using (var shader = new Shader { Code = XmbKit.WavesShader })
        using (var material = new ShaderMaterial { Shader = shader })
        {
            material.SetShaderParameter("motion", reduceMotion ? 0f : design.Scale("waves.speed"));
            foreach(var key in new[]{"amplitude","density","spark","radius","drift"})
                material.SetShaderParameter(key,design.Scale("waves."+key));
            material.SetShaderParameter("thickness",design.Scale("waves.width"));
            material.SetShaderParameter("opacity",design.Scale("waves.alpha"));
            material.SetShaderParameter("count",(float)design.Number("waves.count",3,0,3));
            material.SetShaderParameter("contrast", display.HighContrast ? 1f : 0f);
            material.SetShaderParameter("brightness", preferences.Brightness / 100f * design.Scale(night?"clock.night":"clock.day"));
            material.SetShaderParameter("wave", waveColor);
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
        var defaultImage = DesignImage(design.Text("bg.all")) ?? custom.Texture;
        var visualizer = new ColorRect { Name = "XmbVisualizer", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        var visualizerMaterial = new ShaderMaterial();
        using (var shader = new Shader { Code = XmbVisualizerShader })
            visualizerMaterial.Shader = shader;
        visualizerMaterial.SetShaderParameter("motion", reduceMotion ? 0f : design.Scale("visual.speed"));
        visualizerMaterial.SetShaderParameter("tint", display.HighContrast ? Colors.Yellow : Color.FromString(design.Text("visual.tint"),waveColor));
        visualizerMaterial.SetShaderParameter("base_color", display.HighContrast ? Colors.Black : new Color("#" + backHex));
        visualizer.Material = visualizerMaterial;
        surface.AddChild(visualizer);
        var levels = new float[VisualizerBands];
        double idle = 0, shownFor = 0;
        var musicSettings = profile is null || preview ? MusicPreferences.Default : _database.Music.GetPreferences(profileId);
        // The game's background (PS3 PIC1): it fades in over the waves, a little dimmed so the menu stays readable.
        var background = new TextureRect
        {
            Name = "XmbBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(0.55f, 0.55f, 0.55f, 0)
        };
        surface.AddChild(background);
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            // Room for the control hints at the bottom, except in a compact window, where every line counts.
            inset.AddThemeConstantOverride($"margin_{side}", side == "bottom" && !preview && !XmbCompact() ? 48 : 0);
        surface.AddChild(inset);
        // The menu layer: everything is placed by hand each frame, so nothing gives it a minimum size.
        var layer = new Control { Name = "XmbLayer", MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        inset.AddChild(layer);
        if (!preview)
        {
            launchStatus = AddLaunchStatus(layer);
            launchStatus.HorizontalAlignment = HorizontalAlignment.Center;
        }

        // The right side: the game's logo, its 3D case or booklet and its data, after three seconds.
        var gameLogo = new TextureRect
        {
            Name = "XmbGameLogo", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false
        };
        layer.AddChild(gameLogo);
        var stage = new Control { Name = "XmbStage", MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        layer.AddChild(stage);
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
        var info = new VBoxContainer { Name = "XmbInfo", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        info.AddThemeConstantOverride("separation", 0);
        layer.AddChild(info);
        var infoTitle = XmbKit.Text("XmbInfoTitle", 22, medium: true);
        var infoLine = XmbKit.Text("XmbInfoLine", 17);
        var infoRating = XmbKit.Text("XmbInfoRating", 17);
        var infoStatus = XmbKit.Text("XmbInfoStatus", 17);
        foreach (var label in new[] { infoTitle, infoLine, infoRating, infoStatus })
        {
            label.HorizontalAlignment = HorizontalAlignment.Center;
            info.AddChild(label);
        }

        // The clock of the top right corner and the PS3-style player line at the bottom left.
        var clockLabel = XmbKit.Text("XmbClock", 20);
        clockLabel.HorizontalAlignment = HorizontalAlignment.Right;
        layer.AddChild(clockLabel);
        var nowPlaying = new VBoxContainer { Name = "XmbNowPlaying", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(nowPlaying);
        var nowTitle = XmbKit.Text("XmbNowPlayingTitle", 17);
        nowPlaying.AddChild(nowTitle);
        var nowProgress = new ProgressBar { Name = "XmbNowPlayingProgress", MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore };
        nowProgress.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.18f) });
        nowProgress.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.85f) });
        nowPlaying.AddChild(nowProgress);
        var nowTime = XmbKit.Text("XmbNowPlayingTime", 14);
        nowPlaying.AddChild(nowTime);

        // R10: the PS3 music player. When a song is chosen, or after a while without input, the menu steps aside: the
        // visualizer fills the screen and only the song's details, its progress and a few controls float over it, in the
        // XMB's own text and icons, without a panel.
        var player = new MarginContainer { Name = "XmbMusicPlayer", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        player.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        surface.AddChild(player);
        var playerRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        player.AddChild(playerRow);
        var playerCover = new TextureRect { Name = "XmbPlayerCover", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        playerRow.AddChild(playerCover);
        var playerText = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        playerRow.AddChild(playerText);
        var playerTitle = XmbKit.Text("XmbPlayerTitle", 30);
        var playerArtist = XmbKit.Text("XmbPlayerArtist", 20);
        var playerAlbum = XmbKit.Text("XmbPlayerAlbum", 17);
        playerAlbum.Modulate = new Color(1, 1, 1, 0.75f);
        foreach (var label in new[] { playerTitle, playerArtist, playerAlbum })
            playerText.AddChild(label);
        var playerProgress = new ProgressBar { Name = "XmbPlayerProgress", MinValue = 0, MaxValue = 1, Step = 0.001, ShowPercentage = false,
            MouseFilter = MouseFilterEnum.Ignore };
        playerProgress.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.2f) });
        playerProgress.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.9f) });
        playerText.AddChild(playerProgress);
        var playerFoot = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        playerText.AddChild(playerFoot);
        var playerTime = XmbKit.Text("XmbPlayerTime", 16);
        playerTime.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        playerFoot.AddChild(playerTime);
        playerFoot.AddChild(new Control { CustomMinimumSize = new Vector2(16, 0), MouseFilter = MouseFilterEnum.Ignore });
        Button PlayerControl(string name, string icon, string tooltip, Action pressed)
        {
            var button = new Button { Name = name, Flat = true, FocusMode = FocusModeEnum.None, TooltipText = tooltip, AccessibilityName = tooltip,
                Icon = UniversalIcons.Get(icon, 22), ExpandIcon = false };
            button.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
            button.AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
            button.Pressed += () => { pressed(); surface.GrabFocus(); };
            playerFoot.AddChild(button);
            return button;
        }
        var playerShuffle = PlayerControl("XmbPlayerShuffle", "shuffle", T("Aleatorio", "Shuffle"), () => _music.SetShuffle(!_music.Queue.Shuffle));
        PlayerControl("XmbPlayerPrevious", "previous", T("Anterior", "Previous"), () => _music.Previous());
        var playerToggle = PlayerControl("XmbPlayerToggle", "pause", T("Pausa", "Pause"), () => _music.Toggle());
        PlayerControl("XmbPlayerNext", "next", T("Siguiente", "Next"), () => _music.Next());
        var playerRepeat = PlayerControl("XmbPlayerRepeat", "repeat", T("Repetir", "Repeat"), () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)));
        // The visualizer's name in the top corner, with how to change it; the song notice takes the other corner.
        var playerVisualizer = XmbKit.Text("XmbPlayerVisualizer", 15);
        playerVisualizer.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        playerVisualizer.Modulate = new Color(1, 1, 1, 0.7f);
        player.AddChild(playerVisualizer);
        playerVisualizer.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        playerVisualizer.SizeFlagsVertical = SizeFlags.ShrinkBegin;

        // The column (its area is where an embedded video plays) and the selection halo behind the selected item.
        var column = new Control { Name = "XmbGames", MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(column);
        var glow = new TextureRect
        {
            Name = "XmbGlow", Texture = XmbKit.Glow(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore
        };
        layer.AddChild(glow);
        const int CategorySlots = 9, ItemSlots = 11;
        var categoryButtons = new Button[Math.Min(CategorySlots, Math.Max(1, categories.Count))];
        var categoryShown = new int[categoryButtons.Length];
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
        var categoryName = XmbKit.Text("XmbCategoryName", 20);
        categoryName.HorizontalAlignment = HorizontalAlignment.Center;
        layer.AddChild(categoryName);
        var itemButtons = new Button[ItemSlots];
        var itemIcons = new TextureRect[ItemSlots];
        var itemBadges = new TextureRect[ItemSlots];
        var itemTitles = new Label[ItemSlots];
        var itemShown = new int[ItemSlots];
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
            var label = XmbKit.Text("Title", 20);
            button.AddChild(label);
            itemButtons[index] = button;
            itemIcons[index] = icon;
            itemBadges[index] = badge;
            itemTitles[index] = label;
            itemShown[index] = -1;
            column.AddChild(button);
        }
        var title = XmbKit.Text("XmbSelectedTitle", 26);
        layer.AddChild(title);
        var subtitle = XmbKit.Text("XmbSelectedPlatform", 17);
        subtitle.Modulate = new Color(1, 1, 1, 0.8f);
        layer.AddChild(subtitle);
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
        if (!preview) _designRow = ()=>categories.Count>0?categories[category]:null;
        var show = new InterfaceDesign();
        string ClockText() => design.ContainsKey("clock.date") || design.ContainsKey("clock.short")
            ? DateTime.Now.ToString((design.On("clock.date",true)?"d/M  ":"")+(design.On("clock.short")?"h:mm tt":"HH:mm"))
            : XmbKit.Clock(DateTime.Now,_language==LauncherLanguage.Spanish);
        if(!display.HighContrast && design.Keys.Any(k=>k.StartsWith("bar.")))
        {
            var family=design.Number("bar.family",0,0,3);
            var font=family==0?null:new SystemFont {FontNames=[new[]{"","Segoe UI","Georgia","Consolas"}[family]]};
            foreach(var text in FindChildrenIn<Label>(layer))
            {
                if(font!=null)text.AddThemeFontOverride("font",font);
                if(design.ContainsKey("bar.text"))text.AddThemeColorOverride("font_color",Tint("bar.text","ffffff"));
                if(design.ContainsKey("bar.shadow"))text.AddThemeColorOverride("font_shadow_color",Tint("bar.shadow","00000099"));
            }
        }
        // Where the bar and the column are drawn, easing towards the selection; the selection itself never moves.
        float categoryScroll = category, itemScroll = 0, columnFade = 1, launchZoom = 1;
        var icons = new Dictionary<string, Texture2D?>();
        bool spinning = false;
        Tween? entrance = null, fade = null, reveal = null, launching = null;
        Control? sideMenu = null;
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
            // R10: the PS3 player: Confirm pauses or resumes, left and right change the song, the shoulders change the
            // visualizer, Back (or Up and Down) bring the menu back.
            if (playerShown && input.IsPressed())
            {
                idle = 0;
                if (input.IsActionPressed("ui_accept", exactMatch: true))
                    _music.Toggle();
                else if (input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true))
                    _music.Previous();
                else if (input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true))
                    _music.Next();
                else if (input.IsActionPressed("ui_up", exactMatch: true) || input.IsActionPressed("ui_down", exactMatch: true)
                    || input is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                    ShowPlayer(false);
                else
                    goto visualizers;
                surface.AcceptEvent();
                UpdatePlayer();
                return;
            }
            // While the visualizer fills the screen without the player, the first press only brings the menu back.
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
            visualizers:
            if (InMusic() && visualizer.Visible && (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } joy
                ? (joy.ButtonIndex == JoyButton.RightShoulder ? 1 : -1)
                : input is InputEventKey { Pressed: true, Keycode: Key.Q or Key.E } key ? (key.Keycode == Key.E ? 1 : -1) : 0) is int change and not 0)
            {
                surface.AcceptEvent();
                SetVisualizer((MusicVisualizer)Wrap((int)musicSettings.Visualizer + change, Enum.GetValues<MusicVisualizer>().Length), save: true);
                UpdatePlayer();
                return;
            }
            if (playerShown)
                return;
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
        }
        if (!preview && profile is not null)
        {
            _inspect = Inspect;
            var context = new InterfaceContext(profile, LauncherInterface.Xmb, surface,
                () => !InMusic() && !InVideos() && games.Count > 0 ? games[current] : null,
                () => CurrentAlbum() is not null || (!InMusic() && !InVideos() && games.Count > 0),
                OpenDetails, ReturnToSelection)
            {
                Play = OpenGame,
                Videos = opener =>
                {
                    if (games.Count > 0 && !InMusic() && !InVideos())
                        ShowVideoPicker(profile!, games[current], opener, WatchVideo, () => ShowGameVideos(profile!, games[current], ReturnToSelection()));
                },
                InterfaceActions = XmbActions
            };
            // Triangle opens the PS3 options menu at the side; the universal game options are its first entry.
            // The PS3 player shows the song and its controls by itself: the mini player steps aside while it is up.
            // The mini player's full-player button opens the PS3 player (the idle visualizer view), in the Music category.
            context = context with
            {
                Options = _ => ToggleSideMenu(context),
                HidesMiniPlayer = () => playerShown,
                FullPlayer = opener =>
                {
                    if (!InMusic())
                    {
                        int music = Enumerable.Range(0, categories.Count).FirstOrDefault(index => categories[index].Key == XmbMusicKey, -1);
                        if (music < 0)
                        {
                            ShowMusicPlayer(opener);
                            return;
                        }
                        SelectCategory(music);
                    }
                    if (sideMenu is not null)
                        CloseSideMenu();
                    sounds?.Play(XmbSoundCue.Confirm);
                    ShowPlayer(true);
                }
            };
            RegisterInterface(context);
        }
        if (!preview)
        {
            // Back closes the options menu, then an open album, before it leaves the XMB.
            var exit = _back;
            _back = () =>
            {
                if (sideMenu is not null)
                {
                    sounds?.Play(XmbSoundCue.Back);
                    CloseSideMenu();
                }
                else if (playerShown)
                {
                    sounds?.Play(XmbSoundCue.Back);
                    ShowPlayer(false);
                }
                else if (inset.Modulate.A < 0.5f)
                {
                    inset.Modulate = Colors.White;
                    idle = 0;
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
            surface.TreeExiting += () => _music.Changed -= UpdatePlayer;
            SetVisualizer(musicSettings.Visualizer, save: false);
            UpdatePlayer();
        }
        clockLabel.Text = ClockText();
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
                trackAlbums[song.Id] = song.AlbumId;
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
            games = categories[category].Games;
            columnFade = 0;
            SelectGame(Math.Clamp(folderReturn, 0, Math.Max(0, games.Count - 1)), jump: true);
        }

        bool InVideos() => categories.Count > 0 && categories[category].Key == XmbVideosKey;

        (GameVideo Video, GameEntry Game)? CurrentVideo() => InVideos() && games.Count > 0 && xmbVideos.TryGetValue(games[current].Id, out var item) ? item : null;

        void WatchVideo(GameVideo video)
        {
            StopPresentation();
            music.Stop();
            vlcMusic.Close();
            bool fullScreen = _database.GetVideoPreferences(profileId).XmbFullScreen;
            // R11: the trailer becomes the XMB's background, behind its menu, like a game's PIC1; full screen on request.
            void AsBackground(Texture2D? texture)
            {
                if (!IsInstanceValid(background))
                    return;
                background.Texture = texture;
                background.Modulate = texture is null ? new Color(0.55f, 0.55f, 0.55f, 0) : new Color(0.8f, 0.8f, 0.8f, 1);
            }
            PlayVideo(profile!, video, fullScreen ? VideoSurface.FullScreen : VideoSurface.Background, surface, television: AsBackground,
                closed: () =>
                {
                    if (IsInstanceValid(surface) && surface.IsInsideTree())
                        surface.GrabFocus();
                });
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
            games = [.. _database.Music.Tracks(album.Id).Select(track => new GameEntry(track.Id, GameSource.Rom, "", track.Title, track.Artist, ""))];
            int playing = _music.Album?.Id == album.Id && _music.Track is { } track ? Math.Max(0, games.ToList().FindIndex(item => item.Id == track.Id)) : 0;
            columnFade = 0;
            SelectGame(playing, jump: true);
        }

        string FolderSummary(long folder)
        {
            int count = FolderItems(folder).Count;
            return folder == XmbFolderPlaylists
                ? T($"Música · {count} playlist(s)", $"Music · {count} playlist(s)")
                : T($"Música · {count} álbum(es)", $"Music · {count} album(s)");
        }

        void SetVisualizer(MusicVisualizer chosen, bool save)
        {
            musicSettings = musicSettings with { Visualizer = chosen };
            visualizerMaterial.SetShaderParameter("mode", (int)chosen);
            shownFor = 0;
            if (save && profile is not null)
                _database.Music.SavePreferences(profileId, _database.Music.GetPreferences(profileId) with { Visualizer = chosen });
        }

        // The PS3 player: the menu steps aside and the song's details float over the visualizer.
        void ShowPlayer(bool shown)
        {
            playerShown = shown && _music.Active && InMusic();
            idle = 0;
            inset.Modulate = playerShown ? new Color(1, 1, 1, 0) : Colors.White;
            player.Visible = playerShown;
            if (playerShown)
                surface.GrabFocus();
            UpdatePlayer();
            UpdateMiniPlayer();
        }

        void UpdatePlayer()
        {
            if (!IsInstanceValid(surface))
                return;
            clockLabel.Text = ClockText();
            bool active = _music.Active;
            // The player line is the mini player's now; it remains under the PS3 player, where the mini player steps aside.
            nowPlaying.Visible = active && playerShown && InMusic();
            if (playerShown && (!active || !InMusic()))
            {
                playerShown = false;
                player.Visible = false;
                inset.Modulate = Colors.White;
            }
            // The visualizer stays behind the player while it is paused.
            visualizer.Visible = active && InMusic() && (_music.Playing || playerShown);
            if (!visualizer.Visible)
                inset.Modulate = Colors.White;
            if (!active)
                return;
            if (playerShown)
            {
                var song = _music.Track!;
                playerTitle.Text = song.Title;
                playerArtist.Text = song.Artist;
                playerArtist.Visible = song.Artist.Length > 0;
                playerAlbum.Text = _music.Album?.Title ?? "";
                if (playerCover.GetMeta("album", 0L).AsInt64() != (_music.Album?.Id ?? 0))
                {
                    playerCover.SetMeta("album", _music.Album?.Id ?? 0);
                    playerCover.Texture = _music.Album is { } shownAlbum ? LoadGridMedia(shownAlbum.Cover ?? shownAlbum.Cd, reduceMotion: true)?.Frames[0] : null;
                }
                playerCover.Visible = playerCover.Texture is not null;
                long total = _music.LengthMs;
                playerProgress.Value = total > 0 ? Math.Clamp(_music.PositionMs / (double)total, 0, 1) : 0;
                playerTime.Text = $"{(_music.Playing ? "▶" : "❚❚")}  {MusicTime(_music.PositionMs)} / {MusicTime(total)}";
                playerToggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", 22);
                playerShuffle.Modulate = new Color(1, 1, 1, _music.Queue.Shuffle ? 1 : 0.4f);
                playerRepeat.Icon = UniversalIcons.Get(_music.Queue.Repeat == MusicRepeat.One ? "repeat-one" : "repeat", 22);
                playerRepeat.Modulate = new Color(1, 1, 1, _music.Queue.Repeat == MusicRepeat.Off ? 0.4f : 1);
                playerVisualizer.Text = T($"Visualizador: {VisualizerName(musicSettings.Visualizer)} · LB / RB para cambiar",
                    $"Visualizer: {VisualizerName(musicSettings.Visualizer)} · LB / RB to change");
            }
            var track = _music.Track!;
            nowTitle.Text = $"{(_music.Playing ? "" : T("En pausa · ", "Paused · "))}{track.Title}{(track.Artist.Length > 0 ? " — " + track.Artist : "")}";
            long length = _music.LengthMs;
            nowProgress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            nowTime.Text = $"{_music.Album?.Title} · {MusicTime(_music.PositionMs)} / {MusicTime(length)}";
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
            if (!display.HighContrast)
            {
                custom.Texture=DesignImage(design.Text("bg."+categories[index].Key))??defaultImage;
                custom.Visible=custom.Texture!=null;
                ((ShaderMaterial)waves.Material).SetShaderParameter("base_color",Color.FromString(design.Text("bg.color."+categories[index].Key),Color.FromString(design.Text("waves.back"),new Color(backHex))));
            }
            musicFolder = openAlbum = openPlaylist = 0;
            games = categories[category].Games;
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
            show.Clear();
            if (design.Count>0)
            {
                foreach(string prefix in new[]{"show.all.","show."+categories[category].Key+".","show."+(games.Count>0?games[index].Id:0)+"."})
                    foreach(var pair in design.Where(p=>p.Key.StartsWith(prefix,StringComparison.Ordinal)))
                        show[pair.Key[prefix.Length..]]=pair.Value;
            }
            Arrange();
            var game = games.Count > 0 ? games[current] : null;
            art.Visible = false;
            if (InMusic())
            {
                var album = CurrentAlbum();
                title.Text = game?.Title ?? T("Sin música aquí · importa desde Música", "No music here · import from Music");
                subtitle.Text = MusicDepth() switch
                {
                    0 => game is null ? "" : FolderSummary(game.Id),
                    2 => $"{(openAlbum != 0 ? album?.Title : PlaylistName(openPlaylist))} · {current + 1}/{games.Count}",
                    _ when musicFolder == XmbFolderPlaylists => game is null ? FolderName(musicFolder)
                        : T($"Playlist · {PlaylistSongs(game.Id).Count} canción(es)", $"Playlist · {PlaylistSongs(game.Id).Count} song(s)"),
                    _ => album is null ? FolderName(musicFolder)
                        : $"{FolderName(musicFolder)} · {MusicKindName(album.Kind)}{(album.Artist.Length > 0 ? " · " + album.Artist : "")}"
                };
                art.Texture = album is null ? null : LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];
                art.Visible = art.Texture is not null;
                visualizer.Visible = _music.Playing;
                if (album is not null)
                    timer.Start(Designing && _section=="show"?0.05:Math.Max(0.05,show.Number("delay",(int)XmbPresentationDelay,0,15)));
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
            title.Text = game?.Title ?? (categories[category].Key == XmbEmptyGamesKey ? T("Biblioteca vacía", "Library is empty")
                : T("Sin juegos en esta categoría", "No games in this category"));
            var shown = categories[category];
            subtitle.Text = samples ? T("Juegos de ejemplo", "Sample games")
                : shown.Key == XmbEmptyGamesKey ? T("Añade juegos en Menú › Biblioteca de juegos.", "Add games in Menu › Game library.")
                : shown.Collection is null ? shown.Name
                : shown.Collection.Automatic ? T($"Colección automática · {shown.Name}", $"Automatic collection · {shown.Name}")
                : T($"Colección · {shown.Name}", $"Collection · {shown.Name}");
            // Every new selection starts its own three seconds; the previous presentation never carries over.
            if (game is not null)
                timer.Start(Designing && _section=="show"?0.05:Math.Max(0.05,show.Number("delay",(int)XmbPresentationDelay,0,15)));
        }

        // The layout of the bar and the column for the current scroll positions, in proportion to the screen.
        void Arrange()
        {
            var size = layer.Size;
            if (size.X < 2 || size.Y < 2)
                return;
            float scale = Math.Max(1f, Theme.DefaultFontSize / 16f);
            float u = Math.Min(size.Y / 720f, size.X / 1100f);
            float anchorX = size.X * design.Scale("bar.x",22), barY = size.Y * design.Scale("bar.y",25);
            float iconSide = 64 * u * design.Scale("bar.icons"), step = Math.Max(iconSide * 1.9f, 136 * u) * design.Scale("bar.horizontal");
            int Font(float points) => Math.Max(10, (int)Math.Round(points * u * scale * design.Scale("bar.font")));
            // The bar: earlier categories to the left, later ones to the right of the fixed selection.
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
                    float side = iconSide * (1 + 0.18f * near);
                    var box = new Vector2(side * 1.6f, side);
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
                    button.Modulate = new Color(1, 1, 1, index == category ? 1 : 0.62f + 0.38f * near);
                    button.Visible = x > -box.X && x < size.X + box.X;
                }
            }
            for (int slot = 0; slot < categoryButtons.Length; slot++)
                if (categoryShown[slot] == -1)
                {
                    categoryButtons[slot].Visible = false;
                    categoryButtons[slot].SetMeta("index", -1);
                }
            float columnX = anchorX + (category - categoryScroll) * step;
            categoryName.Text = categories.Count > 0 ? categories[category].Name : "";
            XmbKit.FontSize(categoryName, Font(19));
            categoryName.Position = new Vector2(columnX - 160 * u, barY + iconSide * 0.62f);
            categoryName.Size = new Vector2(320 * u, Font(19) * 1.6f);
            categoryName.Modulate = new Color(1, 1, 1, columnFade);

            // The column: the selection just under the bar, the rest below; earlier items fold up above the bar.
            float selectedY = barY + 128 * u, belowY = selectedY + 112 * u, itemStep = 74 * u * design.Scale("bar.vertical"), aboveY = barY - 100 * u;
            var big = new Vector2(168, 92) * u * launchZoom * design.Scale("bar.icons");
            var small = new Vector2(104, 58) * u * design.Scale("bar.icons");
            column.Position = new Vector2(0, barY + iconSide * 0.9f);
            column.Size = new Vector2(size.X, Math.Max(1, size.Y - column.Position.Y));
            for (int slot = 0; slot < ItemSlots; slot++)
                itemShown[slot] = -1;
            for (int index = Math.Max(0, current - 2); index <= Math.Min(games.Count - 1, current + 8); index++)
            {
                int slot = index % ItemSlots;
                float offset = index - itemScroll;
                float near = Math.Max(0, 1 - Math.Abs(offset));
                var box = small.Lerp(big, near);
                float y = XmbKit.ItemY(offset, selectedY, belowY, itemStep, aboveY);
                var button = itemButtons[slot];
                if ((int)button.GetMeta("index", -1) != index || (string)button.GetMeta("category", "") != ItemsKey())
                {
                    var item = games[index];
                    itemIcons[slot].Texture = ItemIcon(index);
                    itemTitles[slot].Text = item.Title;
                    itemBadges[slot].Visible = !InMusic() && !InVideos() && XmbNeedsDownload(item);
                    button.AccessibilityName = item.Title;
                    button.SetMeta("index", index);
                    button.SetMeta("category", ItemsKey());
                }
                itemShown[slot] = index;
                bool selected = index == current;
                float alpha = (selected ? 1 : offset < 0 ? 0.5f : 0.82f) * columnFade;
                if (y > size.Y - small.Y * 0.4f)
                    alpha *= Math.Clamp((size.Y - y) / small.Y, 0, 1);
                button.Position = new Vector2(columnX - box.X / 2, y - box.Y / 2 - column.Position.Y);
                button.Size = new Vector2(box.X + 640 * u, box.Y);
                button.Modulate = new Color(1, 1, 1, alpha);
                button.Visible = alpha > 0.01f;
                itemIcons[slot].Position = Vector2.Zero;
                itemIcons[slot].Size = box;
                float badgeSide = Math.Max(14, 26 * u);
                itemBadges[slot].Position = new Vector2(box.X - badgeSide * 0.7f, box.Y - badgeSide * 0.8f);
                itemBadges[slot].Size = new Vector2(badgeSide, badgeSide);
                var label = itemTitles[slot];
                XmbKit.FontSize(label, Font(20));
                label.Position = new Vector2(box.X + 22 * u, (box.Y - Font(20) * 1.45f) / 2);
                // Item names end before the presentation side.
                label.Size = new Vector2(Math.Max(60, size.X * 0.57f - (columnX + box.X / 2 + 22 * u)), Font(20) * 1.45f);
                // The selected item's text is the named title and platform beside it, which carry the glow.
                label.Visible = !(selected && near > 0.5f);
            }
            for (int slot = 0; slot < ItemSlots; slot++)
                if (itemShown[slot] == -1)
                {
                    itemButtons[slot].Visible = false;
                    itemButtons[slot].SetMeta("index", -1);
                }
            float textX = columnX + big.X / 2 + 24 * u;
            float selectedCentre = XmbKit.ItemY(current - itemScroll, selectedY, belowY, itemStep, aboveY);
            if (games.Count == 0)
                selectedCentre = selectedY;
            XmbKit.FontSize(title, Font(25));
            XmbKit.FontSize(subtitle, Font(16));
            float textWidth = Math.Max(120, size.X * 0.56f - textX);
            title.Position = new Vector2(games.Count == 0 ? columnX - 60 * u : textX, selectedCentre - Font(25) * 1.25f);
            title.Size = new Vector2(textWidth, Font(25) * 1.45f);
            subtitle.Position = new Vector2(title.Position.X, selectedCentre + 4 * u);
            subtitle.Size = new Vector2(textWidth, Font(16) * 1.45f);
            title.Modulate = subtitle.Modulate = new Color(1, 1, 1, Math.Max(columnFade, 0.25f));
            float titleWidth = Math.Min(textWidth, title.GetThemeFont("font").GetStringSize(title.Text, fontSize: Font(25)).X);
            float glowLeft = columnX - big.X / 2 - 50 * u, glowRight = textX + titleWidth + 60 * u;
            glow.Position = new Vector2(glowLeft, selectedCentre - 80 * u);
            glow.Size = new Vector2(Math.Max(10, glowRight - glowLeft), 160 * u);
            glow.Visible = games.Count > 0;

            // The right side and the corners.
            // Under the bar on the right: the logo stays above the bar, by the clock; the case and the data below it.
            stage.Position = size * new Vector2(show.Scale("case.x",60),show.ContainsKey("case.y")?show.Scale("case.y"):0.34f);
            stage.Scale=Vector2.One*show.Scale("case.size");
            stage.Size = new Vector2(size.X * 0.36f, size.Y * 0.44f);
            gameLogo.Position = size * new Vector2(show.Scale("logo.x",62),show.ContainsKey("logo.y")?show.Scale("logo.y"):0.075f);
            gameLogo.Scale=Vector2.One*show.Scale("logo.size");
            gameLogo.Size = new Vector2(size.X * 0.32f, size.Y * 0.11f);
            info.Position = size * new Vector2(show.Scale("info.x",58),show.ContainsKey("info.y")?show.Scale("info.y"):0.79f);
            info.Scale=Vector2.One*show.Scale("info.size");
            info.Size = new Vector2(size.X * 0.4f, size.Y * 0.18f);
            XmbKit.FontSize(infoTitle, Font(22));
            foreach (var label in new[] { infoLine, infoRating, infoStatus })
                XmbKit.FontSize(label, Font(16));
            XmbKit.FontSize(clockLabel, Font(19));
            clockLabel.Visible=!design.On("clock.hide");
            clockLabel.Position = new Vector2(size.X * design.Scale("clock.x",60), size.Y * (design.ContainsKey("clock.y")?design.Scale("clock.y"):0.025f));
            clockLabel.Size = new Vector2(size.X * 0.37f, Font(19) * 1.5f);
            foreach (string side in new[] { "left", "right" })
                player.AddThemeConstantOverride($"margin_{side}", (int)(size.X * 0.06f));
            player.AddThemeConstantOverride("margin_top", (int)(size.Y * 0.06f));
            player.AddThemeConstantOverride("margin_bottom", (int)(size.Y * 0.1f));
            playerCover.CustomMinimumSize = new Vector2(size.Y * 0.2f, size.Y * 0.2f);
            playerRow.AddThemeConstantOverride("separation", (int)(28 * u));
            playerFoot.AddThemeConstantOverride("separation", (int)(10 * u));
            playerProgress.CustomMinimumSize = new Vector2(size.X * 0.36f, Math.Max(3, 4 * u));
            XmbKit.FontSize(playerTitle, Font(30));
            XmbKit.FontSize(playerArtist, Font(20));
            XmbKit.FontSize(playerAlbum, Font(17));
            XmbKit.FontSize(playerTime, Font(16));
            XmbKit.FontSize(playerVisualizer, Font(15));
            nowPlaying.Position = new Vector2(size.X * 0.04f, size.Y - 64 * u * scale);
            nowPlaying.Size = new Vector2(size.X * 0.42f, 56 * u * scale);
            XmbKit.FontSize(nowTitle, Font(15));
            XmbKit.FontSize(nowTime, Font(13));
            if (launchStatus is not null)
            {
                launchStatus.Position = new Vector2(size.X * 0.2f, size.Y - 40 * u * scale);
                launchStatus.Size = new Vector2(size.X * 0.6f, 32 * u * scale);
            }
        }

        string ItemsKey() => categories.Count == 0 ? "" : InMusic() ? $"music:{musicFolder}:{openAlbum}:{openPlaylist}" : categories[category].Key;

        void Frame()
        {
            if (!IsInstanceValid(surface) || !surface.IsInsideTree())
                return;
            double delta = GetProcessDeltaTime();
            float ease = reduceMotion ? 1 : 1 - Mathf.Exp(-(float)delta * 14 * design.Scale("bar.speed"));
            categoryScroll += (category - categoryScroll) * ease;
            itemScroll += (current - itemScroll) * ease;
            columnFade += (1 - columnFade) * (reduceMotion ? 1 : 1 - Mathf.Exp(-(float)delta * 9));
            if (Math.Abs(category - categoryScroll) < 0.001f)
                categoryScroll = category;
            if (Math.Abs(current - itemScroll) < 0.001f)
                itemScroll = current;
            // The PS3 selection pulse: the halo breathes slowly.
            float pulse = reduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin((float)(Time.GetTicksMsec() / 1000.0) * Mathf.Tau / 1.8f);
            glow.Modulate = new Color(1, 1, 1, (0.14f + 0.14f * pulse) * columnFade);
            Arrange();
            Spin(delta);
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
                if (CurrentAlbum() is not { } album || profile is null || preferences.Representation == XmbRepresentation.None)
                    return;
                art.Visible = false;
                BuildVinyl(turntable, album, display.HighContrast, "XmbVinyl");
                ShowModel(new Vector3(SleeveSize, SleeveSize, SleeveDepth));
                return;
            }
            background.Texture = XmbPresentationBackground(game);
            if(show.Number("blur",0)>0 && background.Texture is {} source)
            {
                using var img=source.GetImage();
                if(img!=null && !img.IsEmpty())
                {
                    int w=1024/(1+show.Number("blur",0,0,10)*2);
                    img.Resize(w,Math.Max(1,img.GetHeight()*w/img.GetWidth()));
                    background.Texture=ImageTexture.CreateFromImage(img);
                }
            }
            Reveal(background, show.Scale("image",55));
            if (preview || profile is null)
                return;
            using (var logo = Art(game, ResourceKind.Logo))
                gameLogo.Texture = logo;
            gameLogo.Visible = gameLogo.Texture is not null && !show.On("logo.hide");
            var details = _database.Metadata.GetDetails(game.Id);
            string year = details.ReleaseYear.Length > 0 ? details.ReleaseYear : details.ReleaseDate.Length >= 4 ? details.ReleaseDate[..4] : "";
            infoTitle.Text = game.Title;
            infoLine.Text = string.Join(" · ", new[] { game.Platform, year }.Where(part => part.Length > 0));
            infoRating.Text = details.ExternalRatings.Split(['\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
            infoRating.Visible = infoRating.Text.Length > 0;
            infoStatus.Text = XmbStatus(game);
            info.Visible = !show.On("info.hide");
            Reveal(info, 1);
            Reveal(gameLogo, 1);
            if (preferences.Music && !Designing)
                PlayMusic(game);
            var representation = _database.Xmb.Effective(profileId, game.Id);
            if (representation == XmbRepresentation.None || show.On("case.hide"))
                return;
            var assignment = _database.PhysicalFormats.Assign(game);
            if (representation == XmbRepresentation.Booklet)
                assignment = assignment with { Format = PhysicalFormats.Find(PhysicalFormats.CodeCardKey)!, MediaCount = 0 };
            var built = BuildPhysicalModel(turntable, "XmbModel", profile, game, assignment, details);
            ShowModel(built.Size);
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
            reveal.TweenProperty(item, "modulate:a", alpha, show.Scale("fade",50)).SetTrans(Tween.TransitionType.Sine);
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
                turntable.RotationDegrees = new Vector3(show.Number("angle",0,-60,60), -20, 0);
                return;
            }
            // The model enters from the right turning towards the viewer, then keeps turning slowly until inspected.
            turntable.Position = new Vector3(distance * 0.55f, 0, 0);
            turntable.RotationDegrees = new Vector3(show.Number("angle",0,-60,60), -110, 0);
            entrance = surface.CreateTween().SetParallel();
            entrance.TweenProperty(turntable, "position", Vector3.Zero, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            entrance.TweenProperty(turntable, "rotation_degrees", new Vector3(show.Number("angle",0,-60,60), -20, 0), 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            entrance.Chain().TweenCallback(Callable.From(() => spinning = true));
        }

        void StopPresentation()
        {
            timer.Stop();
            background.Texture = null;
            background.Modulate = background.Modulate with { A = 0 };
            reveal?.Kill();
            reveal = null;
            gameLogo.Visible = false;
            gameLogo.Texture = null;
            info.Visible = false;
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

        void Spin(double delta)
        {
            if (spinning && view.Visible && IsInstanceValid(turntable))
                turntable.RotateY(Mathf.DegToRad(XmbSpinDegrees) * (float)delta * show.Scale("spin"));
            if (!IsInstanceValid(visualizer) || !visualizer.Visible)
                return;
            // Reduced motion keeps a still picture instead of following the music.
            var heard = reduceMotion ? null : _music.Spectrum(VisualizerBands);
            for (int band = 0; band < VisualizerBands; band++)
                levels[band] = heard is null ? 0.3f : Math.Max(heard[band]*design.Scale("visual.strength"), levels[band] * 0.86f);
            visualizerMaterial.SetShaderParameter("bands", levels);
            float aspect = visualizer.Size.Y > 0 ? visualizer.Size.X / visualizer.Size.Y : 1.78f;
            visualizerMaterial.SetShaderParameter("aspect", aspect);
            shownFor += delta;
            if (musicSettings.AutoVisualizer && shownFor >= VisualizerAutoSeconds)
            {
                SetVisualizer((MusicVisualizer)Wrap((int)musicSettings.Visualizer + 1, Enum.GetValues<MusicVisualizer>().Length), save: false);
                UpdatePlayer();
            }
            // After a while without input the menu steps aside and the visualizer fills the screen.
            idle += delta;
            if (idle >= VisualizerIdleSeconds && inset.Modulate.A > 0.5f && GetViewport().GuiGetFocusOwner() == surface && sideMenu is null)
                ShowPlayer(true);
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
            if(Designing) return;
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
                        StopPresentation();
                        _music.Play([.. games.Select(track => track.Id)], current);
                        ShowPlayer(true);
                        timer.Start(Designing && _section=="show"?0.05:Math.Max(0.05,show.Number("delay",(int)XmbPresentationDelay,0,15)));
                        break;
                }
                return;
            }
            if (preview || games.Count == 0 || launchStatus is null)
                return;
            music.Stop();
            vlcMusic.Close();
            sounds?.Play(XmbSoundCue.Launch);
            PlayGame(profile!, games[current], surface, launchStatus, () => { });
            AnimateLaunch();
        }

        // The selected icon grows while the screen darkens, then the XMB comes back as it was (the selection stays).
        void AnimateLaunch()
        {
            if (reduceMotion)
                return;
            launching?.Kill();
            launching = surface.CreateTween();
            launching.TweenMethod(Callable.From<float>(value =>
            {
                launchZoom = 1 + value * 0.45f;
                launchFade.Color = new Color(0, 0, 0, value * 0.85f);
                layer.Modulate = new Color(1, 1, 1, 1 - value * 0.7f);
            }), 0f, 1f, 0.5).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            launching.TweenInterval(0.9);
            launching.TweenMethod(Callable.From<float>(value =>
            {
                launchZoom = 1 + value * 0.45f;
                launchFade.Color = new Color(0, 0, 0, value * 0.85f);
                layer.Modulate = new Color(1, 1, 1, 1 - value * 0.7f);
            }), 1f, 0f, 0.45).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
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

        // The PS3 options menu (Triangle), sliding in from the right; Triangle or Back close it.
        void ToggleSideMenu(InterfaceContext context)
        {
            if (sideMenu is not null)
            {
                sounds?.Play(XmbSoundCue.Back);
                CloseSideMenu();
                return;
            }
            if (playerShown)
                ShowPlayer(false);
            var entries = new List<(string Text, Action Run)>();
            var game = context.SelectedGame();
            if (game is not null)
                entries.Add((T("Opciones del juego…", "Game options…"), () => ShowGameOptions(context, game, surface)));
            var actions = XmbActions(surface);
            entries.AddRange(actions.Game);
            entries.AddRange(actions.Interface);
            sounds?.Play(XmbSoundCue.Options);
            sideMenu = OpenXmbSideMenu(surface, entries, sounds, reduceMotion, CloseSideMenu);
        }

        void CloseSideMenu()
        {
            if (sideMenu is { } open && IsInstanceValid(open))
                CloseXmbSideMenu(open, reduceMotion);
            sideMenu = null;
            if (IsInstanceValid(surface) && surface.IsInsideTree())
                surface.GrabFocus();
        }

        InterfaceActionSet XmbActions(Control opener)
        {
            var actions = new List<(string Text, Action Run)>();
            var organize = new List<(string Text, Action Run)>();
            var looks = new (string, Action)[]
            {
                (T("Tema y apariencia…", "Theme and appearance…"), () => ShowXmbAppearance(profileId, preferences, display, opener, ReturnToSelection())),
            };
            if (InMusic())
            {
                if (CurrentAlbum() is not null)
                {
                    actions.Add((T("Inspeccionar vinilo", "Inspect record"), Inspect));
                    actions.Add((T("Cambiar color de vinilo", "Change record colour"), () =>
                    {
                        if (CurrentAlbum() is { } album)
                            ShowVinylColor(album, opener);
                    }));
                    actions.Add((T("Abrir en Música", "Open in Music"), OpenDetails));
                }
                actions.Add((T("Preferencias de música…", "Music preferences…"), () => ShowMusicPreferences(profileId, opener, () =>
                {
                    musicSettings = _database.Music.GetPreferences(profileId);
                    SetVisualizer(musicSettings.Visualizer, save: false);
                })));
                if (_music.Active)
                    actions.Add((T("Reproductor de música", "Music player"), () => ShowPlayer(true)));
                actions.AddRange(looks);
                return new InterfaceActionSet(actions, organize);
            }
            if (InVideos())
            {
                if (CurrentVideo() is { } selectedVideo)
                {
                    actions.Add((T("Ver vídeo", "Watch video"), () => WatchVideo(selectedVideo.Video)));
                    actions.Add((T($"Vídeos de «{selectedVideo.Game.Title}»…", $"\"{selectedVideo.Game.Title}\" videos…"), OpenDetails));
                }
                actions.Add((T("Preferencias de vídeo…", "Video preferences…"), () => ShowVideoPreferences(profile!, opener, () => { })));
                actions.AddRange(looks);
                return new InterfaceActionSet(actions, organize);
            }
            var game = games.Count > 0 ? games[current] : null;
            var shown = categories.Count > 0 ? categories[category] : null;
            string? key = shown?.Key;
            actions.AddRange(looks);
            actions.Add((T("Presentación…", "Presentation…"), () => ShowXmbPresentation(profileId, preferences, opener, ReturnToSelection())));
            if (shown is not null)
                actions.Add((T("Logotipos de las categorías…", "Category logos…"), () => ShowXmbLogos(profileId, shown, categories, opener, ReturnToSelection())));
            if (game is not null)
                organize.Add((T("Presentación de este juego…", "This game's presentation…"), () => ShowXmbGamePresentation(profileId, preferences, opener, game, ReturnToSelection())));
            var manual = _database.UserCollections.List(profileId).Where(item => !item.Automatic && item.Id != shown?.Collection?.Id).ToArray();
            if (game is not null && manual.Length > 0)
                organize.Add((T("Añadir a una colección…", "Add to a collection…"), () => ShowAddToCollection(profileId, opener, game, manual, () => Reload(key, game.Id))));
            if (game is not null && shown?.Collection is { Automatic: false } from)
                organize.Add((T("Quitar de esta colección", "Remove from this collection"), () =>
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
            return new InterfaceActionSet(actions, organize);
        }

        // The category's icon: its original logo in white when the user has one (R6-03), its family's glyph otherwise.
        Texture2D CategoryTexture(ShelfRow row)
        {
            if (DesignImage(design.Text("icon."+row.Key)) is {} customIcon) return customIcon;
            if (!display.HighContrast && logos.TryGetValue(row.Key, out var media) && XmbLogo(media) is { } logo)
                return logo;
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
            if (DesignImage(design.Text("gameIcon."+item.Id)) is {} chosenIcon) return icons[key]=chosenIcon;
            Texture2D? texture = null;
            if (InMusic())
            {
                if (MusicDepth() == 0)
                    texture = XmbIcon(item.Id == XmbFolderSoundtracks ? XmbIconKind.Soundtrack : item.Id == XmbFolderPlaylists ? XmbIconKind.Playlist : XmbIconKind.Music);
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
                texture = (xmbVideos.TryGetValue(item.Id, out var video) ? VideoThumbnail(video.Video.Thumbnail) : null) ?? XmbIcon(XmbIconKind.Video);
            else
            {
                texture = XmbIcon(CategoryIcon(categories[category]));
                icons[key] = texture;
                // The artwork replaces the glyph when it arrives, possibly at once from the cache.
                if (!samples && item.Id > 0)
                    RequestXmbIcon(profile, item.Id, key, icons, [ResourceKind.Icon, ResourceKind.Card, ResourceKind.Logo]);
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

    /// <summary>Loads the first of <paramref name="kinds"/> the game has, off the main thread, into the icon cache.</summary>
    private void RequestXmbIcon(LauncherProfile? profile, long game, string key, Dictionary<string, Texture2D?> icons, ResourceKind[] kinds, int index = 0)
    {
        if (index >= kinds.Length)
            return;
        var kind = kinds[index];
        var loader = GridServices().Art;
        if (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Xmb, kind))
        {
            RequestXmbIcon(profile, game, key, icons, kinds, index + 1);
            return;
        }
        loader.Request($"{game}:{(int)kind}:256:{_database.Resources.Version}:{_database.Presentation.Generation}", () => LoadPresentationImage(game, kind, 256), texture =>
        {
            if (texture is null)
            {
                RequestXmbIcon(profile, game, key, icons, kinds, index + 1);
                return;
            }
            icons[key] = texture;
            // The slot showing this item picks the picture up on its next layout.
            if (_interfaceBrowser is { } browser && IsInstanceValid(browser))
                foreach (var button in FindChildrenIn<Button>(browser).Where(button => button.Name.ToString().StartsWith("XmbGame", StringComparison.Ordinal)))
                    if (button.HasMeta("index"))
                        button.SetMeta("index", -1);
        });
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

    /// <summary>A window too short for the hint bar under the XMB at the current text size.</summary>
    private bool XmbCompact() => GetViewport().GetVisibleRect().Size.Y < 500 * Math.Max(1f, Theme.DefaultFontSize / 16f);

    private static int Wrap(int index, int count) => (index % count + count) % count;
}
