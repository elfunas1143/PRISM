using Godot;
using ProjectLauncher.Core;

/// <summary>«Espectro», after the menu of the first PlayStation: words over ragged rainbows on a dark blue, or its grey tiles.</summary>
public partial class ProfilesScreen
{
    private sealed class SpectrumSkin(ConsoleDeck deck) : ConsoleSkin(deck)
    {
        protected override (string, float, float)[] Shades => [(T("Azul", "Blue"), 0, 1), (T("Violeta", "Violet"), 40, 1), (T("Magenta", "Magenta"), 85, 0.95f), (T("Rojo", "Red"), 122, 0.95f), (T("Verde", "Green"), -110, 0.9f), (T("Turquesa", "Turquoise"), -55, 1), (T("Gris", "Grey"), 0, 0.12f)];
        public override string[] Scenes => [T("Azul", "Blue"), T("Gris", "Grey")];
        public override string SceneName => T("Menú", "Menu");
        public override (string, string[])? Detail => (T("Bandas", "Bands"), [T("Arcoíris", "Rainbow"), T("Fuego", "Fire"), T("Hielo", "Ice"), T("Bosque", "Forest")]);
        public bool Grey => Scene == 1;
        public override (Font, Font) Letters => (ConsoleFont("Archivo", 800, 125), ConsoleFont("Archivo", 900, 125));
        public override Color Ink => Colors.White;
        public override Color Soft => I("b9c0ff");
        public override Color Focus => Contrast ? Colors.Yellow : new("ffe14a");
        public override GridPalette Palette => Dark("0a0a44", "14145a", "23237a", "3d46c8", "ffffff", "c4caff", "ffe14a", "10104a");
        public override (Color, string[], float) Bar => (C("0a0a44"), ["ffe14a", "ffe14a"], 0);

        public override ConsolePage Main() => new SpectrumMain(Deck);
        public override ConsolePage Games(long game = 0, string shelf = "") => new SpectrumGames(Deck, game, shelf);
        public override ConsoleMusic Music(string key = "", int part = -1) => new SpectrumMusic(Deck, key, part);
        public override ConsoleFilms Films(long video = 0, bool play = false) => new SpectrumFilms(Deck, video, play);

        protected override void DrawBack(WiiCanvas canvas)
        {
            var full = canvas.Full;
            canvas.Fill(full, 0, C("06063a"));
            Light(canvas, 650, 365, full.Size.X * 0.85f, full.Size.Y * 0.95f, C("2a2cb0"));
            Light(canvas, 650, 365, full.Size.X * 0.5f, full.Size.Y * 0.62f, C("3b46d6", 0.8f));
            for (float y = full.Position.Y + 30; y < full.End.Y; y += 80)
                for (float x = 40 - MathF.Ceiling((40 - full.Position.X) / 80) * 80; x < full.End.X; x += 80)
                    canvas.Fill(new Rect2(x - 3, y - 3, 6, 6), 0, C("0a0a4a", 0.8f));
        }

        public void Ball(WiiCanvas canvas, float x, float y, float radius)
        {
            if (Contrast)
                return;
            float time = Deck.Still ? 0 : (float)Deck.Clock * 0.7f + x;
            (x, y) = (x + 7 - 7 * MathF.Cos(time), y - 9 + 9 * MathF.Cos(time));
            canvas.Dot(x, y, radius, C("0c0c48"));
            for (int step = 1; step <= 30; step++)
                canvas.Dot(x - radius * 0.0088f * step, y - radius * 0.012f * step, radius * (1 - step * 0.031f), C("0c0c48").Lerp(C("6464d6"), step / 30f));
        }

        private static readonly Dictionary<int, ImageTexture> Torn = [];
        private static readonly string[][] Hues =
        [
            ["1fd13a", "e8f020", "ff3b1f", "ff28c8", "2be0d0", "43e02a", "ffb31f", "d32bff"], ["ffd21f", "ff8a1f", "ff3b1f", "c81414", "ff6a1f", "ffd84a", "ff4a1f", "a81414"],
            ["bff4ff", "4ac8ff", "2b6cff", "8a7cff", "5fe8ff", "ffffff", "3aa0ff", "b0a0ff"], ["1f8a3a", "8ad12a", "e8e020", "3fae49", "0f6a4a", "b8d820", "2fd16a", "146a2a"]
        ];

