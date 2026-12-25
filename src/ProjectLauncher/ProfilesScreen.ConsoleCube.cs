using Godot;
using ProjectLauncher.Core;

/// <summary>«Cubo», after the GameCube: a glass cube whose faces are the sections, memory cards, a green player and a calendar.</summary>
public partial class ProfilesScreen
{
    private sealed class CubeSkin(ConsoleDeck deck) : ConsoleSkin(deck)
    {
        protected override (string, float, float)[] Shades => [(T("Índigo", "Indigo"), 0, 1), (T("Naranja", "Orange"), 145, 1), (T("Turquesa", "Turquoise"), -65, 1), (T("Rosa", "Pink"), 80, 0.9f), (T("Verde", "Green"), -115, 0.9f), (T("Plata", "Silver"), 0, 0.15f)];
        public override string[] Scenes => [T("Cuadrícula", "Grid"), T("Liso", "Plain"), T("Puntos", "Dots")];
        public override (Font, Font) Letters => (ConsoleFont("MPR-Bold"), ConsoleFont("MPR-Bold", bold: 0.35f));
        public override Color Ink => Colors.White;
        public override Color Soft => I("cfcaff");
        public override Color Focus => Contrast ? Colors.Yellow : Colors.White;
        public override GridPalette Palette => Dark("150e45", "281c6e", "4436a8", "6d63d6", "ffffff", "cfcaff", "bff5df", "150e45");
        /// <summary>The player of music is green, as the canvas has it, whatever the shade chosen.</summary>
        private bool Green => Deck.Depth > 0 && Deck.Page is CubeMusic;
        public override (Color, string[], float) Bar => Green ? (new Color("06301f"), ["9dffc4", "2fbf74"], 4) : (C("120c38"), S("d7d2ff", "7a6cf0"), 8);

        public override ConsolePage Main() => new CubeMain(Deck);
        public override ConsolePage Games(long game = 0, string shelf = "") => new CubeGames(Deck, game, shelf);
        public override ConsoleMusic Music(string key = "", int part = -1) => new CubeMusic(Deck, key, part);
        public override ConsoleFilms Films(long video = 0, bool play = false) => new CubeFilms(Deck, video, play);

        protected override void DrawBack(WiiCanvas canvas) => Grid(canvas, C("07060f"), C("241c5c"), I("8c8cff"));

        /// <summary>The dark behind everything, with its thin grid, brighter in the middle.</summary>
        public void Grid(WiiCanvas canvas, Color dark, Color middle, Color line)
        {
            var full = canvas.Full;
            canvas.Fill(full, 0, dark);
            Light(canvas, 720, 370, full.Size.X * 0.62f, 620, middle);
            if (Scene == 1)
                return;
            for (float x = MathF.Floor(full.Position.X / 44) * 44; x < full.End.X; x += 44)
                if (Scene == 0)
                    canvas.Fill(new Rect2(x, full.Position.Y, 1.3f, full.Size.Y), 0, line with { A = 0.17f * Math.Max(0, 1 - Math.Abs(x - 720) / (full.Size.X * 0.56f)) });
                else
                    for (float y = 0; y < full.End.Y; y += 44)
                        canvas.Fill(new Rect2(x - 2, y - 2, 4, 4), 0, line with { A = 0.36f * Math.Max(0, 1 - new Vector2((x - 720) / (full.Size.X * 0.56f), (y - 370) / 520).Length()) });
            if (Scene == 0)
                for (float y = 0; y < full.End.Y; y += 44)
                    canvas.Fill(new Rect2(full.Position.X, y, full.Size.X, 1.3f), 0, line with { A = 0.17f * Math.Max(0, 1 - Math.Abs(y - 370) / 480) });
        }

        protected override void DrawPanel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Shadow(area, 2, 20, 0.5f, 0);
            canvas.Fill(area, 0, S("3a2a9a", "1c1258"));
            canvas.Edge(area, 0, 3, I("a29bff"));
        }

