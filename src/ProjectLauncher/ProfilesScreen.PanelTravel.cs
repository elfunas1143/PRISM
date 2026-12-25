using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The ways between the screens of the panel, after the original's: out of a green sphere, across the dark and into
/// another one; or, from an album to the player, along the inside of the same sphere while its machinery turns.
/// </summary>
public partial class ProfilesScreen
{
    private enum PanelRoute { Fade, Spheres, Slide }

    private sealed class PanelTrip
    {
        private readonly PanelDeck _deck;
        private readonly PanelCanvas _old;
        private PanelRoute _route;
        private bool _forward, _looked;
        private double _part = 1, _length;
        private float _slid;

        public bool On => _part < 1;
        /// <summary>The captures stop the way at a point of it.</summary>
        public double? Hold { get; set; }

        public PanelTrip(PanelDeck deck, Control root)
        {
            _deck = deck;
            // The screen that is left is drawn on a surface of its own, behind, so each one moves as a whole.
            _old = new PanelCanvas { Name = "PanelLeaving", Contrast = deck.Canvas.Contrast, TextSize = deck.Canvas.TextSize, FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            root.AddChild(_old);
            root.MoveChild(_old, deck.Canvas.GetIndex());
            _old.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        /// <summary>The way from a screen to one it opens; back, the same one the other way round.</summary>
        public static PanelRoute Way(PanelPage from, PanelPage to) => (from, to) switch
        {
            (PanelMusic, PanelPlayer) => PanelRoute.Slide,
            (PanelMusic, PanelMusic) or (_, PanelTrailer or PanelVisualizer) => PanelRoute.Fade,
            _ => PanelRoute.Spheres
        };

        public void Start(PanelPage from, PanelPage to, PanelRoute route, bool forward)
        {
            End();
            if (route == PanelRoute.Fade || from.HidesMesh || to.HidesMesh)
            {
                _deck.Mesh.Look(to.View, instant: _deck.Still);
                return;
            }
            (_route, _forward, _looked, _part, _slid) = (route, forward, false, 0, 0);
            _length = route == PanelRoute.Slide ? 0.95 : from is PanelMain || to is PanelMain ? 1.15 : 0.9;
            _old.Tone = _deck.Canvas.Tone;
            _old.Paint = canvas =>
            {
                canvas.Wide = from.Wide;
                from.Draw(canvas);
            };
            _old.Visible = true;
            _old.QueueRedraw();
            Place(0);
        }

        public void Move(double delta, bool ready)
        {
            if (!On)
                return;
            if (Hold is { } point && ready)
            {
                Place((float)(_part = point));
                return;
            }
            // The new screen is waited for in the dark, before it is reached.
            double next = _part + Math.Min(delta, 0.05) / _length;
            _part = ready || next < 0.45 ? Math.Min(1, next) : Math.Max(_part, 0.45);
            if (On)
                Place((float)_part);
            else
                End();
        }

        private void End()
        {
            _part = 1;
            if (_route == PanelRoute.Spheres && !_looked)
                _deck.Mesh.Look(_deck.Page.View, instant: true);
            (_route, _looked) = (PanelRoute.Fade, true);
            _deck.Mesh.Spheres = null;
            _old.Visible = false;
            _old.Paint = null;
            foreach (var canvas in new[] { _deck.Canvas, _old })
            {
                (canvas.Scale, canvas.Rotation, canvas.Modulate, canvas.ClipContents) = (Vector2.One, 0, Colors.White, true);
                canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            }
        }

        private static float Smooth(float from, float to, float at) => Mathf.SmoothStep(from, to, at);

        private void Place(float part)
        {
            if (_route == PanelRoute.Slide)
                Slide(part);
            else
                Spheres(part);
        }

        /// <summary>A sphere on the way out: it shrinks and stays behind to the left; on the way in, this backwards from the right.</summary>
        private static Vector3 Ball(float part, float side, float reach)
        {
            float away = Smooth(0, 1, Math.Clamp(part / 0.68f, 0, 1));
            float radius = reach * MathF.Pow(0.13f, away) * (1 - Smooth(0.55f, 0.78f, part));
            var place = PanelKit.Frame.GetCenter() + new Vector2(-350 * side, 95 * side) * away;
            return new(place.X, place.Y, radius);
        }

        private void Spheres(float part)
        {
            var mesh = _deck.Mesh;
            float reach = mesh.Reach;
            var leaving = Ball(part, _forward ? 1 : -1, reach);
            var entering = Ball(1 - part, _forward ? -1 : 1, reach);
            mesh.Spheres = (leaving, entering);
            if (part >= 0.5f && !_looked)
            {
                _looked = true;
                mesh.Look(_deck.Page.View, instant: true);
            }
            Follow(_old, leaving, reach);
            Follow(_deck.Canvas, entering, reach);
        }

        private static void Follow(PanelCanvas canvas, Vector3 ball, float reach)
        {
            float size = Math.Max(0.001f, ball.Z / reach);
            Put(canvas, (new Vector2(ball.X, ball.Y) - PanelKit.Frame.GetCenter()) * canvas.Pixels, size, 0, Math.Clamp((size - 0.14f) / 0.3f, 0, 1));
        }

        private static void Put(PanelCanvas canvas, Vector2 offset, float size, float turn, float alpha)
        {
            canvas.ClipContents = false;
            canvas.PivotOffset = canvas.Size / 2;
            canvas.Position = offset;
            canvas.Scale = Vector2.One * size;
            canvas.Rotation = turn;
            canvas.Modulate = new Color(1, 1, 1, alpha);
        }

        /// <summary>Both screens are on the same wheel: it turns, and the one on the right comes to the front.</summary>
        private void Slide(float part)
        {
            float go = Smooth(0, 1, part), side = _forward ? 1 : -1;
            const float apart = 0.95f;
            float slid = -1.5f * side * go;
            _deck.Mesh.Turned += slid - _slid;
            _slid = slid;
            void Ride(PanelCanvas canvas, float angle)
            {
                // Its hub is below the screen, so what leaves also sinks.
                float radius = canvas.Size.X * 1.25f;
                Put(canvas, new Vector2(MathF.Sin(angle) * radius, (1 - MathF.Cos(angle)) * radius * 0.6f), 1 - 0.25f * Math.Abs(MathF.Sin(angle)), angle * 0.9f, Math.Clamp((apart - Math.Abs(angle)) / 0.35f, 0, 1));
            }
            Ride(_old, -apart * side * go);
            Ride(_deck.Canvas, apart * side * (1 - go));
        }
    }

    // ---- The visualizer --------------------------------------------------------------------------------------------

    /// <summary>The music on the whole screen, with the visualizers of the XMB in the colour of the panel.</summary>
    private sealed class PanelVisualizer(PanelDeck deck) : PanelPage(deck)
    {
        private const double Rest = 4;
        private double _idle;
        private float _shown = 1;
        private long _track = deck.Screen._music.Track?.Id ?? 0;
        private MusicPreferences _look = deck.Data.Music.GetPreferences(deck.ProfileId);

        private LauncherMusic Music => Screen._music;
        public MusicVisualizer Mode => _look.Visualizer;
        public override PanelView View => new();
        public override bool HidesMesh => true;
        public override bool HidesHints => true;
        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.Page, PanelCue.PageBack);
        public override string Spoken => Screen.VisualizerName(_look.Visualizer);
        /// <summary>Another screen returns to the player.</summary>
        public override Func<PanelDeck, PanelPage> Again() => deck => new PanelPlayer(deck);

        public override void Entered()
        {
            Deck.Wave(true);
            Deck.WaveMode(_look.Visualizer);
        }

        public override void Left() => Deck.Wave(false);

        public override void Tick(double delta)
        {
            if (!Music.Active)
            {
                Deck.Close();
                return;
            }
            Deck.Hear();
            _idle += delta;
            _shown = Mathf.MoveToward(_shown, _idle < Rest || !Music.Playing ? 1 : 0, Deck.Still ? 1 : (float)delta * 2.5f);
            if (Music.Track?.Id is { } track && track != _track)
            {
                (_track, _idle) = (track, 0);
                if (_look.AutoVisualizer)
                    Choose(1, save: false);
            }
        }

        private void Choose(int step, bool save = true)
        {
            _look = _look with { Visualizer = (MusicVisualizer)Wrap((int)_look.Visualizer + step, Enum.GetValues<MusicVisualizer>().Length) };
            Deck.WaveMode(_look.Visualizer);
            if (save)
                Deck.Data.Music.SavePreferences(Deck.ProfileId, Deck.Data.Music.GetPreferences(Deck.ProfileId) with { Visualizer = _look.Visualizer });
        }

        public override bool Woken()
        {
            _idle = 0;
            return false;
        }

        public override bool Move(int x, int y)
        {
            if (x == 0)
                return false;
            Choose(x);
            return true;
        }

        public override bool Typed(InputEvent input)
        {
            int step = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.E } => 1,
                _ => 0
            };
            if (step == 0)
                return false;
            Woken();
            Choose(step);
            Deck.Sounds?.Play(PanelCue.Move);
            return true;
        }

