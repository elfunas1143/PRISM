using Godot;
using ProjectLauncher.Core;

/// <summary>How the player looks in «Plaza», «Nave», «Burbujas», «Espiral» and «Canales».</summary>
public partial class ProfilesScreen
{
    // ---- «Plaza»: squares, what is said of them and the people below ------------------------------------------------------

    private sealed class PlazaRoom(ConsoleDeck deck, MusicSpot spot) : ConsoleRoom(deck, spot, 6, 2, paged: true, songs: 9)
    {
        private PlazaSkin Own => (PlazaSkin)Skin;
        protected override float Rounding => 26;
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(110, 60, 330, 330), new(90, 414, 370, 200), new(520, 34, 840, 58), new(532, 122, 816, 530));

        protected override void DrawFrame(WiiCanvas canvas)
        {
            // The icons of its foot, each with its colour.
            var full = canvas.Full;
            canvas.Fill(new Rect2(full.Position.X, 684, full.Size.X, full.End.Y - 684), 0, Contrast ? ["000000", "000000"] : Skin.Scene == 1 ? ["2c3238", "1b2024"] : ["ffffff", "e1e7ea"]);
            string[] tones = ["0e8f84", "d9730c", "7a4fc0", "d6322f", "0d86c8"];
            Tabs(canvas, (index, count) => new Rect2(720 - count * 112 + index * 224, 694, 212, 70), (area, name, on, warm) =>
            {
                int at = Array.IndexOf(["now", "soundtracks", "albums", "playlists", "queue"], name);
                if (on)
                {
                    canvas.Fill(area, 20, Contrast ? new Color("404000") : Skin.I("14b4dc"));
                    canvas.Shape([new(area.GetCenter().X - 13, area.Position.Y + 1), new(area.GetCenter().X, area.Position.Y - 12), new(area.GetCenter().X + 13, area.Position.Y + 1)], Contrast ? Colors.Yellow : Skin.I("14b4dc"));
                }
                else if (warm > 0.02f)
                    canvas.Fill(area, 20, new Color(Skin.Focus, 0.2f * warm));
                if (Contrast)
                {
                    canvas.Text(area.GetCenter().X, area.GetCenter().Y, NameOf(name), 23, Colors.White, WiiAlign.Middle, bold: true, max: 200);
                    return;
                }
                using (canvas.Group(area.Position.X + 38, area.GetCenter().Y))
                    PlayerGlyph(canvas, IconOf(name), 34, on || Contrast ? Colors.White : Skin.Scene == 1 ? new Color(tones[at]).Lightened(0.4f) : new Color(tones[at]));
                canvas.Text(area.Position.X + 66, area.GetCenter().Y, NameOf(name), 23, on ? Colors.White : Skin.Over, bold: true, max: 138);
            });
            Shoulders(canvas, new(110, 729), new(1330, 729), Skin.OverSoft);
        }

