using Godot;
using ProjectLauncher.Core;

/// <summary>«Plaza», after the Wii U: a light grid of icons with its dock, the quick start and the square full of people.</summary>
public partial class ProfilesScreen
{
    private sealed class PlazaSkin(ConsoleDeck deck) : ConsoleSkin(deck)
    {
        protected override (string, float, float)[] Shades => [(T("Celeste", "Sky blue"), 0, 1), (T("Verde", "Green"), -60, 0.85f), (T("Rosa", "Pink"), 140, 0.75f), (T("Naranja", "Orange"), -165, 1), (T("Violeta", "Violet"), 75, 0.7f), (T("Gris", "Grey"), 0, 0.12f)];
        public override string[] Scenes => [T("Claro", "Light"), T("Oscuro", "Dark"), T("Cielo", "Sky")];
        public override (Font, Font) Letters => (ConsoleFont("MPR-Bold"), ConsoleFont("MPR-Bold", bold: 0.3f));
        public override Color Ink => Contrast ? Colors.White : new("3f4449");
        public override Color Soft => Contrast ? Colors.White : new("5c646b");
        public override Color Focus => Contrast ? Colors.Yellow : I("14b4dc");
        public override Color Over => Contrast || Scene == 1 ? Colors.White : new("3f4449");
        public override Color OverSoft => Contrast || Scene == 1 ? new("d6dde2") : new("5c646b");
        public override GridPalette Palette => Pale("eef2f4", "ffffff", "e4f6fb", "c6d0d5", "2f3439", "59626a", "0b7c9b");
        public override (Color, string[], float) Bar => (new("bfcad0"), S("5fd9f3", "12a5cc"), 9);

        public override ConsolePage Main() => new PlazaHome(Deck, 0, "");
        public override ConsolePage Games(long game = 0, string shelf = "") => new PlazaHome(Deck, game, shelf);
        public override ConsoleMusic Music(string key = "", int part = -1) => new PlazaMusic(Deck, key, part);
        public override ConsoleFilms Films(long video = 0, bool play = false) => new PlazaFilms(Deck, video, play);

        protected override void DrawBack(WiiCanvas canvas)
        {
            var full = canvas.Full;
            canvas.Fill(full, 0, Scene == 1 ? new Color("14181b") : Scene == 2 ? I("9fd8ec") : new Color("d2d9dd"));
            Light(canvas, 720, 250, full.Size.X * 0.8f, 780, Scene == 1 ? new Color("454d54") : Colors.White);
            Light(canvas, 720, 250, full.Size.X * 0.45f, 420, Scene == 1 ? new Color("5a636b", 0.5f) : new Color(1, 1, 1, 0.8f));
        }

        protected override void DrawPanel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Shadow(area, 30, 14, 0.28f, 5);
            canvas.Fill(area, 30, ["ffffff", "e8edf0"]);
        }

