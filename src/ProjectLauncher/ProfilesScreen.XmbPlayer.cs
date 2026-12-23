using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The XMB's music player (canvas approved 2026-12-23): the cover with its reflection, the song, its progress and the
/// round controls over the visualizer; after a while only a small cover and a thin line stay (ambient mode). The queue
/// opens at the right and the eight visualizers are chosen from live previews.
/// </summary>
public partial class ProfilesScreen
{
    private sealed class XmbMusicView
    {
        private enum Mode { Player, Ambient, Queue, Chooser }

        private readonly ProfilesScreen _owner;
        private readonly ShaderMaterial _visualizer;
        private readonly Func<MusicVisualizer> _current;
        private readonly Action<MusicVisualizer> _choose;
        private readonly Func<bool, bool> _automatic;
        private readonly Action _changed;
        private readonly XmbSounds? _sounds;
        private readonly float[] _levels;
        private Mode _mode;
        private double _idle;
        private Vector2 _built;
        private string _signature = "";
        private long _coverAlbum;
        private Texture2D? _cover;
        private int _picked, _firstRow, _chosen;
        private Action _refresh = () => { };
        private readonly List<ShaderMaterial> _previews = [];

        public Control Root { get; } = new() { Name = "XmbMusicPlayer", Visible = false, MouseFilter = MouseFilterEnum.Ignore };

        public XmbMusicView(ProfilesScreen owner, Control surface, ShaderMaterial visualizer, float[] levels, Func<MusicVisualizer> current, Action<MusicVisualizer> choose,
            Func<bool, bool> automatic, XmbSounds? sounds, Action changed)
        {
            (_owner, _visualizer, _levels, _current, _choose, _automatic, _sounds, _changed) = (owner, visualizer, levels, current, choose, automatic, sounds, changed);
            Root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            surface.AddChild(Root);
        }

        public bool Shown => Root.Visible;
        private LauncherMusic Music => _owner._music;

        public void Show(bool shown)
        {
            Root.Visible = shown;
            Set(Mode.Player);
        }

        private void Set(Mode mode)
        {
            (_mode, _idle, _built) = (mode, 0, Vector2.Zero);
            Update();
            _changed();
        }

        /// <summary>Time without input: the player leaves only the small cover and the line.</summary>
        public void Tick(double delta)
        {
            if (!Shown)
                return;
            if (_mode == Mode.Player && Music.Playing && _owner._windowLayer.Count == 0 && (_idle += delta) >= VisualizerIdleSeconds)
                Set(Mode.Ambient);
            if (Root.Size != _built)
                Update();
            foreach (var preview in _previews)
                preview.SetShaderParameter("bands", _levels);
        }

        public List<ControlHint> Hints() => _mode switch
        {
            Mode.Ambient => [],
            Mode.Queue => [_owner.XmbHint('A', _owner.T("Saltar a esta", "Jump to this")), _owner.XmbHint('Y', _owner.T("Quitar", "Remove")), _owner.XmbHint('X', _owner.T("Cerrar cola", "Close queue"), Queue)],
            Mode.Chooser => [_owner.XmbHint('A', _owner.T("Elegir", "Choose")), _owner.XmbHint('B', _owner.T("Volver", "Back"), () => Back())],
            _ => [_owner.XmbHint('A', Music.Playing ? _owner.T("Pausa", "Pause") : _owner.T("Reproducir", "Play"), Music.Toggle),
                _owner.XmbHint('L', _owner.T("Visualizador", "Visualizer"), () => Turn(-1)), _owner.XmbHint('Y', "Panel", Panel),
                _owner.XmbHint('X', _owner.T("Cola", "Queue"), Queue), _owner.XmbHint('B', _owner.T("Volver", "Back"), () => _owner._back?.Invoke())]
        };

        /// <summary>Back closes the queue or the visualizers first; false when the player itself closes.</summary>
        public bool Back()
        {
            if (_mode == Mode.Player)
                return false;
            Set(Mode.Player);
            return true;
        }

