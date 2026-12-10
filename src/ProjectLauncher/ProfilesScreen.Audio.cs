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
        _ambient.Target(plan.Ambient ? front!.Type : null, _display.ReduceMotion);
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
    /// The logo of Project Launcher over black while the launcher starts: it fades in, stays about a second and the
    /// launcher appears from black. Nothing waits for it: the start screen is built under it at the same time.
    /// </summary>
    private void ShowBootLogo()
    {
        _bootStarted = Time.GetTicksMsec();
        var layer = _bootLayer = new CanvasLayer { Name = "BootLogo", Layer = 120 };
        AddChild(layer);
        var black = new ColorRect { Name = "BootBlack", Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        black.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(black);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        black.AddChild(center);
        var column = new VBoxContainer { Name = "BootMark", MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", 18);
        center.AddChild(column);
        column.AddChild(new TextureRect
        {
            Texture = UniversalIcons.Get("controller", 96), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore
        });
        var name = new Label { Text = "Project Launcher", HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        name.AddThemeFontSizeOverride("font_size", 34);
        column.AddChild(name);
        bool reduce = _display.ReduceMotion;
        column.Modulate = new Color(1, 1, 1, reduce ? 1 : 0);
        var motion = black.CreateTween();
        if (!reduce)
            motion.TweenProperty(column, "modulate:a", 1f, UniversalMotion.BootIn);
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
