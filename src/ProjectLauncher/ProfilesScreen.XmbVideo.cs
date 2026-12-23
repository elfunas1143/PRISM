using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The XMB's trailer player (canvas approved 2026-12-23): the video fills the screen, its title, timeline and round
/// controls hide after three seconds, Y opens a panel of icons whose values unfold over them, and the end offers the
/// next trailer and playing the game.
/// </summary>
public partial class ProfilesScreen
{
    private const int XmbNextVideoSeconds = 5;

    /// <summary>The nearest usual name of a picture's height: 1080p, 720p…</summary>
    private static string VideoHeightName(int width, int height)
    {
        int lines = Math.Max(height, (int)Math.Round(width * 9 / 16.0));
        return lines <= 0 ? "" : $"{new[] { 144, 240, 360, 480, 720, 1080 }.MinBy(usual => Math.Abs(usual - lines))}p";
    }

    private string VideoHeading(GameVideo video, GameEntry game) => video.Title.Contains(game.Title, StringComparison.CurrentCultureIgnoreCase)
        ? video.Title : $"{game.Title} · {video.Title}";

    private void PlayXmbVideo(LauncherProfile active, IReadOnlyList<(GameVideo Video, GameEntry Game)> queue, int start, Control surface, Action<GameEntry> play,
        Action<GameEntry> goToGame, Action closed)
    {
        var preferences = _database.GetVideoPreferences(active.Id);
        var (previousBack, previousInspect, previousOptions, previousShortcut) = (_back, _inspect, _viewOptions, _interfaceShortcut);
        int at = start, picked = 5, endPicked = 0;
        bool open = true, panel = false, ended = false, counting = false, fill = false, repeat = false, chrome = true;
        double countdown = 0;
        List<(string Text, bool Chosen, Action Choose)>? values = null;
        int valuePicked = 0;
        bool still = _display.ReduceMotion;

        var layer = new CanvasLayer { Name = "VideoPlayerLayer", Layer = 40 };
        AddChild(layer);
        var root = new Control { Name = "VideoPlayer", FocusMode = FocusModeEnum.All, MouseFilter = MouseFilterEnum.Stop, AccessibilityName = T("Reproductor de tráileres", "Trailer player") };
        layer.AddChild(root);
        var backdrop = new ColorRect { Name = "VideoBackdrop", Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(backdrop);
        var picture = new TextureRect { Name = "VideoPicture", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(picture);
        var face = new Control { Name = "VideoFace", MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(face);
        Action refresh = () => { };
        string signature = "";

        _back = Back;
        _inspect = null;
        _viewOptions = _ => TogglePanel();
        _interfaceShortcut = false;
        _video.Volume = preferences.Volume;
        _video.Changed += Changed;
        _video.Finished += Ended;
        GetViewport().SizeChanged += Layout;
        GetTree().ProcessFrame += Tick;
        root.GuiInput += OnInput;
        Layout();
        Start(at);
        root.GrabFocus();
        GD.Print("Video player opened: Xmb");
        return;

        GameVideo Video() => queue[at].Video;
        GameEntry Game() => queue[at].Game;
        bool HasNext() => at + 1 < queue.Count;

        void Start(int index)
        {
            at = Wrap(index, queue.Count);
            (ended, counting, panel, values) = (false, false, false, null);
            _lastInputMs = Time.GetTicksMsec();
            _video.Play(Video(), preferences.Height);
            Build();
        }

        void TogglePlay()
        {
            if (ended)
                Start(at);
            else
                _video.Toggle();
        }

        void TogglePanel()
        {
            if (ended)
                return;
            values = null;
            panel = !panel;
            picked = 5;
            if (panel)
                _video.Pause();
            else
                _video.Resume();
            _lastInputMs = Time.GetTicksMsec();
            Build();
        }

        void Back()
        {
            if (values is not null)
            {
                values = null;
                Build();
            }
            else
                Close();
        }

        void Ended()
        {
            if (repeat)
            {
                Start(at);
                return;
            }
            GD.Print("Video finished; the player stays.");
            (ended, panel, values, endPicked) = (true, false, null, HasNext() ? 0 : 2);
            counting = HasNext();
            countdown = XmbNextVideoSeconds;
            if (!counting)
                _music.ResumeAfterVideo();
            Build();
        }

        void OnInput(InputEvent input)
        {
            _lastInputMs = Time.GetTicksMsec();
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                root.AcceptEvent();
                if (values is not null)
                    Back();
                else if (!ended && !panel)
                    TogglePlay();
                return;
            }
            if (input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } joy)
                Skip(joy.ButtonIndex == JoyButton.RightShoulder ? 10_000 : -10_000);
            else if (input is InputEventKey { Pressed: true, Keycode: Key.Q or Key.E } key)
                Skip(key.Keycode == Key.E ? 10_000 : -10_000);
            else
            {
                bool accept = input.IsActionPressed("ui_accept", exactMatch: true);
                int x = input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true) ? -1 : input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true) ? 1 : 0;
                int y = input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true) ? -1 : input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true) ? 1 : 0;
                if (!accept && x == 0 && y == 0)
                    return;
                if (values is { } list)
                {
                    if (y != 0)
                        valuePicked = Wrap(valuePicked + y, list.Count);
                    else if (accept)
                    {
                        list[valuePicked].Choose();
                        values = null;
                    }
                    Build();
                }
                else if (ended)
                {
                    int[] places = HasNext() && counting ? [0, 1, 2] : [HasNext() ? 0 : 3, 2];
                    if (x + y != 0)
                    {
                        endPicked = places[Wrap(Array.IndexOf(places, endPicked) + x + y, places.Length)];
                        Build();
                    }
                    else if (accept)
                        ChooseEnd(endPicked);
                }
                else if (panel)
                {
                    if (x != 0)
                        picked = Wrap(picked + x, 10);
                    if (accept)
                        Use(picked);
                    if (open)
                        Build();
                }
                else if (accept)
                    TogglePlay();
                else if (x != 0)
                    Skip(x * 10_000);
            }
            root.AcceptEvent();
        }

        void Skip(long milliseconds)
        {
            if (!ended)
                _video.SeekBy(milliseconds);
        }

        void ChooseEnd(int place)
        {
            switch (place)
            {
                case 0:
                    Start(at + 1);
                    break;
                case 1:
                    (counting, endPicked) = (false, 2);
                    _music.ResumeAfterVideo();
                    Build();
                    break;
                case 3:
                    Start(at);
                    break;
                default:
                    var game = Game();
                    Close();
                    play(game);
                    break;
            }
        }

        // The ten places of the panel, in the canvas's order.
        void Use(int place)
        {
            switch (place)
            {
                case 0: Start(at - 1); break;
                case 1: Skip(-10_000); break;
                case 2: TogglePanel(); break;
                case 3: Skip(10_000); break;
                case 4: Start(at + 1); break;
                case 5:
                    Unfold([(T("Desactivados", "Off"), _video.Subtitle < 0, () => _video.Subtitle = -1),
                        .. _video.Subtitles.Select(track => (track.Name, _video.Subtitle == track.Id, (Action)(() => _video.Subtitle = track.Id)))]);
                    break;
                case 6:
                    Unfold([.. new[] { 100, 80, 70, 60, 40, 20, 0 }.Append(_video.Volume).Distinct().OrderDescending()
                        .Select(volume => ($"{volume} %", _video.Volume == volume, (Action)(() =>
                        {
                            _video.Volume = volume;
                            _database.SaveVideoPreferences(active.Id, _database.GetVideoPreferences(active.Id) with { Volume = volume });
                        })))]);
                    break;
                case 7:
                    Unfold([(T("Completa", "Whole picture"), !fill, () => Fill(false)), (T("Llenar la pantalla", "Fill the screen"), fill, () => Fill(true))]);
                    break;
                case 8:
                    Unfold([(T("Una vez", "Once"), !repeat, () => repeat = false), (T("Repetir", "Repeat"), repeat, () => repeat = true)]);
                    break;
                default:
                    var game = Game();
                    Close();
                    goToGame(game);
                    break;
            }
        }

        void Fill(bool whole)
        {
            fill = whole;
            picture.StretchMode = fill ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered;
        }

        void Unfold(List<(string, bool, Action)> list)
        {
            values = list;
            valuePicked = Math.Max(0, list.FindIndex(value => value.Item2));
        }

        void Layout()
        {
            if (!IsInstanceValid(root))
                return;
            var size = GetViewport().GetVisibleRect().Size;
            root.Size = backdrop.Size = picture.Size = face.Size = size;
            Build();
        }

        void Changed()
        {
            if (!IsInstanceValid(root) || !open)
                return;
            picture.Texture = _video.Texture;
            refresh();
        }

        void Tick()
        {
            if (!IsInstanceValid(root) || !open)
                return;
            if (counting && _windowLayer.Count == 0)
            {
                countdown -= GetProcessDeltaTime();
                if (countdown <= 0)
                {
                    Start(at + 1);
                    return;
                }
            }
            // What the video carries is known a moment after it starts; the keys change with the device in use.
            string now = $"{_video.Subtitles.Count}:{_video.Subtitle}:{_video.Chapters.Count}:{_video.Size}:{_video.Volume}:{_lastInput}:{_video.Playing}";
            if (now != signature)
                Build();
            bool show = panel || ended || !_video.Playing || Time.GetTicksMsec() - _lastInputMs <= VideoControlsHideSeconds * 1000;
            if (show != chrome)
            {
                chrome = show;
                if (still)
                    face.Modulate = new Color(1, 1, 1, show ? 1 : 0);
                else
                    face.CreateTween().TweenProperty(face, "modulate:a", show ? 1f : 0f, 0.2);
            }
            refresh();
        }

        void Build()
        {
            if (!IsInstanceValid(face) || face.Size.X < 2)
                return;
            signature = $"{_video.Subtitles.Count}:{_video.Subtitle}:{_video.Chapters.Count}:{_video.Size}:{_video.Volume}:{_lastInput}:{_video.Playing}";
            foreach (Node child in face.GetChildren())
            {
                face.RemoveChild(child);
                child.QueueFree();
            }
            float width = face.Size.X, height = face.Size.Y, scale = Math.Max(1f, Theme.DefaultFontSize / 16f), u = Math.Min(height / 698f, width / 1240f);
            int Font(float points) => Math.Max(10, (int)Math.Round(points * u * scale));
            Label Text(Control parent, string name, string text, float points, float x, float y, float room, float alpha = 1, bool medium = false,
                HorizontalAlignment align = HorizontalAlignment.Left)
            {
                var label = XmbKit.Text(name, Font(points), medium);
                (label.Text, label.Modulate, label.HorizontalAlignment) = (text, new Color(1, 1, 1, alpha), align);
                return XmbParts.Put(parent, label, x, y, room, Font(points) * 1.36f);
            }
            var (video, game) = queue[at];
            string heading = VideoHeading(video, game);
            void Hints(params ControlHint[] hints)
            {
                var row = new HBoxContainer { Name = "VideoHints", Alignment = BoxContainer.AlignmentMode.End, MouseFilter = MouseFilterEnum.Ignore };
                row.AddThemeConstantOverride("separation", (int)(20 * u));
                foreach (var hint in hints)
                    row.AddChild(XmbHintItem(hint, u, scale));
                XmbParts.Put(face, row, 56 * u, height - 20 * u - Math.Max(20 * u, Font(13) * 1.36f), width - 102 * u, Math.Max(20 * u, Font(13) * 1.36f));
            }
            Label status = null!;
            XmbTimeline? bar = null;
            XmbRound? toggle = null;
            Label? elapsed = null, left = null, count = null;
            void Bar(float bottom)
            {
                bar = XmbParts.Put(face, new XmbTimeline { Name = "VideoProgress", Thickness = 5 * u, Knob = 8 * u, Seek = value =>
                {
                    _lastInputMs = Time.GetTicksMsec();
                    if (_video.LengthMs > 0)
                        _video.Seek((long)(value * _video.LengthMs));
                } }, 90 * u, height - bottom - 14.5f * u, width - 180 * u, 24 * u);
                long length = _video.LengthMs;
                bar.Marks = length > 0 ? [.. _video.Chapters.Select(start => start / (double)length).Where(mark => mark < 1)] : [];
            }
            XmbRound Round(string name, string icon, string caption, float x, float y, float side, bool lit, Action pressed)
            {
                var button = new XmbRound(name, caption, side, u, Font(14), () =>
                {
                    _lastInputMs = Time.GetTicksMsec();
                    pressed();
                }) { Face = icon, Lit = lit };
                face.AddChild(button);
                button.Position = new Vector2(x, y);
                return button;
            }

            if (ended)
                BuildEnd();
            else if (panel)
                BuildPanel();
            else
                BuildPlaying();
            status = Text(face, "VideoStatus", "", 16, width * 0.2f, height * 0.5f - Font(16), width * 0.6f, align: HorizontalAlignment.Center);
            refresh = () =>
            {
                long length = _video.LengthMs, position = ended ? length : _video.PositionMs;
                if (bar is not null)
                {
                    bar.Value = length > 0 ? position / (double)length : 0;
                    bar.Buffered = _video.Buffered;
                }
                if (elapsed is not null)
                    elapsed.Text = MusicTime(position);
                if (left is not null)
                    left.Text = "-" + MusicTime(Math.Max(0, length - position));
                if (toggle is not null)
                    toggle.Face = _video.Playing || _video.Loading ? "music-pause" : "music-play";
                if (count is not null)
                    count.Text = counting ? T($"Siguiente en {Math.Max(1, (int)Math.Ceiling(countdown))} s", $"Next in {Math.Max(1, (int)Math.Ceiling(countdown))} s") : T("Siguiente", "Next");
                status.Text = _video.Error is { } error
                    ? error == "missing" ? T("El archivo del vídeo ya no existe.", "The video file no longer exists.") : T("No se pudo reproducir el vídeo.", "The video could not be played.")
                    : _video.Loading ? T("Cargando…", "Loading…") : "";
            };
            refresh();
            return;

            string Facts()
            {
                var (frameWidth, frameHeight) = _video.Size;
                var facts = new List<string> { VideoKindName(video.Kind) };
                if (VideoHeightName(frameWidth, frameHeight) is { Length: > 0 } lines)
                    facts.Add(lines);
                return string.Join(" · ", facts);
            }

            void BuildPlaying()
            {
                XmbParts.Put(face, XmbParts.Shade("Top", true, (0, new Color(0, 0, 0, 0.65f)), (1, new Color(0, 0, 0, 0))), 0, 0, width, 150 * u);
                Text(face, "VideoTitle", heading, 26, 56 * u, 36 * u, width * 0.62f, medium: true);
                Text(face, "VideoFacts", Facts(), 14, 56 * u, 38 * u + Font(26) * 1.36f, width * 0.6f, 0.8f);
                var (date, time) = XmbKit.Clock(DateTime.Now, _language == LauncherLanguage.Spanish);
                var hour = Text(face, "VideoClock", time, 22, 0, 34 * u, width - 46 * u, 0.9f, align: HorizontalAlignment.Right);
                Text(face, "VideoDate", date, 22, 0, 34 * u, width - 60 * u - hour.GetThemeFont("font").GetStringSize(time, fontSize: Font(22)).X, 0.68f, align: HorizontalAlignment.Right);
                XmbParts.Put(face, XmbParts.Shade("Bottom", true, (0, new Color(0, 0, 0, 0)), (1, new Color(0, 0, 0, 0.8f))), 0, height - 230 * u, width, 230 * u);
                Bar(150 * u);
                elapsed = Text(face, "VideoTime", "", 15, 90 * u, height - 116 * u - Font(15) * 1.36f, 200 * u, medium: true);
                left = Text(face, "VideoLeft", "", 15, width - 290 * u, height - 116 * u - Font(15) * 1.36f, 200 * u, 0.7f, medium: true, align: HorizontalAlignment.Right);
                float side = 46 * u, step = side + 14 * u, x = width / 2 - step * 2 - side / 2, y = height - 56 * u - side;
                var previous = Round("VideoPrevious", "music-previous", T("Anterior", "Previous"), x, y, side, false, () => Start(at - 1));
                Round("VideoBack10", "−10", T("Atrás 10 segundos", "Back 10 seconds"), x + step, y, side, false, () => Skip(-10_000));
                toggle = Round("VideoToggle", "music-pause", T("Pausa o reproducir", "Pause or play"), x + step * 2, y, side, true, TogglePlay);
                Round("VideoForward10", "+10", T("Adelante 10 segundos", "Forward 10 seconds"), x + step * 3, y, side, false, () => Skip(10_000));
                var next = Round("VideoNext", "music-next", T("Siguiente", "Next"), x + step * 4, y, side, false, () => Start(at + 1));
                previous.Modulate = next.Modulate = new Color(1, 1, 1, queue.Count > 1 ? 1 : 0.4f);
                var pills = new HBoxContainer { Name = "VideoPills", MouseFilter = MouseFilterEnum.Ignore };
                pills.AddThemeConstantOverride("separation", (int)(8 * u));
                if (_video.Subtitles.Count > 0)
                    pills.AddChild(XmbParts.Pill("CC " + (_video.Subtitles.FirstOrDefault(track => track.Id == _video.Subtitle) is { Name: { Length: > 0 } shown } ? shown : "No"), Font(12), u));
                pills.AddChild(XmbParts.Pill(T($"Volumen {_video.Volume} %", $"Volume {_video.Volume}%"), Font(12), u));
                XmbParts.Put(face, pills, 90 * u, height - 92 * u, x - 100 * u, 24 * u);
                Hints(XmbHint('A', _video.Playing || _video.Loading ? T("Pausa", "Pause") : T("Reproducir", "Play"), TogglePlay), XmbHint('L', "−10 s", () => Skip(-10_000)),
                    XmbHint('R', "+10 s", () => Skip(10_000)), XmbHint('Y', "Panel", TogglePanel), XmbHint('B', T("Salir", "Exit"), Close));
            }

            void BuildPanel()
            {
                XmbParts.Put(face, new ColorRect { Color = new Color(0, 0, 0, 0.45f), MouseFilter = MouseFilterEnum.Ignore }, 0, 0, width, height);
                Text(face, "VideoPaused", T("En pausa", "Paused"), 15, 56 * u, 38 * u, width * 0.5f, 0.75f);
                Text(face, "VideoTitle", heading, 24, 56 * u, 38 * u + Font(15) * 1.36f, width * 0.8f, medium: true);
                (string Name, string Icon, string Caption)[] places =
                [
                    ("VideoPrevious", "music-previous", T("Anterior", "Previous")), ("VideoBack10", "−10", T("Atrás", "Back")), ("VideoToggle", "music-play", T("Reproducir", "Play")),
                    ("VideoForward10", "+10", T("Adelante", "Forward")), ("VideoNext", "music-next", T("Siguiente", "Next")), ("VideoSubtitles", "CC", T("Subtítulos", "Subtitles")),
                    ("VideoVolume", "music-volume", T("Volumen", "Volume")), ("VideoSize", "fullscreen", T("Tamaño", "Size")), ("VideoRepeat", "music-repeat", T("Repetir", "Repeat")),
                    ("VideoGame", "controller", T("Ir al juego", "Go to the game"))
                ];
                float cell = 92 * u, gap = (width - 140 * u - cell * places.Length) / (places.Length - 1), caption = Font(12.5f) * 1.36f, baseline = height - 130 * u;
                for (int index = 0; index < places.Length; index++)
                {
                    int place = index;
                    bool here = index == picked;
                    float side = (here ? 58 : 46) * u, x = 70 * u + index * (cell + gap);
                    Round(places[index].Name, places[index].Icon, places[index].Caption, x + (cell - side) / 2, baseline - caption - 8 * u - side, side, here, () =>
                    {
                        picked = place;
                        Use(place);
                        if (open)
                            Build();
                    });
                    Text(face, "Caption", places[index].Caption, 12.5f, x - gap / 2, baseline - caption, cell + gap, here ? 1 : 0.7f, here, HorizontalAlignment.Center);
                }
                if (values is { } list)
                {
                    float line = Font(14) * 1.36f + 12 * u, wide = Math.Max(150 * u, list.Max(value => XmbKit.Medium.GetStringSize("✓ " + value.Text, fontSize: Font(14)).X) + 40 * u);
                    float tall = list.Count * (line + 4 * u) - 4 * u + 16 * u, centre = 70 * u + picked * (cell + gap) + cell / 2;
                    var box = new Panel { Name = "VideoValues" };
                    box.AddThemeStyleboxOverride("panel", XmbParts.Box(new Color(0.08f, 0.08f, 0.094f, 0.85f), 14 * u));
                    XmbParts.Put(face, box, Math.Clamp(centre - wide / 2, 20 * u, width - wide - 20 * u), height - 226 * u - tall, wide, tall);
                    for (int index = 0; index < list.Count; index++)
                    {
                        int place = index;
                        bool here = index == valuePicked;
                        var button = new Button { Name = $"VideoValue{index}", FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, Text = (list[index].Chosen ? "✓ " : "") + list[index].Text };
                        button.AddThemeFontOverride("font", here ? XmbKit.Medium : XmbKit.Regular);
                        button.AddThemeFontSizeOverride("font_size", Font(14));
                        button.AddThemeColorOverride("font_color", new Color(1, 1, 1, here ? 1 : 0.75f));
                        foreach (string state in new[] { "normal", "hover", "pressed" })
                            button.AddThemeStyleboxOverride(state, XmbParts.Box(new Color(1, 1, 1, here ? 0.18f : state == "normal" ? 0 : 0.1f), 9 * u, 10 * u));
                        button.Pressed += () =>
                        {
                            list[place].Choose();
                            values = null;
                            Build();
                        };
                        XmbParts.Put(box, button, 8 * u, 8 * u + index * (line + 4 * u), wide - 16 * u, line);
                    }
                }
                Bar(60 * u);
                Hints(XmbHint('A', T("Elegir", "Choose")), XmbHint('Y', T("Ocultar panel", "Hide panel"), TogglePanel), XmbHint('B', T("Salir", "Exit"), Close));
            }

            void BuildEnd()
            {
                XmbParts.Put(face, XmbParts.Shade("Dark", false, (0, new Color(0, 0, 0, 0.85f)), (1, new Color(0, 0, 0, 0.35f))), 0, 0, width, height);
                Button Choice(string name, string text, float x, float y, bool strong, Color fill, Color ink, int place)
                {
                    bool here = endPicked == place;
                    var button = new Button { Name = name, Text = text, FocusMode = FocusModeEnum.None };
                    button.AddThemeFontOverride("font", XmbKit.Medium);
                    button.AddThemeFontSizeOverride("font_size", Font(14));
                    foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color" })
                        button.AddThemeColorOverride(color, ink);
                    foreach (string state in new[] { "normal", "hover", "pressed" })
                    {
                        var box = XmbParts.Box(fill, 20 * u, 18 * u, 9 * u);
                        if (here)
                        {
                            box.BorderColor = strong ? new Color(1, 1, 1, 0.6f) : Colors.White;
                            box.SetExpandMarginAll(3 * u);
                            box.SetBorderWidthAll((int)Math.Ceiling(2 * u));
                            (box.ShadowColor, box.ShadowSize) = (new Color(1, 1, 1, 0.35f), (int)(12 * u));
                        }
                        button.AddThemeStyleboxOverride(state, box);
                    }
                    button.Pressed += () => ChooseEnd(place);
                    face.AddChild(button);
                    button.Size = button.GetCombinedMinimumSize();
                    button.Position = new Vector2(x, y);
                    return button;
                }
                var dark = new Color("1a0a10");
                float x = 80 * u, y = 146 * u;
                var (shown, owner) = HasNext() ? queue[at + 1] : queue[at];
                count = null;
                var first = Text(face, "VideoNextCaption", HasNext() ? "" : T("Terminado", "Finished"), 15, x, y, 520 * u, 0.75f);
                if (HasNext())
                    count = first;
                y += Font(15) * 1.36f + 14 * u;
                Texture2D? nextPicture = (Texture2D?)VideoThumbnail(shown.Thumbnail) ?? LoadPresentationArt(owner.Id, ResourceKind.Background);
                XmbParts.Put(face, new TextureRect { Name = "VideoNextPicture", Texture = nextPicture ?? XmbIcon(XmbIconKind.Video), MouseFilter = MouseFilterEnum.Ignore,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = nextPicture is null ? TextureRect.StretchModeEnum.KeepAspectCentered : TextureRect.StretchModeEnum.KeepAspectCovered }, x, y, 420 * u, 236 * u);
                if (shown.DurationMs > 0)
                    Duration(face, MusicTime(shown.DurationMs), Font(12), x + 415 * u, y + 231 * u, u);
                y += 252 * u;
                Text(face, "VideoTitle", VideoHeading(shown, owner), 24, x, y, 600 * u, medium: true);
                y += Font(24) * 1.36f + 14 * u;
                var again = Choice(HasNext() ? "VideoPlayNow" : "VideoToggle", HasNext() ? T("▶ Reproducir ahora", "▶ Play now") : T("↻ Ver de nuevo", "↻ Watch again"), x, y, true, Colors.White, dark, HasNext() ? 0 : 3);
                if (HasNext() && counting)
                    Choice("VideoCancel", T("Cancelar", "Cancel"), x + again.Size.X + 10 * u, y, false, new Color(1, 1, 1, 0.16f), Colors.White, 1);
                // The game of the trailer that has just ended, with its case turning.
                float centre = width - 260 * u;
                var model = new PresentationTurntable("Video");
                XmbParts.Put(face, model, centre - 170 * u, 157 * u, 340 * u, 276 * u);
                var details = _database.Metadata.GetDetails(game.Id);
                var built = BuildPhysicalModel(model.Pivot, "VideoModel", active, game, _database.PhysicalFormats.Assign(game), details);
                model.ShowModel(built.Size, still);
                Text(face, "VideoGameTitle", game.Title, 20, centre - 180 * u, 430 * u, 360 * u, medium: true, align: HorizontalAlignment.Center);
                var playing = Choice("VideoPlayGame", game.Availability == GameAvailability.NotInstalled ? T("▶ Instalar", "▶ Install") : T("▶ Jugar", "▶ Play"),
                    centre, 442 * u + Font(20) * 1.36f, true, XmbParts.Green, new Color("07210f"), 2);
                playing.Position = playing.Position with { X = centre - playing.Size.X / 2 };
                Hints(XmbHint('A', T("Aceptar", "Accept")), XmbHint('B', T("Salir", "Exit"), Close));
            }
        }

        void Close()
        {
            if (!open)
                return;
            open = false;
            _video.Changed -= Changed;
            _video.Finished -= Ended;
            GetViewport().SizeChanged -= Layout;
            GetTree().ProcessFrame -= Tick;
            double measured = _video.Local ? 0 : _video.MeasuredBitsPerSecond;
            _video.Stop();
            _music.ResumeAfterVideo();
            if (measured > 0)
                _database.SaveVideoPreferences(active.Id, _database.GetVideoPreferences(active.Id) with { MeasuredBitsPerSecond = measured });
            layer.QueueFree();
            (_back, _inspect, _viewOptions, _interfaceShortcut) = (previousBack, previousInspect, previousOptions, previousShortcut);
            GD.Print("Video player closed.");
            if (IsInstanceValid(surface) && surface.IsInsideTree())
                surface.GrabFocus();
            closed();
        }
    }

    /// <summary>The length of a video on the corner of its picture.</summary>
    private static Label Duration(Control parent, string text, int font, float right, float bottom, float unit)
    {
        var badge = XmbKit.Text("Duration", font, medium: true);
        badge.Text = text;
        badge.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        badge.AddThemeStyleboxOverride("normal", XmbParts.Box(new Color(0, 0, 0, 0.7f), 4 * unit, 6 * unit, 0));
        parent.AddChild(badge);
        badge.Size = badge.GetCombinedMinimumSize();
        badge.Position = new Vector2(right - badge.Size.X, bottom - badge.Size.Y);
        return badge;
    }
}
