using Godot;
using ProjectLauncher.Core;

/// <summary>«Nave», after the Saturn: the dashboard of a ship among the stars, its memory and a journey where every game is a planet.</summary>
public partial class ProfilesScreen
{
    private sealed class ShipSkin(ConsoleDeck deck) : ConsoleSkin(deck)
    {
        private readonly Vector3[] _stars = [.. Enumerable.Range(0, 260).Select(star => new Vector3((star * 73.13f % 200 - 100) / 100, (star * 41.71f % 200 - 100) / 100, star * 29.3f % 100 / 100))];
        private double _seen;
        /// <summary>How fast the ship goes: still in the menus, forward with music, a jump between planets.</summary>
        public float Speed { get; set; }

        protected override (string, float, float)[] Shades => [(T("Plata", "Silver"), 0, 1), (T("Rojo", "Red"), 150, 1), (T("Verde", "Green"), -75, 0.9f), (T("Violeta", "Violet"), 65, 1), (T("Dorado", "Gold"), -165, 1)];
        public override string[] Scenes => [T("Nebulosa", "Nebula"), T("Solo estrellas", "Only stars"), T("Aurora", "Aurora")];
        public override string SceneName => T("Espacio", "Space");
        public override (string, string[])? Detail => (T("Cubos", "Cubes"), [T("Verdes", "Green"), T("Azules", "Blue"), T("Rojos", "Red"), T("Dorados", "Gold")]);
        public override (Font, Font) Letters => (ConsoleFont("SairaXC-Medium"), ConsoleFont("SairaXC-Bold"));
        public override Color Ink => Colors.White;
        public override Color Soft => I("bcd6ea");
        public override Color Focus => Contrast ? Colors.Yellow : Colors.White;
        /// <summary>The metal of the ship takes a little of the shade chosen.</summary>
        public Color Metal => Look.Tone % Shades.Length == 0 ? Colors.White : I("b4d0ff");
        public override GridPalette Palette => Dark("101c40", "1c2e66", "2c4898", "5d78c0", "ffffff", "c8dcf0", "a9f4ff", "04283c");
        public override (Color, string[], float) Bar => (C("0a1834", 0.85f), S("bff6ff", "2fb0d0"), 10);

        public override ConsolePage Main() => new ShipMain(Deck);
        public override ConsolePage Games(long game = 0, string shelf = "") => new ShipMemory(Deck, game, shelf);
        public override ConsoleMusic Music(string key = "", int part = -1) => new ShipMusic(Deck, key, part);
        public override ConsoleFilms Films(long video = 0, bool play = false) => new ShipFilms(Deck, video, play);

        protected override void DrawBack(WiiCanvas canvas)
        {
            var full = canvas.Full;
            canvas.Fill(full, 0, C("02030f"));
            if (Scene != 1)
            {
                Light(canvas, 1037, 162, full.Size.X * 0.42f, 520, C(Scene == 0 ? "46288c" : "1c7a5a", 0.75f));
                Light(canvas, 288, 324, full.Size.X * 0.36f, 430, C(Scene == 0 ? "0a4682" : "2a5a9a", 0.7f));
            }
            Stars(canvas);
        }

        public void Stars(WiiCanvas canvas)
        {
            float delta = Deck.Still ? 0 : (float)Math.Clamp(Deck.Clock - _seen, 0, 0.05);
            _seen = Deck.Clock;
            float going = 0.09f + Speed * 1.6f, wide = canvas.Full.Size.X * 0.35f;
            for (int star = 0; star < _stars.Length; star++)
            {
                ref var at = ref _stars[star];
                at.Z -= going * delta;
                if (at.Z <= 0.03f)
                    at.Z = 1;
                var here = new Vector2(720 + at.X * wide / at.Z, 340 + at.Y * 284 / at.Z);
                if (!canvas.Full.Grow(40).HasPoint(here))
                    continue;
                float near = 1 - at.Z, tail = at.Z + 0.004f + Speed * 0.07f;
                var colour = new Color(0.78f + near * 0.22f, 0.88f, 1, 0.25f + near * 0.75f);
                if (Speed > 0.05f)
                    canvas.Line([here, new(720 + at.X * wide / tail, 340 + at.Y * 284 / tail)], 1 + near * 2.4f, colour);
                else
                    canvas.Fill(new Rect2(here.X, here.Y, 1.3f + near * 2.6f, 1.3f + near * 2.6f), 0, colour);
            }
        }