        /// <summary>A band of colours torn by noise, made once for each of the four and each set of colours.</summary>
        private ImageTexture Tear(int number)
        {
            int key = Extra * 10 + number;
            if (Torn.TryGetValue(key, out var made))
                return made;
            const int wide = 480, tall = 150;
            var hues = Hues[Extra].Select(hue => new Color(hue)).ToArray();
            using var noise = new FastNoiseLite { Seed = number * 7 + 1, NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 1, FractalOctaves = 3 };
            var data = new byte[wide * tall * 4];
            for (int y = 0; y < tall; y++)
                for (int x = 0; x < wide; x++)
                {
                    float across = noise.GetNoise2D(x * 0.06f, y * 0.016f) * 62, down = noise.GetNoise2D(x * 0.06f + 300, y * 0.016f + 70) * 76;
                    float at = (x + across - 34) / (wide - 68), edge = 34 - Math.Abs(y + down - tall / 2f), side = Math.Min(x + across - 34, wide - 34 - x - across);
                    float seen = Math.Clamp(Math.Min(edge, side) / 1.6f + 0.5f, 0, 1), hue = Math.Clamp(at, 0, 0.999f) * (hues.Length - 1);
                    var colour = hues[(int)hue].Lerp(hues[(int)hue + 1], hue - (int)hue);
                    int place = (y * wide + x) * 4;
                    (data[place], data[place + 1], data[place + 2], data[place + 3]) = ((byte)(colour.R * 255), (byte)(colour.G * 255), (byte)(colour.B * 255), (byte)(seen * 255));
                }
            var image = Image.CreateFromData(wide, tall, false, Image.Format.Rgba8, data);
            image.GenerateMipmaps();
            return Torn[key] = ImageTexture.CreateFromImage(image);
        }

        /// <summary>A word over its band; the chosen one is brighter.</summary>
        public void Splash(WiiCanvas canvas, Rect2 own, string text, float size, int number, float warm)
        {
            if (Contrast)
            {
                canvas.Fill(own.Grow(-4), 6, Colors.Black);
                canvas.Edge(own.Grow(-4), 6, 2 + warm * 5, warm > 0.02f ? Colors.Yellow : Colors.White);
            }
            else
            {
                float light = 0.7f + 0.3f * warm, tall = own.Size.Y * 1.45f;
                canvas.Region(Tear(1 + number % 4), new Rect2(own.Position.X, own.GetCenter().Y - tall / 2, own.Size.X, tall), new Rect2(0, 0, 480, 150), new Color(light, light, light));
            }
            canvas.Text(own.GetCenter().X, own.GetCenter().Y, text.ToUpperInvariant(), size, Colors.White, WiiAlign.Middle, bold: true, max: own.Size.X * 0.92f, halo: size * 0.13f, rim: C("10105a"));
        }

        protected override void DrawPanel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Fill(area, 0, C("0a0a44", 0.94f));
            canvas.Edge(area, 0, 3, C("3d46c8"));
        }

