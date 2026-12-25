using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The start of each console, on arriving at its interface (instrucción del usuario, 2026-12-25): over everything, with its
/// original sound, until it uncovers the interface. Any button leaves it. Coming back from a window does not repeat it.
/// </summary>
public partial class ProfilesScreen
{
    private IntroLayer? _intro;
    /// <summary>The profile was just chosen: its interface starts even if it is the one already seen.</summary>
    private bool _introDue;
    /// <summary>The regression asks for them in their own check, and the pictures take them one by one.</summary>
    private bool _introsAllowed = !OS.GetCmdlineUserArgs().Any(argument => argument is "--controller-smoke" or "--benchmark" or "--startup-smoke" || argument.Contains("gallery", StringComparison.Ordinal));

    /// <summary>The music of an interface waits for its start to be over.</summary>
    private bool IntroSounding => _intro is { } intro && IsInstanceValid(intro);

    internal static string IntroFolder(LauncherInterface type)
    {
        string name = "personal-" + type.ToString().ToLowerInvariant();
        return OS.HasFeature("editor") ? Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "build", name))
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, name);
    }

    private static AudioStream? IntroSound(LauncherInterface type)
    {
        string file = Path.Combine(IntroFolder(type), "boot.wav");
        try
        {
            return File.Exists(file) && new FileInfo(file).Length <= 32 * 1024 * 1024 ? AudioStreamWav.LoadFromBuffer(File.ReadAllBytes(file)) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.Print($"Start sound unavailable: {error.GetType().Name}");
            return null;
        }
    }

    private void ArriveAt(InterfaceContext context)
    {
        bool arriving = _introDue || _lastInterfaceType != context.Type;
        _introDue = false;
        if (!arriving)
            return;
        EndIntro();
        if (_introsAllowed && context.Profile.Settings.Intros && !_display.ReduceMotion && _tutorialRequest is null && !_gameRunning && !_awaitingReturn
            && ConsoleIntro.Of(context.Type, _language == LauncherLanguage.Spanish) is { } start)
            ShowIntro(context.Type, start, IntroSpeaks(context));
    }

    /// <summary>It is silent over the user's music or a video, and when that interface has its sounds off.</summary>
    private bool IntroSpeaks(InterfaceContext context)
    {
        long id = context.Profile.Id;
        return !_music.Playing && !_video.Active && context.Type switch
        {
            LauncherInterface.Xmb => _database.Xmb.GetPreferences(id).Sounds, LauncherInterface.Panel => _database.Panel.GetPreferences(id).Sounds,
            LauncherInterface.Wii => _database.Wii.GetPreferences(id).Sounds, LauncherInterface.Spiral => _database.Spiral.GetPreferences(id).Sounds,
            _ => _database.Consoles.GetPreferences(id, context.Type).Sounds
        };
    }

    private IntroLayer ShowIntro(LauncherInterface type, ConsoleIntro intro, bool sound)
    {
        var layer = _intro = new IntroLayer(intro, sound ? IntroSound(type) : null, () => _bootLayer is not null) { Name = "ConsoleIntro", Layer = 110 };
        AddChild(layer);
        return layer;
    }

    private void EndIntro()
    {
        if (_intro is { } intro && IsInstanceValid(intro))
            intro.QueueFree();
        _intro = null;
    }

    /// <summary>While it covers the screen nothing goes through it, and any button or click leaves it.</summary>
    private bool IntroInput(InputEvent input)
    {
        if (_intro is not { } intro || !IsInstanceValid(intro) || !intro.Covering)
            return false;
        if (input is InputEventJoypadButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true })
            intro.Skip();
        return true;
    }

    internal sealed partial class IntroLayer(ConsoleIntro intro, AudioStream? sound, Func<bool> waits) : CanvasLayer
    {
        private readonly Control _all = new() { Name = "IntroPicture", MouseFilter = Control.MouseFilterEnum.Stop, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        private readonly AudioStreamPlayer _player = new() { Name = "IntroSound" };
        private int _frames;
        private float _left, _shown = 1, _fade = intro.Leaving;
        public float Time { get; private set; }
        /// <summary>The pictures stop it at a moment.</summary>
        public bool Held { get; set; }
        /// <summary>It is over the interface and takes the controller: not once it starts to uncover it.</summary>
        public bool Covering => _left == 0 && !IsQueuedForDeletion();
        public bool Sounding => _player.Playing;

        public override void _Ready()
        {
            AddChild(_all);
            _all.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            foreach (var (paint, light) in new (Action<IntroPen, float>, bool)[] { (intro.Paint, false), (intro.Light, true), (intro.Front, false) })
            {
                var sheet = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, UseParentMaterial = false };
                if (light)
                    sheet.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
                var pen = new IntroPen(sheet);
                sheet.Draw += () =>
                {
                    pen.Begin();
                    paint(pen, Time);
                };
                _all.AddChild(sheet);
                sheet.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            }
            _player.Bus = SoundPacks.Bus;
            _player.VolumeDb = intro.Volume;
            _player.Stream = sound;
            AddChild(_player);
        }

        public void Show(float time)
        {
            (Held, Time) = (true, time);
            Redraw();
        }

        public void Skip()
        {
            if (intro.Press(Time) is { } next)
            {
                Time = next;
                if (_player.Playing)
                    _player.Seek(next);
                return;
            }
            Leave(0.28f);
            _shown = 0;
        }

        private void Leave(float seconds)
        {
            if (_left > 0)
                return;
            (_left, _fade) = (0.0001f, seconds);
            _all.MouseFilter = Control.MouseFilterEnum.Ignore;
        }

        private void Redraw()
        {
            foreach (var sheet in _all.GetChildren())
                ((Control)sheet).QueueRedraw();
        }

        public override void _Process(double delta)
        {
            // The interface is still being built under it in the first frames, and PRISM's own logo goes before.
            if (Held || waits() || ++_frames < 4)
                return;
            float step = Math.Min(0.05f, (float)delta);
            if (_frames == 4)
            {
                if (_player.Stream is not null)
                    _player.Play();
            }
            else
                Time += step;
            if (_player.Playing)
            {
                float heard = _player.GetPlaybackPosition() + (float)AudioServer.GetTimeSinceLastMix();
                if (heard > 0.05f && Math.Abs(heard - Time) > 0.08f)
                    Time = heard;
            }
            if (Time >= intro.Length)
                Leave(intro.Leaving);
            if (_left > 0)
            {
                _left += step;
                _all.Modulate = new Color(1, 1, 1, 1 - Math.Clamp(_left / _fade, 0, 1));
                _all.Visible = _left < _fade;
                // Left with a button the sound goes with it; otherwise its tail is heard to the end over the interface.
                if (_shown == 0)
                    _player.VolumeDb = Mathf.MoveToward(_player.VolumeDb, -60, step * 160);
                if (_left >= _fade && (_shown == 0 || !_player.Playing))
                {
                    QueueFree();
                    return;
                }
            }
            if (_all.Visible)
                Redraw();
        }
    }
}