        public override void Accept() => Music.Toggle();

        public override void Draw(PanelCanvas canvas)
        {
            if (_shown <= 0)
                return;
            using var group = canvas.Group(alpha: _shown);
            canvas.Fill("#043a0a", 0.9f, new(-108, 590), new(-84, 566), new(470, 566), new(494, 590), new(494, 672), new(470, 696), new(-84, 696), new(-108, 672));
            canvas.Line("#8cc41e", 2, new(-108, 590), new(-84, 566), new(470, 566), new(494, 590), new(494, 672), new(470, 696), new(-84, 696), new(-108, 672), new(-108, 590));
            canvas.Title(-78, 612, Screen.VisualizerName(_look.Visualizer), 21, "#a6d83a", wide: 1.1f, max: 420);
            canvas.Text(-78, 647, Music.Track?.Title ?? "", 27, "#e6f0dc", max: 540);
            canvas.Text(-78, 678, Music.Track is { } song ? song.Artist.Length > 0 ? $"{song.Artist} · {Music.Album?.Title}" : Music.Album?.Title ?? "" : "", 21, "#8fc83a", max: 540);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side < 0 ? 420 : 458;
                canvas.Fill("#8fe03a", 1, new(x - 9 * side, 594), new(x + 9 * side, 604), new(x - 9 * side, 614));
                canvas.Zone(x - 19, 584, 38, 40, null, () => Choose(side));
            }
            Deck.Round(canvas, 700, 640);
            Deck.Button(canvas, 'B', 700, 640, 0, Deck.BackWord, 660, 648);
            Deck.Round(canvas, 870, 640);
            Deck.Button(canvas, 'A', 870, 640, 0, Music.Playing ? T("PAUSA", "PAUSE") : T("REPRODUCIR", "PLAY"), 912, 648);
        }
    }

    private sealed partial class PanelDeck
    {
        private ColorRect? _wave;
        private readonly ShaderMaterial _waveLook = new();
        /// <summary>The music now, low to high, falling slowly.</summary>
        public float[] Heard { get; } = new float[VisualizerBands];

        /// <summary>Listens to the song; with reduced motion the drawings stay still.</summary>
        public void Hear()
        {
            var heard = Still ? null : Screen._music.Spectrum(VisualizerBands);
            for (int band = 0; band < Heard.Length; band++)
                Heard[band] = heard is null ? 0.3f : Math.Max(heard[band], Heard[band] * 0.86f);
            if (_wave is not { Visible: true })
                return;
            _waveLook.SetShaderParameter("bands", Heard);
            _waveLook.SetShaderParameter("aspect", _wave.Size.Y > 0 ? _wave.Size.X / _wave.Size.Y : 1.78f);
        }

        public void WaveMode(MusicVisualizer mode) => _waveLook.SetShaderParameter("mode", (int)mode);

        public void Wave(bool shown)
        {
            if (_wave is null && shown)
            {
                using (var shader = new Shader { Code = XmbVisualizerShader })
                    _waveLook.Shader = shader;
                _wave = new ColorRect { Name = "PanelVisualizer", MouseFilter = MouseFilterEnum.Ignore, Material = _waveLook };
                Mesh.AddSibling(_wave);
                _wave.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            }
            if (_wave is null)
                return;
            _wave.Visible = shown;
            _waveLook.SetShaderParameter("motion", Still ? 0f : 1f);
            _waveLook.SetShaderParameter("tint", Canvas.Contrast ? Colors.Yellow : PanelKit.Tone(new Color("#b6f04a"), Look.Tone, false));
            _waveLook.SetShaderParameter("base_color", Canvas.Contrast ? Colors.Black : PanelKit.Tone(new Color("#0b4a10"), Look.Tone, false));
        }

        /// <summary>The body of a round button where no piece draws it.</summary>
        public void Round(PanelCanvas canvas, float x, float y)
        {
            canvas.Dot(new(x, y), 33, "#2fae30", 0.25f);
            canvas.Dot(new(x, y), 28, "#07701a");
            canvas.Ring(new(x, y), 28, 2.4f, "#8fe64a");
        }
    }
}
