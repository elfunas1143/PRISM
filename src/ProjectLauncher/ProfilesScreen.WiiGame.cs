using Godot;
using ProjectLauncher.Core;

/// <summary>What belongs to one channel: its options and how its two faces look.</summary>
public partial class ProfilesScreen
{
    /// <summary>The blue band with the name of a page and the paper under it.</summary>
    private static void WiiSheet(WiiCanvas canvas, string title, float tall = 92, float foot = 706)
    {
        var (ink, full) = (canvas.Ink, canvas.Full);
        canvas.Fill(full, 0, ink.Paper);
        canvas.Fill(new Rect2(full.Position, new Vector2(full.Size.X, tall - full.Position.Y)), 0, ink.Head);
        if (ink.Contrast)
            canvas.Fill(new Rect2(full.Position.X, tall - 3, full.Size.X, 3), 0, Colors.White);
        canvas.Text(70, tall / 2, title, 42, Colors.White, bold: true, max: 780);
        canvas.Foot(foot);
    }

    private sealed class WiiGame(WiiDeck deck, GameEntry game, string at = "start") : WiiPage(deck)
    {
        public override bool Night => true;
        private readonly int _videos = deck.Data.Videos.List(game.Id).Count, _albums = deck.Data.Music.GameAlbums(game.Id).Count;
        private readonly GamePlayStats _played = deck.Data.Sessions.Get(deck.ProfileId, game.Id);
        private readonly string _year = deck.Data.Metadata.GetDetails(game.Id).ReleaseYear;
        private readonly bool _manual = deck.Screen.HasManual(game);
        private bool _favourite = deck.Screen._library.GetPersonalDetails(deck.ProfileId, game.Id).Favorite;
        private bool _opened;

        public override GameEntry Game => game;
        public override string? ExtraName => T("Más opciones", "More options");
        public override Func<WiiDeck, WiiPage> Again()
        {
            string kept = Canvas.Selected;
            return deck => new WiiGame(deck, deck.Tiles.Find(tile => tile.Game?.Id == game.Id && !tile.Own)?.Game ?? game, kept) { Origin = Origin };
        }

        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose(at);
            _opened = true;
        }

        private void Favourite()
        {
            var library = Screen._library;
            var current = library.GetPersonalDetails(Deck.ProfileId, game.Id);
            library.SavePersonalDetails(Deck.ProfileId, game.Id, current with { Favorite = !current.Favorite });
            _favourite = !current.Favorite;
        }

        private void Collections()
        {
            long profile = Deck.ProfileId;
            var all = Deck.Data.UserCollections.List(profile).ToArray();
            void Done() => Deck.Say(T("Añadido a la colección.", "Added to the collection."));
            if (all.Length > 0)
                Screen.ShowAddToCollection(profile, Canvas, game, all, Done);
            else
                Screen.ShowCollectionEditor(profile, Canvas, null, id =>
                {
                    Deck.Data.UserCollections.Add(profile, id, game.Id);
                    Done();
                });
        }