        protected override Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            float radius = Math.Min(22, own.Size.Y * 0.4f);
            canvas.Shadow(own, radius, 7, 0.32f, 3);
            bool full = on || role == Plate.Main;
            canvas.Fill(own, radius, full ? S("5fd9f3", "0d93b8") : ["ffffff", "eef1f3@.55", "dfe4e8"]);
            canvas.Edge(own.Grow(-1), radius, 3, Colors.White);
            if (warm > 0.02f)
                canvas.Edge(own.Grow(4), radius + 4, 6, Focus with { A = warm });
            return full ? Colors.White : Ink;
        }

        public override void Head(WiiCanvas canvas, string title) => canvas.Text(124, 62, title, 38, Over, bold: true, max: 900);

        public override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (Contrast)
                return base.Row(canvas, area, warm, on);
            canvas.Fill(new Rect2(area.Position.X + 8, area.End.Y, area.Size.X - 16, 2), 0, new Color("e2e8eb"));
            if (on)
                canvas.Fill(area, 12, S("1cc0ea", "0d93b8"));
            if (warm > 0.02f)
                canvas.Edge(area.Grow(-2), 12, 5, (on ? Colors.White : Focus) with { A = warm });
            return on ? Colors.White : Ink;
        }

        /// <summary>The square of a game: white rim, its picture and a shine over the top.</summary>
        public void Icon(WiiCanvas canvas, Rect2 own, Action<Rect2> face, float warm, float radius = 26)
        {
            canvas.Shadow(own, radius, 9, 0.36f, 4);
            if (warm > 0.02f)
            {
                float beat = Deck.Still ? 0 : 2 - 2 * MathF.Cos((float)Deck.Clock * 3.9f);
                canvas.Fill(own.Grow(6 + beat), radius + 6, Contrast ? Colors.Yellow with { A = warm } : I("8fe9ff", warm));
            }
            canvas.Fill(own, radius, Contrast ? Colors.Black : Colors.White.Lerp(I("1cc0ea"), warm));
            var inside = own.Grow(-6);
            face(inside);
            if (!Contrast)
                canvas.Fill(inside with { Size = new(inside.Size.X, inside.Size.Y * 0.46f) }, radius - 8, ["ffffff70", "ffffff08"]);
        }
    }

    private sealed class PlazaHome(ConsoleDeck deck, long game, string shelf) : ConsoleGames(deck, game, shelf, 7, 3, paged: true)
    {
        private PlazaSkin Own => (PlazaSkin)Skin;
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new PlazaHome(deck, chosen, group);
        }
        public override ConsolePage? Special() => new PlazaSquare(Deck);
        public override string? SpecialName => T("La plaza", "The square");
        public override bool Turn(int step)
        {
            if (!List.TurnPage(step))
                return TurnGroup(step);
            Canvas.Choose(List.Key);
            return true;
        }

        public override void Draw(WiiCanvas canvas)
        {
            List.Sync(canvas);
            Own.Icon(canvas, new Rect2(36, 24, 76, 76), inside => canvas.Fit(ConsoleDrawing("face0") ?? UniversalIcons.Get("info", 64), inside), 0, 20);
            canvas.Text(134, 62, Deck.Profile?.Name ?? T("Jugador", "Player"), 28, Skin.Over, bold: true, max: 360);
            int pages = List.Pages;
            for (int page = 0; page < pages && pages <= 24; page++)
                canvas.Fill(new Rect2(720 - pages * 14 + page * 28 + 5, 40, 18, 18), 5, page == List.Page ? Skin.Focus : new Color("a9b4bb"));
            canvas.Text(720, 84, pages > 24 ? $"{Group} · {List.Page + 1} / {pages}" : Group, 22, Skin.OverSoft, WiiAlign.Middle, max: 460);
            canvas.Text(1400, 62, Deck.Hour, 30, Skin.Over, WiiAlign.Right, bold: true);
            canvas.Text(1390 - canvas.Wide(Deck.Hour, 30, true), 63, Deck.Day, 24, Skin.OverSoft, WiiAlign.Right);

            for (int slot = Math.Max(0, List.Until - List.From); slot < List.Room; slot++)
            {
                var empty = new Rect2(94 + slot % 7 * 182, 118 + slot / 7 * 182, 164, 164);
                canvas.Fill(empty, 26, Skin.Contrast ? Colors.Black : new Color(1, 1, 1, Skin.Scene == 1 ? 0.12f : 0.5f));
                canvas.Edge(empty.Grow(-1), 26, 3, Skin.Contrast ? Colors.DimGray : new Color(1, 1, 1, Skin.Scene == 1 ? 0.25f : 0.9f));
            }
            if (Games.Count == 0)
                Empty(canvas, 330);
            int chosen = -1;
            for (int turn = 0; turn < 2; turn++)
                for (int index = List.From; index < List.Until; index++)
                {
                    if (turn == 1 && index != chosen)
                        continue;
                    int slot = index - List.From;
                    var area = new Rect2(94 + slot % 7 * 182, 118 + slot / 7 * 182, 164, 164);
                    var item = Games[index];
                    float warm = turn == 0 ? Place(canvas, index, area) : canvas.Warm(List.Prefix + index, true);
                    if (turn == 0 && index == List.At && List.Of(canvas.Selected) is not null)
                    {
                        chosen = index;
                        continue;
                    }
                    using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.05f * warm * turn);
                    var own = new Rect2(-area.Size / 2, area.Size);
                    Own.Icon(canvas, own, inside => Tile(canvas, item, inside, 18, large: turn == 1), warm * turn);
                    if (turn == 0)
                        continue;
                    var start = new Rect2(-76, 44, 152, 38);
                    canvas.Fill(start, 16, Skin.Contrast ? ["404000", "404000"] : Skin.S("14a9d1", "0a86a8"));
                    canvas.Text(0, 63, StartName, 24, Colors.White, WiiAlign.Middle, bold: true, max: 140);
                }
            if (chosen >= 0 && Game is { } shown)
            {
                int slot = chosen - List.From, row = slot / 7;
                float wide = Math.Min(620, canvas.Wide(shown.Title, 27, true)) + 60, x = Math.Clamp(176 + slot % 7 * 182, wide / 2 + 20, 1420 - wide / 2), y = 118 + row * 182 + (row == 0 ? 192 : -28);
                var name = new Rect2(x - wide / 2, y - 27, wide, 54);
                canvas.Shadow(name, 27, 10, 0.35f, 4);
                canvas.Fill(name, 27, Skin.Contrast ? Colors.Black : Colors.White);
                canvas.Edge(name.Grow(-1), 27, 3, Skin.Focus);
                canvas.Text(x, y, shown.Title, 27, Skin.Ink, WiiAlign.Middle, bold: true, max: wide - 56);
            }

            // The dock.
            var full = canvas.Full;
            canvas.Fill(new Rect2(full.Position.X, 690, full.Size.X, full.End.Y - 690), 0, Skin.Contrast ? ["000000", "000000"] : Skin.Scene == 1 ? ["2c3238", "1b2024"] : ["f4f7f8", "ffffff"]);
            canvas.Fill(new Rect2(full.Position.X, 688, full.Size.X, 3), 0, Colors.White);
            Press(canvas, "quick", new Rect2(28, 712, 216, 62), T("Inicio rápido", "Quick start"), T("Inicio rápido", "Quick start"), () => Deck.Open(new PlazaQuick(Deck)), size: 24);
            (string Key, string Icon, string Colour, string Label, Action Press)[] dock =
            [
                ("group", "collection", "d9730c", T("Grupo: ", "Group: ") + Group, () => TurnGroup(1)), ("music", "music", "0e8f84", T("Música", "Music"), () => Deck.Open(Skin.Music())), ("films", "video", "d6322f", T("Vídeos", "Videos"), () => Deck.Open(Skin.Films())),
                ("square", "plaza", "7b5cc4", T("La plaza", "The square"), () => Deck.Open(new PlazaSquare(Deck))), ("find", "search", "1f7fc0", T("Buscar", "Search"), () => Screen.OpenSearch(Deck.Context!)), ("settings", "settings", "5a636b", T("Ajustes", "Settings"), () => Deck.Open(new ConsoleSettings(Deck)))
            ];
            for (int index = 0; index < dock.Length; index++)
            {
                var (key, icon, colour, label, press) = dock[index];
                var middle = new Vector2(420 + index * 120, 736);
                float warm = canvas.Warm(key, canvas.Target(key, new Rect2(middle - new Vector2(42, 36), new Vector2(84, 72)), label, press));
                using (canvas.Group(middle.X, middle.Y - 6 * warm, 1 + 0.18f * warm))
                    Glyph(canvas, icon, 48, Skin.Contrast ? Colors.White : Skin.Scene == 1 ? new Color(colour).Lightened(0.35f) : new Color(colour));
                if (warm < 0.02f)
                    continue;
                canvas.Edge(new Rect2(middle - new Vector2(42, 42), new Vector2(84, 76)), 18, 4, Skin.Focus with { A = warm });
                float wide = canvas.Wide(label, 22, true) + 36;
                var name = new Rect2(middle.X - wide / 2, 646, wide, 40);
                using var _ = canvas.Group(alpha: warm);
                canvas.Fill(name, 20, Skin.Contrast ? Colors.Black : new Color("3f4449"));
                canvas.Text(middle.X, 666, label, 22, Colors.White, WiiAlign.Middle, bold: true);
            }
        }
    }

    /// <summary>The ten games played last, one press away.</summary>
    private sealed class PlazaQuick : ConsolePage
    {
        private readonly GameEntry[] _games;
        private readonly ConsoleList _list = new("q", 5, 2);
        public PlazaQuick(ConsoleDeck deck, long game = 0) : base(deck)
        {
            _games = [.. deck.Games.OrderByDescending(item => deck.Launched.GetValueOrDefault(item.Id)).Take(10)];
            _list.Count = _games.Length;
            _list.Jump(Math.Max(0, Array.FindIndex(_games, item => item.Id == game)));
            Lists.Add(_list);
        }
        public override GameEntry? Game => _games.ElementAtOrDefault(_list.At);
        public override bool Dark => true;
        protected override bool Returns(ConsoleList list) => true;
        protected override string Start => _games.Length > 0 ? _list.Key : "back";
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            long game = Game?.Id ?? 0;
            return deck => new PlazaQuick(deck, game);
        }

        public override void Backdrop(WiiCanvas canvas)
        {
            canvas.Fill(canvas.Full, 0, new Color("0f1214"));
            if (!Skin.Contrast)
                Light(canvas, 720, 160, canvas.Full.Size.X * 0.7f, 700, new Color("454d54"));
        }

        public override void Draw(WiiCanvas canvas)
        {
            _list.Sync(canvas);
            if (!Skin.Contrast)
                canvas.Fill(new Rect2(104, 48, 1232, 702), 48, new Color(1, 1, 1, 0.25f));
            Skin.Panel(canvas, new Rect2(110, 54, 1220, 690));
            canvas.Text(160, 116, T("Inicio rápido", "Quick start"), 40, Skin.Ink, bold: true);
            canvas.Text(1180, 116, Deck.Profile?.Name ?? "", 26, Skin.Ink, WiiAlign.Right, bold: true, max: 400);
            if (ConsoleDrawing("face0") is { } face)
                canvas.Fit(face, new Rect2(1200, 78, 76, 76));
            for (int index = 0; index < _games.Length; index++)
            {
                var item = _games[index];
                var area = new Rect2(160 + index % 5 * 232, 186 + index / 5 * 212, 192, 192);
                string key = _list.Prefix + index;
                float warm = canvas.Warm(key, canvas.Target(key, area, item.Title, () => Deck.Launch(item), WiiCue.Label));
                ((PlazaSkin)Skin).Icon(canvas, area, inside => Tile(canvas, item, inside, 22, large: true), warm, 28);
            }
            if (Game is { } game)
            {
                canvas.Text(160, 640, game.Title, 32, Skin.Ink, bold: true, max: 560);
                canvas.Text(160, 684, $"{Deck.Last(game)} · {Deck.Hours(game)}", 23, Skin.Soft, max: 560);
                Press(canvas, "start", new Rect2(1030, 626, 250, 78), T("Iniciar", "Start"), T("Iniciar", "Start"), () => Deck.Launch(game), Plate.Main, cue: WiiCue.Label, size: 30);
            }
            BackPlate(canvas, new Rect2(750, 626, 250, 78), T("Menú", "Menu"));
        }
    }

    private sealed class PlazaMusic(ConsoleDeck deck, string key, int part) : ConsoleMusic(deck, key, part, 8, discs: 4)
    {
        public override void Draw(WiiCanvas canvas)
        {
            BackPlate(canvas, new Rect2(28, 26, 74, 62), "‹");
            Skin.Head(canvas, T("Música", "Music"));
            var levels = Levels(40);
            var full = canvas.Full;
            float wide = full.Size.X / 40;
            for (int bar = 0; bar < 40; bar++)
                canvas.Fill(new Rect2(full.Position.X + bar * wide + 5, 604 - levels[bar] * 300 - 6, wide - 10, levels[bar] * 300 + 6), 6, Skin.I("5cd2ee", 0.32f));
            var cover = new Rect2(70, 124, 440, 440);
            canvas.Shadow(cover, 46, 22, 0.34f, 9);
            canvas.Fill(cover, 46, Colors.White);
            CoverAt(canvas, cover.Grow(-10), 36);
            if (!Skin.Contrast)
                canvas.Fill(cover.Grow(-10) with { Size = new(420, 170) }, 34, ["ffffff55", "ffffff05"]);
            int lines = canvas.Words(550, 180, 330, PlayingName, 38, Skin.Over, 3, WiiAlign.Left, bold: true, gap: 1.15f);
            canvas.Words(550, 190 + lines * 44, 330, PlayingAbout, 24, Skin.OverSoft, 3, WiiAlign.Left);
            if (Number > 0)
                canvas.Text(550, 420, T($"Canción {Number} de {Math.Max(Number, Player.Active ? Player.Queue.Tracks.Count : Songs.Count)}", $"Song {Number} of {Math.Max(Number, Player.Active ? Player.Queue.Tracks.Count : Songs.Count)}"), 23, Skin.OverSoft);
            Key(canvas, "shuffle", new Rect2(550, 466, 96, 72));
            Key(canvas, "stop", new Rect2(662, 466, 96, 72));
            Key(canvas, "repeat", new Rect2(774, 466, 96, 72));
            Tabs(canvas, new Rect2(920, 34, 142, 54), new Vector2(154, 0), 22);
            Skin.Panel(canvas, new Rect2(920, 106, 450, 470));
            SongRows(canvas, new Rect2(932, 120, 420, 444), 24);

            canvas.Fill(new Rect2(full.Position.X, 604, full.Size.X, full.End.Y - 604), 0, Skin.Contrast ? ["000000", "000000"] : Skin.Scene == 1 ? ["2c3238", "1b2024"] : ["ffffff", "e1e7ea"]);
            canvas.Text(70, 634, Now, 24, Skin.Over, bold: true);
            SeekBar(canvas, new Rect2(160, 625, 920, 18));
            canvas.Text(1100, 634, Length, 24, Skin.Over, bold: true);
            Records(canvas, 70, 664, 100, 16, 20);
            VolumeBar(canvas, new Rect2(1240, 648, 84, 14), Skin.Over, 0.01f);
            canvas.Text(1370, 634, $"{T("Vol.", "Vol.")} {Player.Volume}", 22, Skin.Over, WiiAlign.Right);
            Key(canvas, "previous", new Rect2(900, 676, 112, 84));
            Key(canvas, "play", new Rect2(1030, 670, 170, 96), Plate.Main);
            Key(canvas, "next", new Rect2(1218, 676, 112, 84));
        }
    }

    private sealed class PlazaFilms(ConsoleDeck deck, long video, bool play) : ConsoleFilms(deck, video, play, 5, 1)
    {
        protected override void DrawWindow(WiiCanvas canvas)
        {
            BackPlate(canvas, new Rect2(28, 26, 74, 62), "‹");
            var place = new Rect2(290, 30, 860, 484);
            canvas.Shadow(place.Grow(9), 30, 24, 0.4f, 10);
            canvas.Fill(place.Grow(9), 30, new Color("1b1e21"));
            Picture(canvas, place, 22, 9);
            int lines = canvas.Words(40, 170, 226, Owner?.Title ?? "", 31, Skin.Over, 4, WiiAlign.Left, bold: true, gap: 1.15f);
            canvas.Words(40, 184 + lines * 36, 226, Title, 23, Skin.OverSoft, 4, WiiAlign.Left);
            Key(canvas, "less", new Rect2(1180, 60, 104, 74));
            Key(canvas, "more", new Rect2(1298, 60, 104, 74));
            Key(canvas, "play", new Rect2(1180, 148, 222, 104), Plate.Main);
            Key(canvas, "previous", new Rect2(1180, 266, 104, 74));
            Key(canvas, "next", new Rect2(1298, 266, 104, 74));
            Key(canvas, "stop", new Rect2(1180, 354, 104, 74));
            Key(canvas, "subtitles", new Rect2(1298, 354, 104, 74));
            Key(canvas, "full", new Rect2(1180, 442, 222, 74));
            Times(canvas, 290, 1150, 556, 24, Skin.Over);
            var full = canvas.Full;
            canvas.Fill(new Rect2(full.Position.X, 594, full.Size.X, full.End.Y - 594), 0, Skin.Contrast ? ["000000", "000000"] : Skin.Scene == 1 ? ["2c3238", "1b2024"] : ["ffffff", "e1e7ea"]);
            Films(canvas, 70, 618, new Vector2(248, 140), new Vector2(263, 0), 18);
        }
    }

    // ---- The square: people around the games, which say what is known of each -------------------------------------------

    private sealed class PlazaSquare : ConsolePage
    {
        private static readonly (float X, float Y)[] Spots = [(220, 300), (840, 300), (520, 196), (1190, 210), (720, 590), (360, 556), (1090, 556)];
        private readonly GameEntry[] _games;
        private readonly List<(float X, float Y, int Who, float Beat)> _people = [];
        private int _at;

        public PlazaSquare(ConsoleDeck deck, long game = 0) : base(deck)
        {
            // What was played last, and the last place for one that has not been played yet.
            var played = deck.Games.Where(item => deck.Launched.ContainsKey(item.Id)).OrderByDescending(item => deck.Launched[item.Id]).Take(6).ToArray();
            _games = [.. played.Concat(deck.Games.Where(item => !deck.Launched.ContainsKey(item.Id)).OrderBy(item => item.Id * 7919 % 101)).Take(7)];
            _at = Math.Max(0, Array.FindIndex(_games, item => item.Id == game));
            uint seed = 7;
            float Any() => (seed = (uint)(seed * 16807UL % 2147483647)) / 2147483647f;
            for (int spot = 0; spot < _games.Length; spot++)
                for (int person = 0; person < 17; person++)
                {
                    float turn = person / 17f * MathF.Tau + Any() * 0.3f, round = 130 + Any() * 46;
                    _people.Add((Spots[spot].X + MathF.Cos(turn) * round, Spots[spot].Y + 48 + MathF.Sin(turn) * round * 0.52f, (int)(Any() * 8), Any() * 6));
                }
            for (int person = 0; person < 44; person++)
                _people.Add((-160 + Any() * 1760, 120 + Any() * 580, (int)(Any() * 8), Any() * 6));
            _people.RemoveAll(person => Enumerable.Range(0, _games.Length).Any(spot => Math.Abs(person.X - Spots[spot].X) < 88 && person.Y > Spots[spot].Y - 140 && person.Y < Spots[spot].Y + 100));
            _people.Sort((one, other) => one.Y.CompareTo(other.Y));
        }

        public override GameEntry? Game => _games.ElementAtOrDefault(_at);
        protected override string Start => _games.Length > 0 ? "at" + _at : "back";
        public override string Spoken => Canvas.Selected.StartsWith("at") && Game is { } game ? $"{game.Title}. {Saying(game)}" : Canvas.SelectedLabel;
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            long game = Game?.Id ?? 0;
            return deck => new PlazaSquare(deck, game);
        }

        private string Saying(GameEntry game) => !Deck.Launched.ContainsKey(game.Id) ? T("Todavía sin estrenar", "Still unplayed") : (game.Id % 2 == 0 || Deck.Played(game).Ticks == 0)
            ? T("Última partida: ", "Last session: ") + Deck.Last(game).ToLower() : T($"{Deck.Hours(game)} jugadas", $"{Deck.Hours(game)} played");

        public override void Draw(WiiCanvas canvas)
        {
            if (canvas.Selected.StartsWith("at") && int.TryParse(canvas.Selected[2..], out int chosen) && chosen < _games.Length)
                _at = chosen;
            int person = 0;
            foreach (int spot in Enumerable.Range(0, _games.Length).OrderBy(index => Spots[index].Y))
            {
                for (; person < _people.Count && _people[person].Y < Spots[spot].Y + 60; person++)
                    Person(_people[person]);
                Icon(spot);
            }
            for (; person < _people.Count; person++)
                Person(_people[person]);
            for (int spot = 0; spot < _games.Length; spot++)
            {
                string text = Saying(_games[spot]);
                float wide = canvas.Wide(text, 21, true) + (Skin.Contrast ? 60 : 36), x = Spots[spot].X, y = Spots[spot].Y - 118;
                var bubble = new Rect2(x - wide / 2, y - 21, wide, 42);
                canvas.Shadow(bubble, 18, 6, 0.3f, 3);
                canvas.Fill(bubble, 18, Skin.Contrast ? Colors.Black : Colors.White);
                canvas.Shape([new(x - 9, y + 20), new(x + 9, y + 20), new(x, y + 33)], Skin.Contrast ? Colors.White : Colors.White);
                if (Skin.Contrast)
                    canvas.Edge(bubble, 18, 2, Colors.White);
                canvas.Text(x, y, text, 21, Skin.Ink, WiiAlign.Middle, bold: true);
            }

            var full = canvas.Full;
            canvas.Fill(new Rect2(full.Position.X, 706, full.Size.X, full.End.Y - 706), 0, Skin.Contrast ? Colors.Black : Skin.Scene == 1 ? new Color("22282d") : new Color(1, 1, 1, 0.94f));
            BackPlate(canvas, new Rect2(40, 720, 160, 56), T("Menú", "Menu"));
            if (Game is not { } game)
            {
                canvas.Text(720, 360, T("La plaza se llenará con tus juegos.", "The square will fill with your games."), 34, Skin.Over, WiiAlign.Middle, bold: true);
                return;
            }
            float name = canvas.Text(226, 748, game.Title, 29, Skin.Over, bold: true, max: 420);
            canvas.Text(246 + name, 749, Saying(game), 22, Skin.OverSoft, max: 300);
            Press(canvas, "options", new Rect2(1006, 720, 180, 56), T("Opciones", "Options"), T("Opciones", "Options"), () => Extra(), size: 24);
            Press(canvas, "start", new Rect2(1204, 720, 196, 56), T("Iniciar", "Start"), T("Iniciar", "Start"), () => Deck.Launch(game), Plate.Main, cue: WiiCue.Label, size: 26);

            void Person((float X, float Y, int Who, float Beat) one)
            {
                float beat = Deck.Still ? 0 : Math.Max(0, MathF.Sin(Clock * 2 + one.Beat) - 0.75f) * 36, size = 28 + one.Y / 45;
                if (ConsoleDrawing("person" + one.Who) is { } drawing)
                    canvas.Fit(drawing, new Rect2(one.X - size / 2, one.Y - 30 - beat, size, size * 2));
            }

            void Icon(int spot)
            {
                var item = _games[spot];
                string key = "at" + spot;
                float up = Deck.Still ? 0 : 6 * MathF.Sin(Clock * 1.85f + spot), x = Spots[spot].X, y = Spots[spot].Y - up;
                var area = new Rect2(x - 75, y - 75, 150, 150);
                if (!Skin.Contrast)
                    Light(canvas, x, Spots[spot].Y + 88, 92, 24, new Color(0.2f, 0.28f, 0.33f, 0.45f));
                float warm = canvas.Warm(key, canvas.Target(key, area, item.Title, () => Deck.Launch(item), WiiCue.Label));
                ((PlazaSkin)Skin).Icon(canvas, area, inside => Tile(canvas, item, inside, 24, large: true), Math.Max(warm, spot == _at ? 0.45f : 0), 30);
            }
        }
    }
}