        /// <summary>The people of the square, who dance with the sound.</summary>
        private void Crowd(WiiCanvas canvas, float y, float size, int lines)
        {
            var levels = Levels(12);
            var full = canvas.Full;
            for (int line = 0; line < lines; line++)
                for (int person = 0; person < 19; person++)
                {
                    int one = line * 19 + person;
                    if (ConsoleDrawing("person" + (one * 5 + line * 3) % 8) is not { } drawing)
                        continue;
                    float jump = Player.Playing && !Host.Still ? Math.Abs(MathF.Sin(Clock * 5.2f + one * 1.3f)) * (6 + levels[one * 7 % 12] * 34) : 0;
                    float x = full.Position.X + (person + 0.5f + line % 2 * 0.4f) * full.Size.X / 19, foot = y + line * size * 0.42f + one * 13 % 9;
                    if (!Contrast)
                        Light(canvas, x, foot + size / 2, size * 0.36f, size * 0.1f, new Color(0, 0, 0, 0.32f));
                    canvas.Fit(drawing, new Rect2(x - size / 2, foot - size / 2 - jump, size, size));
                }
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            Crowd(canvas, 590, 90, 2);
            int slot = Records.At - Records.From;
            float over = 235 + slot % 6 * 194;
            var bubble = new Rect2(250, 26, 940, 112);
            canvas.Shadow(bubble, 40, 12, 0.24f, 5);
            var paper = Contrast ? Colors.Black : Colors.White;
            canvas.Fill(bubble, 40, paper);
            float tail = Math.Clamp(over, 320, 1120);
            canvas.Shape([new(tail - 20, 136), new(tail + 20, 136), new(tail + Math.Clamp(over - tail, -30, 30), 166)], paper);
            if (Contrast)
                canvas.Edge(bubble, 40, 3, Colors.White);
            canvas.Text(720, 66, Chosen?.Title ?? "", 36, Skin.Ink, WiiAlign.Middle, bold: true, max: 860);
            canvas.Text(720, 108, Chosen?.About ?? "", 23, Skin.Soft, WiiAlign.Middle, max: 860);
            for (int turn = 0; turn < 2; turn++)
                for (int place = 0; place < 12; place++)
                {
                    int index = Records.From + place;
                    var area = new Rect2(147 + place % 6 * 194, 176 + place / 6 * 190, 176, 176);
                    if (index >= Shown.Count)
                    {
                        if (turn == 0)
                            canvas.Edge(area, 28, 3, Contrast ? Colors.DimGray : new Color(1, 1, 1, Skin.Scene == 1 ? 0.25f : 0.9f));
                        continue;
                    }
                    if (index == Records.At != (turn == 1))
                        continue;
                    var record = Shown[index];
                    float warm = Place(canvas, index, area);
                    using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.07f * warm);
                    Own.Icon(canvas, new Rect2(-88, -88, 176, 176), inside => Sleeve(canvas, record, inside, 20), warm, 28);
                    if (!Plays(record))
                        continue;
                    canvas.Dot(64, 64, 26, Contrast ? Colors.Black : Skin.I("0d93b8"));
                    Beat(canvas, 64, 62, 24, Colors.White);
                }
            for (int page = 0; Records.Pages > 1 && page < Records.Pages && Records.Pages < 30; page++)
                canvas.Fill(new Rect2(1366, 358 - Records.Pages * 13 + page * 26, 16, 16), 5, page == Records.Page ? Skin.Focus : new Color("a9b4bb"));
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            Crowd(canvas, 578, 98, 2);
            using (canvas.Group(275, 235))
                Own.Icon(canvas, new Rect2(-185, -185, 370, 370), inside => Art(canvas, PlayingArt, Player.Album?.Title ?? "", inside, 40), 0, 48);
            canvas.Text(275, 458, T($"Canción {Number} de {Player.Queue.Tracks.Count}", $"Song {Number} of {Player.Queue.Tracks.Count}"), 23, Skin.OverSoft, WiiAlign.Middle);
            canvas.Text(530, 74, PlayingTitle, 48, Skin.Over, bold: true, max: 830);
            canvas.Text(530, 126, PlayingAbout, 26, Skin.OverSoft, max: 830);
            Seek(canvas, new Rect2(530, 172, 830, 18));
            canvas.Text(530, 214, Elapsed, 24, Skin.Over, bold: true);
            canvas.Text(1360, 214, Length, 24, Skin.Over, WiiAlign.Right, bold: true);
            Transport(canvas, 945, 296, 88, 26, 1.24f, 1.2f);
            ExtraRow(canvas, new Rect2(530, 382, 830, 62), size: 25);
            Volume(canvas, new Rect2(640, 484, 610, 16), Skin.Over);
        }
    }

    // ---- «Nave»: the records are planets on the way ------------------------------------------------------------------------

    private sealed class ShipRoom(ConsoleDeck deck, MusicSpot spot) : ConsoleRoom(deck, spot, 9, 1, across: true, songs: 9)
    {
        private float _place = -1, _jump;
        private ShipSkin Own => (ShipSkin)Skin;
        protected override float Rounding => 12;
        protected override float Raise => 150;
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(110, 60, 310, 310), new(80, 396, 370, 190), new(520, 36, 840, 60), new(532, 126, 816, 520));
        protected override Plate Role(string key) => key is "play" or "start" or "empty" ? Plate.Main : key is "previous" or "next" ? Plate.Gold : key is "shuffle" or "repeat" ? Plate.Blue : Plate.Second;
        protected override bool MoveRecord(int x, int y) => Leap(x - y, 0);

        public override void Left() => Own.Speed = 0;

        public override void Tick(double delta)
        {
            base.Tick(delta);
            float before = _place;
            _place = Host.Still || _place < 0 || Math.Abs(_place - Records.At) > 6 ? Records.At : Mathf.Lerp(Math.Clamp(_place, Records.At - 4, Records.At + 0.9f), Records.At, 1 - MathF.Exp(-(float)delta * 6));
            _jump = Mathf.Lerp(_jump, Math.Clamp(Math.Abs(_place - before) / Math.Max(0.001f, (float)delta) * 0.3f, 0, 1), 1 - MathF.Exp(-(float)delta * 8));
            Own.Speed = Host.Still ? 0 : OnRecords ? _jump * 0.8f : Player.Playing ? 0.3f : 0;
        }

        protected override void DrawFrame(WiiCanvas canvas)
        {
            Own.Craft(canvas, "hull", 560);
            // The buttons of the dashboard.
            Tabs(canvas, (index, count) => new Rect2(720 - count * 114 + index * 228, 692, 214, 60), (area, name, on, warm) =>
            {
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y);
                var ink = Skin.Button(canvas, new Rect2(-area.Size / 2, area.Size), warm, on, Plate.Second);
                if (Contrast)
                {
                    canvas.Text(0, 0, NameOf(name), 27, ink, WiiAlign.Middle, bold: true, max: 200);
                    return;
                }
                using (canvas.Group(-78, 0))
                    PlayerGlyph(canvas, IconOf(name), 28, ink);
                canvas.Text(10, 0, NameOf(name), 27, ink, WiiAlign.Middle, bold: true, max: 146);
            });
            Shoulders(canvas, new(100, 722), new(1340, 722), Contrast ? Colors.White : new Color("0a1630"));
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            // From the farthest to the nearest: the ones to come get small in the distance, the ones gone pass by the left.
            for (int index = Math.Min(Shown.Count - 1, (int)_place + 6); index >= Math.Max(0, (int)_place - 1); index--)
            {
                float off = index - _place, scale = off >= 0 ? MathF.Pow(0.6f, off) : 1 - off * 0.7f, seen = off >= 0 ? Math.Clamp(6 - off, 0, 1) : Math.Clamp(1 + off * 0.86f, 0, 1);
                if (seen <= 0.02f)
                    continue;
                float x = off >= 0 ? 560 + 760 * (1 - scale) : 560 + off * 620, y = off >= 0 ? 292 - 190 * (1 - scale) + (index % 2 == 0 ? 26 : -20) * Math.Min(1, off) : 292 - off * 60, radius = 194 * scale;
                var record = Shown[index];
                float warm = Place(canvas, index, new Rect2(x - radius, y - radius, radius * 2, radius * 2), pick: true);
                using var _ = canvas.Group(alpha: seen);
                if (!Contrast)
                    Light(canvas, x, y, radius * 1.7f, radius * 1.7f, Skin.I("6fb4ff", 0.35f));
                bool ringed = Plays(record);
                if (ringed)
                    Belt(true);
                Orb(canvas, record, x, y, radius);
                if (!Contrast)
                    Rounded(canvas, x, y, radius, bubble: false);
                if (ringed)
                    Belt(false);
                if (warm > 0.02f)
                    canvas.Ring(x, y, radius + 9, 5, Focus with { A = warm });

                // The planet whose music sounds has a belt that moves with it.
                void Belt(bool far)
                {
                    var line = new Vector2[37];
                    for (int step = 0; step < 37; step++)
                    {
                        float turn = step / 36f * MathF.PI + (far ? MathF.PI : 0);
                        line[step] = new Vector2(x, y) + new Vector2(MathF.Cos(turn) * radius * 1.44f, MathF.Sin(turn) * radius * 0.36f).Rotated(-0.24f + (Host.Still ? 0 : 0.03f * MathF.Sin(Clock * 2)));
                    }
                    canvas.Line(line, 15 * scale, Contrast ? Colors.Yellow : new Color("ffd45a", 0.75f));
                    canvas.Line(line, 5 * scale, Colors.White);
                }
            }
            Own.Display(canvas, 588);
            canvas.Text(720, 570, Chosen?.Title ?? "", 40, Own.OnDisplay, WiiAlign.Middle, bold: true, max: 560);
            canvas.Text(720, 614, Chosen?.About ?? "", 25, Own.OnDisplay, WiiAlign.Middle, max: 470);
            canvas.Text(1360, 64, $"{Records.At + 1} / {Records.Count}", 34, Colors.White, WiiAlign.Right, bold: true);
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            var levels = Levels(6);
            Own.Dome(canvas, 34, levels[1]);
            Own.Dome(canvas, 1076, levels[4]);
            if (!Contrast)
                Light(canvas, 200, 160, 260, 230, Skin.I("78dcff", 0.4f));
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", new Rect2(84, 40, 232, 232), 12);
            canvas.Text(360, 84, PlayingTitle, 56, Colors.White, bold: true, max: 1000);
            canvas.Text(360, 142, PlayingAbout, 30, Skin.Soft, max: 1000);
            Own.Display(canvas, 260);
            foreach (var (x, name, value) in new[] { (530f, T("CANCIÓN", "SONG"), Number.ToString("00")), (720f, T("TIEMPO", "TIME"), Elapsed), (915f, T("DURACIÓN", "LENGTH"), Length) })
            {
                canvas.Text(x, 229, name, 21, Own.OnDisplay, WiiAlign.Middle, bold: true);
                canvas.Text(x, 270, value, 50, Own.OnDisplay, WiiAlign.Middle, bold: true);
            }
            Panel(canvas, new Rect2(388, 346, 664, 324));
            Seek(canvas, new Rect2(430, 372, 580, 18));
            Transport(canvas, 720, 458, 78, 22, 1.24f, 1.18f);
            ExtraRow(canvas, new Rect2(416, 534, 608, 58), 12, 26);
            Volume(canvas, new Rect2(500, 626, 440, 16), Colors.White);
        }
    }

    // ---- «Burbujas»: each record in a bubble --------------------------------------------------------------------------------

    private sealed class BubblesRoom(ConsoleDeck deck, MusicSpot spot) : ConsoleRoom(deck, spot, 10, 1, paged: true, songs: 9)
    {
        // Three, four and three, as its bubbles are placed.
        private static readonly int[] Starts = [0, 3, 7, 10];
        protected override float Rounding => 14;
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(110, 176, 330, 330), new(90, 528, 370, 190), new(520, 164, 840, 58), new(532, 252, 816, 486));

        public override void Backdrop(WiiCanvas canvas)
        {
            if (Contrast)
            {
                base.Backdrop(canvas);
                return;
            }
            canvas.Fill(canvas.Full, 0, Skin.S("3a1a86", "20115a@.6", "0d0730"));
            Light(canvas, 320, 300, 700, 520, Skin.I("7a4ad0", 0.4f));
            if (Now)
                return;
            for (int bubble = 0; bubble < 12; bubble++)
            {
                float size = 24 + bubble * 53 % 70, y = 860 - (Clock * (10 + bubble % 5 * 4) + bubble * 137) % 1000, x = canvas.Full.Position.X + bubble * 271 % 1440 / 1440f * canvas.Full.Size.X + MathF.Sin(Clock * 0.4f + bubble) * 22;
                canvas.Dot(x, y, size, new Color(1, 1, 1, 0.035f));
                canvas.Ring(x, y, size, 2, new Color(1, 1, 1, 0.12f));
            }
        }

        protected override void DrawFrame(WiiCanvas canvas)
        {
            ((BubblesSkin)Skin).Strip(canvas);
            string[] tones = ["127fd0", "2f9a4a", "d9730c", "c03a8a", "6a52d8"];
            Tabs(canvas, (index, count) => new Rect2(720 - count * 88 + index * 176, 52, 176, 100), (area, name, on, warm) =>
            {
                int at = Array.IndexOf(["now", "soundtracks", "albums", "playlists", "queue"], name);
                var middle = new Vector2(area.GetCenter().X, 88);
                using (canvas.Group(middle.X, middle.Y, on ? 1.12f : 0.92f + 0.06f * warm))
                {
                    canvas.Dot(0, 0, 32, Contrast ? on ? new Color("404000") : Colors.Black : new Color(tones[at]).Lerp(Colors.Black, on ? 0 : 0.3f));
                    if (!Contrast)
                        Rounded(canvas, 0, 0, 32, bubble: true);
                    if (on)
                        canvas.Ring(0, 0, 37, 4, Focus);
                    PlayerGlyph(canvas, IconOf(name), 32, Colors.White);
                }
                canvas.Text(middle.X, 141, NameOf(name), 21, on ? Colors.White : Skin.Soft, WiiAlign.Middle, bold: on, max: 168);
            });
            Shoulders(canvas, new(720 - 88 * 5 - 60, 88), new(720 + 88 * 5 + 60, 88), Skin.Soft);
        }

        protected override bool MoveRecord(int x, int y)
        {
            int slot = Records.At % 10, row = slot < 3 ? 0 : slot < 7 ? 1 : 2, to = Records.At + x;
            if (y != 0)
            {
                // Half a place to one side or the other, and past the last row to the next page.
                float across = slot - Starts[row] - (Starts[row + 1] - Starts[row] - 1) / 2f;
                int next = row + y, page = Records.At / 10;
                (next, page) = next < 0 ? (2, page - 1) : next > 2 ? (0, page + 1) : (next, page);
                if (page < 0 || page * 10 >= Records.Count)
                    return false;
                int wide = Starts[next + 1] - Starts[next], first = page * 10 + Starts[next];
                if (first >= Records.Count && page == Records.At / 10)
                    return false;
                to = Math.Min(Records.Count - 1, first + Math.Clamp((int)MathF.Floor(across + (wide - 1) / 2f + 0.5f), 0, wide - 1));
            }
            if (to < 0 || to >= Records.Count || to == Records.At)
                return false;
            Records.Take(to);
            return true;
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            for (int index = Records.From; index < Records.Until; index++)
            {
                int slot = index - Records.From, row = slot < 3 ? 0 : slot < 7 ? 1 : 2, wide = Starts[row + 1] - Starts[row];
                float x = 720 + (slot - Starts[row] - (wide - 1) / 2f) * 236, y = 226 + row * 163 + (Host.Still ? 0 : MathF.Sin(Clock * 1.1f + slot * 1.7f) * 4);
                var record = Shown[index];
                float warm = Place(canvas, index, new Rect2(x - 66, y - 66, 132, 132));
                using (canvas.Group(x, y, 1 + 0.13f * warm))
                {
                    if (!Contrast)
                        Light(canvas, 0, 8, 100, 100, warm > 0.02f ? Skin.I("8fdcff", 0.3f + 0.4f * warm) : new Color(0, 0, 0, 0.35f));
                    Orb(canvas, record, 0, 0, 62);
                    if (!Contrast)
                        Rounded(canvas, 0, 0, 62, bubble: true);
                    canvas.Ring(0, 0, 63 + 4 * warm, 2 + 3 * warm, warm > 0.02f ? Focus : new Color(1, 1, 1, 0.6f));
                    if (Plays(record))
                    {
                        canvas.Dot(46, 44, 20, Contrast ? Colors.Black : Skin.I("127fd0"));
                        Beat(canvas, 46, 42, 19, Colors.White);
                    }
                }
                if (warm < 0.5f)
                    canvas.Text(x, y + 84, record.Title, 20, Skin.Soft, WiiAlign.Middle, max: 216);
            }
            Caption(canvas, 720, 696, 1100, 36);
            for (int page = 0; Records.Pages > 1 && page < Records.Pages && Records.Pages < 26; page++)
                canvas.Dot(1396, 420 - Records.Pages * 11 + page * 22, page == Records.Page ? 8 : 5, page == Records.Page ? Colors.White : new Color(1, 1, 1, 0.45f));
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            var levels = Levels(30);
            var full = canvas.Full;
            float wide = full.Size.X / 30;
            for (int bar = 0; bar < 30; bar++)
                canvas.Fill(new Rect2(full.Position.X + bar * wide + 6, full.End.Y - 20 - levels[bar] * 300, wide - 12, 20 + levels[bar] * 300), 14, Contrast ? ["333333", "333333"] : ["aae6ff50", "aae6ff08"]);
            var cover = new Rect2(110, 180, 420, 420);
            canvas.Shadow(cover, 14, 26, 0.6f, 14);
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", cover, 14);
            if (PlayingArt is { } art && !Contrast && Math.Abs(art.GetWidth() / (float)art.GetHeight() - 1) < 0.08f)
                for (int slice = 0; slice < 9; slice++)
                    // Its reflection, line by line until it is gone.
                    using (canvas.Group(320, 608 + slice * 9, tall: -1))
                        canvas.Region(art, new Rect2(-210, -9, 420, 9), new Rect2(0, art.GetHeight() * (1 - (slice + 1) * 9 / 420f), art.GetWidth(), art.GetHeight() * 9 / 420f), new Color(1, 1, 1, 0.34f * (1 - slice / 9f)));
            int lines = canvas.Words(600, 222, 760, PlayingTitle, 46, Colors.White, 2, WiiAlign.Left, bold: true, gap: 1.12f);
            canvas.Text(600, 232 + lines * 52, PlayingAbout, 26, Skin.Soft, max: 760);
            canvas.Text(600, 400, Elapsed, 24, Colors.White);
            canvas.Text(1360, 400, Length, 24, Colors.White, WiiAlign.Right);
            Seek(canvas, new Rect2(600, 428, 760, 14));
            Transport(canvas, 980, 518, 86, 34, 1.3f);
            ExtraRow(canvas, new Rect2(600, 606, 760, 56), size: 23);
            Volume(canvas, new Rect2(700, 712, 560, 14), Colors.White);
        }
    }

    // ---- «Espiral»: a ring of records that turns ----------------------------------------------------------------------------

    private sealed class SpiralMusic : SpiralPage, IMusicPage
    {
        public MusicRoom Room { get; }
        public SpiralMusic(SpiralDeck deck, MusicSpot? spot = null) : base(deck) => Room = new SpiralRoom(deck, spot ?? new());

        public override Func<SpiralDeck, SpiralPage> Again()
        {
            var (spot, origin) = (Room.Spot, Origin);
            return deck => new SpiralMusic(deck, spot) { Origin = origin };
        }

        public override void Draw(WiiCanvas canvas) => Room.Draw(canvas);
        public override void Entered() => Room.Entered();
        public override void Tick(double delta) => Room.Tick(delta);
        public override bool Move(int x, int y) => Room.Move(x, y) || y < 0 && CardOpens && Go("card");
        public override bool Back() => Room.Back();
        public override bool Turn(int step) => Room.Turn(step);
        public override void Scroll(int step) => Room.Scroll(step);
        public override bool Extra() => Room.Extra();
        public override string? ExtraName => Room.ExtraName;
        public override string HintKey => Room.HintKey;
        public override string Spoken => Room.Spoken;
        public override bool CardOpens => !Room.InMenu;
        public override bool Black => Room.InMenu;
    }

    private sealed class SpiralRoom(SpiralDeck deck, MusicSpot spot) : MusicRoom(deck, spot, 7, 1, across: true, songs: 9)
    {
        private float _place = -1;
        private SpiralInk Own => deck.Ink;
        protected override Color Ink => Own.OnSky;
        protected override Color Soft => Own.OnSky;
        protected override Color PanelInk => Own.Ink;
        protected override Color PanelSoft => Own.Soft;
        protected override Color Focus => Own.Focus;
        protected override float Rounding => 30;
        protected override (Color, string[], float) Bar => (Own.Contrast ? Colors.DimGray : new Color(Own.Ink, 0.22f), SpiralInk.Cyan, 9);
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(110, 196, 320, 320), new(80, 540, 380, 190), new(520, 186, 840, 58), new(532, 274, 816, 472));
        protected override bool MoveRecord(int x, int y) => Leap(x, y * 5);
        public override void Backdrop(WiiCanvas canvas) { }

        public override void Tick(double delta)
        {
            base.Tick(delta);
            _place = Host.Still || _place < 0 || Math.Abs(_place - Records.At) > 8 ? Records.At : Mathf.Lerp(Math.Clamp(_place, Records.At - 3, Records.At + 3), Records.At, 1 - MathF.Exp(-(float)delta * 8));
        }

        protected override void Panel(WiiCanvas canvas, Rect2 area)
        {
            if (InMenu && !Contrast)
                canvas.Fill(area, 34, new Color("f4f6fd"));
            deck.Glass(canvas, area);
        }

        private string[] Tone(string key) => key switch { "play" or "start" or "empty" => SpiralInk.Orange, "previous" or "next" => SpiralInk.Cyan, "shuffle" or "repeat" => SpiralInk.Lilac, "like" => SpiralInk.Pink, "list" or "mix" or "save" => SpiralInk.Green, "disc" => SpiralInk.Cyan, _ => SpiralInk.Lilac };

        protected override Color Button(WiiCanvas canvas, Rect2 own, float warm, bool on, string key)
        {
            deck.DrawPill(canvas, own, "", on ? key == "like" ? SpiralInk.Pink : SpiralInk.Green : Tone(key), 20, warm, on);
            return Colors.White;
        }

        protected override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            float round = Math.Min(23, area.Size.Y / 2);
            if (on)
                canvas.Fill(area, round, Contrast ? ["404000", "404000"] : SpiralInk.Cyan);
            else if (warm > 0.02f && !Contrast)
                canvas.Fill(area, round, new Color(1, 1, 1, 0.8f * warm));
            if (warm > 0.02f)
                canvas.Edge(area.Grow(-2), round - 2, 4, Focus with { A = warm });
            return on && !Contrast ? new Color("072f3d") : Own.Ink;
        }

        protected override void DrawFrame(WiiCanvas canvas)
        {
            deck.Strip(canvas, T("Música", "Music"));
            // The capsules under the strip, clear of the card of the corner.
            Tabs(canvas, (index, count) => new Rect2(720 - count * 106 + index * 212, 114, 200, 48), (area, name, on, warm) =>
            {
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, on ? 1.04f : 1);
                deck.DrawPill(canvas, new Rect2(-area.Size / 2, area.Size), NameOf(name), on ? SpiralInk.Orange : SpiralInk.White, 23, on ? 0 : warm * 0.8f);
                if (on && Contrast)
                    canvas.Edge(new Rect2(-area.Size / 2, area.Size).Grow(3), 27, 5, Colors.Yellow);
            });
            Shoulders(canvas, new(158, 138), new(1282, 138), Own.OnSky);
        }

        private void Spiral(WiiCanvas canvas, float x, float y, float size, float width, Color colour)
        {
            var line = new Vector2[110];
            float turn = Clock * (Player.Playing ? 0.8f : 0.18f);
            for (int step = 0; step < line.Length; step++)
                line[step] = new Vector2(x, y) + Vector2.Right.Rotated(step * 0.18f - turn) * size * step / line.Length;
            canvas.Line(line, width, colour);
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            Spiral(canvas, 720, 440, 262, 24, Contrast ? new Color("333333") : new Color("f08a1c", 0.22f));
            // Those behind first.
            foreach (int index in Enumerable.Range(Math.Max(0, (int)_place - 4), 10).Append(Records.At).Distinct().Where(index => index < Shown.Count).OrderByDescending(index => Math.Abs(index - _place)))
            {
                float off = index - _place, turn = off * 0.52f;
                if (Math.Abs(turn) > 2 && index != Records.At)
                    continue;
                float near = (1 + MathF.Cos(turn)) / 2, half = Mathf.Lerp(48, 158, near * near), x = 720 + MathF.Sin(turn) * 520, y = 452 - (1 - MathF.Cos(turn)) * 112 - 40 * near;
                var record = Shown[index];
                float warm = Place(canvas, index, new Rect2(x - half, y - half, half * 2, half * 2), pick: true);
                using var _ = canvas.Group(x, y, 1 + 0.03f * warm, alpha: Math.Clamp(3.6f - Math.Abs(off), 0, 1));
                var own = new Rect2(-half, -half, half * 2, half * 2);
                canvas.Shadow(own, half * 0.24f, 16, 0.3f, 8);
                canvas.Fill(own.Grow(7), half * 0.24f + 5, Contrast ? Colors.Black : Colors.White);
                Sleeve(canvas, record, own, half * 0.22f);
                if (warm > 0.02f)
                    canvas.Edge(own.Grow(12), half * 0.24f + 9, 8, Focus with { A = warm });
                if (!Plays(record))
                    continue;
                canvas.Dot(half - 8, half - 8, 26, Contrast ? Colors.Black : new Color("1a9cc4"));
                Beat(canvas, half - 8, half - 10, 24, Colors.White);
            }
            canvas.Text(720, 646, Chosen?.Title ?? "", 42, Ink, WiiAlign.Middle, bold: true, max: 1100);
            canvas.Text(720, 692, Chosen?.About ?? "", 25, Soft, WiiAlign.Middle, max: 1100);
            canvas.Text(720, 738, $"{Records.At + 1} / {Records.Count}", 23, Soft, WiiAlign.Middle);
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            Spiral(canvas, 330, 446, 266, 28, Contrast ? new Color("333333") : new Color("f08a1c", 0.55f));
            var cover = new Rect2(170, 280, 320, 320);
            canvas.Shadow(cover, 40, 22, 0.35f, 10);
            canvas.Fill(cover.Grow(9), 46, Contrast ? Colors.Black : Colors.White);
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", cover, 38);
            // The sound goes round the cover.
            var levels = Levels(24);
            for (int ray = 0; ray < 24; ray++)
            {
                var way = Vector2.Up.Rotated(ray * MathF.Tau / 24);
                float from = 254, tall = 8 + levels[ray < 12 ? ray : 23 - ray] * 62;
                canvas.Line([new Vector2(330, 440) + way * from, new Vector2(330, 440) + way * (from + tall)], 9, Contrast ? Colors.White : new Color(SpiralInk.Cyan[1]));
            }
            deck.Glass(canvas, new Rect2(680, 188, 690, 560), 44);
            canvas.Text(1025, 238, PlayingTitle, 42, Own.Ink, WiiAlign.Middle, bold: true, max: 620);
            canvas.Text(1025, 288, PlayingAbout, 24, Own.Soft, WiiAlign.Middle, max: 620);
            canvas.Text(730, 346, Elapsed, 25, Own.Ink, bold: true);
            canvas.Text(1025, 346, T($"Canción {Number}", $"Song {Number}"), 22, Own.Soft, WiiAlign.Middle);
            canvas.Text(1320, 346, Length, 25, Own.Ink, WiiAlign.Right, bold: true);
            Seek(canvas, new Rect2(730, 376, 590, 18));
            Transport(canvas, 1025, 474, 82, 20, 1.26f, 1.16f);
            ExtraRow(canvas, new Rect2(716, 572, 618, 58), 12, 22);
            Volume(canvas, new Rect2(806, 684, 430, 18), Own.Ink);
        }
    }

    // ---- «Canales»: a page of channels, as its menu ------------------------------------------------------------------------

    private sealed class WiiMusic : WiiPage, IMusicPage
    {
        public MusicRoom Room { get; }
        public WiiMusic(WiiDeck deck, MusicSpot? spot = null) : base(deck) => Room = new WiiRoom(deck, spot ?? new());

        public override Func<WiiDeck, WiiPage> Again()
        {
            var (spot, origin) = (Room.Spot, Origin);
            return deck => new WiiMusic(deck, spot) { Origin = origin };
        }

        public override string Music => WiiSounds.Mii;
        public override bool Night => Room.InMenu;
        public override void Draw(WiiCanvas canvas)
        {
            Room.Backdrop(canvas);
            Room.Draw(canvas);
        }
        public override void Entered() => Room.Entered();
        public override void Tick(double delta) => Room.Tick(delta);
        public override bool Move(int x, int y) => Room.Move(x, y);
        public override bool Back() => Room.Back();
        public override bool Turn(int step) => Room.Turn(step);
        public override bool Scroll(int step)
        {
            Room.Scroll(step);
            return false;
        }
        public override bool Extra() => Room.Extra();
        public override string? ExtraName => Room.ExtraName;
        public override string HintKey => Room.HintKey;
        public override string Spoken => Room.Spoken;
    }

    private sealed class WiiRoom(WiiDeck deck, MusicSpot spot) : MusicRoom(deck, spot, 4, 3, paged: true, songs: 9)
    {
        private WiiInk Own => Canvas.Ink;
        protected override Color Ink => Own.Strong;
        protected override Color Soft => Own.Soft;
        protected override Color Focus => Contrast ? Colors.Yellow : Own.Accent;
        protected override float Rounding => 14;
        protected override (Color, string[], float) Bar => (Contrast ? Colors.DimGray : new Color("b4b9c0"), [Own.Accent.ToHtml(false), Own.Accent.ToHtml(false)], 9);
        protected override (Rect2, Rect2, Rect2, Rect2) Sheet => (new(110, 176, 320, 320), new(80, 520, 380, 200), new(520, 166, 840, 60), new(532, 256, 816, 490));

        public override void Backdrop(WiiCanvas canvas)
        {
            canvas.Stripes(false);
            var full = canvas.Full;
            // The blue wave, with the sections over it.
            var curve = new List<Vector2> { new(full.End.X, full.Position.Y), new(full.Position.X, full.Position.Y), new(full.Position.X, 128) };
            for (int step = 0; step <= 32; step++)
                curve.Add(new Vector2(0, 128).BezierInterpolate(new(520, 176), new(920, 92), new(1440, 140), step / 32f));
            curve.Add(new(full.End.X, 140));
            canvas.Shape([.. curve], Contrast ? new Color("222222") : Own.Head, smooth: true);
        }

        protected override void Panel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Shadow(area, 20, 12, 0.22f, 4);
            canvas.Fill(area, 20, Own.Paper);
            canvas.Edge(area, 20, 4, Contrast ? Colors.White : Own.Accent);
        }

        protected override Color Button(WiiCanvas canvas, Rect2 own, float warm, bool on, string key)
        {
            float round = own.Size.Y / 2;
            canvas.Shadow(own, round, 9, 0.28f, 5);
            canvas.Fill(own, round, on && !Contrast ? [Own.Tint.ToHtml(false), "ffffff@.55", Own.Tint.ToHtml(false)] : on ? ["404000", "404000"] : Own.Plastic);
            canvas.Edge(own.Grow(-4), round - 4, 3, Contrast ? Colors.Black : Colors.White);
            canvas.Edge(own.Grow(-1 + 2 * warm), round, 4 + 4 * warm, Contrast && warm > 0.5f ? Colors.Yellow : Own.Accent.Darkened(0.1f * warm));
            if (warm > 0.02f && !Contrast)
                canvas.Edge(own.Grow(9), round + 9, 4, Own.Accent with { A = 0.45f * warm });
            return on && !Contrast ? Own.Deep.Darkened(0.2f) : Own.Text;
        }

        protected override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (on)
                canvas.Fill(area, 12, Contrast ? new Color("404000") : Own.Tint);
            if (warm > 0.02f)
            {
                if (!Contrast)
                    canvas.Fill(area, 12, Colors.White with { A = 0.7f * warm });
                canvas.Edge(area.Grow(-2), 12, 5, Focus with { A = warm });
            }
            return on && !Contrast ? Own.Deep.Darkened(0.35f) : Own.Strong;
        }

        protected override void DrawFrame(WiiCanvas canvas)
        {
            Tabs(canvas, (index, count) => new Rect2(720 - count * 118 + index * 236, 34, 222, 62), (area, name, on, warm) =>
            {
                float grown = on ? 3 : 0;
                canvas.Fill(area.Grow(grown), 18, Contrast ? on ? ["404000", "404000"] : ["000000", "000000"] : on ? ["ffffff", "e9edf0"] : ["ffffff66", "ffffff33"]);
                canvas.Edge(area.Grow(grown), 18, on ? 5 : 3, Contrast ? on ? Colors.Yellow : Colors.White : Colors.White with { A = on ? 1 : 0.6f + 0.4f * warm });
                canvas.Text(area.GetCenter().X, area.GetCenter().Y, NameOf(name), 25, Contrast || !on ? Colors.White : Own.Deep.Darkened(0.25f), WiiAlign.Middle, bold: true, max: 200);
            });
            Shoulders(canvas, new(82, 65), new(1358, 65), Colors.White);
        }

        protected override void DrawRecords(WiiCanvas canvas)
        {
            for (int turn = 0; turn < 2; turn++)
                for (int place = 0; place < 12; place++)
                {
                    int index = Records.From + place;
                    var area = new Rect2(114 + place % 4 * 308, 172 + place / 4 * 190, 288, 172);
                    if (index >= Shown.Count)
                    {
                        if (turn == 0)
                        {
                            canvas.Fill(area, 20, Contrast ? ["000000", "000000"] : ["dcdee1", "ebecee"]);
                            canvas.Edge(area, 20, 4, Contrast ? Colors.DimGray : new Color("c4c7cc"));
                        }
                        continue;
                    }
                    if (index == Records.At != (turn == 1))
                        continue;
                    var record = Shown[index];
                    float warm = Place(canvas, index, area);
                    using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.05f * warm);
                    var own = new Rect2(-area.Size / 2, area.Size);
                    canvas.Shadow(own, 20, 8, 0.25f, 4);
                    canvas.Fill(own, 20, Contrast ? new Color("222222") : Blank(record.Title));
                    if (Cover(record) is { } art)
                        canvas.Picture(art, own, 20, alpha: Contrast ? 0 : 0.42f);
                    Sleeve(canvas, record, new Rect2(-66, -80, 132, 132), 8);
                    // Its name, on the strip at the foot of the channel.
                    canvas.Fill(new Rect2(own.Position.X + 4, 56, own.Size.X - 8, 26), 6, Contrast ? Colors.Black : new Color(1, 1, 1, 0.92f));
                    canvas.Text(0, 69, record.Title, 20, Contrast ? Colors.White : Own.Strong, WiiAlign.Middle, bold: true, max: own.Size.X - 24);
                    canvas.Edge(own, 20, 4 + 5 * warm, warm > 0.02f ? Focus : Contrast ? Colors.White : new Color("a4a7ac"));
                    if (!Plays(record))
                        continue;
                    canvas.Dot(112, -56, 22, Contrast ? Colors.Black : Colors.White);
                    Beat(canvas, 112, -58, 22, Contrast ? Colors.White : Own.Deep);
                }
            canvas.Text(114, 756, Chosen?.About ?? "", 24, Ink, max: 700);
            if (Records.Pages > 1)
                canvas.Text(1326, 756, T($"Página {Records.Page + 1} de {Records.Pages}", $"Page {Records.Page + 1} of {Records.Pages}"), 23, Soft, WiiAlign.Right);
        }

        protected override void DrawNow(WiiCanvas canvas)
        {
            // The cover is what a television shows.
            var set = new Rect2(96, 186, 500, 400);
            canvas.Shadow(set, 40, 18, 0.3f, 8);
            canvas.Fill(set, 40, Own.Plastic);
            canvas.Edge(set, 40, 5, Own.Accent);
            var glass = new Rect2(118, 208, 456, 356);
            canvas.Fill(glass, 26, Contrast ? Colors.Black : Blank(Player.Album?.Title ?? ""));
            if (PlayingArt is { } behind && !Contrast)
                canvas.Picture(behind, glass, 26, alpha: 0.4f);
            var levels = Levels(18);
            for (int bar = 0; bar < 18; bar++)
                canvas.Fill(new Rect2(140 + bar * 23.4f, 552 - levels[bar] * 230 - 6, 17, levels[bar] * 230 + 6), 5, new Color(1, 1, 1, 0.55f));
            Art(canvas, PlayingArt, Player.Album?.Title ?? "", new Rect2(211, 226, 270, 270), 10);
            canvas.Text(1000, 218, PlayingTitle, 46, Ink, WiiAlign.Middle, bold: true, max: 720);
            canvas.Text(1000, 270, PlayingAbout, 26, Soft, WiiAlign.Middle, max: 720);
            canvas.Text(660, 336, Elapsed, 26, Ink, bold: true);
            canvas.Text(1000, 336, T($"Canción {Number} de {Player.Queue.Tracks.Count}", $"Song {Number} of {Player.Queue.Tracks.Count}"), 23, Soft, WiiAlign.Middle);
            canvas.Text(1340, 336, Length, 26, Ink, WiiAlign.Right, bold: true);
            Seek(canvas, new Rect2(660, 368, 680, 18));
            Transport(canvas, 1000, 466, 86, 30, 1.28f);
            ExtraRow(canvas, new Rect2(650, 554, 700, 62), size: 24);
            canvas.Foot(654);
            Volume(canvas, new Rect2(460, 706, 520, 18), Own.Strong, 27);
        }
    }
}
