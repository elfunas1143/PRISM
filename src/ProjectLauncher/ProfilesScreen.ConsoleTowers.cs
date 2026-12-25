using Godot;
using ProjectLauncher.Core;

/// <summary>«Torres», after the PlayStation 2: a black menu with a ring of lights, a browser in the mist and the city of the hours.</summary>
public partial class ProfilesScreen
{
    private sealed class TowersSkin(ConsoleDeck deck) : ConsoleSkin(deck)
    {
        protected override (string, float, float)[] Shades => [(T("Azul", "Blue"), 0, 1), (T("Violeta", "Violet"), 45, 0.9f), (T("Rojo", "Red"), 145, 1), (T("Dorado", "Gold"), -170, 1), (T("Verde", "Green"), -80, 0.9f), (T("Gris", "Grey"), 0, 0.15f)];
        public override string[] Scenes => [T("Niebla", "Mist"), T("Noche", "Night"), T("Negro", "Black")];
        public override (string, string[])? Detail => (T("Luces del menú", "Lights of the menu"), [T("Siete", "Seven"), T("Doce", "Twelve"), T("Tres", "Three")]);
        public override (Font, Font) Letters => (ConsoleFont("Jost", 400), ConsoleFont("Jost", 560));
        public override Color Ink => Colors.White;
        public override Color Soft => I("dcd8f5");
        public override Color Focus => Contrast ? Colors.Yellow : I("74d4ff");
        public Color Gold => Contrast ? Colors.Yellow : new("ffe45c");
        public override GridPalette Palette => Dark("12142e", "23264c", "343a74", "4b5290", "ffffff", "cfd0ee", "74d4ff", "0a1030");

        public override ConsolePage Main() => new TowersMain(Deck);
        public override ConsolePage Games(long game = 0, string shelf = "") => new TowersGames(Deck, game, shelf);
        public override ConsoleMusic Music(string key = "", int part = -1) => new TowersMusic(Deck, key, part);
        public override ConsoleFilms Films(long video = 0, bool play = false) => new TowersFilms(Deck, video, play);

        protected override void DrawBack(WiiCanvas canvas)
        {
            var full = canvas.Full;
            if (Scene == 2)
            {
                canvas.Fill(full, 0, Colors.Black);
                Light(canvas, 720, 830, full.Size.X * 0.7f, 420, C("2a3a80", 0.6f));
                return;
            }
            canvas.Fill(full, 0, Scene == 0 ? S("35345e", "5b5789@.65", "6c679a") : S("05060f", "141a3c@.6", "26306a"));
            Light(canvas, 720, 875, full.Size.X * 0.75f, 560, C(Scene == 0 ? "beb8eb" : "4a5cc0", 0.5f));
            Light(canvas, 288, 0, full.Size.X * 0.55f, 460, C(Scene == 0 ? "2b2a4f" : "02030a", 0.75f));
            float time = Deck.Still ? 0 : (float)Deck.Clock * 0.05f;
            for (int cloud = 0; cloud < 5; cloud++)
                Light(canvas, 720 + MathF.Sin(time * (1 + cloud * 0.3f) + cloud * 2.1f) * 700, 560 + cloud * 60, 520, 150, C("d8d4ff", 0.07f));
        }

        protected override void DrawPanel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Fill(area, 12, C("282e56", 0.86f));
            canvas.Edge(area, 12, 2, I("9aa6d8"));
        }