        protected override Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            if (role >= Plate.Red)
            {
                // The round buttons of the player, each of its colour.
                var tone = new Color(role switch { Plate.Red => "e02a2a", Plate.Green => "1fae4a", Plate.Blue => "1f7fd1", _ => "d9b51f" });
                float radius = own.Size.X / 2;
                for (int step = 0; step <= 16; step++)
                    canvas.Dot(-radius * 0.011f * step, -radius * 0.015f * step, radius * (1 - step * 0.052f), new Color("08082c").Lerp(tone.Lightened(0.25f * warm), 0.25f + step / 16f * 0.75f));
                Light(canvas, -radius * 0.32f, -radius * 0.44f, radius * 0.6f, radius * 0.5f, new Color(1, 1, 1, 0.6f));
                if (on)
                    canvas.Ring(0, 0, radius + 3, 5, Focus);
                if (warm > 0.02f)
                    canvas.Ring(0, 0, radius + 8, 5, Focus with { A = warm });
                return Colors.White;
            }
            canvas.Fill(own, 0, on ? Focus : C("0a0a44").Lerp(C("2b2ba0"), warm));
            canvas.Edge(own, 0, 3, C("3d46c8").Lerp(Focus, warm));
            if (warm > 0.02f)
                canvas.Edge(own.Grow(6), 0, 4, Focus with { A = warm });
            return on ? new Color("10104a") : Colors.White;
        }

        public override void Head(WiiCanvas canvas, string title)
        {
            canvas.Fill(new Rect2(420, 36, 600, 68), 0, C("0a0a44"));
            canvas.Edge(new Rect2(420, 36, 600, 68), 0, 3, I("3d46c8"));
            canvas.Text(720, 70, title.ToUpperInvariant(), 32, Colors.White, WiiAlign.Middle, bold: true, max: 560);
        }

        public override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (warm > 0.02f)
                canvas.Edge(area.Grow(-2), 0, 4, Focus with { A = warm });
            return on ? Focus : Colors.White;
        }
    }

    private abstract class SpectrumPlace(ConsoleDeck deck) : ConsolePage(deck)
    {
        protected SpectrumSkin Own => (SpectrumSkin)Skin;
    }

    /// <summary>A word over its band that can be chosen, in any page of «Espectro».</summary>
    private static float SpectrumWord(ConsoleDeck deck, string key, Rect2 area, string text, int number, Action press, float size = 0, WiiCue cue = WiiCue.Select)
    {
        var canvas = deck.Canvas;
        float warm = canvas.Warm(key, canvas.Target(key, area, text, press, cue));
        using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.07f * warm);
        ((SpectrumSkin)deck.Skin).Splash(canvas, new Rect2(-area.Size / 2, area.Size), text, size > 0 ? size : area.Size.Y * 0.4f, number, warm);
        return warm;
    }

    private sealed class SpectrumMain(ConsoleDeck deck) : SpectrumPlace(deck)
    {
        private float _hand = -1;
        private int _at;
        protected override string Start => "games";
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new SpectrumMain(deck);
        public override ConsolePage? Special() => new SpectrumViewer(Deck);
        public override string? SpecialName => T("Visor de sonido", "Sound viewer");

        private (string Key, string Text, string About, Action Press)[] Choices =>
        [
            ("games", T("Juegos", "Games"), Deck.Games.Count == 1 ? T("1 juego", "1 game") : T($"{Deck.Games.Count} juegos", $"{Deck.Games.Count} games"), () => Deck.Open(Skin.Games())),
            ("music", T("Lector de CD", "CD player"), Screen._music.Track?.Title ?? T("Tu música", "Your music"), () => Deck.Open(Skin.Music())),
            ("films", T("Vídeos", "Videos"), T("Tráileres y vídeos", "Trailers and videos"), () => Deck.Open(Skin.Films())),
            ("viewer", T("Visor de sonido", "Sound viewer"), T("Cinco efectos", "Five effects"), () => Deck.Open(new SpectrumViewer(Deck)))
        ];

        public override Color? Hints => Own.Grey && !Skin.Contrast ? new Color("14141c") : null;
        private void Change() => Deck.SaveLook(Deck.Look with { Scene = Own.Grey ? 0 : 1 });

        public override void Backdrop(WiiCanvas canvas)
        {
            if (!Own.Grey || Skin.Contrast)
            {
                base.Backdrop(canvas);
                return;
            }
            // The wall of the grey menu: tiles of 72, lit from above.
            var full = canvas.Full;
            canvas.Fill(full, 0, new Color("6e7075"));
            Light(canvas, 720, 324, full.Size.X * 0.85f, full.Size.Y, new Color("babcc1"));
            float left = MathF.Floor(full.Position.X / 72) * 72;
            for (float x = left; x < full.End.X; x += 72)
            {
                canvas.Fill(new Rect2(x, full.Position.Y, 2, full.Size.Y), 0, new Color(1, 1, 1, 0.42f));
                canvas.Fill(new Rect2(x + 69, full.Position.Y, 3, full.Size.Y), 0, new Color(0, 0, 0, 0.36f));
            }
            for (float y = 0; y < 810; y += 72)
            {
                canvas.Fill(new Rect2(full.Position.X, y, full.Size.X, 2), 0, new Color(1, 1, 1, 0.42f));
                canvas.Fill(new Rect2(full.Position.X, y + 69, full.Size.X, 3), 0, new Color(0, 0, 0, 0.36f));
            }
        }

        public override void Draw(WiiCanvas canvas)
        {
            var choices = Choices;
            int found = Array.FindIndex(choices, choice => choice.Key == canvas.Selected);
            if (found >= 0)
                _at = found;
            float sway = Deck.Still ? 0 : 6 - 6 * MathF.Cos(Clock * 7);
            if (Own.Grey)
                DrawGrey(canvas, choices, sway);
            else
            {
                Own.Ball(canvas, 410, 150, 92);
                Own.Ball(canvas, 560, 250, 64);
                Own.Ball(canvas, 1040, 560, 122);
                Own.Ball(canvas, 1220, 330, 40);
                Skin.Panel(canvas, new Rect2(960, 50, 400, 62));
                canvas.Text(1160, 81, T("MENÚ PRINCIPAL", "MAIN MENU"), 29, Colors.White, WiiAlign.Middle, bold: true, max: 370);
                canvas.Text(1160, 148, choices[_at].About, 22, Skin.Soft, WiiAlign.Middle, max: 440);
                for (int index = 0; index < 4; index++)
                    SpectrumWord(Deck, choices[index].Key, new Rect2(250, 190 + index * 130, 640, 116), choices[index].Text, index, choices[index].Press, 46);
                _hand = Follow(248 + _at * 130);
                if (found >= 0 && ConsoleDrawing("ps1hand") is { } hand)
                    canvas.Fit(hand, new Rect2(142 + sway, _hand - 26, 76, 53));
            }
            var look = Own.Grey ? new Rect2(1060, 696, 264, 54) : new Rect2(1080, 716, 300, 50);
            Press(canvas, "look", look, Own.Grey ? T("Cambiar a azul", "Change to blue") : T("Cambiar a gris", "Change to grey"), T("Cambiar de menú", "Change the menu"), Change, size: 21);
            Press(canvas, "settings", look with { Position = look.Position - new Vector2(260, 0), Size = new(236, 54) }, T("Ajustes", "Settings"), T("Ajustes", "Settings"), () => Deck.Open(new ConsoleSettings(Deck)), size: 21);
        }

        private float Follow(float to) => _hand < 0 || Deck.Still ? to : Mathf.Lerp(_hand, to, 1 - MathF.Exp(-Math.Min(0.05f, (float)Screen.GetProcessDeltaTime()) * 22));

        private void DrawGrey(WiiCanvas canvas, (string Key, string Text, string About, Action Press)[] choices, float sway)
        {
            string[] colours = ["d8a912", "b3141c", "1f5fae", "1c8a45"], drawings = ["ps1games", "ps1music", "ps1films", "ps1viewer"];
            string[] names = [T("JUEGOS", "GAMES"), T("MÚSICA", "MUSIC"), T("VÍDEOS", "VIDEOS"), T("VISOR", "VIEWER")];
            for (int index = 0; index < 4; index++)
            {
                var area = new Rect2(117 + index * 312, 216, 270, 330);
                float warm = canvas.Warm(choices[index].Key, canvas.Target(choices[index].Key, area, choices[index].Text, choices[index].Press));
                var label = new Rect2(area.Position, new Vector2(270, 62));
                canvas.Fill(label with { Position = label.Position + new Vector2(4, 5) }, 0, new Color(0, 0, 0, 0.35f));
                canvas.Fill(label, 0, Skin.Contrast ? Colors.Black : new Color(colours[index]));
                canvas.Text(label.GetCenter().X, label.GetCenter().Y, names[index], 28, Colors.White, WiiAlign.Middle, bold: true, max: 250);
                using (canvas.Group(area.GetCenter().X, 422, 1 + 0.18f * warm))
                    if (ConsoleDrawing(drawings[index]) is { } drawing)
                    {
                        canvas.Fit(drawing, new Rect2(-78, -79, 170, 176), new Color(0, 0, 0, 0.35f));
                        canvas.Fit(drawing, new Rect2(-85, -88, 170, 176));
                    }
                if (warm > 0.02f && Skin.Contrast)
                    canvas.Edge(area.Grow(10), 0, 6, Colors.Yellow with { A = warm });
            }
            _hand = Follow(252 + _at * 312);
            if (canvas.Lit && choices.Any(choice => choice.Key == canvas.Selected) && ConsoleDrawing("ps1hand") is { } hand)
                using (canvas.Group(_hand, 580 + sway, turn: -MathF.PI / 2))
                    canvas.Fit(hand, new Rect2(-42, -29, 84, 58));
            var last = Deck.LastPlayed;
            if (last is not null)
                canvas.Text(120, 726, last.Title + "   " + Deck.Hours(last), 30, Colors.White, bold: true, max: 640, halo: 4, rim: new Color(0, 0, 0, 0.55f));
        }
    }

    // ---- Two memory cards: the group chosen and another with the favourites or what was played last --------------------

    private abstract class ConsoleCards : ConsoleGames
    {
        protected ConsoleList Second { get; }
        protected IReadOnlyList<GameEntry> SecondGames { get; }
        protected string SecondName { get; }
        private bool _second;

        protected ConsoleCards(ConsoleDeck deck, long game, string shelf, int columns, int rows) : base(deck, game, shelf, columns, rows)
        {
            var favourites = deck.Games.Where(item => item.Personal.Favorite).ToArray();
            SecondGames = favourites.Length > 0 ? favourites : [.. deck.Games.Where(item => deck.Launched.ContainsKey(item.Id)).OrderByDescending(item => deck.Launched[item.Id])];
            SecondName = favourites.Length > 0 ? T("Favoritos", "Favourites") : T("Recientes", "Recent");
            Second = new ConsoleList("s", columns, rows) { Count = SecondGames.Count };
            Lists.Add(Second);
        }

        public override GameEntry? Game => _second ? SecondGames.ElementAtOrDefault(Second.At) : base.Game;
        public override Rect2? Selection => Second.Of(Canvas.Selected) is not null ? Canvas.SelectedArea : base.Selection;
        public override string Spoken => Second.Of(Canvas.Selected) is not null && Game is { } game ? $"{game.Title}. {Deck.About(game)}. {Deck.Hours(game)}" : base.Spoken;
        protected override bool Returns(ConsoleList list) => true;

        protected void SyncCards(WiiCanvas canvas)
        {
            List.Sync(canvas);
            Second.Sync(canvas);
            if (List.Of(canvas.Selected) is not null || canvas.Selected == "group")
                _second = false;
            else if (Second.Of(canvas.Selected) is not null)
                _second = true;
        }

        /// <summary>The games of one of the cards, each in its square, and the empty ones.</summary>
        protected void Squares(WiiCanvas canvas, bool second, float x, float y, float size, float gap, Action<Rect2, GameEntry?, float> square)
        {
            var (list, games) = second ? (Second, SecondGames) : (List, Games);
            int chosen = -1;
            for (int turn = 0; turn < 2; turn++)
                for (int slot = 0; slot < list.Room; slot++)
                {
                    int index = list.From + slot;
                    var area = new Rect2(x + slot % list.Columns * (size + gap), y + slot / list.Columns * (size + gap), size, size);
                    if (index >= games.Count)
                    {
                        if (turn == 0)
                            square(area, null, 0);
                        continue;
                    }
                    if (turn == 1 && index != chosen)
                        continue;
                    var game = games[index];
                    string key = list.Prefix + index;
                    if (turn == 0)
                    {
                        bool on = canvas.Target(key, area, game.Title, () => Deck.Launch(game), WiiCue.Label);
                        float warm = canvas.Warm(key, on || second == _second && index == list.At && List.Of(canvas.Selected) is null && Second.Of(canvas.Selected) is null);
                        if (warm > 0.02f && index == list.At)
                        {
                            // The chosen one goes over the others.
                            chosen = index;
                            continue;
                        }
                        square(area, game, warm);
                    }
                    else
                        square(area, game, canvas.Warm(key, true));
                }
        }
    }

    private sealed class SpectrumGames(ConsoleDeck deck, long game, string shelf) : ConsoleCards(deck, game, shelf, 4, 5)
    {
        private SpectrumSkin Own => (SpectrumSkin)Skin;
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new SpectrumGames(deck, chosen, group);
        }

        public override void Draw(WiiCanvas canvas)
        {
            SyncCards(canvas);
            SpectrumWord(Deck, "group", new Rect2(40, 36, 400, 90), Group, 0, () => TurnGroup(1), 34, WiiCue.Page);
            Own.Splash(canvas, new Rect2(1000, 36, 400, 90), SecondName, 34, 1, 0);
            Cards(false, 62);
            Cards(true, 1022);
            Skin.Panel(canvas, new Rect2(520, 50, 400, 62));
            canvas.Text(720, 81, "MEMORY CARD", 29, Colors.White, WiiAlign.Middle, bold: true);
            SpectrumWord(Deck, "start", new Rect2(500, 150, 440, 96), StartName, 0, () => { if (Game is { } game) Deck.Launch(game); }, 40, WiiCue.Label);
            SpectrumWord(Deck, "trailer", new Rect2(500, 256, 440, 96), T("Tráiler", "Trailer"), 1, () => { if (Game is { } game) Deck.Watch(game); }, 40);
            SpectrumWord(Deck, "options", new Rect2(500, 362, 440, 96), T("Opciones", "Options"), 2, () => Extra(), 40);
            SpectrumWord(Deck, "back", new Rect2(500, 468, 440, 96), T("Salir", "Exit"), 3, Deck.Close, 40, WiiCue.Back);
            Skin.Panel(canvas, new Rect2(62, 630, 1316, 122));
            if (Game is not { } shown)
            {
                Empty(canvas, 660);
                return;
            }
            Tile(canvas, shown, new Rect2(80, 643, 96, 96));
            canvas.Text(204, 670, shown.Title, 38, Colors.White, bold: true, max: 830);
            canvas.Text(204, 718, Deck.About(shown), 22, Skin.Soft, max: 830);
            canvas.Text(1354, 670, Deck.Hours(shown), 26, Colors.White, WiiAlign.Right, bold: true, max: 300);
            canvas.Text(1354, 716, Deck.Last(shown), 21, Skin.Soft, WiiAlign.Right, max: 300);

            void Cards(bool second, float x)
            {
                Squares(canvas, second, x, 142, 80, 12, (area, game, warm) =>
                {
                    canvas.Fill(area, 0, Skin.C("050532", 0.6f));
                    if (game is not null)
                        Tile(canvas, game, area.Grow(-2));
                    canvas.Edge(area, 0, 3, Skin.I("3a40b4"));
                    if (warm < 0.02f)
                        return;
                    bool blink = Deck.Still || Clock * 4 % 2 < 1.3f;
                    canvas.Edge(area.Grow(3), 0, 7, Skin.Focus with { A = warm * (blink ? 1 : 0.55f) });
                });
                if (second && SecondGames.Count == 0)
                    canvas.Words(1200, 340, 320, T("Aquí saldrán tus favoritos.", "Your favourites will be here."), 24, Colors.White, 3);
            }
        }
    }

    // ---- The CD player ----------------------------------------------------------------------------------------------

    private sealed class SpectrumMusic(ConsoleDeck deck, string key, int part) : ConsoleMusic(deck, key, part, 7)
    {
        private SpectrumSkin Own => (SpectrumSkin)Skin;
        public override ConsolePage? Special() => new SpectrumViewer(Deck);
        public override string? SpecialName => T("Visor de sonido", "Sound viewer");

        public override void Draw(WiiCanvas canvas)
        {
            Own.Ball(canvas, 330, 130, 62);
            Own.Ball(canvas, 700, 140, 62);
            SpectrumRail(this, canvas, ["next", "repeat", "play", "stop", "shuffle", "previous"], (name, area) => Key(canvas, name, area, SpectrumPlate(name)));
            string number = Number == 0 ? "--" : Number.ToString("00");
            canvas.Text(170, 112, number, 80, Skin.Focus, bold: true);
            canvas.Text(320, 112, T("CANCIÓN", "SONG"), 20, Colors.White, bold: true);
            canvas.Text(460, 112, Now, 70, Colors.White, bold: true);
            canvas.Text(720, 98, "MIN", 20, Colors.White, bold: true);
            canvas.Text(720, 126, "SEG", 20, Colors.White, bold: true);
            Skin.Panel(canvas, new Rect2(860, 44, 520, 52));
            canvas.Text(1120, 70, T("LECTOR DE CD", "CD PLAYER"), 26, Colors.White, WiiAlign.Middle, bold: true);
            Tabs(canvas, new Rect2(860, 112, 164, 52), new Vector2(178, 0), 20);

            // The cover, and the sound moving at both sides.
            var box = new Rect2(180, 196, 520, 344);
            canvas.Fill(box, 0, Skin.C("06063c", 0.6f));
            var levels = Levels(12);
            for (int index = 0; index < 12; index++)
            {
                float tall = 8 + levels[index] * 240, x = index < 6 ? 192 + index * 13.5f : 608 + (index - 6) * 13.5f;
                canvas.Fill(new Rect2(x, 536 - tall, 11, tall), 0, Skin.Contrast ? ["ffffff", "ffffff"] : ["ff28c8", "ffe14a@.4", "2be0d0"]);
            }
            CoverAt(canvas, new Rect2(284, 204, 312, 312), 0);
            canvas.Fill(new Rect2(180, 462, 520, 78), 0, Skin.C("060632", 0.9f));
            canvas.Text(200, 486, PlayingName, 28, Colors.White, bold: true, max: 480);
            canvas.Text(200, 519, PlayingAbout, 20, Skin.Soft, max: 480);
            canvas.Edge(box, 0, 3, Skin.I("6a74f0"));

            SongRows(canvas, new Rect2(730, 190, 630, 350), 24);
            SeekBar(canvas, new Rect2(180, 562, 780, 20));
            VolumeBar(canvas, new Rect2(1120, 562, 190, 20), Colors.White, 20);
            Records(canvas, 180, 612, 96, 12, 0);
            Press(canvas, "viewer", new Rect2(836, 626, 270, 66), T("Visor de sonido", "Sound viewer"), T("Visor de sonido", "Sound viewer"), () => Deck.Open(new SpectrumViewer(Deck)), size: 20);
            SpectrumWord(Deck, "back", new Rect2(1110, 610, 280, 100), T("Salir", "Exit"), 2, Deck.Close, 38, WiiCue.Back);
        }
    }

    private static Plate SpectrumPlate(string key) => key switch { "play" or "stop" => Plate.Red, "next" or "more" => Plate.Green, "previous" or "less" => Plate.Gold, _ => Plate.Blue };

    /// <summary>The column of round buttons at the left of the players.</summary>
    private static void SpectrumRail(ConsolePage _, WiiCanvas canvas, string[] keys, Action<string, Rect2> draw)
    {
        for (int index = 0; index < keys.Length; index++)
            draw(keys[index], new Rect2(52, 60 + index * (keys.Length > 6 ? 82 : 92), 66, 66));
    }

    private sealed class SpectrumFilms(ConsoleDeck deck, long video, bool play) : ConsoleFilms(deck, video, play, 6, 1)
    {
        protected override void DrawWindow(WiiCanvas canvas)
        {
            var own = (SpectrumSkin)Skin;
            own.Ball(canvas, 1310, 400, 70);
            own.Ball(canvas, 1180, 450, 34);
            SpectrumRail(this, canvas, ["next", "more", "play", "stop", "less", "previous", "subtitles", "full"], (name, area) => Key(canvas, name, area, SpectrumPlate(name)));
            var place = new Rect2(170, 50, 920, 518);
            canvas.Fill(place.Grow(12), 0, Skin.C("0a0a44"));
            canvas.Edge(place.Grow(12), 0, 3, Skin.I("3d46c8"));
            Picture(canvas, place);
            Skin.Panel(canvas, new Rect2(1130, 50, 250, 62));
            canvas.Text(1255, 81, T("VÍDEOS", "VIDEOS"), 29, Colors.White, WiiAlign.Middle, bold: true);
            canvas.Words(1130, 160, 270, Title, 25, Colors.White, 3, WiiAlign.Left, bold: true, gap: 1.2f);
            if (Owner is { } game)
                canvas.Words(1130, 262, 270, game.Title, 20, Skin.Soft, 2, WiiAlign.Left, gap: 1.2f);
            canvas.Text(1130, 520, Now, 44, Skin.Focus, bold: true);
            canvas.Text(1390, 526, Length, 22, Colors.White, WiiAlign.Right);
            SeekBar(canvas, new Rect2(170, 594, 920, 20));
            SpectrumWord(Deck, "back", new Rect2(1120, 562, 280, 84), T("Salir", "Exit"), 1, Deck.Close, 34, WiiCue.Back);
            Films(canvas, 170, 648, new Vector2(190, 106), new Vector2(204, 0), 0);
        }
    }

    // ---- The sound viewer: every drawing goes away from the middle, leaving its trail -----------------------------------

    private sealed class SpectrumViewer(ConsoleDeck deck) : SpectrumPlace(deck)
    {
        private sealed record Mark(Vector2[] Points, Color Colour, float Width);
        private readonly List<Mark[]> _trail = [];
        private int _effect;
        private double _since, _idle, _time;
        private float[] _heard = new float[16];
        private string[] Effects => [T("Túnel", "Tunnel"), T("Rosa", "Rose"), T("Estrellas", "Stars"), T("Cinta", "Ribbon"), T("Mosaico", "Mosaic")];
        protected override string Start => "effect" + _effect;
        public override bool Black => true;
        private bool Shown => _idle < 4 || Deck.Still;
        public override bool HidesHints => !Shown;
        public override string HintKey => $"{Shown}";
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            int effect = _effect;
            return deck => new SpectrumViewer(deck) { _effect = effect };
        }

        public override void Backdrop(WiiCanvas canvas) => canvas.Fill(canvas.Full, 0, Colors.Black);
        public override bool Woken()
        {
            bool asleep = !Shown;
            _idle = 0;
            return asleep;
        }
        public override bool Turn(int step)
        {
            Set(Wrap(_effect + step, 5));
            Canvas.Choose("effect" + _effect);
            return true;
        }
        private void Set(int effect)
        {
            _effect = effect;
            _trail.Clear();
        }

        private float Beat(int index) => _heard[index % 16];

        public override void Tick(double delta)
        {
            (_idle, _since, _time) = (_idle + delta, _since + delta, _time + delta);
            if (_since < 1 / 30.0)
                return;
            var music = Screen._music;
            var heard = music.Playing ? music.Spectrum(16) : null;
            for (int index = 0; index < 16; index++)
                // Without a song it moves by itself, softly.
                _heard[index] = heard is not null ? Math.Max(_heard[index] - 0.06f, Math.Clamp(heard[index], 0, 1)) : 0.35f + 0.3f * MathF.Sin((float)_time * (1.2f + index % 5 * 0.4f) + index * 1.7f) * MathF.Cos((float)_time * 0.8f + index);
            _since = 0;
            _trail.Insert(0, [.. Made()]);
            int most = _effect switch { 4 => 1, 3 => 14, _ => 34 };
            if (_trail.Count > most)
                _trail.RemoveRange(most, _trail.Count - most);
        }

        private IEnumerable<Mark> Made()
        {
            float time = (float)_time, hue = time * 40;
            Color Tone(float add, float light = 1) => Color.FromHsv(Mathf.PosMod((hue + add) / 360, 1), 0.85f, light);
            switch (_effect)
            {
                case 0:
                    for (int ring = 0; ring < 3; ring++)
                    {
                        int sides = 6 + ring * 2;
                        float round = 60 + Beat(ring * 3) * 170 + ring * 50;
                        yield return new([.. Enumerable.Range(0, sides + 1).Select(side => Vector2.Right.Rotated(side * MathF.Tau / sides + time * (ring % 2 == 1 ? -1 : 1)) * round)], Tone(ring * 90), 7);
                    }
                    break;
                case 1:
                    for (int rose = 0; rose < 2; rose++)
                    {
                        float size = 60 + 150 * Beat(rose * 4 + 1);
                        yield return new([.. Enumerable.Range(0, 73).Select(step => { float turn = step / 72f * MathF.Tau; return Vector2.Right.Rotated(turn + time * 0.5f) * size * (1 + 0.6f * MathF.Sin(turn * (5 + rose * 2) + time * 2)); })], Tone(rose * 140), 6);
                    }
                    break;
                case 2:
                    for (int star = 0; star < 16; star++)
                        yield return new([Vector2.Right.Rotated(star * 2.399f + time * 0.3f) * (20 + 70 * Beat(star))], Tone(star * 22), 4 + Beat(star) * 9);
                    break;
                case 3:
                    for (int band = 0; band < 4; band++)
                        yield return new([.. Enumerable.Range(0, 73).Select(step => { float x = (step - 36) * 26; return new Vector2(x, MathF.Sin(x * 0.01f + time * 2 + band) * 190 * Beat(band * 3) + MathF.Sin(x * 0.0037f - time) * 70); })], Tone(band * 45), 14);
                    break;
                default: yield break;
            }
        }

        public override void Draw(WiiCanvas canvas)
        {
            if (_effect == 4)
            {
                float wide = canvas.Full.Size.X / 22;
                for (int column = 0; column < 22; column++)
                {
                    var colour = Color.FromHsv(Mathf.PosMod(((float)_time * 40 + column * 12) / 360, 1), 0.8f, 0.95f);
                    for (float y = 0; y < Beat(column) * 360; y += 27)
                    {
                        canvas.Fill(new Rect2(canvas.Full.Position.X + column * wide + 3, 400 + y, wide - 6, 21), 0, colour);
                        canvas.Fill(new Rect2(canvas.Full.Position.X + column * wide + 3, 379 - y, wide - 6, 21), 0, colour);
                    }
                }
            }
            for (int age = _trail.Count - 1; age >= 0; age--)
            {
                float grown = MathF.Pow(_effect == 2 ? 1.1f : _effect == 3 ? 1.04f : 1.07f, age), alpha = MathF.Pow(_effect == 3 ? 0.8f : 0.91f, age);
                using var _ = canvas.Group(720, 405, grown, age * (_effect == 3 ? 0.02f : 0.012f * MathF.Sin((float)_time * 0.4f)), alpha);
                foreach (var mark in _trail[age])
                    if (mark.Points.Length == 1)
                        canvas.Dot(mark.Points[0].X, mark.Points[0].Y, mark.Width, mark.Colour);
                    else
                        canvas.Line(mark.Points, mark.Width / MathF.Sqrt(grown), mark.Colour);
            }
            if (!Shown)
                return;
            var full = canvas.Full;
            canvas.Fill(full with { Size = new(full.Size.X, 130) }, 0, ["05052ee6", "05052e00"]);
            canvas.Fill(new Rect2(full.Position.X, 640, full.Size.X, full.End.Y - 640), 0, ["05052e00", "05052ee6@.6"]);
            BackPlate(canvas, new Rect2(50, 34, 150, 56), T("Salir", "Exit"));
            var music = Screen._music;
            canvas.Text(230, 62, music.Track is { } track ? $"{track.Title} · {track.Artist}" : T("Pon música para verla moverse.", "Play some music to see it move."), 28, Colors.White, bold: true, max: 880);
            if (music.Active)
                canvas.Text(1390, 62, MusicTime(music.PositionMs), 36, Skin.Focus, WiiAlign.Right, bold: true);
            Press(canvas, "previous", new Rect2(70, 694, 76, 60), "=previous", T("Canción anterior", "Previous song"), () => { if (music.Active) music.Previous(); });
            Press(canvas, "play", new Rect2(160, 694, 76, 60), music.Playing ? "=pause" : "=play", music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"), Deck.ToggleMusic);
            Press(canvas, "next", new Rect2(250, 694, 76, 60), "=next", T("Canción siguiente", "Next song"), () => { if (music.Active) music.Next(); });
            for (int index = 0; index < 5; index++)
            {
                int effect = index;
                Press(canvas, "effect" + index, new Rect2(380 + index * 200, 694, 186, 60), Effects[index], Effects[index], () => Set(effect), on: _effect == index, size: 21);
            }
        }
    }
}