        protected override Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            if (role is Plate.Main or Plate.Red or Plate.Gold)
            {
                // The buttons of its controller: green A, red B, grey the others.
                string[] tones = role == Plate.Main ? ["5fe8ab", "0b8a55"] : role == Plate.Red ? ["f07080", "a01428"] : ["b4b8c4", "5a5e6b"];
                canvas.Fill(own, own.Size.Y / 2, tones);
                canvas.Edge(own.Grow(-1), own.Size.Y / 2, 2, new Color(1, 1, 1, 0.5f));
                if (warm > 0.02f)
                    canvas.Edge(own.Grow(5), own.Size.Y / 2 + 5, 5, Colors.White with { A = warm });
                return role == Plate.Gold ? new Color("14151d") : Colors.White;
            }
            float radius = Math.Min(18, own.Size.Y * 0.3f);
            canvas.Fill(own, radius, Green ? on ? ["3fe39a", "158a55"] : ["1d6b49", "0c2f22"] : on ? S("8f86ff", "5a4fd0") : S("4a3cb4", "221868"));
            if (warm > 0.02f)
                canvas.Fill(own, radius, Green ? new Color(0.35f, 0.9f, 0.6f, 0.5f * warm) : I("8f86ff", 0.55f * warm));
            canvas.Edge(own.Grow(-1), radius, 2, Green ? new Color("7dffb9") : I("a29bff"));
            if (warm > 0.02f)
                canvas.Edge(own.Grow(5), radius + 5, 5, Colors.White with { A = warm });
            return Colors.White;
        }
    }

    private sealed class CubeMain(ConsoleDeck deck) : ConsolePage(deck)
    {
        private static readonly string[] Faces = ["games", "calendar", "music", "films"];
        private Vector2 _tilt;
        private int _face;
        protected override string Start => "games";
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new CubeMain(deck);
        public override ConsolePage? Special() => new CubeCalendar(Deck);
        public override string? SpecialName => T("Calendario", "Calendar");

        public override bool Move(int x, int y)
        {
            if (!Canvas.Lit)
                return Canvas.Go(x, y);
            string to = x > 0 ? Canvas.Selected == "calendar" ? "settings" : "calendar" : x < 0 ? Canvas.Selected == "settings" ? "calendar" : "films" : y < 0 ? "games" : Canvas.Selected == "music" ? "settings" : "music";
            if (Canvas.Selected == "settings" && y < 0)
                to = "music";
            return to != Canvas.Selected && Go(to);
        }

        private void Press(string face) => Deck.Open(face switch { "games" => Skin.Games(), "calendar" => new CubeCalendar(Deck), "music" => Skin.Music(), _ => Skin.Films() });

        public override void Draw(WiiCanvas canvas)
        {
            int found = Array.IndexOf(Faces, canvas.Selected);
            _face = found >= 0 ? found : _face;
            var aim = _face switch { 0 => new Vector2(0.15f, 0), 1 => new(0, 0.15f), 2 => new(-0.15f, 0), _ => new(0, -0.15f) };
            _tilt = Deck.Still ? aim : _tilt.Lerp(aim, 1 - MathF.Exp(-Math.Min(0.05f, (float)Screen.GetProcessDeltaTime()) * 7));
            float wave = Deck.Still ? 0 : Clock * MathF.Tau / 9;
            var turn = new Vector3(_tilt.X + 0.06f * MathF.Cos(wave), _tilt.Y + 0.05f * MathF.Sin(wave), 0.05f * MathF.Sin(wave));
            const float half = 240, deep = -230;
            Vector2 At(float x, float y, float z)
            {
                var place = new Vector3(x, y, z - deep / 2).Rotated(Vector3.Back, turn.Z).Rotated(Vector3.Right, turn.X).Rotated(Vector3.Up, turn.Y);
                float near = 620 / (620 - place.Z - deep / 2);
                return new(720 + place.X * near, 372 + place.Y * near);
            }
            Vector2[] front = [At(-half, -half, 0), At(half, -half, 0), At(half, half, 0), At(-half, half, 0)], back = [At(-half, -half, deep), At(half, -half, deep), At(half, half, deep), At(-half, half, deep)];
            var edge = Skin.Contrast ? Colors.White : new Color(0.75f, 0.92f, 0.88f, 0.55f);
            canvas.Mesh(back, [Skin.C("5ea48c", 0.85f), Skin.C("4b4178", 0.8f), Skin.C("181024", 0.95f), Skin.C("4b4178", 0.8f)]);
            canvas.Line([.. back, back[0]], 2, edge);

            // The disc inside: what was played last.
            if (Deck.LastPlayed is { } last)
            {
                var middle = At(0, 0, deep * 0.7f);
                if (!Skin.Contrast)
                    Light(canvas, middle.X, middle.Y, 190, 190, new Color(0.67f, 1, 0.88f, 0.5f));
                float spin = Clock * 0.45f;
                Orb(canvas, last, middle.X, middle.Y, 104, spin, large: true);
                for (int shine = 0; shine < 2; shine++)
                {
                    float from = -0.7f + shine * MathF.PI;
                    canvas.Shape([middle, middle + Vector2.Right.Rotated(from) * 104, middle + Vector2.Right.Rotated(from + 0.22f) * 104, middle + Vector2.Right.Rotated(from + 0.44f) * 104], new Color(1, 1, 1, 0.2f));
                }
                canvas.Dot(middle.X, middle.Y, 22, new Color(0.9f, 0.92f, 0.96f, 0.9f));
                canvas.Dot(middle.X, middle.Y, 15, new Color("0a0a12"));
                canvas.Ring(middle.X, middle.Y, 104, 3, new Color(1, 1, 1, 0.6f));
                canvas.Text(70, 72, T("Último juego", "Last game"), 24, Skin.Soft);
                canvas.Text(70, 106, last.Title, 28, Colors.White, bold: true, max: 380);
            }
            canvas.Text(1370, 72, Deck.Day, 24, Skin.Soft, WiiAlign.Right);
            canvas.Text(1370, 106, Deck.Hour, 28, Colors.White, WiiAlign.Right, bold: true);

            string[] names = [T("Juegos", "Games"), T("Calendario", "Calendar"), T("Música", "Music"), T("Vídeos", "Videos")];
            string[] about = [T("Biblioteca de juegos", "Library of games"), T("Calendario de partidas", "Calendar of sessions"), T("Música", "Music"), T("Tráileres y vídeos", "Trailers and videos")];
            for (int face = 0; face < 4; face++)
            {
                int next = (face + 1) % 4;
                Vector2[] wall = [front[face], front[next], back[next], back[face]];
                var middle = (wall[0] + wall[1] + wall[2] + wall[3]) / 4;
                string key = Faces[face];
                var place = new Rect2(middle - (face % 2 == 0 ? new Vector2(150, 34) : new Vector2(34, 150)), face % 2 == 0 ? new(300, 68) : new(68, 300));
                float warm = canvas.Warm(key, canvas.Target(key, place, names[face], () => Press(key)) || !canvas.Lit && _face == face);
                var near = Skin.Contrast ? new Color(1, 1, 0, 0.6f * warm) : new Color(0.47f, 0.75f, 0.67f, 0.38f).Lerp(new Color(0.6f, 1, 0.85f, 0.85f), warm);
                var far = Skin.Contrast ? Colors.Black : Skin.I("464678", 0.25f).Lerp(Skin.I("8a80ff", 0.5f), warm);
                canvas.Mesh(wall, [near, near, far, far]);
                canvas.Line([.. wall, wall[0]], 2, edge);
                float angle = ((wall[1] + wall[2]) / 2 - (wall[0] + wall[3]) / 2).Angle();
                if (face == 2)
                    angle += MathF.PI;
                using var _ = canvas.Group(middle.X, middle.Y, 1 + 0.08f * warm, angle);
                canvas.Text(0, 0, names[face], 40, Colors.White, WiiAlign.Middle, bold: true, max: 330, halo: 5 * warm, rim: Skin.C("0c4a3a", 0.7f));
            }
            // The glass at the front.
            if (!Skin.Contrast)
            {
                canvas.Mesh(front, [new(1, 1, 1, 0.17f), new(1, 1, 1, 0.02f), new(1, 1, 1, 0.08f), new(1, 1, 1, 0.02f)]);
                canvas.Line([.. front, front[0], front[1]], 14, new Color(0.76f, 0.94f, 0.9f, 0.32f));
                canvas.Line([.. front, front[0], front[1]], 4, new Color(0.9f, 1, 0.97f, 0.5f));
            }
            canvas.Text(720, 706, canvas.Selected == "settings" ? T("Aspecto y sonidos", "Look and sounds") : about[_face], 30, Skin.Contrast ? Colors.White : new Color("bff5df"), WiiAlign.Middle, bold: true);
            base.Press(canvas, "settings", new Rect2(1170, 700, 200, 56), T("Ajustes", "Settings"), T("Ajustes", "Settings"), () => Deck.Open(new ConsoleSettings(Deck)));
        }
    }

    private sealed class CubeGames(ConsoleDeck deck, long game, string shelf) : ConsoleCards(deck, game, shelf, 5, 4)
    {
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new CubeGames(deck, chosen, group);
        }

        public override void Draw(WiiCanvas canvas)
        {
            SyncCards(canvas);
            canvas.Text(104, 66, "A", 44, Colors.White, bold: true);
            GroupPlate(canvas, new Rect2(160, 40, 400, 52), 24);
            canvas.Text(884, 66, "B", 44, Colors.White, bold: true);
            canvas.Text(1120, 66, SecondName, 26, Skin.Soft, WiiAlign.Middle, max: 300);
            canvas.Text(1380 - 40, 66, SecondGames.Count.ToString(), 26, Colors.White, WiiAlign.Right, bold: true);
            canvas.Fill(new Rect2(719, 108, 2, 460), 0, Skin.S("6b79ff00", "6b79ff@.5", "6b79ff00"));
            Card(false, 68);
            Card(true, 828);
            var foot = new Rect2(110, 596, 1220, 124);
            Skin.Panel(canvas, foot);
            if (Game is not { } shown)
            {
                Empty(canvas, 610);
                return;
            }
            var art = new Rect2(113, 599, 210, 118);
            if (Deck.Wide(shown) is { } wide)
                canvas.Picture(wide, art);
            else
                Tile(canvas, shown, art);
            canvas.Fill(new Rect2(323, 596, 3, 124), 0, Skin.I("a29bff"));
            canvas.Text(352, 640, shown.Title, 34, Colors.White, bold: true, max: 700);
            canvas.Text(352, 684, string.Join(" · ", new[] { Deck.About(shown), Deck.Hours(shown) }.Where(text => text.Length > 0)), 22, Skin.Soft, max: 700);
            canvas.Text(1210, 640, T("Última vez", "Last time"), 21, Skin.Soft, WiiAlign.Middle);
            canvas.Text(1210, 676, Deck.Last(shown), 23, Colors.White, WiiAlign.Middle, bold: true, max: 220);
            BackPlate(canvas, new Rect2(110, 734, 150, 48));
            Press(canvas, "options", new Rect2(276, 734, 180, 48), T("Opciones", "Options"), T("Opciones", "Options"), () => Extra());

            void Card(bool second, float x) => Squares(canvas, second, x, 112, 96, 16, (area, game, warm) =>
            {
                using var _ = canvas.Group(alpha: game is null ? 0.5f : 1);
                canvas.Fill(area, 0, warm > 0.02f ? Skin.C("282e78").Lerp(Skin.I("6b79ff"), warm) : Skin.C("282e78", 0.6f));
                canvas.Edge(area, 0, 2, Skin.I("4c56b8"));
                if (game is null)
                    return;
                if (warm > 0.02f)
                    canvas.Edge(area.Grow(3), 0, 5, Skin.Focus with { A = warm });
                float beat = Deck.Still ? 0.5f : 0.5f - 0.5f * MathF.Cos(Clock * MathF.PI);
                using var over = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + warm * (0.05f + 0.19f * beat), warm * (beat - 0.4f) * 0.13f);
                canvas.Fill(new Rect2(-42, -38, 84, 84), 0, new Color("1a1d52"));
                Tile(canvas, game, new Rect2(-42, -42, 84, 84), large: warm > 0.5f);
            });
        }
    }

    private sealed class CubeMusic(ConsoleDeck deck, string key, int part) : ConsoleMusic(deck, key, part, 9)
    {
        private Color Light => Skin.Contrast ? Colors.Yellow : new("5dff9a");
        public override void Backdrop(WiiCanvas canvas)
        {
            if (Skin.Contrast)
                base.Backdrop(canvas);
            else
                ((CubeSkin)Skin).Grid(canvas, new Color("010805"), new Color("0a4a30"), new Color("46ff96"));
        }

        /// <summary>The letters of points of its player.</summary>
        private void Dots(WiiCanvas canvas, float x, float y, string text, float size, WiiAlign align = WiiAlign.Left, float max = 0)
        {
            var usual = canvas.Strong;
            if (!Skin.Contrast)
                canvas.Strong = ConsoleFont("Doto", 900);
            canvas.Text(x, y, text, size, Light, align, bold: true, max: max);
            canvas.Strong = usual;
        }

        public override void Draw(WiiCanvas canvas)
        {
            var soft = Skin.Contrast ? Colors.White : new Color("8fd9b3");
            canvas.Text(110, 56, (Number > 0 ? T($"Canción {Number} · ", $"Song {Number} · ") : "") + PlayingAbout, 23, Skin.Contrast ? Colors.White : new Color("e4fff1"), bold: true, max: 790);
            Dots(canvas, 108, 116, PlayingName, 62, max: 790);
            CoverAt(canvas, new Rect2(110, 180, 350, 350), 6);
            var levels = Levels(8);
            for (int column = 0; column < 8; column++)
                for (int block = 0; block < 9; block++)
                {
                    bool on = block < Math.Max(1, (int)MathF.Round(levels[column] * 9));
                    canvas.Fill(new Rect2(490 + column * 52, 496 - block * 39, 44, 33), 0, on ? Light.Lerp(new Color("e8ff70"), block / 12f) : new Color(0.27f, 0.94f, 0.55f, 0.09f));
                }
            Dots(canvas, 110, 580, Now, 44);
            Dots(canvas, 900, 580, Length, 44, WiiAlign.Right);
            SeekBar(canvas, new Rect2(250, 570, 510, 20));
            Key(canvas, "shuffle", new Rect2(196, 640, 66, 66));
            Key(canvas, "previous", new Rect2(282, 634, 78, 78));
            Key(canvas, "stop", new Rect2(380, 634, 78, 78));
            Key(canvas, "play", new Rect2(478, 626, 94, 94), Plate.Main);
            Key(canvas, "next", new Rect2(592, 634, 78, 78));
            Key(canvas, "repeat", new Rect2(690, 640, 66, 66));
            Tabs(canvas, new Rect2(950, 36, 136, 48), new Vector2(148, 0), 22);
            Records(canvas, 950, 104, 76, 12, 38);
            var panel = new Rect2(950, 200, 430, 462);
            canvas.Fill(panel, 0, Skin.Contrast ? Colors.Black : new Color(0.01f, 0.09f, 0.06f, 0.78f));
            canvas.Edge(panel, 0, 2, Skin.Contrast ? Colors.White : new Color("2f8c62"));
            canvas.Text(972, 230, Name, 26, Colors.White, bold: true, max: 386);
            SongRows(canvas, new Rect2(960, 256, 398, 396), 22);
            VolumeBar(canvas, new Rect2(1100, 690, 200, 14), soft, 22);
            BackPlate(canvas, new Rect2(110, 734, 150, 48));
        }
    }

    private sealed class CubeFilms(ConsoleDeck deck, long video, bool play) : ConsoleFilms(deck, video, play, 7, 1)
    {
        protected override void DrawWindow(WiiCanvas canvas)
        {
            var place = new Rect2(290, 42, 860, 484);
            if (!Skin.Contrast)
            {
                Light(canvas, 720, 284, 640, 420, Skin.I("826eff", 0.4f));
                canvas.Edge(place.Grow(9), 16, 16, new Color(0.62f, 0.7f, 0.86f, 0.6f));
                canvas.Edge(place.Grow(15), 20, 3, new Color(0.9f, 1, 0.98f, 0.5f));
            }
            Picture(canvas, place, 0, 9);
            canvas.Text(250, 312, T("Tráiler de", "Trailer of"), 21, Skin.Soft, WiiAlign.Right);
            canvas.Words(250, 346, 200, Owner?.Title ?? "", 27, Colors.White, 4, WiiAlign.Right, bold: true, gap: 1.2f);
            canvas.Words(250, 486, 200, Title, 20, Skin.Soft, 2, WiiAlign.Right, gap: 1.2f);
            // The controls as its pad.
            Key(canvas, "previous", new Rect2(1259, 122, 66, 66), Plate.Gold);
            Key(canvas, "less", new Rect2(1172, 212, 66, 66), Plate.Gold);
            Key(canvas, "play", new Rect2(1246, 199, 92, 92), Plate.Main);
            Key(canvas, "more", new Rect2(1346, 212, 66, 66), Plate.Gold);
            Key(canvas, "next", new Rect2(1259, 302, 66, 66), Plate.Gold);
            Key(canvas, "stop", new Rect2(1172, 402, 66, 66), Plate.Red);
            Key(canvas, "subtitles", new Rect2(1259, 402, 66, 66), Plate.Gold);
            Key(canvas, "full", new Rect2(1346, 402, 66, 66), Plate.Gold);
            Times(canvas, 290, 1150, 566, 23, Colors.White);
            Films(canvas, 64, 606, new Vector2(176, 100), new Vector2(189, 0), 0);
            BackPlate(canvas, new Rect2(110, 734, 150, 48));
        }
    }

    // ---- The calendar: every day with what was played -------------------------------------------------------------------

    private sealed class CubeCalendar : ConsolePage
    {
        private readonly ILookup<DateTime, SessionRecord> _sessions;
        private readonly Dictionary<long, GameEntry> _games;
        private readonly DateTime _first;
        private DateTime _month, _day;

        public CubeCalendar(ConsoleDeck deck, DateTime? day = null) : base(deck)
        {
            var all = deck.Profile is null ? [] : deck.Data.Sessions.History(deck.ProfileId, limit: 4000);
            _sessions = all.ToLookup(session => session.LaunchedAt.LocalDateTime.Date);
            _games = deck.Games.ToDictionary(game => game.Id);
            _first = all.Count == 0 ? DateTime.Today : all.Min(session => session.LaunchedAt).LocalDateTime.Date;
            _day = day ?? DateTime.Today;
            _month = new(_day.Year, _day.Month, 1);
        }

        private System.Globalization.CultureInfo Culture => new(T("es-ES", "en-US"));
        public override GameEntry? Game => Main(_day);
        public override string HintKey => _month.ToString("yyyyMM");
        protected override string Start => "d" + _day.Day;
        public override string Spoken => Canvas.Selected.StartsWith('d') ? $"{_day.ToString(T("d 'de' MMMM", "MMMM d"), Culture)}. {(_sessions[_day].Any() ? string.Join(", ", _sessions[_day].Select(session => session.Title).Distinct()) : T("Este día no se jugó", "Nothing was played this day"))}" : Canvas.SelectedLabel;
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var day = _day;
            return deck => new CubeCalendar(deck, day);
        }

        private GameEntry? Main(DateTime day) => _sessions[day].GroupBy(session => session.GameId).Where(group => _games.ContainsKey(group.Key))
            .MaxBy(group => group.Sum(session => session.Duration?.TotalMinutes ?? 0)) is { } most ? _games[most.Key] : null;

        public override bool Turn(int step)
        {
            var month = _month.AddMonths(step);
            if (month > DateTime.Today || month.AddMonths(1) <= new DateTime(_first.Year, _first.Month, 1))
                return false;
            _month = month;
            _day = month.AddDays(Math.Min(_day.Day, DateTime.DaysInMonth(month.Year, month.Month)) - 1);
            if (Canvas.Selected.StartsWith('d'))
                Canvas.Choose("d" + _day.Day);
            return true;
        }

        public override void Draw(WiiCanvas canvas)
        {
            if (!canvas.Asleep && canvas.Selected.Length > 1 && canvas.Selected[0] == 'd' && int.TryParse(canvas.Selected[1..], out int chosen) && chosen <= DateTime.DaysInMonth(_month.Year, _month.Month))
                _day = _month.AddDays(chosen - 1);
            var played = Enumerable.Range(0, DateTime.DaysInMonth(_month.Year, _month.Month)).Select(day => _month.AddDays(day)).Where(day => _sessions[day].Any()).ToArray();
            var hours = TimeSpan.FromTicks(played.Sum(day => _sessions[day].Sum(session => session.Duration?.Ticks ?? 0)));
            string month = _month.ToString("MMMM", Culture);
            float wide = canvas.Text(110, 66, char.ToUpper(month[0]) + month[1..], 44, Colors.White, bold: true);
            canvas.Text(128 + wide, 70, _month.Year.ToString(), 28, Skin.Soft, bold: true);
            canvas.Text(966, 68, played.Length == 0 ? T("Sin partidas", "No sessions") : played.Length == 1 ? T($"{Screen.FormatPlayTime(hours)} en 1 día", $"{Screen.FormatPlayTime(hours)} on 1 day") : T($"{Screen.FormatPlayTime(hours)} en {played.Length} días", $"{Screen.FormatPlayTime(hours)} on {played.Length} days"), 24, Skin.Soft, WiiAlign.Right, bold: true);
            string[] week = T("Lun Mar Mié Jue Vie Sáb Dom", "Mon Tue Wed Thu Fri Sat Sun").Split(' ');
            for (int day = 0; day < 7; day++)
                canvas.Text(122 + day * 124, 122, week[day], 21, Skin.Soft, bold: true);
            int from = ((int)_month.DayOfWeek + 6) % 7, days = DateTime.DaysInMonth(_month.Year, _month.Month), lines = (from + days + 6) / 7;
            float tall = 564f / lines - 10;
            for (int index = 0; index < days; index++)
            {
                var date = _month.AddDays(index);
                var area = new Rect2(110 + (from + index) % 7 * 124, 144 + (from + index) / 7 * (tall + 10), 112, tall);
                string key = "d" + (index + 1);
                bool on = date == _day;
                float warm = canvas.Warm(key, canvas.Target(key, area, date.ToString("D", Culture), () => { if (Game is { } game) Deck.Launch(game); }, WiiCue.Label));
                canvas.Fill(area, 0, on ? Skin.Contrast ? new Color("404000") : Skin.I("5a6bff") : Skin.C("181e5c", 0.6f));
                canvas.Edge(area, 0, date == DateTime.Today ? 3 : 2, date == DateTime.Today ? Skin.Contrast ? Colors.Yellow : new Color("bff5df") : Skin.I("31408f"));
                if (warm > 0.02f || on)
                    canvas.Edge(area.Grow(3), 0, 5, Skin.Focus with { A = Math.Max(warm, on ? 0.5f : 0) });
                canvas.Text(area.Position.X + 9, area.Position.Y + 17, (index + 1).ToString(), 21, Colors.White, bold: true);
                // A block for each half hour or so, of the colour of its game.
                float y = area.End.Y - 8;
                foreach (var session in _sessions[date].Reverse())
                    for (int block = 0; block < Math.Max(1, (int)Math.Round((session.Duration?.TotalMinutes ?? 0) / 40)) && y > area.Position.Y + 14; block++)
                    {
                        canvas.Fill(new Rect2(area.End.X - 54, y - 8, 46, 8), 2, ConsoleDeck.Blank(session.Title).Lightened(0.35f));
                        y -= 11;
                    }
            }

            var side = new Rect2(1000, 108, 380, 600);
            Skin.Panel(canvas, side);
            canvas.Text(1024, 142, _day.ToString(T("d 'de' MMMM", "MMMM d"), Culture), 26, Skin.Soft, bold: true);
            if (Game is { } main)
            {
                var art = new Rect2(1024, 172, 332, 260);
                if (Deck.Wide(main) is { } picture)
                    canvas.Picture(picture, art);
                else
                    Tile(canvas, main, art, large: true);
                canvas.Edge(art, 0, 3, Skin.I("6d63d6"));
                canvas.Words(1024, 462, 332, main.Title, 30, Colors.White, 2, WiiAlign.Left, bold: true, gap: 1.15f);
                float y = 540;
                foreach (var group in _sessions[_day].GroupBy(session => session.Title).OrderByDescending(group => group.Sum(session => session.Duration?.Ticks ?? 0)).Take(4))
                {
                    long ticks = group.Sum(session => session.Duration?.Ticks ?? 0);
                    canvas.Text(1024, y, group.Key, 22, Skin.Soft, max: 210);
                    canvas.Text(1356, y, ticks > 0 ? Screen.FormatPlayTime(TimeSpan.FromTicks(ticks)) : T("Sin medir", "Not measured"), 22, Colors.White, WiiAlign.Right, bold: true, max: 116);
                    y += 34;
                }
            }
            else
                canvas.Words(1190, 390, 300, _sessions[_day].Any() ? string.Join(", ", _sessions[_day].Select(session => session.Title).Distinct()) : _day > DateTime.Today ? T("Todavía no ha llegado", "It has not come yet") : T("Este día no se jugó", "Nothing was played this day"), 26, Skin.Soft, 4);
            BackPlate(canvas, new Rect2(110, 734, 150, 48));
            Press(canvas, "before", new Rect2(560, 734, 200, 48), T("Mes anterior", "Previous month"), T("Mes anterior", "Previous month"), () => Turn(-1), cue: WiiCue.Page, size: 22);
            Press(canvas, "after", new Rect2(776, 734, 200, 48), T("Mes siguiente", "Next month"), T("Mes siguiente", "Next month"), () => Turn(1), cue: WiiCue.Page, size: 22);
        }
    }
}