        protected override Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            canvas.Shadow(own, 6, 4, 0.4f, 3);
            canvas.Fill(own, 6, ["e9ecf2", "a9b0bd"]);
            if (on || warm > 0.02f)
                using (canvas.Group(alpha: on ? 1 : warm))
                    canvas.Fill(own, 6, S("a9dcff", "2f7fe0"));
            canvas.Edge(own.Grow(-1), 6, 2, Colors.White);
            if (warm > 0.02f)
                canvas.Edge(own.Grow(4), 9, 4, Focus with { A = warm });
            return on || warm > 0.5f ? Colors.White : new Color("23305e");
        }

        public override void Head(WiiCanvas canvas, string title) => canvas.Text(70, 66, title, 40, Colors.White, max: 900);
        public override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (Contrast)
                return base.Row(canvas, area, warm, on);
            if (warm > 0.02f)
                Light(canvas, area.GetCenter().X, area.GetCenter().Y, area.Size.X * 0.62f, area.Size.Y * 1.1f, I("2a8cff", 0.6f * warm));
            return on ? Gold : new Color("c4c6e6").Lerp(I("9aeaff"), warm);
        }
    }

    private sealed class TowersMain(ConsoleDeck deck) : ConsolePage(deck)
    {
        protected override string Start => "games";
        public override bool Black => true;
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new TowersMain(deck);
        public override ConsolePage? Special() => new TowersCity(Deck);
        public override string? SpecialName => T("Ciudad de horas", "City of hours");
        public override void Backdrop(WiiCanvas canvas) => canvas.Fill(canvas.Full, 0, Colors.Black);

        public override void Draw(WiiCanvas canvas)
        {
            int count = Skin.Extra switch { 1 => 12, 2 => 3, _ => 7 };
            float time = Clock + 3, tilt = time * 0.35f;
            var (glow, core) = (Skin.I("328ceb"), Skin.Contrast ? Colors.White : new Color("ebfaff"));
            for (int light = 0; light < count; light++)
                for (int trail = 25; trail >= 0; trail--)
                {
                    float turn = light * MathF.Tau / count + time * 0.9f - trail * 0.035f + MathF.Sin(time * 0.5f) * 0.8f, round = 172 * (1 + 0.08f * MathF.Sin(time * 0.7f + light));
                    float x = MathF.Cos(turn) * round, y = MathF.Sin(turn) * round, z = x * MathF.Sin(tilt) * 0.7f + y * 0.35f, near = 1 + z / 520 * 1.6f;
                    float size = (trail == 0 ? 17 : 9 - trail * 0.28f) * near;
                    if (size <= 0.3f)
                        continue;
                    var at = new Vector2(475 + x * (0.55f + 0.45f * Math.Abs(MathF.Cos(tilt) * 0.75f)), 390 + y * 0.86f + x * 0.14f * MathF.Sin(tilt));
                    float seen = Math.Clamp(near, 0.3f, 1) * (trail == 0 ? 1 : 0.42f * (1 - trail / 26f));
                    Light(canvas, at.X, at.Y, size * 2.6f, size * 2.6f, glow with { A = seen * 0.75f });
                    Light(canvas, at.X, at.Y, size * 1.2f, size * 1.2f, core with { A = seen });
                }
            var idle = Skin.Contrast ? Colors.White : new Color("727b86");
            (string Key, string Text, Action Press)[] choices =
            [
                ("games", T("Biblioteca", "Library"), () => Deck.Open(Skin.Games())), ("music", T("Música", "Music"), () => Deck.Open(Skin.Music())), ("films", T("Tráileres", "Trailers"), () => Deck.Open(Skin.Films())),
                ("city", T("Ciudad de horas", "City of hours"), () => Deck.Open(new TowersCity(Deck))), ("settings", T("Ajustes", "Settings"), () => Deck.Open(new ConsoleSettings(Deck)))
            ];
            for (int index = 0; index < choices.Length; index++)
                Word(canvas, choices[index].Key, 800, 260 + index * 68, choices[index].Text, 46, idle, Skin.Focus, choices[index].Press);
            canvas.Text(1370, 60, $"{Deck.Day}   {Deck.Hour}", 28, idle, WiiAlign.Right);
        }
    }

    private sealed class TowersGames(ConsoleDeck deck, long game, string shelf) : ConsoleGames(deck, game, shelf, 5, 3)
    {
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new TowersGames(deck, chosen, group);
        }

        public override void Draw(WiiCanvas canvas)
        {
            List.Sync(canvas);
            var own = (TowersSkin)Skin;
            Word(canvas, "group", 70, 62, Group, 34, Colors.White, Skin.Focus, () => TurnGroup(1), max: 480, cue: WiiCue.Page, label: T("Grupo: ", "Group: ") + Group);
            canvas.Text(70, 106, Games.Count == 1 ? T("1 juego", "1 game") : T($"{Games.Count} juegos", $"{Games.Count} games"), 24, Skin.Soft);
            if (Empty(canvas))
            {
                BackPlate(canvas, new Rect2(70, 716, 170, 54));
                return;
            }
            var shown = Game!;
            canvas.Text(1370, 62, shown.Title, 42, own.Gold, WiiAlign.Right, bold: true, max: 780);
            canvas.Text(1370, 110, string.Join(" · ", new[] { Deck.About(shown), Deck.Hours(shown) }.Where(text => text.Length > 0)), 24, Colors.White, WiiAlign.Right, max: 780);
            for (int turn = 0; turn < 2; turn++)
                for (int index = List.From; index < List.Until; index++)
                {
                    if (index == List.At != (turn == 1))
                        continue;
                    int place = index - List.From;
                    var area = new Rect2(90 + place % 5 * 252, 160 + place / 5 * 182, 252, 176);
                    float warm = Place(canvas, index, area);
                    var middle = area.GetCenter();
                    float swing = Deck.Still ? 0.35f * warm : MathF.Sin(Clock * MathF.PI / 2) * 0.96f * warm, size = 104 * (1 + 0.42f * warm), wide = size * MathF.Cos(swing);
                    middle.Y += Deck.Still ? 0 : MathF.Sin(Clock * 1.1f + index * 1.3f) * 4;
                    if (!Skin.Contrast)
                        Light(canvas, middle.X, middle.Y + size * 0.62f, size * 0.62f, size * 0.2f, new Color(0.08f, 0.06f, 0.2f, 0.75f));
                    if (warm > 0.02f)
                        if (Skin.Contrast)
                            canvas.Edge(new Rect2(middle.X - size / 2, middle.Y - size / 2, size, size).Grow(8), 6, 6, Colors.Yellow);
                        else
                            Light(canvas, middle.X, middle.Y, size * 1.05f, size * 1.05f, new Color(1, 1, 1, 0.55f * warm));
                    // The side of the piece, seen while it turns.
                    float side = MathF.Sin(swing) * size * 0.1f;
                    if (Math.Abs(side) > 0.5f)
                        canvas.Fill(new Rect2(side > 0 ? middle.X - wide / 2 - side : middle.X + wide / 2, middle.Y - size / 2 + 2, Math.Abs(side), size - 4), 0, ["e4e6f4", "8c8fb4"]);
                    Tile(canvas, shown.Id == Games[index].Id && turn == 1 ? shown : Games[index], new Rect2(middle.X - wide / 2, middle.Y - size / 2, wide, size), large: turn == 1);
                    if (turn == 0 && !Skin.Contrast)
                        canvas.Fill(new Rect2(middle.X - wide / 2, middle.Y - size / 2, wide, size), 0, new Color(0.1f, 0.08f, 0.25f, 0.2f));
                }
            ScrollMark(canvas, List, new Rect2(1376, 176, 6, 520));
            BackPlate(canvas, new Rect2(70, 716, 170, 54));
        }
    }

    private sealed class TowersMusic(ConsoleDeck deck, string key, int part) : ConsoleMusic(deck, key, part, 8)
    {
        public override void Backdrop(WiiCanvas canvas)
        {
            if (Skin.Contrast || Skin.Scene == 2)
            {
                base.Backdrop(canvas);
                return;
            }
            canvas.Fill(canvas.Full, 0, Skin.C("1b1a4a"));
            Light(canvas, 390, 400, 1100, 760, Skin.C("4c4aa0"));
            Light(canvas, 390, 400, 480, 480, Skin.C("7a78cc", 0.7f));
        }

        public override void Draw(WiiCanvas canvas)
        {
            var own = (TowersSkin)Skin;
            canvas.Text(70, 56, $"{Deck.Day}   {Deck.Hour}", 28, Colors.White);
            var levels = Levels(16);
            var songs = Songs;
            for (int ray = 0; ray < 16; ray++)
            {
                float turn = (ray * 22.5f + 11) * MathF.PI / 180, quiet = Deck.Still ? 0.5f : 0.5f + 0.5f * MathF.Sin(Clock * (1.4f + ray % 5 * 0.3f) + ray);
                float length = 205 + (Player.Playing ? levels[ray] * 130 : quiet * 26);
                using var _ = canvas.Group(390, 390, turn: turn);
                var (faint, tip) = Skin.Contrast ? (new Color("3a3a3a"), new Color("6a6a6a")) : (Skin.I("6c8cf0", 0.9f), Skin.I("a8c8ff"));
                canvas.Mesh([new(-5, 90), new(5, 90), new(13, length), new(0, length + 14), new(-13, length)], [faint with { A = 0 }, faint with { A = 0 }, faint, tip, faint]);
            }
            // A cube for each song in sight; the one that sounds is lit.
            for (int cube = 0; cube < 8; cube++)
            {
                int song = List.From + cube;
                float turn = (cube * 45 - 90) * MathF.PI / 180, spin = Clock * 0.57f + cube * 0.75f;
                bool on = song < songs.Count && Player.Track?.Id == songs[song].Id;
                var at = new Vector2(390, 390) + Vector2.Right.Rotated(turn) * 232;
                if (on)
                    Light(canvas, at.X, at.Y, 110, 110, Skin.I("3cb4ff", 0.85f));
                Solid(canvas, at.X, at.Y, 58, 0.42f, spin, on ? Skin.I("96f0ff", 0.85f) : new Color(1, 1, 1, song < songs.Count ? 0.42f : 0.12f), on ? Skin.I("1e82ff", 0.6f) : Skin.I("96a0d7", 0.16f), new Color(0.92f, 0.94f, 1, song < songs.Count ? 0.85f : 0.3f));
            }
            if (!Skin.Contrast)
                Light(canvas, 390, 390, 190, 190, new Color(0.8f, 0.87f, 1, 0.55f));
            CoverAt(canvas, new Rect2(292, 292, 196, 196), 4);

            Tabs(canvas, new Rect2(760, 34, 180, 48), new Vector2(196, 0), 24);
            canvas.Text(760, 122, PlayingName, 42, own.Gold, bold: true, max: 610);
            canvas.Text(760, 170, PlayingAbout, 26, Colors.White, max: 390);
            canvas.Text(1370, 170, $"{Now} / {Length}", 26, Colors.White, WiiAlign.Right);
            SeekBar(canvas, new Rect2(760, 200, 610, 12));
            SongRows(canvas, new Rect2(750, 230, 620, 360), 27);
            Records(canvas, 760, 612, 72, 12, 0);
            float x = 760;
            foreach (string name in new[] { "previous", "play", "stop", "next", "shuffle", "repeat" })
            {
                Key(canvas, name, new Rect2(x, 712, 76, 54));
                x += 88;
            }
            VolumeBar(canvas, new Rect2(470, 734, 170, 12), Colors.White, 24);
            BackPlate(canvas, new Rect2(70, 712, 170, 54));
        }
    }

    private sealed class TowersFilms(ConsoleDeck deck, long video, bool play) : ConsoleFilms(deck, video, play, 4, 1)
    {
        protected override void DrawWindow(WiiCanvas canvas)
        {
            // As in its DVD player: the video fills the screen and the panels go over it.
            Picture(canvas, canvas.Full, 0, -8);
            var full = canvas.Full;
            canvas.Fill(full with { Size = new(full.Size.X, 130) }, 0, ["000000b0", "00000000"]);
            canvas.Text(70, 62, Title + (Owner is { } game && game.Title != Title ? " · " + game.Title : ""), 30, Colors.White, max: 960);
            canvas.Text(1370, 62, $"{Now} / {Length}", 30, Colors.White, WiiAlign.Right);
            Skin.Panel(canvas, new Rect2(70, 482, 520, 270));
            string[] keys = ["previous", "less", "play", "more", "next", "stop", "subtitles", "full"];
            for (int index = 0; index < keys.Length; index++)
                Key(canvas, keys[index], new Rect2(92 + index % 4 * 120, 504 + index / 4 * 78, 108, 64));
            BackPlate(canvas, new Rect2(92, 672, 164, 56));
            canvas.Text(276, 700, canvas.Lit && keys.Contains(canvas.Selected) ? canvas.SelectedLabel : "", 24, ((TowersSkin)Skin).Gold, max: 300);
            Skin.Panel(canvas, new Rect2(620, 482, 750, 270));
            canvas.Text(644, 514, T("Tráileres", "Trailers"), 27, Colors.White);
            Films(canvas, 644, 544, new Vector2(166, 104), new Vector2(178, 0), 0);
            Times(canvas, 644, 1346, 700, 24, Colors.White);
        }
    }

    // ---- The city: a tower for each game, as tall as the hours played ---------------------------------------------------

    private sealed class TowersCity : ConsolePage
    {
        private const int Most = 40;
        private readonly List<GameEntry> _games;
        private readonly ConsoleList _list = new("tower", 12, 1, across: true);
        private readonly Vector2[] _spots;
        private readonly float[] _tall;
        private readonly List<(Vector2 At, float Tall)> _around = [];
        private Vector3 _camera;

        public TowersCity(ConsoleDeck deck, long game = 0) : base(deck)
        {
            _games = [.. deck.Games.OrderByDescending(item => deck.Played(item)).ThenByDescending(item => deck.Launched.GetValueOrDefault(item.Id)).Take(Most)];
            _list.Count = _games.Count;
            _list.Jump(Math.Max(0, _games.FindIndex(item => item.Id == game)));
            Lists.Add(_list);
            double most = Math.Max(1, _games.Count == 0 ? 1 : deck.Played(_games[0]).TotalHours);
            // The taller ones in the middle; the heights are softened so that the short ones are seen too.
            _spots = [.. _games.Select((_, index) => Vector2.Right.Rotated(index * 2.39996f) * 1.02f * MathF.Sqrt(index))];
            _tall = [.. _games.Select(item => deck.Played(item).TotalHours is > 0 and var hours ? 0.16f + 2.2f * (float)Math.Pow(hours / most, 0.62) : 0.1f)];
            for (int x = -7; x <= 7; x++)
                for (int y = -7; y <= 7; y++)
                {
                    var at = new Vector2(x, y) * 0.86f;
                    if (_spots.All(spot => (spot - at).Abs() is var far && Math.Max(far.X, far.Y) > 0.6f))
                        _around.Add((at, 0.03f + Math.Abs(MathF.Sin(x * 12.9f + y * 78.2f) * 437.5f % 1) * 0.12f));
                }
            _camera = Aim;
        }

        private Vector3 Aim => _games.Count == 0 ? Vector3.Zero : new(_spots[_list.At].X, _spots[_list.At].Y, _tall[_list.At]);
        public override GameEntry? Game => _games.ElementAtOrDefault(_list.At);
        public override bool Dark => true;
        protected override bool Returns(ConsoleList list) => true;
        protected override string Start => _games.Count > 0 ? _list.Key : "back";
        public override string Spoken => Game is { } game && _list.Of(Canvas.Selected) is not null ? $"{game.Title}. {Deck.Hours(game)}" : Canvas.SelectedLabel;
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            long game = Game?.Id ?? 0;
            return deck => new TowersCity(deck, game);
        }

        public override void Tick(double delta)
        {
            base.Tick(delta);
            _camera = Deck.Still ? Aim : _camera.Lerp(Aim, 1 - MathF.Exp(-(float)delta * 3.6f));
        }

        public override void Backdrop(WiiCanvas canvas)
        {
            if (Skin.Contrast)
                canvas.Fill(canvas.Full, 0, Colors.Black);
            else
                canvas.Fill(canvas.Full, 0, Skin.S("02040c", "0a1a3c@.5", "030610"));
        }

        public override void Draw(WiiCanvas canvas)
        {
            _list.Sync(canvas);
            float turn = Clock * 0.1f + 0.6f, sin = MathF.Sin(turn), cos = MathF.Cos(turn);
            const float down = 0.814f, up = 0.581f;
            (Vector2 At, float Far) Seen(float x, float y, float z)
            {
                (x, y, z) = (x - _camera.X, y - _camera.Y, z - _camera.Z * 0.72f);
                float across = x * cos - y * sin, away = x * sin + y * cos, far = 6.2f + away * down - z * up, high = z * down + away * up, near = 930 / Math.Max(0.4f, far);
                return (new(720 + across * near, 380 - high * near), far);
            }
            var blocks = _around.Select(item => (item.At, item.Tall, Game: -1)).Concat(_spots.Select((at, index) => (At: at, Tall: _tall[index], Game: index)))
                .OrderByDescending(item => item.At.X * sin + item.At.Y * cos);
            Span<Vector2> corners = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];
            foreach (var (at, tall, index) in blocks)
            {
                float half = index < 0 ? 0.28f : 0.32f, far = Seen(at.X, at.Y, tall / 2).Far;
                if (far < 1 || far > 12)
                    continue;
                bool on = index == _list.At && index >= 0;
                float fog = Math.Clamp(1.9f - far * 0.17f, 0.08f, 1);
                Color Tone(float light) => Skin.Contrast ? on ? Colors.Yellow.Darkened(1 - Math.Min(1, light)) : Colors.White.Darkened(Math.Clamp(1 - light * (index < 0 ? 0.25f : 0.6f), 0, 1))
                    : on ? new Color((60 + 110 * light) / 255, (55 + 180 * light) / 255, 1) : index < 0 ? Skin.I("1a3064").Darkened(Math.Clamp(1 - light, 0, 1)) with { A = fog } : Skin.I("4a78c8").Darkened(Math.Clamp(1 - light, 0, 0.9f)).Lightened(Math.Max(0, light - 1) * 0.6f) with { A = fog };
                var foot = new Vector2[4];
                var top = new Vector2[4];
                for (int corner = 0; corner < 4; corner++)
                {
                    var place = at + corners[corner] * half;
                    (foot[corner], top[corner]) = (Seen(place.X, place.Y, 0).At, Seen(place.X, place.Y, tall).At);
                }
                for (int face = 0; face < 4; face++)
                {
                    int next = (face + 1) % 4;
                    if ((foot[next] - foot[face]).Cross(top[face] - foot[face]) > 0)
                        continue;
                    var (bright, dim) = (Tone(face % 2 == 0 ? 0.62f : 0.95f), Tone(0.12f));
                    canvas.Mesh([foot[face], foot[next], top[next], top[face]], [dim, dim, bright, bright]);
                }
                canvas.Shape(top, Tone(1.25f));
                if (on)
                    canvas.Line([.. top, top[0]], 3, Colors.White);
            }
            if (!Skin.Contrast)
                for (int light = 0; light < 9; light++)
                {
                    float round = Clock * 0.7f + light * 0.698f;
                    var (at, far) = Seen(_camera.X + MathF.Cos(round) * 2.3f, _camera.Y + MathF.Sin(round) * 2.3f, 1.1f + MathF.Sin(Clock * 0.8f + light) * 0.7f);
                    float size = Math.Min(60, 90 / Math.Max(0.5f, far));
                    Light(canvas, at.X, at.Y, size * 1.5f, size * 1.5f, Skin.I("5096ff", 0.6f));
                    Light(canvas, at.X, at.Y, size * 0.6f, size * 0.6f, new Color("dcf0ff"));
                }
            if (Game is not { } game)
            {
                canvas.Text(720, 360, T("Aquí crecerá una torre por cada juego.", "A tower will grow here for each game."), 36, Colors.White, WiiAlign.Middle);
                BackPlate(canvas, new Rect2(70, 716, 170, 54));
                return;
            }
            canvas.Text(70, 72, game.Title, 48, Colors.White, bold: true, max: 860, halo: 4, rim: new Color(0, 0, 0, 0.6f));
            canvas.Text(70, 124, Deck.Played(game).Ticks > 0 ? T($"{Deck.Hours(game)} de partida", $"{Deck.Hours(game)} played") : Deck.Hours(game), 31, Skin.Focus, halo: 4, rim: new Color(0, 0, 0, 0.6f));
            var box = new Rect2(970, 40, 400, 92);
            canvas.Fill(box, 8, Skin.Contrast ? Colors.Black : new Color(0, 0.03f, 0.12f, 0.78f));
            var all = TimeSpan.FromTicks(_games.Sum(item => Deck.Played(item).Ticks));
            int played = _games.Count(item => Deck.Played(item).Ticks > 0);
            canvas.Text(1350, 68, T($"Torre número {_list.At + 1} por altura", $"Tower number {_list.At + 1} by height"), 25, Colors.White, WiiAlign.Right, max: 370);
            canvas.Text(1350, 104, played == 0 ? T("Todavía sin horas", "No hours yet") : T($"{Screen.FormatPlayTime(all)} en {played} juegos", $"{Screen.FormatPlayTime(all)} in {played} games"), 25, Skin.Soft, WiiAlign.Right, max: 370);
            for (int index = _list.From; index < _list.Until; index++)
            {
                var item = _games[index];
                var area = new Rect2(192 + (index - _list.From) * 88, 612, 80, 80);
                string key = _list.Prefix + index;
                float warm = canvas.Warm(key, canvas.Target(key, area, item.Title, () => Deck.Launch(item), WiiCue.Label));
                using var _ = canvas.Group(alpha: index == _list.At ? 1 : 0.7f);
                Tile(canvas, item, area, 8);
                if (index == _list.At)
                    canvas.Edge(area.Grow(3), 10, 5, Skin.Focus);
                if (warm > 0.02f)
                    canvas.Edge(area.Grow(7), 13, 4, Colors.White with { A = warm });
            }
            BackPlate(canvas, new Rect2(70, 716, 170, 54));
            Press(canvas, "start", new Rect2(260, 716, 190, 54), T("Jugar", "Play"), T("Jugar", "Play"), () => Deck.Launch(game), Plate.Main, cue: WiiCue.Label);
            Press(canvas, "stats", new Rect2(470, 716, 250, 54), T("Estadísticas", "Statistics"), T("Ver estadísticas", "See the statistics"), () => Screen.ShowStatistics(Deck.Profile!));
        }
    }
}