/// <summary>The start animations moment by moment, to compare them with recordings of the consoles («console-intro-all» or «console-intro-cube»).</summary>
public partial class ProfilesScreen
{
    private async Task IntroPictures(LauncherProfile profile, string which, string output)
    {
        Dictionary<LauncherInterface, float[]> moments = new()
        {
            [LauncherInterface.Xmb] = [1.6f, 2.2f, 3, 4, 4.7f, 5.4f, 6, 6.3f], [LauncherInterface.Panel] = [0.9f, 2.4f, 3.4f, 4.4f, 5.3f, 5.6f, 5.85f, 6.02f, 6.1f, 6.2f, 6.44f, 7.4f],
            [LauncherInterface.Wii] = [0.6f, 1.9f, 3.2f, 3.6f], [LauncherInterface.Spiral] = [0.8f, 1.5f, 1.65f, 2.1f, 2.8f, 3.4f, 4.03f, 4.6f, 5.2f, 5.5f, 5.8f, 6.5f],
            [LauncherInterface.Spectrum] = [2.2f, 2.8f, 3.2f, 3.5f, 5, 9.05f, 9.5f, 12], [LauncherInterface.Towers] = [0.5f, 1.5f, 2.6f, 3.4f, 3.9f, 4.3f, 9.04f, 9.12f, 9.2f, 10],
            [LauncherInterface.Cube] = [0.1f, 0.3f, 0.6f, 1.1f, 1.35f, 1.75f, 2.2f, 2.6f, 3.0f, 3.35f, 3.6f, 3.85f, 4.02f, 4.12f, 4.3f, 5.4f], [LauncherInterface.Plaza] = [0.3f, 1.5f],
            [LauncherInterface.Ship] = [0.5f, 1.1f, 1.8f, 2.6f, 3.1f, 3.5f, 3.8f, 4.1f, 4.25f, 4.36f, 4.7f, 6], [LauncherInterface.Bubbles] = [1.5f, 5.5f]
        };
        CloseAllWindows();
        ShowGrid(profile);
        foreach (var (type, times) in moments.Where(item => which == "all" || item.Key.ToString().Equals(which, StringComparison.OrdinalIgnoreCase)))
        {
            var layer = ShowIntro(type, ConsoleIntro.Of(type, true)!, false);
            foreach (float time in times)
            {
                layer.Show(time);
                await Frame();
                await Frame();
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(output, $"{type.ToString().ToLowerInvariant()}-{(int)(time * 100):0000}.jpg"), 0.92f);
            }
            EndIntro();
        }
    }
}