        /// <summary>A drawing of the ship over the whole width, its edge going on in a wide window.</summary>
        public void Craft(WiiCanvas canvas, string name, float edge)
        {
            if (Contrast || ConsoleDrawing(name) is not { } drawing)
                return;
            var full = canvas.Full;
            if (full.Position.X < 0 && name != "screen" || full.Position.X < 0)
            {
                string[] metal = [.. new[] { "e2e9f2", "97a8c0@.28", "27334a" }.Select(stop => (new Color(stop[..6]) * Metal).ToHtml(false) + stop[6..])];
                canvas.Fill(new Rect2(full.Position.X, edge, -full.Position.X + 1, full.End.Y - edge), 0, metal);
                canvas.Fill(new Rect2(1439, edge, full.End.X - 1439, full.End.Y - edge), 0, metal);
            }
            canvas.Fit(drawing, new Rect2(0, 0, 1440, 810), Metal);
        }

        /// <summary>One of the two domes, with its glass cube.</summary>
        public void Dome(WiiCanvas canvas, float x, float level)
        {
            string[][] tones = [["beffbe", "14964a"], ["bedcff", "1450c8"], ["ffc8be", "c02818"], ["fff0b4", "c08a10"]];
            var (light, deep) = (new Color(tones[Extra][0]), new Color(tones[Extra][1]));
            var area = new Rect2(x, 318, 330, 232);
            var shape = new Vector2[44];
            for (int point = 0; point < 40; point++)
            {
                float turn = MathF.PI + point / 39f * MathF.PI;
                shape[point] = new(x + 165 + MathF.Cos(turn) * 165, 500 + MathF.Sin(turn) * 182);
            }
            (shape[40], shape[41], shape[42], shape[43]) = (new(area.End.X, 520), new(area.End.X - 30, 550), new(x + 30, 550), new(x, 520));
            if (!Contrast)
            {
                Light(canvas, x + 165, 440, 240, 190, light with { A = 0.3f });
                canvas.Shape(shape, [light.Lerp(Colors.White, 0.4f).ToHtml(false) + "55", deep.Darkened(0.5f).ToHtml(false) + "90@.45", light.ToHtml(false) + "b0"]);
            }
            float time = Deck.Still ? 0.6f : (float)Deck.Clock;
            Solid(canvas, x + 165, 440, 92 * (1 + level * 0.35f), -0.42f + time * 0.9f, time * 1.8f, light with { A = 0.72f }, deep with { A = 0.6f }, light.Lerp(Colors.White, 0.6f), 3);
            canvas.Line([.. shape, shape[0]], 5, Contrast ? Colors.White : new Color(0.8f, 0.89f, 0.93f, 0.9f) * Metal);
            if (!Contrast)
                using (canvas.Group(x + 110, 362, turn: -0.38f, tall: 0.42f))
                    Light(canvas, 0, 0, 78, 78, new Color(1, 1, 1, 0.75f));
        }

        /// <summary>The oval screen in the middle.</summary>
        public void Display(WiiCanvas canvas, float y)
        {
            Vector2[] Oval(float wide, float tall) => [.. Enumerable.Range(0, 72).Select(point => new Vector2(720 + MathF.Cos(point * MathF.Tau / 72) * wide, y + MathF.Sin(point * MathF.Tau / 72) * tall))];
            if (Contrast)
            {
                var plain = Oval(350, 71);
                canvas.Shape(plain, Colors.Black);
                canvas.Line([.. plain, plain[0]], 4, Colors.White);
                return;
            }
            Light(canvas, 720, y + 12, 400, 104, new Color(0, 0, 0, 0.55f));
            canvas.Shape(Oval(350, 71), [(new Color("e8eef6") * Metal).ToHtml(false), (new Color("5a6c88") * Metal).ToHtml(false)]);
            canvas.Shape(Oval(336, 59), S("2b93b8", "46c4e0@.4", "3ab4d4"));
            Light(canvas, 720, y, 330, 62, I("d4faff", 0.95f));
        }

