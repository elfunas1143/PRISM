using Godot;
using ProjectLauncher.Core;

/// <summary>«Burbujas», after the PlayStation Vita: bubbles over waves, a window for each game that peels off, and a lock screen.</summary>
public partial class ProfilesScreen
{
    private sealed class BubblesSkin(ConsoleDeck deck) : ConsoleSkin(deck)
    {
        protected override (string, float, float)[] Shades => [(T("Azul", "Blue"), 0, 1), (T("Turquesa", "Turquoise"), -40, 0.95f), (T("Verde", "Green"), -90, 0.85f), (T("Violeta", "Violet"), 45, 0.9f), (T("Rosa", "Pink"), 105, 0.8f), (T("Naranja", "Orange"), 165, 0.9f), (T("Grafito", "Graphite"), 0, 0.12f)];
        public override string[] Scenes => [T("Olas", "Waves"), T("Burbujas", "Bubbles"), T("Liso", "Plain")];
        public override (Font, Font) Letters => (ConsoleFont("OpenSans", 400), ConsoleFont("OpenSans", 600));
        public override Color Ink => Colors.White;
        public override Color Soft => I("d2e4ff");
        public override Color Focus => Contrast ? Colors.Yellow : Colors.White;
        public override GridPalette Palette => Dark("0c1e60", "17338c", "2450c4", "5f86dc", "ffffff", "d2e4ff", "8fe3ff", "06184a");
        public override (Color, string[], float) Bar => (new Color(1, 1, 1, 0.27f), S("8fe3ff", "1a90e0"), 8);

        public override ConsolePage Main() => new BubblesHome(Deck, 0, "");
        public override ConsolePage Games(long game = 0, string shelf = "") => new BubblesHome(Deck, game, shelf);
        public override ConsoleMusic Music(string key = "", int part = -1) => new BubblesMusic(Deck, key, part);
        public override ConsoleFilms Films(long video = 0, bool play = false) => new BubblesFilms(Deck, video, play);

        protected override void DrawBack(WiiCanvas canvas)
        {
            var full = canvas.Full;
            canvas.Fill(full, 0, S("1b46c8", "1f6fe6@.45", "1a3fae@.72", "0d1c66"));
            float time = Deck.Still ? 0 : (float)Deck.Clock;
            if (Scene == 1)
                for (int bubble = 0; bubble < 16; bubble++)
                {
                    float size = 30 + bubble * 53 % 90, y = 860 - (time * (14 + bubble % 5 * 5) + bubble * 137) % 1000, x = full.Position.X + (bubble * 271 % 1440) / 1440f * full.Size.X + MathF.Sin(time * 0.4f + bubble) * 26;
                    canvas.Dot(x, y, size, new Color(1, 1, 1, 0.05f));
                    canvas.Ring(x, y, size, 2, new Color(1, 1, 1, 0.22f));
                    Light(canvas, x - size * 0.3f, y - size * 0.45f, size * 0.5f, size * 0.35f, new Color(1, 1, 1, 0.35f));
                }
            if (Scene != 0)
                return;
            const int steps = 48;
            for (int wave = 0; wave < 3; wave++)
            {
                var line = new Vector2[steps + 1];
                for (int step = 0; step <= steps; step++)
                {
                    float part = step / (float)steps;
                    line[step] = new(full.Position.X + part * full.Size.X, 810 * (0.62f + wave * 0.07f) + MathF.Sin(part * 3.4f + time * 0.25f + wave * 0.8f) * 73);
                }
                // Each slice of the wave is lighter at its crest.
                var points = new Vector2[steps * 2 + 2];
                var colours = new Color[points.Length];
                for (int step = 0; step <= steps; step++)
                {
                    (points[step], points[^(step + 1)]) = (line[step], line[step] + new Vector2(0, 150));
                    (colours[step], colours[^(step + 1)]) = (I("96d7ff", 0.36f - wave * 0.09f), I("286ee6", 0.03f));
                }
                for (int step = 0; step < steps; step++)
                    canvas.Mesh([points[step], points[step + 1], points[^(step + 2)], points[^(step + 1)]], [colours[step], colours[step + 1], colours[^(step + 2)], colours[^(step + 1)]]);
                canvas.Line(line, 2.5f, new Color(0.88f, 0.96f, 1, 0.6f - wave * 0.16f));
            }
        }

