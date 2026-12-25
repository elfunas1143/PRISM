using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R16: the sound of the launcher as one system. Interface sounds by interface (the Grid's handheld set, the Shelf's
/// discreet one, the XMB's PS3 one; the universal menu and the windows use the active interface's), the sound pack and
/// the volume per category (each on its own bus), the ambient music of each interface and the priority between the
/// sources. Also the start (the logo over black, without waiting for anything) and the fade to black on closing.
/// </summary>
public partial class ProfilesScreen
{
    private SoundPreferences _sound = SoundPreferences.Default;
    private long _soundProfile = -1;
    private AmbientMusic? _ambient;
    private SoftSounds? _shelfSounds;
    private SoftSounds? _universalSounds;
    private readonly NotificationQueue _notifications = new();
    private bool _suppressedNotifications;

    private void InitializeAudio()
    {
        foreach (string bus in new[] { SoundPacks.Bus, AmbientMusic.Bus })
            if (AudioServer.GetBusIndex(bus) < 0)
            {
                AudioServer.AddBus();
                int index = AudioServer.BusCount - 1;
                AudioServer.SetBusName(index, bus);
                AudioServer.SetBusSend(index, "Master");
            }
        _ambient = new AmbientMusic();
        AddChild(_ambient);
        _shelfSounds = new SoftSounds("shelf");
        AddChild(_shelfSounds);
        _universalSounds = new SoftSounds("universal");
        AddChild(_universalSounds);
        _inputSound.Bus = SoundPacks.Bus;
    }

    /// <summary>Reads a profile's sound settings and applies them: the bus volumes, the pack and the game music volume.</summary>
    private void LoadSoundPreferences(long profileId)
    {
        _soundProfile = profileId;
        _sound = profileId > 0 ? _database.GetSoundPreferences(profileId) : SoundPreferences.Default;
        SoundPacks.Use(_sound.Pack, Path.Combine(_dataDirectory, "sounds"));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(SoundPacks.Bus), AudioPriority.Decibels(_sound.InterfaceVolume));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(AmbientMusic.Bus), AudioPriority.Decibels(_sound.AmbientVolume));
    }

    private void SaveSoundPreferences(long profileId, Func<SoundPreferences, SoundPreferences> change)
    {
        _database.SaveSoundPreferences(profileId, change(_database.GetSoundPreferences(profileId)));
        LoadSoundPreferences(profileId);
    }

    /// <summary>
    /// Every frame: one source at a time (<see cref="AudioPriority"/>). A game silences the launcher and drops the
    /// notifications; the ambient music sounds over an interface only while no music or trailer plays.
    /// </summary>
    private void UpdateAudio()
    {
        if (_ambient is null || _database is null)
            return;
        long profile = _interface?.Profile.Id ?? _soundProfile;
        if (profile != _soundProfile)
            LoadSoundPreferences(profile);
        bool game = _gameRunning || _awaitingReturn;
        if (game != _suppressedNotifications)
        {
            _suppressedNotifications = game;
            _notifications.Suppressed = game;
            if (game)
                ClearToasts();
        }
        var front = FrontInterface();
        var plan = AudioPriority.Resolve(new AudioState(game, _video.Playing, _music.Playing, _sound.Ambient, front is not null));
        // The panel and the Wii menu bring their own, the originals' (PanelSounds, WiiSounds).
        _ambient.Target(plan.Ambient && !IntroSounding && front!.Type is not (LauncherInterface.Panel or LauncherInterface.Wii or LauncherInterface.Spiral) && !front.Type.IsConsole() ? front!.Type : null, _display.ReduceMotion);
        _music.CategoryGainDb = _music.Album?.Kind == MusicKind.Game ? AudioPriority.Decibels(_sound.GameMusicVolume) : 0;
    }

    /// <summary>
    /// The sound of a navigation input. Over the Grid and the XMB their own code plays it; over the Shelf, its discreet
    /// set; in the universal menu and the windows, the set of the active interface; with no interface, the neutral one.
    /// </summary>
    private void RouteInterfaceSound(InputEvent input)
    {
        if (!_controls.Sounds || input is InputEventMouseMotion)
            return;
        InterfaceCue? cue = input.IsActionPressed("ui_accept") ? InterfaceCue.Confirm : input.IsActionPressed("ui_cancel") ? InterfaceCue.Back
            : input.IsActionPressed("ui_up", true) || input.IsActionPressed("ui_down", true) || input.IsActionPressed("ui_left", true)
                || input.IsActionPressed("ui_right", true) ? InterfaceCue.Move : null;
        if (cue is not { } played)
            return;
        bool overlay = _windowLayer.Count > 0 || _menu is not null;
        if (FrontInterface() is { } front && !overlay)
        {
            if (front.Type == LauncherInterface.Shelf && _tutorial is null)
                _shelfSounds?.Play(played);
            return;
        }
        if (!overlay && _interface is null && played == InterfaceCue.Move)
            return;
        PlayInterfaceCue(played);
    }

    /// <summary>A sound of the active interface's set (the universal menu and the windows sound like their interface).</summary>
    private void PlayInterfaceCue(InterfaceCue cue)
    {
        if (!_controls.Sounds)
            return;
        switch (_interface?.Type)
        {
            case LauncherInterface.Grid when _gridSounds is { } grid && IsInstanceValid(grid):
                grid.Play(cue switch { InterfaceCue.Move => GridSounds.Cue.Move, InterfaceCue.Confirm => GridSounds.Cue.Confirm,
                    InterfaceCue.Back => GridSounds.Cue.Back, _ => GridSounds.Cue.Edge });
                break;
            case LauncherInterface.Xmb when _xmbSounds is { } xmb && IsInstanceValid(xmb) && xmb.IsInsideTree():
                xmb.Play(cue switch { InterfaceCue.Move => XmbSoundCue.Cursor, InterfaceCue.Confirm => XmbSoundCue.Confirm,
                    InterfaceCue.Back => XmbSoundCue.Back, _ => XmbSoundCue.Error });
                break;
            case LauncherInterface.Panel when _panel?.Sounds is { } sounds && IsInstanceValid(sounds):
                sounds.Play(cue switch { InterfaceCue.Move => PanelCue.Move, InterfaceCue.Confirm => PanelCue.Confirm, InterfaceCue.Back => PanelCue.Back, _ => PanelCue.Error });
                break;
            case LauncherInterface.Wii when _wii?.Sounds is { } wii && IsInstanceValid(wii):
                wii.Play(cue switch { InterfaceCue.Move => WiiCue.Hover, InterfaceCue.Confirm => WiiCue.Select, InterfaceCue.Back => WiiCue.Back, _ => WiiCue.Error });
                break;
            case LauncherInterface.Spiral when _spiral?.Sounds is { } spiral && IsInstanceValid(spiral):
                spiral.Play(cue switch { InterfaceCue.Move => WiiCue.Hover, InterfaceCue.Confirm => WiiCue.Select, InterfaceCue.Back => WiiCue.Back, _ => WiiCue.Alert });
                break;
            case { } console when console.IsConsole() && _consoleDeck?.Sounds is { } sound && IsInstanceValid(sound):
                sound.Play(cue switch { InterfaceCue.Move => WiiCue.Hover, InterfaceCue.Confirm => WiiCue.Select, InterfaceCue.Back => WiiCue.Back, _ => WiiCue.Alert });
                break;
            case LauncherInterface.Shelf:
                _shelfSounds?.Play(cue);
                break;
            default:
                _universalSounds?.Play(cue);
                break;
        }
    }

    // --- Start and close ---------------------------------------------------------------------------------------

    private CanvasLayer? _bootLayer;
    /// <summary>When the start screen was built, in milliseconds after the logo appeared (measured, never waited for).</summary>
    public ulong BootReadyMs { get; private set; }
    private ulong _bootStarted;

    /// <summary>
    /// The start screen of PRISM: the emblem (the infinite prism), the name and the slogan over the brand's deep violet.
    /// The emblem fades in growing slightly, the name and the slogan follow, it stays about a second and the launcher
    /// appears from it. Nothing waits for it: the start screen is built under it at the same time.
    /// </summary>
    private void ShowBootLogo()
    {
        _bootStarted = Time.GetTicksMsec();
        var layer = _bootLayer = new CanvasLayer { Name = "BootLogo", Layer = 120 };
        AddChild(layer);
        var black = new ColorRect { Name = "BootBlack", Color = PrismBrand.Background, MouseFilter = Control.MouseFilterEnum.Ignore };
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(black);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        black.AddChild(center);
        var column = new VBoxContainer { Name = "BootMark", MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 0);
        center.AddChild(column);
        // Sizes follow the window height, like the reference: the emblem about a third of it, the name below.
        float height = Math.Max(360f, GetViewport().GetVisibleRect().Size.Y);
        var emblem = new TextureRect
        {
            Name = "BootEmblem", Texture = PrismBrand.Emblem, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(height * 0.36f, height * 0.36f)
        };
        column.AddChild(emblem);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, height * 0.035f), MouseFilter = Control.MouseFilterEnum.Ignore });
        var name = PrismBrand.Wordmark("BootName", "PRISM", (int)(height * 0.135f), PrismBrand.Name, 0.32f, bold: true);
        column.AddChild(name);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, height * 0.045f), MouseFilter = Control.MouseFilterEnum.Ignore });
        var slogan = PrismBrand.Wordmark("BootSlogan", T("UNA COLECCIÓN. MUCHOS MUNDOS.", "ONE COLLECTION. MANY WORLDS."),
            (int)(height * 0.03f), PrismBrand.Slogan, 0.3f, bold: false);
        column.AddChild(slogan);

        bool reduce = _display.ReduceMotion;
        var motion = black.CreateTween();
        if (!reduce)
        {
            foreach (var part in new Control[] { emblem, name, slogan })
                part.Modulate = new Color(1, 1, 1, 0);
            emblem.PivotOffset = emblem.CustomMinimumSize / 2;
            emblem.Scale = new Vector2(0.92f, 0.92f);
            motion.SetParallel();
            motion.TweenProperty(emblem, "modulate:a", 1f, UniversalMotion.BootIn).SetTrans(Tween.TransitionType.Sine);
            motion.TweenProperty(emblem, "scale", Vector2.One, UniversalMotion.BootIn + 0.25).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            motion.TweenProperty(name, "modulate:a", 1f, UniversalMotion.BootIn).SetDelay(0.12);
            motion.TweenProperty(slogan, "modulate:a", 1f, UniversalMotion.BootIn).SetDelay(0.24);
            motion.SetParallel(false);
        }
        // A picture of the start screen for the documentation: --capture-boot=<file.png> saves it once it is drawn and quits.
        if (OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith("--capture-boot=", StringComparison.Ordinal)) is { } capture)
        {
            motion.Kill();
            foreach (var part in new Control[] { emblem, name, slogan })
                part.Modulate = Colors.White;
            emblem.Scale = Vector2.One;
            // A file name ending in -en.png shows the English slogan, for the English documentation.
            if (capture.EndsWith("-en.png", StringComparison.OrdinalIgnoreCase))
                slogan.GetChild<Label>(0).Text = "ONE COLLECTION. MANY WORLDS.";
            GetTree().CreateTimer(1.0).Timeout += () =>
            {
                GetViewport().GetTexture().GetImage().SavePng(capture["--capture-boot=".Length..]);
                GetTree().Quit();
            };
            return;
        }
        motion.TweenInterval(UniversalMotion.BootHold);
        if (!reduce)
            motion.TweenProperty(black, "modulate:a", 0f, UniversalMotion.BootOut);
        motion.TweenCallback(Callable.From(() =>
        {
            layer.QueueFree();
            if (_bootLayer == layer)
                _bootLayer = null;
        }));
    }

    /// <summary>Notes the moment the start screen is ready (for the start measurement of the regression).</summary>
    private void MarkBootReady() => BootReadyMs = _bootStarted == 0 ? 0 : Time.GetTicksMsec() - _bootStarted;

    /// <summary>Closes the launcher after a short fade to black (none with reduced motion).</summary>
    private void QuitWithFade()
    {
        double seconds = UniversalMotion.Scaled(UniversalMotion.ExitFade, _display.ReduceMotion);
        if (seconds <= 0 || !IsInsideTree())
        {
            GetTree().Quit();
            return;
        }
        var layer = new CanvasLayer { Name = "ExitFade", Layer = 121 };
        AddChild(layer);
        var black = new ColorRect { Color = Colors.Black, Modulate = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Stop };
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(black);
        var motion = black.CreateTween();
        motion.TweenProperty(black, "modulate:a", 1f, seconds);
        motion.TweenCallback(Callable.From(() => GetTree().Quit()));
    }

    /// <summary>
    /// A cross-fade between the games and the music: the picture of the screen being left fades out over the new one.
    /// </summary>
    private void CrossFade()
    {
        double seconds = UniversalMotion.Scaled(UniversalMotion.CrossFade, _display.ReduceMotion);
        if (seconds <= 0 || DisplayServer.GetName() == "headless" || GetViewport().GetTexture()?.GetImage() is not { } image || image.IsEmpty())
            return;
        var layer = new CanvasLayer { Name = "CrossFade", Layer = 110 };
        AddChild(layer);
        var picture = new TextureRect
        {
            Texture = ImageTexture.CreateFromImage(image), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        picture.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(picture);
        var motion = picture.CreateTween();
        motion.TweenProperty(picture, "modulate:a", 0f, seconds).SetTrans(Tween.TransitionType.Sine);
        motion.TweenCallback(Callable.From(layer.QueueFree));
    }
}