        public Color OnDisplay => Contrast ? Colors.White : new("04283c");

        protected override void DrawPanel(WiiCanvas canvas, Rect2 area)
        {
            canvas.Fill(area, 18, C("0e1e50", 0.86f));
            canvas.Edge(area, 18, 3, I("6f8ad0"));
        }

        protected override Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            float radius = Math.Min(40, own.Size.Y / 2);
            string[] tones = role switch { Plate.Main or Plate.Gold => ["ffe98a", "d89a10"], Plate.Second or Plate.Back or Plate.Green => S("a9f4ff", "1f9cc0"), _ => S("8fb4ff", "2a4fc8") };
            canvas.Shadow(own, radius, 7, 0.5f, 5);
            canvas.Fill(own, radius, on ? ["fff6c8", "f0c040"] : tones);
            canvas.Fill(new Rect2(own.Position.X + radius * 0.5f, own.Position.Y + 5, own.Size.X - radius, own.Size.Y * 0.28f), own.Size.Y * 0.14f, new Color(1, 1, 1, 0.35f));
            canvas.Edge(own.Grow(-1), radius, 4, new Color(1, 1, 1, 0.75f));
            if (warm > 0.02f)
            {
                Light(canvas, 0, 0, own.Size.X * 0.8f, own.Size.Y, new Color(1, 1, 1, 0.35f * warm));
                canvas.Edge(own.Grow(5), radius + 5, 6, Colors.White with { A = warm });
            }
            return on || role is not (Plate.Usual or Plate.Blue or Plate.Red) ? new Color("0a1630") : Colors.White;
        }

        public override void Head(WiiCanvas canvas, string title)
        {
            var area = new Rect2(60, 36, 1320, 70);
            canvas.Fill(area, 35, Contrast ? ["000000", "000000"] : [(new Color("e8eef6") * Metal).ToHtml(false), (new Color("7f90aa") * Metal).ToHtml(false)]);
            var ink = Contrast ? Colors.White : new Color("0f1c36");
            if (Contrast)
                canvas.Edge(area, 35, 3, Colors.White);
            canvas.Text(100, 71, title, 42, ink, bold: true, max: 900);
            canvas.Text(1340, 71, $"{Deck.Day}   {Deck.Hour}", 38, ink, WiiAlign.Right, bold: true);
        }