        protected override void DrawPanel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Fill(area, 12, C("000a28", 0.72f));
            canvas.Edge(area, 12, 3, new Color(1, 1, 1, 0.85f));
        }

        protected override Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            bool round = Math.Abs(own.Size.X - own.Size.Y) < 2;
            float radius = round ? own.Size.X / 2 : 12;
            bool lit = on || role == Plate.Main;
            if (round)
            {
                canvas.Shadow(own, radius, 6, 0.4f, 4);
                canvas.Fill(own, radius, lit ? S("5fd0ff", "127fd0") : S("3f63d8", "14246e"));
                Rounded(canvas, 0, 0, radius, bubble: true);
            }
            else
            {
                canvas.Fill(own, radius, lit ? S("5fd0ff", "127fd0") : [C("001446").ToHtml(false) + "a8", C("001446").ToHtml(false) + "a8"]);
                canvas.Edge(own.Grow(-1), radius, 2, new Color(1, 1, 1, 0.85f));
            }
            if (warm > 0.02f)
            {
                Light(canvas, 0, 0, own.Size.X * 0.75f, own.Size.Y * 0.95f, I("8fdcff", 0.4f * warm));
                canvas.Edge(own.Grow(4), radius + 4, 5, Colors.White with { A = warm });
            }
            return Colors.White;
        }

        public override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (Contrast)
                return base.Row(canvas, area, warm, on);
            canvas.Fill(new Rect2(area.Position.X, area.End.Y + 1, area.Size.X, 1), 0, new Color(1, 1, 1, 0.18f));
            if (on)
                canvas.Fill(area, 4, I("5abeff", 0.42f));
            if (warm > 0.02f)
                canvas.Edge(area.Grow(-2), 6, 4, Colors.White with { A = warm });
            return Colors.White;
        }

        /// <summary>The black strip at the top: where it is, what was opened last and the hour.</summary>
        public void Strip(WiiCanvas canvas, long open = 0)
        {
            var full = canvas.Full;
            canvas.Fill(new Rect2(full.Position.X, full.Position.Y, full.Size.X, 42 - full.Position.Y), 0, Colors.Black);
            var recent = Deck.Games.Where(game => Deck.Launched.ContainsKey(game.Id)).OrderByDescending(game => Deck.Launched[game.Id]).Take(5).ToArray();
            float x = 720 - recent.Length * 20;
            canvas.Fit(UniversalIcons.Get("home", 48), new Rect2(x - 13, 8, 26, 26), open == 0 ? Colors.White : new Color(1, 1, 1, 0.6f));
            foreach (var game in recent)
            {
                x += 40;
                canvas.Disc(Deck.Tile(game), x, 21, 14, 0, ConsoleDeck.Blank(game.Title));
                if (game.Id == open)
                    canvas.Ring(x, 21, 16, 3, Colors.White);
            }
            canvas.Text(1400, 21, Deck.Hour, 24, Colors.White, WiiAlign.Right);
        }

        public override void Head(WiiCanvas canvas, string title)
        {
            Strip(canvas);
            canvas.Text(720, 84, title, 36, Colors.White, WiiAlign.Middle, max: 900);
        }
    }

    /// <summary>A window that closes by pulling its corner: what is under it shows and the sheet folds over.</summary>
    private abstract class BubblesSheet(ConsoleDeck deck) : ConsolePage(deck)
    {
        private float _pull = 92;
        private bool _going;
        protected BubblesSkin Own => (BubblesSkin)Skin;
        protected abstract float Top { get; }

        public override void Entered()
        {
            (_pull, _going) = (92, false);
            base.Entered();
        }

        protected void Peel()
        {
            if (Deck.Still)
                Deck.Close();
            else
                _going = true;
        }

        public override bool Back()
        {
            if (!_going)
                Peel();
            return Deck.Page == this;
        }

        public override void Tick(double delta)
        {
            base.Tick(delta);
            if (!_going)
                return;
            _pull += (float)delta * (900 + _pull * 5.5f);
            Deck.Redraw();
            if (_pull > Canvas.Full.Size.X + 900)
            {
                _going = false;
                Deck.Close();
            }
        }

        protected void Corner(WiiCanvas canvas)
        {
            float right = canvas.Full.End.X, warm = canvas.Warm("peel", canvas.Target("peel", new Rect2(right - 92, Top, 92, 92), T("Despegar para cerrar", "Peel off to close"), Peel, WiiCue.Back)), size = _pull + 22 * warm;
            Vector2 left = new(right - size, Top), down = new(right, Top + size), fold = new(right - size, Top + size);
            if (Skin.Contrast)
            {
                canvas.Shape([left, new(right, Top), down], Colors.Black);
                canvas.Shape([left, down, fold], Colors.White);
                canvas.Line([left, down, fold, left], 3, warm > 0.02f ? Colors.Yellow : Colors.White);
                return;
            }
            canvas.Mesh([left, new(right, Top), down], [Skin.C("1b46c8"), Skin.C("2f7cf0"), Skin.C("1a3fae")]);
            // The shade the sheet leaves, and the back of its corner.
            var away = new Vector2(-1, 1).Normalized() * Math.Min(26, size * 0.2f);
            canvas.Mesh([left, down, down + away, fold + away, left + away], [new(0, 0, 0, 0.3f), new(0, 0, 0, 0.3f), new(0, 0, 0, 0), new(0, 0, 0, 0), new(0, 0, 0, 0)]);
            canvas.Mesh([left, down, fold], [new("8fa2c2"), new("8fa2c2"), new("f8fbff")]);
            canvas.Line([left, down], 2, new Color(1, 1, 1, 0.8f));
            if (warm > 0.02f)
                canvas.Line([left, fold, down], 5, Colors.White with { A = warm });
        }
    }

    // ---- The bubbles ------------------------------------------------------------------------------------------------------

    private sealed class BubblesHome(ConsoleDeck deck, long game, string shelf) : ConsoleGames(deck, game, shelf, 5, 2, paged: true, ahead: 3)
    {
        private static readonly Vector2[] Slots = [new(478, 146), new(720, 146), new(962, 146), new(356, 369), new(598, 369), new(840, 369), new(1082, 369), new(478, 597), new(720, 597), new(962, 597)];
        private static int Line(int slot) => slot < 3 ? 0 : slot < 7 ? 1 : 2;
        private int _page = -1;
        private float _slide;

        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new BubblesHome(deck, chosen, group);
        }
        public override ConsolePage? Special() => new BubblesLock(Deck);
        public override string? SpecialName => T("Bloquear", "Lock");
        public override string HintKey => GroupKey + List.Page;
        public override string Spoken => List.At < Ahead ? Canvas.SelectedLabel : base.Spoken;

        public override bool Turn(int step)
        {
            if (!List.TurnPage(step))
                return TurnGroup(step);
            Canvas.Choose(List.Key);
            return true;
        }

        public override bool Move(int x, int y)
        {
            if (!Canvas.Lit || List.Of(Canvas.Selected) is null)
                return base.Move(x, y);
            int slot = List.At - List.From, count = List.Until - List.From, line = Line(slot);
            if (x != 0)
            {
                int to = slot + x;
                if (to >= 0 && to < count && Line(to) == line)
                    List.Take(List.At + x);
                else if (List.Page + x >= 0 && List.Page + x < List.Pages)
                {
                    // To the same line of the next page.
                    int first = (List.Page + x) * List.Room, wanted = x > 0 ? line switch { 0 => 0, 1 => 3, _ => 7 } : line switch { 0 => 2, 1 => 6, _ => 9 };
                    List.Take(Math.Min(first + wanted, List.Count - 1));
                }
                else
                    return Canvas.Go(x, 0) && List.Of(Canvas.Selected) is null || Restore();
                Canvas.Choose(List.Key);
                return true;
            }
            var next = Enumerable.Range(0, count).Where(other => Line(other) == line + y).ToArray();
            if (next.Length == 0)
                return Canvas.Go(0, y);
            List.Take(List.From + next.MinBy(other => Math.Abs(Slots[other].X - Slots[slot].X)));
            Canvas.Choose(List.Key);
            return true;

            bool Restore()
            {
                Canvas.Choose(List.Key);
                return false;
            }
        }

        public override void Scroll(int step) => Turn(step);
        public override void Tick(double delta)
        {
            base.Tick(delta);
            _slide = Deck.Still ? 0 : Mathf.Lerp(_slide, 0, 1 - MathF.Exp(-(float)delta * 9));
        }

        public override void Draw(WiiCanvas canvas)
        {
            List.Sync(canvas);
            if (_page != List.Page)
            {
                if (_page >= 0)
                    _slide = List.Page > _page ? 260 : -260;
                _page = List.Page;
            }
            using (canvas.Group(0, _slide, alpha: 1 - Math.Abs(_slide) / 260))
                for (int index = List.From; index < List.Until; index++)
                {
                    int slot = index - List.From;
                    var at = Slots[slot];
                    string key = List.Prefix + index;
                    var area = new Rect2(at - new Vector2(79, 79), new Vector2(158, 158));
                    (string Text, string Icon, string Colour, Action Press) own = index switch
                    {
                        0 => (T("Música", "Music"), "music", "8a3fd6", () => Deck.Open(Skin.Music())),
                        1 => (T("Vídeos", "Videos"), "video", "1f9fd6", () => Deck.Open(Skin.Films())),
                        2 => (T("Ajustes", "Settings"), "settings", "5a6a80", () => Deck.Open(new ConsoleSettings(Deck))),
                        _ => ("", "", "", () => { })
                    };
                    var item = index < Ahead ? null : Games[index - Ahead];
                    float warm;
                    if (item is not null)
                        warm = Place(canvas, index, area, () => Deck.Open(new BubblesGame(Deck, item)), WiiCue.Open);
                    else
                    {
                        canvas.Target(key, area, own.Text, own.Press, WiiCue.Open);
                        warm = canvas.Warm(key, index == List.At && canvas.Selected == key);
                    }
                    float up = Deck.Still ? 0 : 4.5f - 4.5f * MathF.Cos(Clock * 1.4f + slot * 0.7f), size = 79 * (1 + 0.05f * warm);
                    if (!Skin.Contrast)
                        Light(canvas, at.X, at.Y + 14 - up, 96, 96, new Color(0, 0.04f, 0.24f, 0.55f));
                    if (warm > 0.02f)
                        Light(canvas, at.X, at.Y - up, 128, 128, Skin.I("8fdcff", 0.8f * warm));
                    if (item is not null)
                        Orb(canvas, item, at.X, at.Y - up, size, large: warm > 0.5f);
                    else
                    {
                        canvas.Dot(at.X, at.Y - up, size, new Color(own.Colour));
                        using (canvas.Group(at.X, at.Y - up))
                            Glyph(canvas, own.Icon, 88, Colors.White);
                    }
                    Rounded(canvas, at.X, at.Y - up, size, bubble: true);
                    if (warm > 0.02f)
                        canvas.Ring(at.X, at.Y - up, size + 5, 5, Skin.Focus with { A = warm });
                    canvas.Text(at.X, at.Y + 98, item?.Title ?? own.Text, 23, Colors.White, WiiAlign.Middle, bold: warm > 0.5f, max: 226, halo: 4, rim: Skin.C("0a1c60", 0.75f));
                }
            ((BubblesSkin)Skin).Strip(canvas);
            int pages = List.Pages;
            if (pages > 1)
            {
                int most = Math.Min(pages, 13), first = Math.Clamp(List.Page - most / 2, 0, pages - most);
                for (int dot = 0; dot < most; dot++)
                    canvas.Dot(54, 405 + (dot - (most - 1) / 2f) * 32, 9, new Color(1, 1, 1, first + dot == List.Page ? 1 : 0.4f));
            }
            GroupPlate(canvas, new Rect2(40, 724, 330, 52), 23);
            Press(canvas, "lock", new Rect2(1230, 700, 170, 52), T("Bloquear", "Lock"), T("Bloquear", "Lock"), () => Deck.Open(new BubblesLock(Deck)), cue: WiiCue.Open, size: 23);
        }
    }

    // ---- The window of a game -----------------------------------------------------------------------------------------------

    private sealed class BubblesGame(ConsoleDeck deck, GameEntry game) : BubblesSheet(deck)
    {
        private readonly GamePlayStats? _stats = deck.Profile is null ? null : deck.Data.Sessions.Get(deck.ProfileId, game.Id);
        public override GameEntry? Game => game;
        protected override float Top => 42;
        protected override string Start => "start";
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new BubblesGame(deck, game);

        public override void Draw(WiiCanvas canvas)
        {
            var full = canvas.Full;
            if (!Skin.Contrast)
            {
                if (Deck.Art(game, 1280, ResourceKind.Background) is { } back)
                    canvas.Picture(back, full);
                else if (Deck.Large(game) is { } cover)
                    canvas.Picture(cover, full, alpha: 0.35f);
                canvas.Fill(full, 0, ["00001470", "00001430@.4", "000014a0"]);
            }
            (string Key, string Icon, string[] Tones, string Label, Action Press)[] squares =
            [
                ("inspect", "folder", ["6fdcff", "1a9bd6"], T("Ver en 3D", "View in 3D"), Deck.Inspect),
                ("manual", "info", ["ff8fb8", "d62a72"], "Manual", () => { if (Screen.HasManual(game)) Screen.ShowManual(Deck.ProfileId, game, Canvas); else Deck.Say(T("Este juego todavía no tiene manual. Se añade en su ficha.", "This game has no manual yet. It is added in its details.")); }),
                ("films", "video", ["ffd46b", "e08a1a"], T("Tráileres y vídeos", "Trailers and videos"), () => Deck.Watch(game)),
                ("music", "music", ["c79bff", "7a3fd0"], T("Banda sonora", "Soundtrack"), () => Deck.Listen(game))
            ];
            string named = "";
            for (int index = 0; index < squares.Length; index++)
            {
                var (key, icon, tones, label, press) = squares[index];
                var area = new Rect2(515 + index * 108, 62, 86, 86);
                float warm = canvas.Warm(key, canvas.Target(key, area, label, press));
                if (warm > 0.5f)
                    named = label;
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.08f * warm);
                var own = new Rect2(-43, -43, 86, 86);
                canvas.Shadow(own, 12, 9, 0.45f, 5);
                canvas.Fill(own, 12, Skin.Contrast ? ["000000", "000000"] : tones);
                canvas.Edge(own, 12, warm > 0.02f || Skin.Contrast ? 4 : 0.01f, Skin.Contrast && warm < 0.02f ? Colors.White : Skin.Focus with { A = Math.Max(warm, Skin.Contrast ? 1 : 0) });
                Glyph(canvas, icon, 50, Colors.White);
            }
            canvas.Text(720, 168, named, 22, Colors.White, WiiAlign.Middle, bold: true, halo: 4, rim: new Color(0, 0, 0.1f, 0.7f));

            var gate = new Rect2(440, 190, 560, 316);
            float beat = Deck.Still ? 0.5f : 0.5f - 0.5f * MathF.Cos(Clock * 2.6f);
            if (!Skin.Contrast)
                Light(canvas, 720, 348, 440, 290, Skin.I("6ed7ff", 0.35f + 0.35f * beat));
            if (Deck.Wide(game) is { } wide)
                canvas.Picture(wide, gate, 16);
            else
                Tile(canvas, game, gate, 16, large: true);
            canvas.Edge(gate, 16, 5, Colors.White);
            string start = game.Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Iniciar", "Start");
            Press(canvas, "start", new Rect2(560, 474, 320, 66), start, start, () => Deck.Launch(game), Plate.Main, cue: WiiCue.Label, size: 32);

            Skin.Panel(canvas, new Rect2(110, 190, 280, 350));
            canvas.Text(250, 226, T("Tiempo jugado", "Time played"), 23, Skin.Soft, WiiAlign.Middle);
            canvas.Text(250, 274, Deck.Hours(game), 34, Colors.White, WiiAlign.Middle, bold: true, max: 250);
            canvas.Text(250, 346, T("Última vez", "Last time"), 23, Skin.Soft, WiiAlign.Middle);
            canvas.Text(250, 388, Deck.Last(game), 29, Colors.White, WiiAlign.Middle, bold: true, max: 250);
            canvas.Text(250, 454, T("Partidas", "Sessions"), 23, Skin.Soft, WiiAlign.Middle);
            canvas.Text(250, 494, (_stats?.Launches ?? 0).ToString(), 29, Colors.White, WiiAlign.Middle, bold: true);

            Skin.Panel(canvas, new Rect2(1050, 190, 280, 350));
            var film = Deck.Profile is null ? null : Deck.Data.Videos.List(game.Id).FirstOrDefault();
            var picture = new Rect2(1053, 193, 274, 156);
            if (film is not null && Deck.Picture("video:" + film.Id, () => VideoThumbnail(film.Thumbnail, 640)) is { } still)
                canvas.Picture(still, picture, 10);
            else
                Tile(canvas, game, picture, 10, large: true);
            canvas.Words(1190, 384, 250, film?.Title ?? T("Sin tráiler todavía", "No trailer yet"), 23, Colors.White, 2, bold: true);
            Press(canvas, "watch", new Rect2(1080, 460, 220, 54), film is null ? T("Añadir", "Add") : T("Ver", "Watch"), film is null ? T("Añadir un tráiler", "Add a trailer") : T("Ver el tráiler", "Watch the trailer"), () => Deck.Watch(game), size: 24);

            var foot = new Rect2(110, 584, 1220, 140);
            Skin.Panel(canvas, foot);
            Orb(canvas, game, 194, 654, 52);
            Rounded(canvas, 194, 654, 52, bubble: true);
            canvas.Text(272, 632, game.Title, 35, Colors.White, bold: true, max: 780);
            canvas.Text(272, 680, Deck.About(game), 24, Skin.Soft, max: 780);
            Press(canvas, "options", new Rect2(1110, 624, 190, 60), T("Opciones", "Options"), T("Opciones", "Options"), () => Extra(), size: 25);
            Corner(canvas);
            Own.Strip(canvas, game.Id);
        }
    }

    private sealed class BubblesMusic(ConsoleDeck deck, string key, int part) : ConsoleMusic(deck, key, part, 8, discs: 5)
    {
        public override void Backdrop(WiiCanvas canvas)
        {
            if (Skin.Contrast)
            {
                base.Backdrop(canvas);
                return;
            }
            canvas.Fill(canvas.Full, 0, Skin.S("3a1a86", "20115a@.6", "0d0730"));
            Light(canvas, 320, 300, 700, 520, Skin.I("7a4ad0", 0.4f));
        }

        public override void Draw(WiiCanvas canvas)
        {
            var levels = Levels(30);
            var full = canvas.Full;
            float wide = full.Size.X / 30;
            for (int bar = 0; bar < 30; bar++)
                canvas.Fill(new Rect2(full.Position.X + bar * wide + 6, full.End.Y - 20 - levels[bar] * 330, wide - 12, 20 + levels[bar] * 330), 14, Skin.Contrast ? ["333333", "333333"] : ["aae6ff50", "aae6ff08"]);
            ((BubblesSkin)Skin).Strip(canvas);
            var cover = new Rect2(110, 84, 430, 430);
            canvas.Shadow(cover, 14, 26, 0.6f, 14);
            CoverAt(canvas, cover, 14);
            if (Art is { } art && !Skin.Contrast)
                using (canvas.Group(325, 522, tall: -1))
                    for (int slice = 0; slice < 7; slice++)
                        canvas.Region(art, new Rect2(-215, -8 * (slice + 1), 430, 8), new Rect2(0, art.GetHeight() * (1 - (slice + 1) * 0.0186f), art.GetWidth(), art.GetHeight() * 0.0186f), new Color(1, 1, 1, 0.3f * (1 - slice / 7f)));
            int lines = canvas.Words(580, 122, 350, PlayingName, 40, Colors.White, 3, WiiAlign.Left, gap: 1.15f);
            canvas.Words(580, 132 + lines * 46, 350, PlayingAbout, 25, Skin.Soft, 3, WiiAlign.Left);
            Tabs(canvas, new Rect2(580, 330, 112, 48), new Vector2(120, 0), 20);
            Key(canvas, "shuffle", new Rect2(580, 412, 82, 82));
            Key(canvas, "stop", new Rect2(684, 412, 82, 82));
            Key(canvas, "repeat", new Rect2(788, 412, 82, 82));
            if (!Skin.Contrast)
                canvas.Fill(new Rect2(970, 84, 410, 470), 12, Skin.C("000028", 0.42f));
            SongRows(canvas, new Rect2(978, 92, 388, 454), 24);
            canvas.Text(110, 602, Now, 24, Colors.White);
            SeekBar(canvas, new Rect2(200, 594, 1090, 16));
            canvas.Text(1380, 602, Length, 24, Colors.White, WiiAlign.Right);
            Records(canvas, 110, 640, 88, 16, 44);
            VolumeBar(canvas, new Rect2(790, 676, 140, 14), Colors.White, 22);
            Key(canvas, "previous", new Rect2(1014, 638, 90, 90));
            Key(canvas, "play", new Rect2(1126, 626, 114, 114), Plate.Main);
            Key(canvas, "next", new Rect2(1262, 638, 90, 90));
            BackPlate(canvas, new Rect2(28, 64, 62, 62), "‹");
        }
    }

    private sealed class BubblesFilms(ConsoleDeck deck, long video, bool play) : ConsoleFilms(deck, video, play, 6, 1)
    {
        protected override void DrawWindow(WiiCanvas canvas)
        {
            var full = canvas.Full;
            Picture(canvas, full, 0, -8);
            canvas.Fill(new Rect2(full.Position.X, 42, full.Size.X, 86), 0, Skin.C("000a28", 0.62f));
            canvas.Fill(new Rect2(full.Position.X, 486, full.Size.X, full.End.Y - 486), 0, Skin.C("000a28", 0.74f));
            canvas.Fill(new Rect2(full.Position.X, 486, full.Size.X, 2), 0, new Color(1, 1, 1, 0.4f));
            ((BubblesSkin)Skin).Strip(canvas);
            BackPlate(canvas, new Rect2(28, 54, 62, 62), "‹");
            float wide = canvas.Text(116, 85, Owner?.Title ?? "", 32, Colors.White, max: 760);
            canvas.Text(136 + wide, 88, Title, 24, Skin.Soft, max: 420);
            string[] keys = ["stop", "previous", "less", "play", "more", "next", "subtitles", "full"];
            for (int index = 0; index < keys.Length; index++)
            {
                float size = index == 3 ? 94 : 80, x = 720 + (index - 3.5f) * 106;
                Key(canvas, keys[index], new Rect2(x - size / 2, 544 - size / 2, size, size), index == 3 ? Plate.Main : Plate.Usual);
            }
            Times(canvas, 70, 1370, 616, 24, Colors.White);
            Films(canvas, 72, 646, new Vector2(202, 114), new Vector2(219, 0), 12);
        }
    }

    // ---- The lock screen: the hour, what there is to know, and the corner to pull ---------------------------------------------

    private sealed class BubblesLock(ConsoleDeck deck) : BubblesSheet(deck)
    {
        private readonly int _downloads = deck.Profile is null ? 0 : deck.Screen.DownloadCards(deck.Profile).Count(card => card.State is DownloadState.Active or DownloadState.Pending);
        protected override float Top => Canvas.Full.Position.Y;
        protected override string Start => "peel";
        public override bool Dark => true;
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new BubblesLock(deck);

        public override void Draw(WiiCanvas canvas)
        {
            var full = canvas.Full;
            var last = Deck.LastPlayed;
            if (!Skin.Contrast)
            {
                if (last is not null && Deck.Wide(last) is { } picture)
                    canvas.Picture(picture, full);
                canvas.Mesh([full.Position, new(full.GetCenter().X, full.Position.Y), new(full.GetCenter().X, full.End.Y), new(full.Position.X, full.End.Y)], [new(0, 0, 0.08f, 0.72f), new(0, 0, 0.08f, 0.1f), new(0, 0, 0.08f, 0.1f), new(0, 0, 0.08f, 0.72f)]);
                canvas.Fill(new Rect2(full.Position.X, 600, full.Size.X, full.End.Y - 600), 0, ["00001400", "000014a0"]);
            }
            var usual = canvas.Plain;
            if (!Skin.Contrast)
                canvas.Plain = ConsoleFont("OpenSans", 300);
            canvas.Text(86, 200, Deck.Hour, 166, Colors.White, halo: 3, rim: new Color(0, 0, 0.1f, 0.3f));
            canvas.Plain = usual;
            string day = DateTime.Now.ToString(T("dddd, d 'de' MMMM", "dddd, MMMM d"), new System.Globalization.CultureInfo(T("es-ES", "en-US")));
            canvas.Text(92, 326, char.ToUpper(day[0]) + day[1..], 38, Colors.White);

            float y = 440;
            if (last is not null && Deck.Launched.ContainsKey(last.Id))
                Notice(T("Última partida: ", "Last session: ") + last.Title, $"{Deck.Last(last)} · {Deck.Hours(last)}", last);
            if (_downloads > 0)
                Notice(T("Descargas en curso", "Downloads in progress"), _downloads.ToString(), null);
            var music = Screen._music;
            if (music.Track is { } track)
            {
                float at = y;
                Notice(track.Title, music.Album?.Title ?? track.Artist, null, 640);
                Press(canvas, "previous", new Rect2(520, at + 11, 56, 56), "=previous", T("Canción anterior", "Previous song"), music.Previous);
                Press(canvas, "play", new Rect2(586, at + 11, 56, 56), music.Playing ? "=pause" : "=play", music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), music.Toggle);
                Press(canvas, "next", new Rect2(652, at + 11, 56, 56), "=next", T("Canción siguiente", "Next song"), music.Next);
            }
            canvas.Text(full.End.X - 118, 150, T("Tira de la esquina", "Pull the corner"), 25, Colors.White, WiiAlign.Right, bold: true, halo: 4, rim: new Color(0, 0, 0.1f, 0.6f));
            Press(canvas, "enter", new Rect2(1160, 680, 200, 60), T("Entrar", "Enter"), T("Entrar", "Enter"), Peel, cue: WiiCue.Back, size: 25);
            Corner(canvas);

            void Notice(string title, string about, GameEntry? game, float wide = 640)
            {
                var area = new Rect2(90, y, wide, 78);
                canvas.Fill(area, 12, Skin.Contrast ? Colors.Black : new Color(0, 0.04f, 0.2f, 0.6f));
                if (Skin.Contrast)
                    canvas.Edge(area, 12, 2, Colors.White);
                if (game is not null)
                    Tile(canvas, game, new Rect2(100, y + 10, 58, 58), 8);
                else
                    using (canvas.Group(129, y + 39))
                        Glyph(canvas, title == Screen._music.Track?.Title ? "music" : "download", 38, Colors.White);
                float room = title == Screen._music.Track?.Title ? 330 : 540;
                canvas.Text(178, y + 27, title, 24, Colors.White, bold: true, max: room);
                canvas.Text(178, y + 56, about, 20, Skin.Soft, max: room);
                y += 92;
            }
        }
    }
}