        /// <summary>X: the queue, or closing it.</summary>
        public void Queue()
        {
            _sounds?.Play(_mode == Mode.Queue ? XmbSoundCue.Back : XmbSoundCue.Options);
            (_picked, _firstRow) = (Math.Min(1, Music.Queue.Upcoming.Count - 1), 0);
            Set(_mode == Mode.Queue ? Mode.Player : Mode.Queue);
        }

        /// <summary>Y: the visualizers; in the queue it takes the chosen song out.</summary>
        public void Panel()
        {
            if (_mode == Mode.Queue)
            {
                if (_picked < 1 || _picked >= Music.Queue.Upcoming.Count)
                    return;
                _sounds?.Play(XmbSoundCue.Confirm);
                Music.RemoveAhead(_picked);
                _picked = Math.Min(_picked, Music.Queue.Upcoming.Count - 1);
                _built = Vector2.Zero;
                Update();
                return;
            }
            _sounds?.Play(_mode == Mode.Chooser ? XmbSoundCue.Back : XmbSoundCue.Options);
            _chosen = Array.IndexOf(Order, _current());
            Set(_mode == Mode.Chooser ? Mode.Player : Mode.Chooser);
        }

        // The order of the canvas; the stored values keep theirs.
        private static readonly MusicVisualizer[] Order = [MusicVisualizer.Waves, MusicVisualizer.Spectrum, MusicVisualizer.Tunnel, MusicVisualizer.Particles,
            MusicVisualizer.Geometry, MusicVisualizer.Swirl, MusicVisualizer.Magnetosphere, MusicVisualizer.Space];

        private static int Modes => Order.Length;

        private void Turn(int step)
        {
            _choose(Order[Wrap(Array.IndexOf(Order, _current()) + step, Modes)]);
            _built = Vector2.Zero;
            Update();
        }