        public override Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (Contrast)
                return base.Row(canvas, area, warm, on);
            if (warm > 0.02f)
                using (canvas.Group(alpha: warm))
                    canvas.Fill(area, 10, S("bff6ff", "2fb0d0"));
            else if (on)
                canvas.Fill(area, 10, I("2fb0d0", 0.35f));
            return warm > 0.5f ? new Color("04283c") : Colors.White;
        }
    }

    private sealed class ShipMain(ConsoleDeck deck) : ConsolePage(deck)
    {
        protected override string Start => "journey";
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new ShipMain(deck);
        public override ConsolePage? Special() => new ShipJourney(Deck);
        public override string? SpecialName => T("Viaje", "Journey");
        public override void Entered()
        {
            ((ShipSkin)Skin).Speed = 0;
            base.Entered();
        }

        public override void Draw(WiiCanvas canvas)
        {
            var own = (ShipSkin)Skin;
            own.Craft(canvas, "hull", 560);
            float level = Screen._music.Playing ? Math.Clamp(Screen._music.Spectrum(4)[0], 0, 1) : 0;
            own.Dome(canvas, 76, level);
            own.Dome(canvas, 1034, level);
            own.Display(canvas, 303);
            var last = Deck.LastPlayed;
            var played = TimeSpan.FromTicks(Deck.Games.Sum(game => Deck.Played(game).Ticks));
            (string Key, string Icon, Plate Role, string Text, string About, Action Press)[] keys =
            [
                ("journey", "ship", Plate.Gold, T("Viaje", "Journey"), Deck.Games.Count == 1 ? T("1 planeta", "1 planet") : T($"{Deck.Games.Count} planetas", $"{Deck.Games.Count} planets"), () => Deck.Open(new ShipJourney(Deck))),
                ("music", "music", Plate.Gold, T("Música", "Music"), Screen._music.Track?.Title ?? T("Lector de CD", "CD player"), () => Deck.Open(Skin.Music())),
                ("films", "video", Plate.Gold, T("Tráileres", "Trailers"), T("En el parabrisas", "On the windscreen"), () => Deck.Open(Skin.Films())),
                ("memory", "folder", Plate.Blue, T("Memoria del sistema", "System memory"), played.Ticks > 0 ? T($"{Screen.FormatPlayTime(played)} guardadas", $"{Screen.FormatPlayTime(played)} stored") : T("Tus juegos en lista", "Your games in a list"), () => Deck.Open(Skin.Games())),
                ("last", "play", Plate.Blue, T("Seguir jugando", "Keep playing"), last?.Title ?? T("Sin juegos", "No games"), () => { if (last is not null) Deck.Launch(last); }),
                ("stats", "clock", Plate.Blue, T("Estadísticas", "Statistics"), T("Tus horas de juego", "Your hours played"), () => Screen.ShowStatistics(Deck.Profile!)),
                ("settings", "settings", Plate.Green, T("Ajustes", "Settings"), T("Nave y sonido", "Ship and sound"), () => Deck.Open(new ConsoleSettings(Deck))),
                ("find", "search", Plate.Green, T("Buscar", "Search"), T("Juegos, música y más", "Games, music and more"), () => Screen.OpenSearch(Deck.Context!)),
                ("menu", "grid", Plate.Green, T("Menú", "Menu"), T("Perfil, energía y más", "Profile, power and more"), () => Screen.ShowUniversalMenu(Deck.Profile!, Canvas))
            ];
            for (int index = 0; index < keys.Length; index++)
                Press(canvas, keys[index].Key, new Rect2(548 + index % 3 * 120, 452 + index / 3 * 92, 104, 78), "=" + keys[index].Icon, $"{keys[index].Text}. {keys[index].About}", keys[index].Press, keys[index].Role, cue: keys[index].Key == "last" ? WiiCue.Label : WiiCue.Select, size: 40);
            int at = Math.Max(0, Array.FindIndex(keys, key => key.Key == canvas.Selected));
            canvas.Text(720, 276, Deck.Hour, 28, own.OnDisplay, WiiAlign.Middle, bold: true);
            canvas.Text(720, 320, keys[at].About, 48, own.OnDisplay, WiiAlign.Middle, bold: true, max: 590);
            canvas.Text(720, 762, keys[at].Text.ToUpperInvariant(), 42, Colors.White, WiiAlign.Middle, bold: true, max: 480, halo: 4, rim: new Color(0, 0, 0, 0.7f));
        }
    }

    private sealed class ShipMemory(ConsoleDeck deck, long game, string shelf) : ConsoleGames(deck, game, shelf, 1, 12)
    {
        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new ShipMemory(deck, chosen, group);
        }

        public override void Draw(WiiCanvas canvas)
        {
            List.Sync(canvas);
            Skin.Head(canvas, T("Memoria del sistema", "System memory"));
            Skin.Panel(canvas, new Rect2(60, 126, 840, 640));
            GroupPlate(canvas, new Rect2(80, 140, 440, 50), 29);
            if (Empty(canvas, 330))
            {
                BackPlate(canvas, new Rect2(940, 700, 420, 60));
                return;
            }
            for (int index = List.From; index < List.Until; index++)
            {
                var item = Games[index];
                var area = new Rect2(72, 200 + (index - List.From) * 46, 806, 44);
                float warm = Place(canvas, index, area), y = area.GetCenter().Y;
                var ink = Skin.Row(canvas, area, warm, false);
                canvas.Text(94, y, item.Title, 30, ink, bold: warm > 0.5f, max: 460);
                canvas.Text(644, y, Deck.Last(item), 26, ink, WiiAlign.Middle, max: 164);
                canvas.Text(866, y, Deck.Hours(item), 26, ink, WiiAlign.Right, max: 132);
            }
            ScrollMark(canvas, List, new Rect2(886, 204, 6, 544));
            var shown = Game!;
            Skin.Panel(canvas, new Rect2(920, 126, 460, 640));
            var art = new Rect2(942, 148, 416, 220);
            if (Deck.Wide(shown) is { } wide)
                canvas.Picture(wide, art, 12);
            else
                Tile(canvas, shown, art, 12, large: true);
            canvas.Words(942, 404, 416, shown.Title, 42, Colors.White, 2, WiiAlign.Left, bold: true, gap: 1.05f);
            canvas.Words(942, 486, 416, Deck.About(shown), 28, Skin.Soft, 2, WiiAlign.Left, gap: 1.15f);
            Press(canvas, "start", new Rect2(942, 546, 416, 58), StartName, StartName, () => Deck.Launch(shown), Plate.Main, cue: WiiCue.Label, size: 32);
            Press(canvas, "journey", new Rect2(942, 616, 416, 58), T("Viajar entre planetas", "Travel between planets"), T("Viajar entre planetas", "Travel between planets"), () => Deck.Open(new ShipJourney(Deck, shown.Id, GroupKey)), size: 32);
            BackPlate(canvas, new Rect2(942, 686, 200, 58));
            Press(canvas, "options", new Rect2(1158, 686, 200, 58), T("Opciones", "Options"), T("Opciones", "Options"), () => Extra(), Plate.Second, size: 30);
        }
    }

    private sealed class ShipMusic(ConsoleDeck deck, string key, int part) : ConsoleMusic(deck, key, part, 9)
    {
        public override void Left() => ((ShipSkin)Skin).Speed = 0;

        public override void Draw(WiiCanvas canvas)
        {
            var own = (ShipSkin)Skin;
            own.Speed = Mathf.MoveToward(own.Speed, Player.Playing ? 0.3f : 0, 0.01f);
            // The cover floats in space over the dashboard.
            if (!Skin.Contrast)
                Light(canvas, 340, 118, 220, 190, Skin.I("78dcff", 0.4f));
            CoverAt(canvas, new Rect2(244, 26, 186, 186), 8);
            canvas.Text(460, 96, PlayingName, 54, Colors.White, bold: true, max: 500);
            canvas.Text(460, 152, PlayingAbout, 32, Skin.Soft, max: 500);
            own.Craft(canvas, "hull", 560);
            own.Dome(canvas, 1034, Levels(6)[1]);
            own.Display(canvas, 303);
            foreach (var (x, name, value) in new[] { (590f, T("CANCIÓN", "SONG"), Number == 0 ? "--" : Number.ToString("00")), (850f, T("TIEMPO", "TIME"), Now) })
            {
                canvas.Text(x, 268, name, 24, own.OnDisplay, WiiAlign.Middle, bold: true);
                canvas.Text(x, 314, value, 60, own.OnDisplay, WiiAlign.Middle, bold: true);
            }
            Skin.Panel(canvas, new Rect2(48, 244, 312, 490));
            Tabs(canvas, new Rect2(1000, 30, 126, 50), new Vector2(134, 0), 27);
            canvas.Text(204, 274, Name, 27, Skin.Soft, WiiAlign.Middle, bold: true, max: 280);
            SongRows(canvas, new Rect2(60, 296, 280, 428), 26);
            string[] keys = ["previous", "play", "next", "shuffle", "stop", "repeat"];
            for (int index = 0; index < keys.Length; index++)
                Key(canvas, keys[index], new Rect2(548 + index % 3 * 120, 452 + index / 3 * 92, 104, 78), index < 3 ? Plate.Gold : Plate.Blue);
            canvas.Text(720, 654, $"{T("Volumen", "Volume")} {Player.Volume}", 26, Colors.White, WiiAlign.Middle, bold: true);
            Bar(canvas, "volume", new Rect2(566, 678, 308, 18), Player.Volume / 100f, $"{T("Volumen", "Volume")}: {Player.Volume}", to => Player.SetVolume((int)MathF.Round(to * 20) * 5), Play);
            var ink = Skin.Contrast ? Colors.White : new Color("0a1630");
            canvas.Text(1040, 590, Now, 28, ink, bold: true);
            canvas.Text(1396, 590, Length, 28, ink, WiiAlign.Right, bold: true);
            SeekBar(canvas, new Rect2(1040, 612, 356, 18));
            Records(canvas, 1040, 654, 62, 11, 31);
            BackPlate(canvas, new Rect2(48, 746, 190, 46));
        }
    }

    private sealed class ShipFilms(ConsoleDeck deck, long video, bool play) : ConsoleFilms(deck, video, play, 4, 1)
    {
        protected override void DrawWindow(WiiCanvas canvas)
        {
            var own = (ShipSkin)Skin;
            own.Craft(canvas, "screen", 560);
            Picture(canvas, new Rect2(292, 32, 856, 481), 0, 4);
            canvas.Words(204, 210, 170, Owner?.Title ?? "", 32, Colors.White, 4, bold: true, gap: 1.05f);
            canvas.Words(1236, 210, 170, Title, 28, Skin.Soft, 4, gap: 1.1f);
            canvas.Text(130, 588, Now, 31, Colors.White, bold: true, halo: 4, rim: new Color(0, 0, 0, 0.7f));
            canvas.Text(1310, 588, Length, 31, Colors.White, WiiAlign.Right, bold: true, halo: 4, rim: new Color(0, 0, 0, 0.7f));
            SeekBar(canvas, new Rect2(214, 578, 1012, 20));
            Films(canvas, 84, 652, new Vector2(162, 100), new Vector2(172, 0), 12);
            string[] keys = ["previous", "less", "play", "more", "next", "stop", "subtitles", "full"];
            for (int index = 0; index < keys.Length; index++)
                Key(canvas, keys[index], new Rect2(784 + index % 5 * 100, 640 + index / 5 * 66, 90, 56), keys[index] is "play" or "previous" or "next" ? Plate.Gold : Plate.Blue);
            BackPlate(canvas, new Rect2(1084, 706, 190, 56));
        }
    }

    // ---- The journey: every game is a planet ------------------------------------------------------------------------------

    private sealed class ShipJourney : ConsoleGames
    {
        private float _place, _jump;
        private int _before;

        public ShipJourney(ConsoleDeck deck, long game = 0, string shelf = "") : base(deck, game > 0 ? game : deck.LastPlayed?.Id ?? 0, shelf, 9, 1, across: true) => (_place, _before) = (List.At, List.At);

        protected override Func<ConsoleDeck, ConsolePage> Remake()
        {
            var (chosen, group) = (Game?.Id ?? 0, GroupKey);
            return deck => new ShipJourney(deck, chosen, group);
        }

        public override void Left() => ((ShipSkin)Skin).Speed = 0;
        public override void Scroll(int step) => Travel(step);
        private void Travel(int step)
        {
            if (List.Step(step, 0) && List.Of(Canvas.Selected) is not null)
                Canvas.Choose(List.Key);
        }

        public override void Tick(double delta)
        {
            if (List.At != _before)
                (_before, _jump) = (List.At, 1);
            _jump = Deck.Still ? 0 : Math.Max(0, _jump - (float)delta * 1.1f);
            _place = Deck.Still || Math.Abs(_place - List.At) > 12 ? List.At : Mathf.Lerp(_place, List.At, 1 - MathF.Exp(-(float)delta * 6));
            ((ShipSkin)Skin).Speed = _jump * _jump;
            Deck.Redraw();
        }

        public override void Draw(WiiCanvas canvas)
        {
            List.Sync(canvas);
            var own = (ShipSkin)Skin;
            foreach (int index in Enumerable.Range(0, Games.Count).Where(index => Math.Abs(index - _place) < 5.5f).OrderByDescending(index => Math.Abs(index - _place)))
            {
                float apart = index - _place, far = Math.Abs(apart), near = Math.Clamp(1 - far, 0, 1), rest = Math.Max(1, far);
                near = near * near * (3 - 2 * near);
                float size = Mathf.Lerp(Math.Max(0.12f, 0.46f - rest * 0.09f), 1, near) * 172, x = 720 + Math.Sign(apart) * (275 + rest * 135) * (1 - near), y = Mathf.Lerp(320 - rest * 14 + index % 3 * 46, 266, near);
                var game = Games[index];
                int at = index;
                using var _ = canvas.Group(x, y, alpha: Math.Clamp(5.2f - far, 0, 1));
                bool chosen = index == List.At;
                float warm = chosen ? Place(canvas, index, new Rect2(-size, -size, size * 2, size * 2)) : 0;
                if (!chosen)
                    canvas.Target(List.Prefix + index, new Rect2(-size, -size, size * 2, size * 2), game.Title, () =>
                    {
                        List.Take(at);
                        Canvas.Choose(List.Key);
                    }, WiiCue.Hover, mouse: true);
                if (!Skin.Contrast)
                    Light(canvas, 0, 0, size * 1.45f, size * 1.45f, new Color(0.47f, 0.75f, 1, 0.4f));
                Ring(size, false, near);
                Orb(canvas, game, 0, 0, size, large: near > 0.5f);
                Rounded(canvas, 0, 0, size + 1, bubble: false);
                Ring(size, true, near);
                if (On(canvas, index))
                    canvas.Ring(0, 0, size + 8, 4, Skin.Focus with { A = warm });
            }

            own.Craft(canvas, "bridge", 690);
            own.Display(canvas, 591);
            if (Empty(canvas, 300) || Game is not { } shown)
            {
                BackPlate(canvas, new Rect2(60, 722, 180, 54));
                return;
            }
            canvas.Text(720, 572, shown.Title, 46, own.OnDisplay, WiiAlign.Middle, bold: true, max: 590);
            canvas.Text(720, 618, $"{(Deck.Played(shown).Ticks > 0 ? T($"{Deck.Hours(shown)} de viaje", $"{Deck.Hours(shown)} of journey") : T("Planeta sin explorar", "Unexplored planet"))} · {Deck.Last(shown)}", 27, own.OnDisplay, WiiAlign.Middle, bold: true, max: 560);
            Press(canvas, "left", new Rect2(476, 692, 100, 72), "‹", T("Planeta anterior", "Previous planet"), () => Travel(-1), cue: WiiCue.Hover, size: 54);
            Press(canvas, "land", new Rect2(594, 692, 252, 72), T("Aterrizar", "Land"), T("Aterrizar: jugar", "Land: play"), () => Deck.Launch(shown), Plate.Main, cue: WiiCue.Label, size: 38);
            Press(canvas, "right", new Rect2(864, 692, 100, 72), "›", T("Planeta siguiente", "Next planet"), () => Travel(1), cue: WiiCue.Hover, size: 54);
            BackPlate(canvas, new Rect2(60, 722, 180, 54));
            GroupPlate(canvas, new Rect2(1060, 700, 320, 54), 28);
            canvas.Text(1380, 676, T($"{List.At + 1} de {Games.Count}", $"{List.At + 1} of {Games.Count}"), 28, Colors.White, WiiAlign.Right, bold: true, halo: 4, rim: new Color(0, 0, 0, 0.7f));

            void Ring(float size, bool front, float near)
            {
                if (near < 0.02f)
                    return;
                var points = new Vector2[37];
                for (int point = 0; point < points.Length; point++)
                {
                    float turn = (front ? 0 : MathF.PI) + point / 36f * MathF.PI;
                    points[point] = new Vector2(MathF.Cos(turn) * size * 1.5f, MathF.Sin(turn) * size * 0.28f).Rotated(-0.28f);
                }
                canvas.Line(points, 15, Skin.I("bedcff", 0.72f * near));
                canvas.Line(points, 4, new Color(1, 1, 1, 0.5f * near));
            }
        }
    }
}