        public override void Draw(WiiCanvas canvas)
        {
            var (ink, full) = (canvas.Ink, canvas.Full);
            canvas.Stripes(true, black: true);
            foreach (float y in new[] { 104f, 640f })
                canvas.Fill(new Rect2(full.Position.X, y - 2, full.Size.X, 5), 0, new Color("e6e8eb"));
            var sheet = new Rect2(220, 36, 1000, 738);
            canvas.Fill(sheet, 18, ink.Paper);
            if (ink.Contrast)
                canvas.Edge(sheet, 18, 3, Colors.White);
            WiiArt.Tile(Deck, canvas, new WiiTile("g" + game.Id, game.Title, game), new Rect2(280, 80, 288, 158), Deck.Look.Motion != WiiMotion.Never, 4, ink.Edge);
            canvas.Text(606, 114, game.Title, 50, ink.Strong, bold: true, max: 570);
            string place = game.Source == GameSource.Rom ? game.Platform : game.Platform + " · " + Screen.SourceName(game.Source);
            canvas.Text(606, 172, _year.Length > 0 ? place + " · " + _year : place, 30, ink.Soft, max: 570);
            canvas.Text(606, 214, _played.Launches == 0 ? T("Sin jugar", "Not played") : T($"{Screen.FormatPlayTime(_played.Observed)} jugadas", $"{Screen.FormatPlayTime(_played.Observed)} played"), 30, ink.Soft, max: 570);
            bool absent = game.Availability == GameAvailability.NotInstalled;
            (string Key, string Text, Action Press, WiiCue Cue, bool On)[] cards =
            [
                ("start", absent ? T("Instalar", "Install") : T("Comenzar", "Start"), () => Deck.Launch(game), WiiCue.Big, false),
                ("channel", T("Editar canal", "Edit channel"), () => Deck.Open(new WiiAdjust(Deck, game) { Origin = "channel" }), WiiCue.Open, false),
                ("inspect", T("Ver en 3D", "View in 3D"), Deck.Inspect, WiiCue.Select, false),
                ("videos", T("Vídeos", "Videos"), () => { if (_videos > 0) Deck.Watch(game); else Screen.ShowGameVideos(Deck.Profile!, game, Deck.Return()); }, WiiCue.Select, false),
                ("music", T("Banda sonora", "Soundtrack"), () => { if (Deck.Data.Music.GameAlbums(game.Id) is { Count: > 0 } albums) Deck.Open(new WiiMusic(Deck, MusicSpot.Of(albums[0])) { Origin = "music" }); else Screen.ShowGameSoundtracks(Deck.Profile!, game, Deck.Return()); }, WiiCue.Select, false),
                ("manual", "Manual", () => { if (_manual) Screen.ShowManual(Deck.ProfileId, game, Canvas); else Deck.Say(T("Este juego todavía no tiene manual. Se añade en su ficha.", "This game has no manual yet. It is added in its details.")); }, WiiCue.Select, false),
                ("favourite", _favourite ? T("Favorito ★", "Favourite ★") : T("Favorito", "Favourite"), Favourite, WiiCue.Select, _favourite),
                ("collections", T("Colecciones", "Collections"), Collections, WiiCue.Select, false),
                ("settings", T("Ajustes del juego", "Game settings"), () => Screen.ShowGameSettings(Deck.Context!, game, Canvas), WiiCue.Select, false)
            ];
            for (int index = 0; index < cards.Length; index++)
                canvas.Card(cards[index].Key, 280 + index % 3 * 300, 274 + index / 3 * 122, 280, 102, cards[index].Text, 29, cards[index].Press, cards[index].Cue, cards[index].On);
            canvas.Pill("back", 570, 662, 300, 84, T("Volver", "Back"), 36, () => Deck.Close(), WiiCue.Back);
        }
    }

    // ---- How its channel looks --------------------------------------------------------------------------------------

    private string WiiShowName(WiiShow show, WiiPart part) => show switch
    {
        WiiShow.All => part == WiiPart.Icon ? T("Todo, por turnos", "All, in turns") : T("Automático", "Automatic"),
        WiiShow.CoverOver => T("Fondo y portada", "Background, cover"),
        WiiShow.LogoOver => T("Fondo y logo", "Background, logo"),
        WiiShow.Cover => T("Solo la portada", "Only the cover"),
        WiiShow.Logo => T("Solo el logo", "Only the logo"),
        WiiShow.Background => T("Solo el fondo", "Only the background"),
        _ => T("Solo el icono", "Only the icon")
    };

    /// <summary>The square and the presentation of one game: what they show, the part of its background and how the logo comes in.</summary>
    private sealed class WiiAdjust(WiiDeck deck, GameEntry game, int tab = 0) : WiiPage(deck)
    {
        public override bool HidesHints => true;
        private const float IconShape = 288 / 158f, BannerShape = 1440 / 612f;
        /// <summary>0, the icon; 1, the presentation; 2, its logo.</summary>
        private int _tab = tab;
        // Null while it is the usual one.
        private WiiLook? _icon = deck.Channel(game.Id, WiiPart.Icon), _banner = deck.Channel(game.Id, WiiPart.Banner);
        private bool _held, _opened;
        private double _since;
        private Rect2 _view;
        private Vector2 _grip;
        private float _shape = 1.78f;

        public override GameEntry Game => game;
        public override string HintKey => $"{_tab}{_held}";
        public override string Spoken => _held ? T("Mueve con las flechas y suelta con aceptar", "Move with the arrows and drop with confirm") : Canvas.SelectedLabel;
        private WiiPart Part => _tab == 0 ? WiiPart.Icon : WiiPart.Banner;
        private float Shape => _tab == 0 ? IconShape : BannerShape;
        private bool OnLogo => _tab == 2;
        private WiiLook? Kept => _tab == 0 ? _icon : _banner;
        private WiiShow Shows => Deck.Shows(Part, Kept);
        private WiiLook Look
        {
            get => Kept ?? WiiArt.Usual(Deck, game, Part);
            set
            {
                WiiLook? next = value == WiiArt.Usual(Deck, game, Part) ? null : value;
                if (_tab == 0)
                    _icon = next;
                else
                    _banner = next;
            }
        }
        private float Length => 4 + Look.LogoDelay + WiiArt.Lengths[(int)Look.Entrance] + (Look.Rest == WiiRest.Still ? 0 : 5);

        public override Func<WiiDeck, WiiPage> Again()
        {
            var (icon, banner, at, origin) = (_icon, _banner, _tab, Origin);
            return deck => new WiiAdjust(deck, game, at) { Origin = origin, _icon = icon, _banner = banner };
        }

        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose(OnLogo ? "entrance" + (int)Look.Entrance : "show");
            _opened = true;
        }

        public override void Tick(double delta)
        {
            _since += delta;
            // The entrance is seen again and again while it is being chosen.
            if (OnLogo && _since > Length)
                _since = 0;
        }

        public override bool Backs => _held;
        public override bool Back()
        {
            bool held = _held;
            _held = false;
            return held;
        }

        public override bool Turn(int step)
        {
            if (_tab + step is < 0 or > 2)
                return false;
            Go(_tab + step);
            // The same thing in the other tab, or its first one: never the tab itself, that would have to be left again.
            Canvas.Choose(OnLogo ? "entrance" + (int)Look.Entrance : "show");
            return true;
        }

        private void Go(int tab)
        {
            (_tab, _held, _since) = (tab, false, 0);
            Canvas.Sliders.Clear();
        }

        public override bool Move(int x, int y)
        {
            if (!_held)
                return Canvas.Lit ? Walk(x, y) : Canvas.Go(x, y);
            if (OnLogo)
                Place(Look.LogoX + x * 0.02f, Look.LogoY + y * 0.03f, snap: false);
            else
                Set(Look.X + x * 0.02f, Look.Y + y * 0.03f);
            return true;
        }

        /// <summary>
        /// The way of the controller: in each tab, one thing under another; left and right change the ones that have a value.
        /// </summary>
        private bool Walk(int x, int y)
        {
            string key = Canvas.Selected;
            if (key.StartsWith("tab"))
            {
                if (x == 0)
                    return y > 0 && To(OnLogo ? "logo" : "frame", OnLogo ? "entrance0" : "show");
                if (_tab + x is < 0 or > 2)
                    return false;
                Go(_tab + x);
                Canvas.Choose("tab" + _tab);
                return true;
            }
            if (x != 0 && key == "show")
            {
                NextShow(x);
                return true;
            }
            if (x != 0 && Canvas.Sliders.ContainsKey(key))
                return base.Move(x, y);
            string[] foot = ["back", "centre", OnLogo ? "again" : "reset", "use"];
            if (!OnLogo)
                return Step(x, y, [["tab0", "tab1", "tab2"], ["frame"], ["show"], ["zoom"], ["size"], foot], row => row[0] == "tab0" ? "tab" + _tab : null);
            int number = char.IsDigit(key[^1]) ? key[^1] - '0' : 0;
            if (key.StartsWith("entrance"))
                return x < 0 ? number % 2 == 1 ? To("entrance" + (number - 1)) : To("logo") : x > 0 ? number % 2 == 0 && To("entrance" + (number + 1))
                    : y < 0 ? To(number < 2 ? "tab2" : "entrance" + (number - 2)) : To(number < 8 ? "entrance" + (number + 2) : number == 8 ? "logoOn" : "logoOff");
            return (key, x, y) switch
            {
                ("logo", > 0, _) => To("entrance" + (int)Look.Entrance),
                ("logo", _, < 0) => To("tab2"),
                ("logo", _, > 0) => To("size"),
                ("size", _, < 0) => To("logo", "tab2"),
                ("size", _, > 0) => To("delay"),
                ("delay", _, < 0) => To("size"),
                ("delay", _, > 0) => To("rest" + (int)Look.Rest),
                ("logoOn" or "logoOff", _, < 0) => To(key == "logoOn" ? "entrance8" : "entrance9"),
                (_, _, < 0) when key.StartsWith("rest") => To("delay"),
                (_, _, < 0) when key == "use" => To("logoOn"),
                (_, _, < 0) when foot.Contains(key) => To("rest" + (key == "back" ? 0 : key == "centre" ? 1 : 3)),
                _ => Step(x, y, [["rest0", "rest1", "rest2", "rest3", "logoOn", "logoOff"], foot])
            };

            bool To(params string[] keys)
            {
                if (keys.FirstOrDefault(Canvas.Keys.Contains) is not { } to)
                    return false;
                Canvas.Choose(to);
                return true;
            }
        }

        /// <summary>The next thing to show; before the first one, what the settings of the interface say.</summary>
        private void NextShow(int step)
        {
            int count = Enum.GetValues<WiiShow>().Length + 1, next = Wrap((Look.Show is { } show ? (int)show + 1 : 0) + step, count);
            Show(next == 0 ? null : (WiiShow)(next - 1));
        }

        private void Show(WiiShow? show)
        {
            // A logo still in its usual place goes to the usual one of what is shown now.
            var (look, before, after) = (Look, WiiArt.Usual(Deck, game, Part, Look.Show), WiiArt.Usual(Deck, game, Part, show));
            if ((look.LogoX, look.LogoY, look.LogoSize) == (before.LogoX, before.LogoY, before.LogoSize))
                look = look with { LogoX = after.LogoX, LogoY = after.LogoY, LogoSize = after.LogoSize };
            if ((look.Entrance, look.LogoDelay) == (before.Entrance, before.LogoDelay))
                look = look with { Entrance = after.Entrance, LogoDelay = after.LogoDelay };
            Look = look with { Show = show };
            _since = 0;
            Canvas.Sliders.Clear();
        }

        private void WithLogo(bool on)
        {
            if (WiiArt.HasLogo(Shows) != on)
                Show(on ? WiiArt.HasScene(Shows) ? WiiShow.LogoOver : WiiShow.Logo : Shows == WiiShow.Logo ? WiiShow.Cover : WiiShow.Background);
        }

        private void Set(float x, float y)
        {
            // The middle stays where the frame still fits, so the first push back is felt.
            var (_, _, width, height) = Look.Crop(_shape, Shape);
            Look = Look with { X = Math.Clamp(x, width / 2, 1 - width / 2), Y = Math.Clamp(y, height / 2, 1 - height / 2) };
        }

        private void Place(float x, float y, bool snap)
        {
            (x, y) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
            // Near the middle it goes to it by itself.
            if (snap)
                (x, y) = (Math.Abs(x - 0.5f) < 0.02f ? 0.5f : x, Math.Abs(y - 0.5f) < 0.03f ? 0.5f : y);
            Look = Look with { LogoX = x, LogoY = y };
        }

        public override void Drag(string key, Vector2 at, WiiHold hold)
        {
            if (key is not ("frame" or "logo") || _view.Size.X < 1)
                return;
            var point = (at - _view.Position) / _view.Size;
            if (hold == WiiHold.Begin)
                _grip = (OnLogo ? new Vector2(Look.LogoX, Look.LogoY) : new Vector2(Look.X, Look.Y)) - point;
            if (OnLogo)
                Place(point.X + _grip.X, point.Y + _grip.Y, snap: true);
            else
                Set(point.X + _grip.X, point.Y + _grip.Y);
        }

        private float ZoomAt => (Look.Zoom - 1) / (WiiLook.MaxZoom - 1);
        private float SizeAt => (Look.LogoSize - WiiLook.MinLogo) / (WiiLook.MaxLogo - WiiLook.MinLogo);

        protected override float? Slide(string key, int step) => key switch
        {
            "zoom" => ZoomAt + step * 0.05f,
            "size" => SizeAt + step * 0.05f,
            "delay" => Look.LogoDelay / WiiLook.MaxDelay + step * 0.05f,
            _ => null
        };

        private void Replay(Action change)
        {
            change();
            Canvas.Sliders.Clear();
            _since = 0;
        }

        private void Save()
        {
            Deck.Data.Wii.SaveChannel(game.Id, WiiPart.Icon, _icon);
            Deck.Data.Wii.SaveChannel(game.Id, WiiPart.Banner, _banner);
            Deck.Say(T("Canal guardado.", "Channel saved."));
            Deck.Close();
        }

        public override void Draw(WiiCanvas canvas)
        {
            WiiSheet(canvas, T("Editar canal", "Edit channel"));
            string[] tabs = [T("Icono", "Icon"), T("Presentación", "Presentation"), T("Logo animado", "Animated logo")];
            float x = 1370;
            for (int index = tabs.Length - 1; index >= 0; index--)
            {
                int own = index;
                float wide = WiiCanvas.Width(tabs[index], 27, true) + 60;
                canvas.Choice("tab" + index, x - wide, 16, 60, tabs[index], _tab == index, () => Go(own));
                x -= wide + 14;
            }
            bool pad = Screen._lastInput == InputKind.Controller;
            canvas.Text(x - 6, 46, pad ? "LB" : "Q", 27, Colors.White, WiiAlign.Right, bold: true);
            canvas.Text(1384, 46, pad ? "RB" : "E", 27, Colors.White, bold: true);
            double time = Deck.Still ? 30 : _since;
            if (OnLogo)
                DrawLogo(canvas, time);
            else
                DrawFace(canvas, time);
            canvas.Pill("back", 70, 720, 260, 74, T("Volver", "Back"), 32, () => Deck.Close(), WiiCue.Back);
            canvas.Pill("centre", 430, 720, 260, 74, T("Centrar", "Centre"), 32, () => Look = OnLogo ? Look with { LogoX = 0.5f, LogoY = 0.5f } : Look with { X = 0.5f, Y = 0.5f });
            if (OnLogo)
                canvas.Pill("again", 750, 720, 260, 74, T("Repetir", "Repeat"), 32, () => _since = 0);
            else
                canvas.Pill("reset", 750, 720, 260, 74, T("Restablecer", "Reset"), 32, () => Replay(() => Look = WiiArt.Usual(Deck, game, Part)));
            canvas.Pill("use", 1110, 720, 260, 74, T("Guardar", "Save"), 32, Save, WiiCue.Big);
        }

        /// <summary>The background with its frame, what is shown over it and how the channel ends up.</summary>
        private void DrawFace(WiiCanvas canvas, double time)
        {
            var ink = canvas.Ink;
            var room = new Rect2(70, 108, 1300, 374);
            canvas.Fill(room, 14, new Color("0d1016"));
            var picture = WiiArt.HasScene(Shows) ? Deck.Art(game, 2048, ResourceKind.Background, ResourceKind.Screenshot) : null;
            if (picture is null)
                canvas.Text(720, room.GetCenter().Y, WiiArt.HasScene(Shows) ? T("Este juego no tiene imagen de fondo.", "This game has no background picture.") : T("Así no se ve el fondo: no hay nada que encuadrar.", "The background is not shown this way: there is nothing to frame."), 30, Colors.White, WiiAlign.Middle, max: 1240);
            else
            {
                _shape = picture.GetWidth() / (float)picture.GetHeight();
                var size = new Vector2(_shape, 1) * Math.Min(room.Size.X / _shape, room.Size.Y);
                _view = new Rect2(room.GetCenter() - size / 2, size);
                canvas.Picture(picture, _view, 0, new Rect2(0, 0, 1, 1));
                var (x, y, width, height) = Look.Crop(_shape, Shape);
                var part = new Rect2(x, y, width, height);
                canvas.Fill(_view, 0, new Color(0, 0, 0, 0.62f));
                var seen = new Rect2(_view.Position + part.Position * _view.Size, part.Size * _view.Size);
                canvas.Picture(picture, seen, 0, part);
                bool on = canvas.Target("frame", seen, T("Recuadro: pulsa para moverlo", "Frame: press to move it"), () => _held = !_held, drag: true);
                float warm = canvas.Warm("frame", on);
                canvas.Edge(seen, 10, 6 + 4 * warm, _held ? new Color("ff9f2e") : ink.Accent);
                if (on || _held)
                    Note(canvas, room);
            }
            canvas.Pill("show", 70, 494, 760, 62, T("Muestra", "Shows"), 29, () => NextShow(1), value: Look.Show is { } show ? "◄  " + Screen.WiiShowName(show, Part) + "  ►" : "◄  " + T("Como en Ajustes", "As in Settings") + "  ►");
            float names = Math.Max(WiiCanvas.Width(T("Acercar", "Zoom"), 29), WiiCanvas.Width(T("Tamaño", "Size"), 29));
            if (picture is not null)
                canvas.SliderRow("zoom", new Rect2(70, 566, 760, 62), T("Acercar", "Zoom"), $"{Look.Zoom * 100:0} %", ZoomAt, names, value =>
                {
                    Look = Look with { Zoom = Mathf.Lerp(1, WiiLook.MaxZoom, value) };
                    Set(Look.X, Look.Y);
                });
            // With only the background there is nothing over it to make larger.
            if (Shows != WiiShow.Background)
                Size(canvas, new Rect2(70, picture is null ? 566 : 638, 760, 62), names);
            canvas.Text(1115, 512, T("Así quedará", "How it will look"), 28, ink.Strong, WiiAlign.Middle, bold: true);
            var result = new Rect2(1115 - 80 * Shape, 534, 160 * Shape, 160);
            var frame = _tab == 0 ? new Vector2(288, 158) : new Vector2(1440, 612);
            var look = Kept;
            if (Deck.Face("result" + _tab, frame, canvas.Pixels * result.Size.X / frame.X, !Deck.Still, face =>
                {
                    if (_tab == 0)
                        WiiArt.IconOf(Deck, face, game, time, look);
                    else
                        WiiArt.Presentation(Deck, face, game, new Rect2(Vector2.Zero, frame), time, look);
                }) is { } done)
                canvas.Picture(done, result, 18, new Rect2(0, 0, 1, 1));
            canvas.Edge(result.Grow(-2.5f), 16, 5, ink.Edge);
        }

        private void Size(WiiCanvas canvas, Rect2 area, float names) => canvas.SliderRow("size", area, T("Tamaño", "Size"), $"{Look.LogoSize * 100:0} %", SizeAt, names,
            value => Look = Look with { LogoSize = Mathf.Lerp(WiiLook.MinLogo, WiiLook.MaxLogo, value) });

        /// <summary>How what is chosen over the picture is moved, said while it is.</summary>
        private void Note(WiiCanvas canvas, Rect2 room)
        {
            if (Screen._lastInput == InputKind.Mouse)
                return;
            string text = _held ? T("Muévelo con las flechas y pulsa Aceptar", "Move it with the arrows and press Confirm") : T("Pulsa Aceptar para moverlo", "Press Confirm to move it");
            float wide = WiiCanvas.Width(text, 27, true) + 50;
            var place = new Rect2(room.GetCenter().X - wide / 2, room.End.Y - 58, wide, 46);
            canvas.Fill(place, 23, new Color(0, 0, 0, 0.78f));
            canvas.Text(place.GetCenter().X, place.GetCenter().Y, text, 27, Colors.White, WiiAlign.Middle, bold: true);
        }

        private void DrawLogo(WiiCanvas canvas, double time)
        {
            var ink = canvas.Ink;
            _view = new Rect2(70, 108, 900, 388);
            var stage = new Vector2(1440, 1440 * 388 / 900f);
            var look = Look;
            if (Deck.Face("adjust", stage, canvas.Pixels * 900 / 1440, !Deck.Still, face => WiiArt.Presentation(Deck, face, game, new Rect2(Vector2.Zero, stage), time, look)) is { } seen)
                canvas.Picture(seen, _view, 14, new Rect2(0, 0, 1, 1));
            bool has = WiiArt.HasLogo(Shows);
            var place = WiiArt.LogoArea(look, _view);
            if (has)
            {
                bool on = canvas.Target("logo", place, T("Logo: pulsa para moverlo", "Logo: press to move it"), () => _held = !_held, drag: true);
                if (on || _held)
                {
                    canvas.Edge(place, 8, 4, _held ? new Color("ff9f2e") : ink.Accent);
                    Note(canvas, _view);
                }
                if (_held || canvas.Dragging)
                {
                    if (look.LogoX == 0.5f)
                        canvas.Line([new(_view.GetCenter().X, _view.Position.Y), new(_view.GetCenter().X, _view.End.Y)], 2, ink.Accent);
                    if (look.LogoY == 0.5f)
                        canvas.Line([new(_view.Position.X, _view.GetCenter().Y), new(_view.End.X, _view.GetCenter().Y)], 2, ink.Accent);
                }
            }
            canvas.Text(1000, 130, T("Cómo aparece", "How it comes in"), 28, ink.Strong, bold: true);
            string[] names = [T("Fundido", "Fade"), T("Acercar", "Zoom"), T("Golpe", "Punch"), T("Caída", "Drop"), T("Deslizar", "Slide"), T("Barrido", "Wipe"), T("Destello", "Flash"), T("Giro", "Turn"), T("Elástico", "Elastic"), T("Niebla", "Mist")];
            for (int index = 0; index < names.Length; index++)
            {
                var entrance = (WiiEntrance)index;
                canvas.Choice("entrance" + index, 1000 + index % 2 * 191, 160 + index / 2 * 74, 62, names[index], has && look.Entrance == entrance, () => Replay(() =>
                {
                    WithLogo(true);
                    Look = Look with { Entrance = entrance };
                }), 27, 179);
            }
            float titles = Math.Max(WiiCanvas.Width(T("Aparece a los", "Comes after"), 29), WiiCanvas.Width(T("Tamaño", "Size"), 29));
            Size(canvas, new Rect2(70, 506, 900, 60), titles);
            canvas.SliderRow("delay", new Rect2(70, 574, 900, 60), T("Aparece a los", "Comes after"), look.LogoDelay.ToString("0.0", Screen.PlayCulture()) + " s", look.LogoDelay / WiiLook.MaxDelay, titles,
                value => Replay(() => Look = Look with { LogoDelay = MathF.Round(value * WiiLook.MaxDelay * 10) / 10 }));
            canvas.Text(70, 670, T("Después", "Then"), 28, ink.Strong);
            float x = 204;
            string[] rests = [T("Quieto", "Still"), T("Flotar", "Float"), T("Latir", "Beat"), T("Brillar", "Shine")];
            for (int index = 0; index < rests.Length; index++)
            {
                var rest = (WiiRest)index;
                x += canvas.Choice("rest" + index, x, 642, 56, rests[index], look.Rest == rest, () => Look = Look with { Rest = rest }) + 14;
            }
            canvas.Text(1000, 670, "Logo", 28, ink.Strong);
            float yes = canvas.Choice("logoOn", 1080, 642, 56, T("Sí", "Yes"), has, () => Replay(() => WithLogo(true)));
            canvas.Choice("logoOff", 1094 + yes, 642, 56, "No", !has, () => Replay(() => WithLogo(false)));
        }
    }
}
