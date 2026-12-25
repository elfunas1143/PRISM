using Godot;
using ProjectLauncher.Core;

/// <summary>How the player looks in «Espectro», «Torres» and «Cubo»: each keeps its records in a way of its own.</summary>
public partial class ProfilesScreen
{
    /// <summary>The page of the player in the interfaces that share the frame of the consoles.</summary>
    private sealed class ConsoleMusic : ConsolePage, IMusicPage
    {
        public MusicRoom Room { get; }
        public ConsoleMusic(ConsoleDeck deck, MusicSpot spot) : base(deck) => Room = deck.Skin.Room(spot);
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var spot = Room.Spot;
            return deck => new ConsoleMusic(deck, spot);
        }

        public override void Backdrop(WiiCanvas canvas) => Room.Backdrop(canvas);
        public override void Draw(WiiCanvas canvas) => Room.Draw(canvas);
        public override void Entered() => Room.Entered();
        public override void Left() => Room.Left();
        public override void Tick(double delta) => Room.Tick(delta);
        public override bool Move(int x, int y) => Room.Move(x, y);
        public override bool Back() => Room.Back();
        public override bool Turn(int step) => Room.Turn(step);
        public override void Scroll(int step) => Room.Scroll(step);
        public override bool Extra() => Room.Extra();
        public override string? ExtraName => Room.ExtraName;
        public override string HintKey => Room.HintKey;
        public override string Spoken => Room.Spoken;
        public override Color? Hints => Room.InMenu ? Colors.White : (Room as ConsoleRoom)?.HintInk;
        public override ConsolePage? Special() => Room.InMenu ? null : (Room as ConsoleRoom)?.Special();
        public override string? SpecialName => Room.InMenu ? null : (Room as ConsoleRoom)?.SpecialName;
    }

    private abstract class ConsoleRoom(ConsoleDeck deck, MusicSpot spot, int columns, int rows, bool paged = false, bool across = false, int songs = 8) : MusicRoom(deck, spot, columns, rows, paged, across, songs)
    {
        protected ConsoleDeck Deck { get; } = deck;
        protected ConsoleSkin Skin => Deck.Skin;
        protected override Color Ink => Skin.Over;
        protected override Color Soft => Skin.OverSoft;
        protected override Color PanelInk => Skin.Ink;
        protected override Color PanelSoft => Skin.Soft;
        protected override Color Focus => Skin.Focus;
        protected override (Color Bed, string[] Fill, float Radius) Bar => Skin.Bar;
        public virtual Color? HintInk => null;
        public virtual ConsolePage? Special() => null;
        public virtual string? SpecialName => null;
        public override void Backdrop(WiiCanvas canvas) => Skin.Back(canvas);
        protected override void Panel(WiiCanvas canvas, Rect2 area) => Skin.Panel(canvas, area);
        protected override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on) => Skin.Row(canvas, area, warm, on);
        protected virtual Plate Role(string key) => key is "play" or "start" or "empty" ? Plate.Main : Plate.Usual;
        protected override Color Button(WiiCanvas canvas, Rect2 own, float warm, bool on, string key) => Skin.Button(canvas, own, warm, on, Role(key));

        /// <summary>The name of the record in front and what is known of it, in the middle.</summary>
        protected void Caption(WiiCanvas canvas, float x, float y, float width, float size = 38)
        {
            if (Chosen is not { } record)
                return;
            canvas.Text(x, y, record.Title, size, Ink, WiiAlign.Middle, bold: true, max: width);
            canvas.Text(x, y + size * 0.62f + 20, record.About, size * 0.6f, Soft, WiiAlign.Middle, max: width);
        }
    }

    // ---- «Espectro»: the memory card and the reader of discs ----------------------------------------------------------------

    private sealed class SpectrumRoom(ConsoleDeck deck, MusicSpot spot) : ConsoleRoom(deck, spot, 5, 4, songs: 9)
    {
        private SpectrumSkin Own => (SpectrumSkin)Skin;
        protected override string[] Extras => ["like", "list", "disc", "viewer"];
        public override ConsolePage? Special() => new SpectrumViewer(Deck);
        public override string? SpecialName => T("Visor de sonido", "Sound viewer");
        protected override float Rounding => 0;
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(350, 150, 280, 280), new(340, 444, 300, 190), new(680, 96, 690, 56), new(692, 186, 666, 540));
        protected override (string, Action, bool) OwnExtra(string key) => (T("Visor", "Viewer"), () => Deck.Open(new SpectrumViewer(Deck)), false);

        protected override Color Button(WiiCanvas canvas, Rect2 own, float warm, bool on, string key) => Skin.Button(canvas, own, warm, on, key switch
        {
            "play" => Plate.Red, "next" => Plate.Green, "previous" => Plate.Gold, "shuffle" or "repeat" => Plate.Blue, _ => Plate.Usual
        });

        protected override void DrawFrame(WiiCanvas canvas)
        {
            // The sections are the words of its menu, one under another.
            Tabs(canvas, (index, count) => new Rect2(26, 372 - count * 56 + index * 112, 280, 98), (area, name, on, warm) =>
            {
                using (canvas.Group(area.GetCenter().X, area.GetCenter().Y, on ? 1.06f : 0.9f + 0.05f * warm, alpha: on || Contrast ? 1 : 0.62f + 0.3f * warm))
                    Own.Splash(canvas, new Rect2(-area.Size / 2, area.Size), NameOf(name), Math.Min(31, 31 * 250 / canvas.Wide(NameOf(name).ToUpperInvariant(), 31, true)), name.Length, on ? 1 : warm);
                if (on)
                    canvas.Shape([new(area.End.X - 2, area.GetCenter().Y - 14), new(area.End.X + 20, area.GetCenter().Y), new(area.End.X - 2, area.GetCenter().Y + 14)], Focus);
            });
            Shoulders(canvas, new(132, 58), new(200, 58), Colors.White);
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            Panel(canvas, new Rect2(344, 40, 616, 56));
            canvas.Text(652, 68, "MEMORY CARD", 28, Colors.White, WiiAlign.Middle, bold: true);
            for (int turn = 0; turn < 2; turn++)
                for (int place = 0; place < Records.Room; place++)
                {
                    int index = Records.From + place;
                    var area = new Rect2(350 + place % 5 * 122, 118 + place / 5 * 152, 114, 114);
                    if (index >= Shown.Count)
                    {
                        if (turn == 0)
                            Square(area);
                        continue;
                    }
                    bool front = index == Records.At;
                    if (front != (turn == 1))
                        continue;
                    var record = Shown[index];
                    float warm = Place(canvas, index, area.Grow(4));
                    Square(area);
                    Sleeve(canvas, record, area.Grow(-3), 0);
                    if (Plays(record))
                    {
                        canvas.Fill(new Rect2(area.End.X - 40, area.End.Y - 40, 37, 37), 0, new Color("0a0a44"));
                        Beat(canvas, area.End.X - 21, area.End.Y - 21, 24, Skin.Focus);
                    }
                    if (warm > 0.02f)
                    {
                        bool lit = Host.Still || Clock * 4 % 2 < 1.3f;
                        canvas.Edge(area.Grow(4), 0, 8, Focus with { A = warm * (lit ? 1 : 0.55f) });
                    }
                }
            ScrollLine(canvas, Records, new Rect2(968, 118, 7, 570));
            if (Chosen is not { } chosen)
                return;
            Panel(canvas, new Rect2(1000, 40, 390, 648));
            Sleeve(canvas, chosen, new Rect2(1030, 70, 330, 330), 0);
            int lines = canvas.Words(1195, 442, 340, chosen.Title, 31, Colors.White, 3, bold: true, gap: 1.15f);
            canvas.Words(1195, 456 + lines * 36, 340, chosen.About, 22, Skin.Soft, 3);
            canvas.Text(1195, 654, $"{Records.At + 1} / {Records.Count}", 24, Focus, WiiAlign.Middle, bold: true);

            void Square(Rect2 area)
            {
                canvas.Fill(area, 0, Skin.C("050532", 0.6f));
                canvas.Edge(area, 0, 3, Skin.I("3a40b4"));
            }
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            // The reader: what number, what time, and the sound at both sides of the cover.
            Panel(canvas, new Rect2(344, 40, 1036, 128));
            canvas.Text(376, 72, T("CANCIÓN", "SONG"), 20, Skin.Soft, bold: true);
            canvas.Text(376, 122, Number.ToString("00"), 62, Focus, bold: true);
            canvas.Text(570, 72, T("TIEMPO", "TIME"), 20, Skin.Soft, bold: true);
            canvas.Text(570, 122, Elapsed, 62, Colors.White, bold: true);
            canvas.Text(850, 72, T("DURACIÓN", "LENGTH"), 20, Skin.Soft, bold: true);
            canvas.Text(850, 122, Length, 62, Skin.Soft, bold: true);
            canvas.Text(1354, 72, T("LECTOR DE CD", "CD PLAYER"), 20, Colors.White, WiiAlign.Right, bold: true);

            var levels = Levels(20);
            for (int band = 0; band < 20; band++)
            {
                bool left = band < 10;
                float x = left ? 346 + band * 21 : 1170 + (band - 10) * 21, tall = 10 + levels[left ? 9 - band : band] * 236;
                canvas.Fill(new Rect2(x, 456 - tall, 17, tall), 0, Contrast ? ["ffffff", "ffffff"] : ["ff28c8", "ffe14a@.4", "2be0d0"]);
            }
            var cover = new Rect2(580, 190, 266, 266);
            canvas.Fill(cover.Grow(7), 0, Skin.C("0a0a44"));
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", cover, 0);
            canvas.Edge(cover.Grow(7), 0, 3, Skin.I("6a74f0"));
            canvas.Words(866, 262, 290, PlayingTitle, 34, Colors.White, 3, WiiAlign.Left, bold: true, gap: 1.12f);
            canvas.Words(866, 392, 290, PlayingAbout, 21, Skin.Soft, 2, WiiAlign.Left);
            Seek(canvas, new Rect2(376, 490, 972, 18));
            Transport(canvas, 862, 572, 78, 34, 1.24f);
            ExtraRow(canvas, new Rect2(376, 640, 972, 52), size: 21);
            Volume(canvas, new Rect2(700, 726, 330, 14), Colors.White);
        }
    }

    // ---- «Torres»: a wheel of names between lights and cubes ---------------------------------------------------------------

    private sealed class TowersRoom(ConsoleDeck deck, MusicSpot spot) : ConsoleRoom(deck, spot, 1, 9)
    {
        private float _place = -1;
        private TowersSkin Own => (TowersSkin)Skin;
        protected override float Rounding => 4;
        protected override WiiAlign WordsAlign => WiiAlign.Left;
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(90, 150, 330, 330), new(90, 500, 400, 200), new(560, 142, 800, 56), new(572, 232, 778, 488));

        public override void Tick(double delta)
        {
            base.Tick(delta);
            _place = Host.Still || _place < 0 || Math.Abs(_place - Records.At) > 14 ? Records.At : Mathf.Lerp(Math.Clamp(_place, Records.At - 3, Records.At + 3), Records.At, 1 - MathF.Exp(-(float)delta * 10));
        }

        // Left and right go over several.
        protected override bool MoveRecord(int x, int y) => Leap(y, x * 6);

        public override void Backdrop(WiiCanvas canvas)
        {
            if (Contrast || Skin.Scene == 2)
            {
                base.Backdrop(canvas);
                return;
            }
            canvas.Fill(canvas.Full, 0, Skin.C("1b1a4a"));
            Light(canvas, 390, 400, 1100, 760, Skin.C("4c4aa0"));
            Light(canvas, 390, 400, 480, 480, Skin.C("7a78cc", 0.7f));
        }

        protected override void DrawFrame(WiiCanvas canvas)
        {
            // Words that float over the page, the chosen one lit.
            Tabs(canvas, (index, count) => new Rect2(130 + index * (1180f / count), 34, 1180f / count, 60), (area, name, on, warm) =>
            {
                var at = area.GetCenter();
                if (on && !Contrast)
                    Light(canvas, at.X, at.Y, 150, 44, Skin.I("2a8cff", 0.75f));
                canvas.Text(at.X, at.Y, NameOf(name), on ? 34 : 28, Contrast ? on ? Colors.Yellow : Colors.White : on ? Skin.I("9aeaff") : new Color("a7a9cf").Lerp(Colors.White, warm), WiiAlign.Middle, bold: on, max: area.Size.X - 20);
            });
            Shoulders(canvas, new(96, 64), new(1344, 64), Skin.Soft);
        }

        private void Cube(WiiCanvas canvas, float x, float y, float size, float phase, bool lit)
        {
            if (lit && !Contrast)
                Light(canvas, x, y, size * 1.8f, size * 1.8f, Skin.I("3cb4ff", 0.85f));
            Solid(canvas, x, y, size, 0.42f, Clock * 0.57f + phase, lit ? Skin.I("96f0ff", 0.85f) : new Color(1, 1, 1, 0.42f), lit ? Skin.I("1e82ff", 0.6f) : Skin.I("96a0d7", 0.16f), new Color(0.92f, 0.94f, 1, 0.85f));
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            if (Chosen is { } chosen)
            {
                float swing = Host.Still ? 0 : MathF.Sin(Clock * 0.9f) * 0.42f, wide = 340 * MathF.Cos(swing), side = MathF.Sin(swing) * 32;
                if (!Contrast)
                {
                    Light(canvas, 330, 590, 250, 50, new Color(0.05f, 0.04f, 0.16f, 0.8f));
                    Light(canvas, 330, 370, 330, 330, new Color(1, 1, 1, 0.25f));
                }
                canvas.Fill(new Rect2(side > 0 ? 330 - wide / 2 - side : 330 + wide / 2, 202, Math.Abs(side), 336), 0, ["e4e6f4", "8c8fb4"]);
                Sleeve(canvas, chosen, new Rect2(330 - wide / 2, 200, wide, 340), 0);
                Caption(canvas, 330, 632, 520, 34);
            }
            for (int index = Math.Max(0, (int)_place - 5); index < Math.Min(Shown.Count, (int)_place + 7); index++)
            {
                float off = index - _place, far = Math.Abs(off), seen = Math.Clamp(1.12f - far * 0.235f, 0, 1);
                if (seen <= 0.02f)
                    continue;
                // A wheel: what is far from the middle goes away from it.
                float y = 420 + off * 66 * (1 - far * 0.028f), x = 730 + far * far * 5;
                var record = Shown[index];
                float warm = Place(canvas, index, new Rect2(660, y - 31, 700, 62), pick: true);
                using var _ = canvas.Group(alpha: seen);
                if (warm > 0.02f)
                    if (Contrast)
                        canvas.Edge(new Rect2(660, y - 33, 700, 66), 6, 5, Colors.Yellow with { A = warm });
                    else
                        Light(canvas, 960, y, 420, 56, Skin.I("2a8cff", 0.55f * warm));
                Cube(canvas, x - 34, y, 34 + 10 * warm, index * 0.75f, Plays(record) || warm > 0.6f);
                canvas.Text(x + 14, y, record.Title, 31 + 8 * warm, warm > 0.5f ? Own.Gold : new Color("dfe0f6"), bold: warm > 0.5f, max: 1340 - x);
                if (Plays(record))
                    Beat(canvas, 1360, y, 26, Focus);
            }
            canvas.Text(1360, 742, $"{Records.At + 1} / {Records.Count}", 24, Skin.Soft, WiiAlign.Right);
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            var levels = Levels(16);
            for (int ray = 0; ray < 16; ray++)
            {
                float turn = (ray * 22.5f + 11) * MathF.PI / 180, quiet = Host.Still ? 0.5f : 0.5f + 0.5f * MathF.Sin(Clock * (1.4f + ray % 5 * 0.3f) + ray);
                float length = 225 + (Player.Playing ? levels[ray] * 110 : quiet * 26);
                using var _ = canvas.Group(390, 440, turn: turn);
                var (faint, tip) = Contrast ? (new Color("3a3a3a"), new Color("6a6a6a")) : (Skin.I("6c8cf0", 0.9f), Skin.I("a8c8ff"));
                canvas.Mesh([new(-5, 90), new(5, 90), new(13, length), new(0, length + 14), new(-13, length)], [faint with { A = 0 }, faint with { A = 0 }, faint, tip, faint]);
            }
            // The cubes go round with the song: the one lit is the part that sounds.
            int part = Player.LengthMs > 0 ? (int)(Player.PositionMs * 8 / Player.LengthMs) % 8 : 0;
            for (int cube = 0; cube < 8; cube++)
            {
                var at = new Vector2(390, 440) + Vector2.Right.Rotated((cube * 45 - 90) * MathF.PI / 180) * 250;
                Cube(canvas, at.X, at.Y, 50, cube * 0.75f, cube == part);
            }
            if (!Contrast)
                Light(canvas, 390, 440, 230, 230, new Color(0.8f, 0.87f, 1, 0.5f));
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", new Rect2(260, 310, 260, 260), 4);

            int lines = canvas.Words(740, 210, 620, PlayingTitle, 50, Own.Gold, 2, WiiAlign.Left, bold: true, gap: 1.1f);
            canvas.Text(740, 222 + lines * 55, PlayingAbout, 27, Colors.White, max: 620);
            canvas.Text(740, 424, Elapsed, 25, Colors.White);
            canvas.Text(1360, 424, Length, 25, Colors.White, WiiAlign.Right);
            Seek(canvas, new Rect2(740, 450, 620, 12));
            Transport(canvas, 1050, 538, 74, 30, 1.25f, 1.25f);
            ExtraRow(canvas, new Rect2(740, 618, 620, 54), size: 24);
            Volume(canvas, new Rect2(860, 724, 380, 12), Colors.White);
        }
    }

    // ---- «Cubo»: the records are the faces of a cube -----------------------------------------------------------------------

    private sealed class CubeRoom(ConsoleDeck deck, MusicSpot spot) : ConsoleRoom(deck, spot, 9, 1, across: true, songs: 9)
    {
        private float _place = -1;
        private Color Glow => Contrast ? Colors.Yellow : new("5dff9a");
        protected override Color Soft => Contrast ? Colors.White : new("8fd9b3");
        protected override Color PanelSoft => Soft;
        protected override Color Focus => Contrast ? Colors.Yellow : Colors.White;
        protected override float Rounding => 6;
        protected override Plate Role(string key) => key is "play" or "start" or "empty" ? Plate.Main : Plate.Usual;
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(200, 120, 330, 330), new(200, 476, 330, 200), new(600, 58, 770, 56), new(612, 148, 746, 576));

        public override void Tick(double delta)
        {
            base.Tick(delta);
            _place = Host.Still || _place < 0 || Math.Abs(_place - Records.At) > 4 ? Records.At : Mathf.Lerp(_place, Records.At, 1 - MathF.Exp(-(float)delta * 8));
        }

        // Up and down leap over the strip under the cube.
        protected override bool MoveRecord(int x, int y) => Leap(x, y * 5);

        public override void Backdrop(WiiCanvas canvas)
        {
            if (Contrast)
                base.Backdrop(canvas);
            else
                ((CubeSkin)Skin).Grid(canvas, new Color("010805"), new Color("0a4a30"), new Color("46ff96"));
        }

        protected override void Panel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Fill(area, 0, Contrast ? Colors.Black : new Color(0.01f, 0.1f, 0.065f, InMenu ? 0.97f : 0.78f));
            canvas.Edge(area, 0, 3, Contrast ? Colors.White : new Color("2f8c62"));
        }

        /// <summary>The letters of points of its player.</summary>
        private void Dots(WiiCanvas canvas, float x, float y, string text, float size, WiiAlign align = WiiAlign.Left, float max = 0)
        {
            var usual = canvas.Strong;
            if (!Contrast)
                canvas.Strong = ConsoleFont("Doto", 900);
            canvas.Text(x, y, text, size, Glow, align, bold: true, max: max);
            canvas.Strong = usual;
        }

        protected override void DrawFrame(WiiCanvas canvas)
        {
            // Small faces of the cube down the side.
            Tabs(canvas, (index, count) => new Rect2(44, 400 - count * 60 + index * 120, 92, 92), (area, name, on, warm) =>
            {
                var at = area.GetCenter();
                using (canvas.Group(at.X, at.Y, on ? 1 : 0.88f + 0.06f * warm))
                {
                    var own = new Rect2(-46, -46, 92, 92);
                    canvas.Fill(own, 12, Contrast ? on ? ["404000", "404000"] : ["000000", "000000"] : on ? ["3fe39a", "158a55"] : ["1d6b49", "0c2f22"]);
                    canvas.Edge(own, 12, on ? 5 : 3, on ? Focus : new Color("7dffb9", 0.7f));
                    PlayerGlyph(canvas, IconOf(name), 46, Colors.White);
                }
                canvas.Text(at.X, area.End.Y + 14, NameOf(name), 19, on ? Colors.White : Soft, WiiAlign.Middle, bold: on, max: 160);
            });
            Shoulders(canvas, new(62, 48), new(120, 48), Soft);
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            const float x = 790, y = 330, half = 158;
            float tilt = 0.2f + (Host.Still ? 0 : 0.035f * MathF.Sin(Clock * 0.8f)), sway = Host.Still ? 0.3f : 0.3f + 0.05f * MathF.Sin(Clock * 0.6f);
            Vector2 At(Vector3 point)
            {
                point = point.Rotated(Vector3.Right, tilt);
                float near = 1000 / (1000 - point.Z);
                return new(x + point.X * near, y + point.Y * near);
            }
            if (!Contrast)
                Light(canvas, x, y + 20, 460, 380, new Color(0.3f, 1, 0.65f, 0.28f));
            int middle = (int)MathF.Round(_place);
            foreach (int index in Enumerable.Range(middle - 1, 3).OrderBy(index => MathF.Cos((index - _place) * MathF.PI / 2 + sway)))
            {
                float turn = (index - _place) * MathF.PI / 2 + sway;
                Vector3 Corner(float across, float down) => new Vector3((across * 2 - 1) * half, (down * 2 - 1) * half, half).Rotated(Vector3.Up, turn);
                Vector2[] face = [At(Corner(0, 0)), At(Corner(1, 0)), At(Corner(1, 1)), At(Corner(0, 1))];
                if ((face[1] - face[0]).Cross(face[3] - face[0]) < 1)
                    continue;
                float light = 0.42f + 0.58f * Math.Max(0, MathF.Cos(turn));
                if (index >= 0 && index < Shown.Count)
                {
                    var record = Shown[index];
                    var art = Cover(record);
                    canvas.Shape(face, Contrast ? new Color("222222") : Blank(record.Title).Darkened(1 - light));
                    if (art is not null)
                        canvas.Wall(art, (across, down) => At(Corner(across, down)), new Color(light, light, light));
                    else
                        using (canvas.Group((face[0].X + face[2].X) / 2, (face[0].Y + face[2].Y) / 2))
                            PlayerGlyph(canvas, record.Icon, 130, Colors.White);
                }
                else
                    canvas.Mesh(face, [new(0.3f, 1, 0.65f, 0.16f), new(0.3f, 1, 0.65f, 0.05f), new(0.3f, 1, 0.65f, 0.16f), new(0.3f, 1, 0.65f, 0.05f)]);
                canvas.Line([.. face, face[0]], 4, Contrast ? Colors.White : new Color(0.75f, 1, 0.88f, 0.8f));
            }
            // The glass on top.
            Vector2[] top = [.. new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(corner => At(new Vector3(corner.Item1 * half, -half, corner.Item2 * half).Rotated(Vector3.Up, sway + (middle - _place) * MathF.PI / 2)))];
            canvas.Mesh(top, [new(0.5f, 1, 0.8f, 0.55f), new(0.2f, 0.7f, 0.5f, 0.5f), new(0.5f, 1, 0.8f, 0.7f), new(0.2f, 0.7f, 0.5f, 0.5f)]);
            canvas.Line([.. top, top[0]], 4, Contrast ? Colors.White : new Color(0.75f, 1, 0.88f, 0.8f));

            foreach (int side in new[] { -1, 1 })
                if (Records.At + side >= 0 && Records.At + side < Shown.Count)
                {
                    float at = x + side * (400 + (Host.Still ? 0 : 5 * MathF.Sin(Clock * 3)));
                    canvas.Shape([new(at - 12 * side, y - 28), new(at + 16 * side, y), new(at - 12 * side, y + 28)], Glow);
                }
            Dots(canvas, x, 578, Chosen?.Title ?? "", 44, WiiAlign.Middle, 1080);
            canvas.Text(x, 626, Chosen?.About ?? "", 24, Colors.White, WiiAlign.Middle, max: 1000);
            float left = x - Math.Min(Shown.Count, 9) * 45;
            for (int index = Records.From; index < Records.Until; index++)
            {
                var area = new Rect2(left + (index - Records.From) * 90 + 6, 662, 78, 78);
                float warm = Place(canvas, index, area, pick: true);
                Sleeve(canvas, Shown[index], area, 4);
                canvas.Edge(area.Grow(warm * 4), 5, 2 + 4 * warm, warm > 0.02f ? Focus : new Color("2f8c62"));
                if (!Plays(Shown[index]))
                    continue;
                canvas.Fill(new Rect2(area.End.X - 32, area.End.Y - 32, 30, 30), 3, new Color("06301f"));
                Beat(canvas, area.End.X - 17, area.End.Y - 17, 18, Glow);
            }
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            Dots(canvas, 220, 96, PlayingTitle, 60, max: 1150);
            canvas.Text(222, 152, PlayingAbout, 26, Colors.White, bold: true, max: 1140);
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", new Rect2(220, 200, 270, 270), 4);
            canvas.Edge(new Rect2(220, 200, 270, 270), 4, 3, new Color("7dffb9"));
            var levels = Levels(14);
            for (int column = 0; column < 14; column++)
                for (int block = 0; block < 9; block++)
                {
                    bool on = block < Math.Max(1, (int)MathF.Round(levels[column] * 9));
                    canvas.Fill(new Rect2(526 + column * 60.5f, 446 - block * 30, 52, 24), 0, on ? Glow.Lerp(new Color("e8ff70"), block / 12f) : new Color(0.27f, 0.94f, 0.55f, 0.09f));
                }
            Dots(canvas, 220, 514, Elapsed, 40);
            Dots(canvas, 1370, 514, Length, 40, WiiAlign.Right);
            Seek(canvas, new Rect2(380, 506, 828, 18));
            Transport(canvas, 795, 588, 76, 30, 1.24f);
            ExtraRow(canvas, new Rect2(420, 654, 750, 52), size: 23);
            Volume(canvas, new Rect2(640, 734, 310, 14), Colors.White);
        }
    }
}