        /// <summary>The player's keys; true when the press was for it, <paramref name="leave"/> when the menu must return.</summary>
        public bool Handle(InputEvent input, out bool leave)
        {
            leave = false;
            if (!input.IsPressed() && input is not InputEventJoypadMotion)
                return false;
            bool accept = input.IsActionPressed("ui_accept", exactMatch: true);
            int x = input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true) ? -1 : input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true) ? 1 : 0;
            int y = input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true) ? -1 : input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true) ? 1 : 0;
            int shoulder = input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder or JoyButton.RightShoulder } joy
                ? (joy.ButtonIndex == JoyButton.RightShoulder ? 1 : -1) : input is InputEventKey { Pressed: true, Keycode: Key.Q or Key.E } key ? (key.Keycode == Key.E ? 1 : -1) : 0;
            bool click = input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left };
            if (!accept && x == 0 && y == 0 && shoulder == 0 && !click)
                return false;
            _idle = 0;
            if (_mode == Mode.Ambient)
            {
                // The first press only brings the player back.
                Set(Mode.Player);
                if (shoulder != 0)
                    Turn(shoulder);
                return true;
            }
            if (shoulder != 0 && _mode != Mode.Chooser)
            {
                Turn(shoulder);
                return true;
            }
            switch (_mode)
            {
                case Mode.Queue:
                    int count = Music.Queue.Upcoming.Count;
                    if (y != 0 && count > 0)
                    {
                        _sounds?.Play(XmbSoundCue.Cursor);
                        _picked = Wrap(_picked + y, count);
                        _built = Vector2.Zero;
                        Update();
                    }
                    else if (accept)
                        Jump(_picked);
                    else if (click)
                        Back();
                    return true;
                case Mode.Chooser:
                    if (x != 0 || y != 0 || shoulder != 0)
                    {
                        _sounds?.Play(XmbSoundCue.Cursor);
                        // The switch is one more place, under the previews.
                        if (_chosen >= Modes)
                            _chosen = y < 0 ? Modes - 4 : y > 0 ? 0 : _chosen;
                        else if (y != 0)
                            _chosen = _chosen + y * 4 < 0 ? Modes : _chosen + y * 4 >= Modes ? Modes : _chosen + y * 4;
                        else
                            _chosen = Wrap(_chosen + x + shoulder, Modes);
                        _built = Vector2.Zero;
                        Update();
                    }
                    else if (accept)
                        Pick(_chosen);
                    return true;
                default:
                    if (accept)
                        Music.Toggle();
                    else if (x < 0)
                        Music.Previous();
                    else if (x > 0)
                        Music.Next();
                    else
                        leave = true;
                    return true;
            }
        }

        private void Jump(int song)
        {
            if (song < 1 || song >= Music.Queue.Upcoming.Count)
                return;
            _sounds?.Play(XmbSoundCue.Confirm);
            Music.JumpAhead(song);
            _picked = Math.Min(1, Music.Queue.Upcoming.Count - 1);
            _built = Vector2.Zero;
            Update();
        }

        private void Pick(int place)
        {
            _sounds?.Play(XmbSoundCue.Confirm);
            if (place >= Modes)
            {
                _automatic(true);
                _built = Vector2.Zero;
                Update();
                return;
            }
            _choose(Order[place]);
            Set(Mode.Player);
        }

        private Texture2D? Cover(MusicAlbum? album) => album is null ? null : _owner.LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];

        private string Signature() => $"{_mode}:{Music.Track?.Id}:{Music.Album?.Id}:{Music.Queue.Upcoming.Count}:{Music.Queue.Tracks.Count}:{Music.Queue.Shuffle}:{_owner._language}";

        public void Update()
        {
            if (!Shown || Root.Size.X < 2 || Music.Track is null)
                return;
            if (_built != Root.Size || _signature != Signature())
                Build();
            _refresh();
        }

        private void Build()
        {
            (_built, _signature) = (Root.Size, Signature());
            foreach (Node child in Root.GetChildren())
            {
                Root.RemoveChild(child);
                child.QueueFree();
            }
            _previews.Clear();
            float scale = Math.Max(1f, _owner.Theme.DefaultFontSize / 16f), u = Math.Min(Root.Size.Y / 698f, Root.Size.X / 1240f), width = Root.Size.X, height = Root.Size.Y;
            int Font(float points) => Math.Max(10, (int)Math.Round(points * u * scale));
            Label Text(Control parent, string name, string text, float points, float x, float y, float room, float alpha = 1, bool medium = false, float line = 1.36f)
            {
                var label = XmbKit.Text(name, Font(points), medium);
                label.Text = text;
                label.Modulate = new Color(1, 1, 1, alpha);
                return XmbParts.Put(parent, label, x, y, room, Font(points) * line);
            }
            TextureRect Picture(Control parent, string name, Texture2D? texture, float x, float y, float side) => XmbParts.Put(parent, new TextureRect
            {
                Name = name, Texture = texture ?? _owner.XmbIcon(XmbIconKind.Music), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore
            }, x, y, side, side);
            var (track, album) = (Music.Track!, Music.Album);
            if (_coverAlbum != (album?.Id ?? 0) || _cover is null)
                (_coverAlbum, _cover) = (album?.Id ?? 0, Cover(album));
            if (_mode == Mode.Chooser)
                XmbParts.Put(Root, new ColorRect { Color = new Color(0.04f, 0.01f, 0.016f, 0.55f), MouseFilter = MouseFilterEnum.Ignore }, 0, 0, width, height);
            // The clock of the menu, which has stepped aside.
            var (date, time) = XmbKit.Clock(DateTime.Now, _owner._language == LauncherLanguage.Spanish);
            var clock = new Control { Name = "XmbPlayerClock", MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, _mode == Mode.Player ? 1 : 0.5f) };
            Root.AddChild(clock);
            var timeLabel = Text(clock, "Time", time, 22, 0, 34 * u, width - 46 * u);
            var dateLabel = Text(clock, "Date", date, 22, 0, 34 * u, width - 46 * u, 0.75f);
            timeLabel.HorizontalAlignment = dateLabel.HorizontalAlignment = HorizontalAlignment.Right;
            void Clock()
            {
                (date, time) = XmbKit.Clock(DateTime.Now, _owner._language == LauncherLanguage.Spanish);
                (timeLabel.Text, dateLabel.Text) = (time, date);
                dateLabel.Size = new Vector2(width - 60 * u - timeLabel.GetThemeFont("font").GetStringSize(time, fontSize: Font(22)).X, dateLabel.Size.Y);
            }
            double Share() => Music.LengthMs > 0 ? Music.PositionMs / (double)Music.LengthMs : 0;

            if (_mode == Mode.Ambient)
            {
                var small = new Control { Name = "XmbPlayerAmbient", MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.85f) };
                Root.AddChild(small);
                Picture(small, "XmbPlayerCover", _cover, 60 * u, height - 112 * u, 64 * u);
                Text(small, "XmbPlayerTitle", track.Title, 20, 140 * u, height - 80 * u - Font(20) * 1.36f, width * 0.6f, medium: true);
                Text(small, "XmbPlayerArtist", track.Artist, 14, 140 * u, height - 80 * u, width * 0.6f, 0.8f);
                var line = XmbParts.Put(Root, new XmbTimeline { Name = "XmbPlayerProgress", Thickness = 2 * u, Knob = 0, MouseFilter = MouseFilterEnum.Ignore }, 60 * u, height - 37 * u, width - 120 * u, 12 * u);
                _refresh = () => { Clock(); line.Value = Share(); };
                return;
            }
            if (_mode == Mode.Chooser)
            {
                BuildChooser();
                _refresh = Clock;
                return;
            }

            bool queue = _mode == Mode.Queue;
            float side = (queue ? 170 : 210) * u, left = 90 * u, bottom = height - 70 * u, words = left + side + 30 * u, room = width - words - (queue ? 420 : 60) * u;
            if (!queue)
                Text(Root, "XmbPlayerVisualizer", _owner.T($"Visualizador: {_owner.VisualizerName(_current())} · LB / RB para cambiar",
                    $"Visualizer: {_owner.VisualizerName(_current())} · LB / RB to change"), 14, 60 * u, 40 * u, width * 0.55f, 0.75f);
            var reflection = XmbParts.Put(Root, new Control { Name = "XmbPlayerReflection", ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }, left, bottom, side, 50 * u);
            var mirrored = Picture(reflection, "Mirror", _cover, 0, 0, side);
            mirrored.FlipV = true;
            mirrored.Material = XmbParts.Material(XmbParts.ReflectionShader);
            var cover = Picture(Root, "XmbPlayerCover", _cover, left, bottom - side, side);
            cover.Visible = reflection.Visible = _cover is not null;
            // From the controls up to the heading, as in the canvas.
            float round = 46 * u, y = bottom - 4 * u - round, x = words;
            XmbRound Control(string name, string face, string caption, Action pressed)
            {
                var button = new XmbRound(name, caption, round, u, Font(16), () => { _idle = 0; pressed(); Update(); }) { Face = face };
                Root.AddChild(button);
                button.Position = new Vector2(x, y);
                x += round + 12 * u;
                return button;
            }
            var shuffle = Control("XmbPlayerShuffle", "music-shuffle", _owner.T("Aleatorio", "Shuffle"), () => Music.SetShuffle(!Music.Queue.Shuffle));
            Control("XmbPlayerPrevious", "music-previous", _owner.T("Anterior", "Previous"), Music.Previous);
            var toggle = Control("XmbPlayerToggle", "music-pause", _owner.T("Pausa", "Pause"), Music.Toggle);
            toggle.Lit = true;
            Control("XmbPlayerNext", "music-next", _owner.T("Siguiente", "Next"), Music.Next);
            var repeat = Control("XmbPlayerRepeat", "music-repeat", _owner.T("Repetir", "Repeat"), () => Music.SetRepeat((MusicRepeat)(((int)Music.Queue.Repeat + 1) % 3)));
            var upcoming = Music.Queue.Upcoming;
            var songs = _owner._database.Music.TracksById(upcoming.Take(60));
            if (upcoming.Count > 1 && songs.TryGetValue(upcoming[1], out var after))
                Text(Root, "XmbPlayerAfter", _owner.T($"A continuación: {after.Title}", $"Up next: {after.Title}"), 13, x + 10 * u, y + (round - Font(13) * 1.36f) / 2, words + room - x - 10 * u, 0.7f);
            y -= 16 * u + Font(14) * 1.36f;
            var elapsed = Text(Root, "XmbPlayerTime", "", 14, words, y, 80 * u * scale, medium: true);
            elapsed.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            float track0 = words + Math.Max(Font(14) * 2.4f, 40 * u);
            var bar = XmbParts.Put(Root, new XmbTimeline { Name = "XmbPlayerProgress", Thickness = 4 * u, Knob = 8 * u, Seek = at => { _idle = 0; Music.Seek((long)(at * Music.LengthMs)); } },
                track0, y + Font(14) * 0.68f - 12 * u, 420 * u, 24 * u);
            var total = Text(Root, "XmbPlayerLength", "", 14, track0 + 434 * u, y, 80 * u * scale, 0.7f, medium: true);
            total.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            y -= 18 * u;
            var facts = new List<string>();
            if (album?.Title is { Length: > 0 } named)
                facts.Add(named);
            if (album?.Year is { Length: > 0 } year)
                facts.Add(year);
            if (facts.Count > 0)
                Text(Root, "XmbPlayerAlbum", string.Join(" · ", facts), 15, words, y -= Font(15) * 1.36f + 2 * u, room, 0.65f);
            if (track.Artist.Length > 0)
                Text(Root, "XmbPlayerArtist", track.Artist, 20, words, y -= Font(20) * 1.36f, room, 0.9f);
            Text(Root, "XmbPlayerTitle", track.Title, 40, words, y -= Font(40) * 1.36f - 6 * u, room, medium: true);
            int number = Music.Queue.Tracks.Count - upcoming.Count + 1;
            Text(Root, "XmbPlayerPlace", _owner.T($"Sonando · {number} de {Music.Queue.Tracks.Count}", $"Playing · {number} of {Music.Queue.Tracks.Count}").ToUpper(System.Globalization.CultureInfo.CurrentCulture),
                13, words, y - Font(13) * 1.36f, room, 0.7f);
            if (queue)
                BuildQueue();
            _refresh = () =>
            {
                Clock();
                elapsed.Text = MusicTime(Music.PositionMs);
                total.Text = MusicTime(Music.LengthMs);
                bar.Value = Share();
                toggle.Face = Music.Playing ? "music-pause" : "music-play";
                toggle.AccessibilityName = toggle.TooltipText = Music.Playing ? _owner.T("Pausa", "Pause") : _owner.T("Reproducir", "Play");
                shuffle.Modulate = new Color(1, 1, 1, Music.Queue.Shuffle ? 1 : 0.55f);
                repeat.Face = Music.Queue.Repeat == MusicRepeat.One ? "music-repeat-one" : "music-repeat";
                repeat.Modulate = new Color(1, 1, 1, Music.Queue.Repeat == MusicRepeat.Off ? 0.55f : 1);
            };
            return;

            void BuildQueue()
            {
                float band = 400 * u, at = width - band;
                var panel = XmbParts.Shade("XmbPlayerQueue", false, (0, new Color(0, 0, 0, 0.2f)), (0.18f, new Color(0, 0, 0, 0.72f)), (1, new Color(0, 0, 0, 0.72f)));
                panel.MouseFilter = MouseFilterEnum.Stop;
                XmbParts.Put(Root, panel, at, 0, band, height);
                // The clock stays over the queue.
                Root.MoveChild(clock, -1);
                Text(panel, "XmbQueueTitle", _owner.T($"Cola · {upcoming.Count} {(upcoming.Count == 1 ? "canción" : "canciones")}", $"Queue · {upcoming.Count} {(upcoming.Count == 1 ? "song" : "songs")}")
                    .ToUpper(System.Globalization.CultureInfo.CurrentCulture), 13, 60 * u, 100 * u, band - 94 * u, 0.7f);
                float row = Math.Max(56 * u, (Font(16) + Font(12)) * 1.36f + 16 * u), step = row + 6 * u, top = 134 * u;
                int fit = Math.Max(1, (int)((height - top - 60 * u) / step));
                _picked = Math.Clamp(_picked, 0, Math.Max(0, upcoming.Count - 1));
                _firstRow = Math.Clamp(_firstRow, Math.Max(0, _picked - fit + 1), _picked);
                var albums = new Dictionary<long, MusicAlbum>();
                foreach (var item in _owner._database.Music.Albums())
                    albums[item.Id] = item;
                var shown = _owner._database.Music.TracksById(upcoming.Skip(_firstRow).Take(fit));
                for (int index = _firstRow; index < Math.Min(upcoming.Count, _firstRow + fit); index++)
                {
                    if (!shown.TryGetValue(upcoming[index], out var song))
                        continue;
                    int place = index;
                    bool here = index == _picked;
                    var line = new Button { Name = $"XmbQueue{index}", FocusMode = FocusModeEnum.None, AccessibilityName = song.Title };
                    foreach (string state in new[] { "normal", "hover", "pressed" })
                    {
                        var box = XmbParts.Box(new Color(1, 1, 1, here ? 0.16f : state == "normal" ? 0 : 0.08f), 10 * u);
                        if (here)
                            (box.BorderColor, box.BorderWidthLeft) = (Colors.White, (int)Math.Ceiling(3 * u));
                        line.AddThemeStyleboxOverride(state, box);
                    }
                    line.Pressed += () => { _idle = 0; Jump(place); };
                    line.Modulate = new Color(1, 1, 1, index == 0 && !here ? 0.55f : 1);
                    XmbParts.Put(panel, line, 60 * u, top + (index - _firstRow) * step, band - 94 * u, row);
                    Picture(line, "Cover", Cover(albums.GetValueOrDefault(song.AlbumId)), 10 * u, (row - 40 * u) / 2, 40 * u);
                    float start = (row - (Font(16) + Font(12)) * 1.36f) / 2;
                    Text(line, "Title", song.Title, 16, 64 * u, start, band - 168 * u, medium: here);
                    Text(line, "Note", index == 0 ? _owner.T("Sonando", "Playing") : song.Artist.Length > 0 ? song.Artist : albums.GetValueOrDefault(song.AlbumId)?.Title ?? "", 12,
                        64 * u, start + Font(16) * 1.36f, band - 168 * u, 0.7f);
                }
            }

            void BuildChooser()
            {
                Text(Root, "XmbChooserTitle", _owner.T("Visualizador", "Visualizer"), 28, 90 * u, 66 * u, width * 0.5f, medium: true);
                Text(Root, "XmbChooserNote", _owner.T("LB / RB cambian sin abrir esta pantalla", "LB / RB change it without opening this screen"), 14, 90 * u, 68 * u + Font(28) * 1.36f, width * 0.6f, 0.75f);
                float span = width - 180 * u, cell = (span - 78 * u) / 4, tall = 138 * u;
                for (int place = 0; place < Modes; place++)
                {
                    int index = place;
                    var mode = Order[index];
                    bool here = index == _chosen;
                    float cx = 90 * u + index % 4 * (cell + 26 * u), cy = 170 * u + index / 4 * (tall + 8 * u + Font(15) * 1.36f + 22 * u);
                    var frame = new Panel { Name = $"XmbVisualizerFrame{index}", MouseFilter = MouseFilterEnum.Ignore };
                    var border = XmbParts.Box(Colors.Transparent, 14 * u);
                    border.DrawCenter = false;
                    border.BorderColor = here ? Colors.White : new Color(1, 1, 1, 0.18f);
                    int thick = here ? (int)Math.Ceiling(3 * u) : 1;
                    border.SetBorderWidthAll(thick);
                    if (here)
                        (border.ShadowColor, border.ShadowSize) = (new Color(1, 1, 1, 0.3f), (int)(16 * u));
                    frame.AddThemeStyleboxOverride("panel", border);
                    XmbParts.Put(Root, frame, cx - thick, cy - thick, cell + thick * 2, tall + thick * 2);
                    var clip = new Panel { Name = $"XmbVisualizerPreview{index}", ClipChildren = CanvasItem.ClipChildrenMode.Only, MouseFilter = MouseFilterEnum.Stop };
                    clip.AddThemeStyleboxOverride("panel", XmbParts.Box(Colors.White, 12 * u));
                    XmbParts.Put(Root, clip, cx, cy, cell, tall);
                    clip.GuiInput += input =>
                    {
                        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                        {
                            clip.AcceptEvent();
                            Pick(index);
                        }
                    };
                    var material = (ShaderMaterial)_visualizer.Duplicate();
                    material.SetShaderParameter("mode", (int)mode);
                    material.SetShaderParameter("aspect", cell / tall);
                    material.SetShaderParameter("bands", _levels);
                    _previews.Add(material);
                    XmbParts.Put(clip, new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore }, 0, 0, cell, tall);
                    if (mode == _current())
                    {
                        var badge = XmbKit.Text("XmbVisualizerCurrent", Font(11), medium: true);
                        badge.Text = _owner.T("Actual", "Current");
                        badge.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
                        badge.AddThemeStyleboxOverride("normal", XmbParts.Box(Colors.White, 10 * u, 8 * u, 2 * u));
                        badge.AddThemeColorOverride("font_color", new Color("3a0c12"));
                        badge.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
                        Root.AddChild(badge);
                        badge.Size = badge.GetCombinedMinimumSize();
                        badge.Position = new Vector2(cx + cell - badge.Size.X - 8 * u, cy + 8 * u);
                    }
                    Text(Root, $"XmbVisualizerName{index}", _owner.VisualizerName(mode), 15, cx, cy + tall + 8 * u, cell, medium: here);
                }
                bool chosen = _chosen >= Modes;
                var line = new Button { Name = "XmbVisualizerAutomatic", FocusMode = FocusModeEnum.None, AccessibilityName = _owner.T("Cambiar automáticamente en cada canción", "Change by itself at every song") };
                foreach (string state in new[] { "normal", "hover", "pressed" })
                    line.AddThemeStyleboxOverride(state, XmbParts.Box(new Color(1, 1, 1, chosen ? 0.2f : state == "normal" ? 0 : 0.1f), 18 * u));
                line.Pressed += () => { _chosen = Modes; Pick(Modes); };
                float rowTall = Math.Max(36 * u, Font(15) * 1.8f);
                XmbParts.Put(Root, line, 78 * u, height - 80 * u - rowTall / 2, 84 * u + Font(15) * 24, rowTall);
                XmbParts.Put(line, new XmbSwitch { On = _automatic(false), MouseFilter = MouseFilterEnum.Ignore }, 12 * u, rowTall / 2 - 10 * u, 38 * u, 20 * u);
                Text(line, "Title", line.AccessibilityName, 15, 64 * u, (rowTall - Font(15) * 1.36f) / 2, Font(15) * 24);
            }
        }
    }
}
