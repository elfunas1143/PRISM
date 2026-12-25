using Godot;
using ProjectLauncher.Core;

/// <summary>What belongs to one channel: its options, the animations found for it and how one is used.</summary>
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
                ("animated", T("Canal animado", "Animated channel"), () => Deck.Open(new WiiGallery(Deck, game) { Origin = "animated" }), WiiCue.Open, false),
                ("inspect", T("Ver en 3D", "View in 3D"), Deck.Inspect, WiiCue.Select, false),
                ("videos", T("Vídeos", "Videos"), () => { if (_videos > 0) Deck.Watch(game); else Screen.ShowGameVideos(Deck.Profile!, game, Deck.Return()); }, WiiCue.Select, false),
                ("music", T("Banda sonora", "Soundtrack"), () => { if (_albums > 0) Deck.Open(new WiiRecords(Deck, game.Id) { Origin = "music" }); else Screen.ShowGameSoundtracks(Deck.Profile!, game, Deck.Return()); }, WiiCue.Select, false),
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

    // ---- The animations found ---------------------------------------------------------------------------------------

    private sealed class WiiGallery : WiiPage
    {
        public override bool HidesHints => true;
        private static readonly Dictionary<(long, WiiPart), WiiClipSearch> Known = [];
        private readonly GameEntry _game;
        private readonly Dictionary<WiiClip, (WiiReel? Reel, bool Asked)> _stills = [];
        private CancellationTokenSource? _search;
        private WiiPart _part;
        private WiiSource? _from;
        private bool _named, _busy, _opened;
        private int _page;
        private WiiClipSearch? _found;

        public WiiGallery(WiiDeck deck, GameEntry game, WiiPart part = WiiPart.Icon) : base(deck)
        {
            (_game, _part) = (game, part);
        }

        public override GameEntry Game => _game;
        public override string HintKey => $"{_part}{_page}";
        public override Func<WiiDeck, WiiPage> Again()
        {
            var part = _part;
            return deck => new WiiGallery(deck, _game, part) { Origin = Origin };
        }

        public override void Entered()
        {
            if (_opened && _found is not null)
                return;
            Canvas.Choose(_part == WiiPart.Icon ? "icon" : "banner");
            _opened = true;
            Search();
        }

        public override void Left() => _search?.Cancel();

        private async void Search()
        {
            _search?.Cancel();
            _page = 0;
            _busy = false;
            if (Known.TryGetValue((_game.Id, _part), out _found))
                return;
            var search = _search = new CancellationTokenSource();
            var part = _part;
            var data = Deck.Data;
            WiiClipSearch result;
            try
            {
                var query = new ArtworkQuery(_game.Title, _game.Platform, _game.SteamAppId);
                result = Screen._wiiSearchOverride is { } fake ? fake(query, part)
                    : await WiiClips.SearchAsync(DownloadClient, data.Providers.Enabled(), query, part, data.Credentials.Get, search.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            if (search.IsCancellationRequested)
                return;
            _found = result;
            // What failed by the connection is asked again the next time.
            if (result.Clips.Count > 0)
                Known[(_game.Id, part)] = result;
        }

        private void Show(WiiPart part)
        {
            if (_part == part)
                return;
            _part = part;
            Search();
        }

        private List<WiiClip> Shown => _found is null ? [] : [.. _found.Clips.Where(clip => (_from is null || clip.Source == _from) && (!_named || clip.Named))];
        private int Pages => Math.Max(1, (Shown.Count + 1 + 7) / 8);

        public override bool Turn(int step)
        {
            int next = Math.Clamp(_page + step, 0, Pages - 1);
            if (next == _page)
                return false;
            _page = next;
            if (Canvas.Selected.StartsWith("clip"))
                Canvas.Choose("clip0");
            return true;
        }

        public override bool Move(int x, int y)
        {
            // From the last column to the next page, as in the menu.
            if (Canvas.Selected.StartsWith("clip") && x != 0 && int.Parse(Canvas.Selected[4..]) % 4 == (x > 0 ? 3 : 0) && Turn(x))
                return true;
            return base.Move(x, y);
        }

        private string Source(WiiSource source) => source switch
        {
            WiiSource.SteamGridDb => "SteamGridDB", WiiSource.Steam => "Steam", WiiSource.TrailerEnd => T("Final del tráiler", "End of the trailer"), WiiSource.Bing => "Bing (GIF)", _ => T("Archivo tuyo", "Your file")
        };

        private string About(WiiClip clip)
        {
            if (clip.Source == WiiSource.Steam)
                return T("Clip de la tienda · 6 s", "Store clip · 6 s");
            if (clip.Source == WiiSource.TrailerEnd)
                return clip.Title;
            float shape = clip.Height > 0 ? clip.Width / (float)clip.Height : 1.6f;
            string name = shape < 1.2f ? T("Cuadrada", "Square") : shape > 2.6f ? T("Muy ancha", "Very wide") : T("Horizontal", "Wide");
            return clip.Width > 0 ? $"{name} · {clip.Width} × {clip.Height}" : name;
        }

        private async void Still(WiiClip clip)
        {
            _stills[clip] = (null, true);
            try
            {
                var bytes = await WiiClips.ThumbnailAsync(DownloadClient, clip);
                if (IsInstanceValid(Canvas))
                    _stills[clip] = (WiiReel.Get(Deck.Cache, (clip.Thumbnail ?? clip.Media).AbsoluteUri, false, bytes), true);
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or OperationCanceledException or ArgumentException) { }
        }

        private async void Take(WiiClip clip)
        {
            if (_busy)
                return;
            _busy = true;
            var part = _part;
            Deck.Say(T("Descargando la animación…", "Downloading the animation…"));
            try
            {
                var bytes = await WiiClips.DownloadAsync(DownloadClient, clip);
                var data = Deck.Data;
                string media = await Task.Run(() => data.Wii.Import(bytes));
                if (IsInstanceValid(Canvas) && Deck.Page == this)
                    Adjust(new WiiChannel(_game.Id, part, media, Source(clip.Source), WiiLook.Default with { Logo = part == WiiPart.Banner && !clip.Named }));
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or OperationCanceledException or ArgumentException or UnauthorizedAccessException)
            {
                GD.Print($"Wii channel download failed: {error.GetType().Name}");
                if (IsInstanceValid(Canvas))
                {
                    Deck.Sounds?.Play(WiiCue.Error);
                    Deck.Say(T("No se pudo descargar esa animación. Prueba con otra.", "That animation could not be downloaded. Try another one."));
                }
            }
            finally
            {
                _busy = false;
            }
        }

        private void Adjust(WiiChannel channel)
        {
            Deck.Say("");
            Deck.Open(new WiiAdjust(Deck, _game, channel) { Origin = Canvas.Selected });
        }

        private void Own() => Screen.ShowFileBrowser("WiiMedia", T("Elegir una animación", "Choose an animation"), Canvas, FileBrowserMode.OpenFile, WiiStore.Extensions, null, null, path =>
        {
            try
            {
                Adjust(new WiiChannel(_game.Id, _part, Deck.Data.Wii.Import(path), Source(WiiSource.Own), WiiLook.Default));
            }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            {
                Deck.Say(T("Ese archivo no se puede usar: tiene que ser una imagen o un vídeo de hasta 64 MB.", "That file cannot be used: it must be a picture or a video of up to 64 MB."));
            }
        });

        public override void Draw(WiiCanvas canvas)
        {
            var ink = canvas.Ink;
            WiiSheet(canvas, T("Canal animado · ", "Animated channel · ") + _game.Title, 100, 700);
            float x = 70;
            x += canvas.Choice("icon", x, 122, 76, T("Icono (cuadro pequeño)", "Icon (small square)"), _part == WiiPart.Icon, () => Show(WiiPart.Icon), 31, T("Icono (cuadro pequeño)", "Icon (small square)").Length * 17 + 80) + 20;
            canvas.Choice("banner", x, 122, 76, T("Presentación (dentro del canal)", "Presentation (inside the channel)"), _part == WiiPart.Banner, () => Show(WiiPart.Banner), 31, T("Presentación (dentro del canal)", "Presentation (inside the channel)").Length * 17 + 80);
            x = 70;
            Filter("all", T("Todas", "All"), _from is null, () => (_from, _page) = (null, 0));
            foreach (var source in new[] { WiiSource.SteamGridDb, WiiSource.Steam, WiiSource.TrailerEnd, WiiSource.Bing })
                Filter("from" + source, Source(source), _from == source, () => (_from, _page) = (source, 0));
            Filter("own", T("Archivo tuyo…", "Your file…"), false, Own);

            var current = Deck.Channel(_game.Id, _part);
            var shown = Shown;
            for (int index = _page * 8; index < Math.Min(shown.Count + 1, _page * 8 + 8); index++)
            {
                int cell = index - _page * 8;
                var area = new Rect2(70 + cell % 4 * 326, 296 + cell / 4 * 202, 300, 118);
                var clip = index == 0 ? null : shown[index - 1];
                string key = "clip" + cell, name = clip is null ? T("Automático", "Automatic") : Source(clip.Source), about = clip is null ? T("Lo dibuja PRISM", "Drawn by PRISM") : About(clip);
                bool on = canvas.Target(key, area, $"{name}, {about}", () => { if (clip is null) Automatic(); else Take(clip); });
                float warm = canvas.Warm(key, on);
                canvas.Fill(area, 14, ink.Contrast ? Colors.Black : new Color("d3d8dd"));
                Texture2D? picture = null;
                if (clip is null)
                    picture = Deck.Face($"auto:{_game.Id}", new Vector2(300, 158), canvas.Pixels, !Deck.Still, face => WiiArt.IconOf(Deck, face, _game, Deck.Clock, null));
                else
                {
                    var (reel, asked) = _stills.GetValueOrDefault(clip);
                    if (!asked)
                        Still(clip);
                    picture = reel?.Picture(Deck.Still ? 0 : Deck.Clock);
                }
                if (picture is not null)
                    canvas.Picture(picture, area, 14);
                bool used = clip is null ? current is null : false;
                canvas.Edge(area.Grow(-2 - warm * 1.5f), 13, 4 + 4 * warm, warm > 0.3f || used ? ink.Accent : ink.Edge);
                canvas.Text(area.Position.X, area.End.Y + 25, name, 25, ink.Strong, bold: true, max: 300);
                canvas.Text(area.Position.X, area.End.Y + 58, about, 23, ink.Soft, max: 300);
            }
            string? state = _found is null ? T("Buscando animaciones…", "Looking for animations…") : shown.Count > 0 ? null : Nothing();
            if (state is not null)
                canvas.Words(396, 330, 900, state, 27, ink.Soft, 4, WiiAlign.Left);
            canvas.Pill("back", 70, 716, 260, 78, T("Volver", "Back"), 32, () => Deck.Close(), WiiCue.Back);
            canvas.Pill("named", 470, 716, 500, 78, _named ? T("Solo con el nombre: sí", "Only with the name: yes") : T("Solo con el nombre: no", "Only with the name: no"), 32, () => (_named, _page) = (!_named, 0));
            canvas.Pill("adjust", 1010, 716, 360, 78, T("Ajustar", "Adjust"), 32, () => Adjust(current ?? new WiiChannel(_game.Id, _part, null, "", WiiLook.Default with { Logo = _part == WiiPart.Banner })), WiiCue.Open);
            if (Pages > 1)
            {
                if (_page < Pages - 1)
                    canvas.Arrow("next", true, 1372, 400, T("Más animaciones", "More animations"), () => Turn(1), Deck.Clock);
                if (_page > 0)
                    canvas.Arrow("previous", false, 4, 400, T("Animaciones anteriores", "Previous animations"), () => Turn(-1), Deck.Clock);
                canvas.Text(1370, 245, $"{_page + 1} / {Pages}", 26, ink.Soft, WiiAlign.Right);
            }

            void Filter(string key, string text, bool on, Action press)
            {
                float width = WiiCanvas.Width(text, 25) + 52;
                float warm = canvas.Warm(key, canvas.Target(key, new Rect2(x, 218, width, 54), text, press));
                var area = new Rect2(x, 218, width, 54).Grow(warm * 2);
                canvas.Fill(area, 27, on ? ink.Contrast ? Colors.Yellow : new Color("5c6067") : ink.Contrast ? Colors.Black : Colors.White);
                canvas.Edge(area.Grow(-1.5f), 26, 3 + warm, warm > 0.3f ? ink.Accent : ink.Edge);
                canvas.Text(x + width / 2, 245, text, 25, on ? ink.Contrast ? Colors.Black : Colors.White : ink.Text, WiiAlign.Middle);
                x += width + 14;
            }
        }

        private string Nothing()
        {
            if (_found!.Clips.Count > 0)
                return T("Ninguna de las encontradas pasa ese filtro.", "None of the ones found passes that filter.");
            if (_found.Outcomes.Any(outcome => outcome.Kind == ProviderOutcomeKind.NeedsCredential))
                return T("No hay animaciones. SteamGridDB, la fuente con más, necesita tu clave: se pone en Ajustes, en los proveedores de imágenes.", "There are no animations. SteamGridDB, the source with the most, needs your key: it goes in Settings, in the picture providers.");
            return _found.Outcomes.All(outcome => outcome.Kind == ProviderOutcomeKind.Empty)
                ? T("No se encontraron animaciones para este juego. Puedes usar un archivo tuyo.", "No animations were found for this game. You can use a file of your own.")
                : T("Las fuentes no respondieron. Prueba otra vez más tarde.", "The sources did not answer. Try again later.");
        }

        private void Automatic()
        {
            Deck.Data.Wii.RemoveChannel(_game.Id, _part);
            Deck.Say(T("El canal vuelve a la animación de PRISM.", "The channel goes back to PRISM's animation."));
        }
    }

    /// <summary>Search results of its own for the regression and the gallery.</summary>
    private Func<ArtworkQuery, WiiPart, WiiClipSearch>? _wiiSearchOverride;

    // ---- How it is used ---------------------------------------------------------------------------------------------

    /// <summary>The part of the picture that is shown and the logo over it. The file never changes.</summary>
    private sealed class WiiAdjust(WiiDeck deck, GameEntry game, WiiChannel channel, bool logo = false) : WiiPage(deck)
    {
        public override bool HidesHints => true;
        private const float IconShape = 288 / 158f, BannerShape = 1440 / 612f;
        private WiiLook _look = channel.Look;
        private WiiPart _part = channel.Part;
        private bool _logo = logo, _held;
        private double _since;
        private Rect2 _view;
        private bool _opened;

        public override GameEntry Game => game;
        public override string HintKey => $"{_logo}{_held}";
        public override string Spoken => _held ? T("Mueve con las flechas y suelta con aceptar", "Move with the arrows and drop with confirm") : Canvas.SelectedLabel;
        private float Shape => _part == WiiPart.Icon ? IconShape : BannerShape;
        private float Length => 4 + _look.LogoDelay + WiiArt.Lengths[(int)_look.Entrance] + (_look.Rest == WiiRest.Still ? 0 : 5);
        public override Func<WiiDeck, WiiPage> Again()
        {
            var (kept, tab) = (channel with { Part = _part, Look = _look }, _logo);
            return deck => new WiiAdjust(deck, game, kept, tab) { Origin = Origin };
        }

        public override void Entered()
        {
            if (!_opened)
                Canvas.Choose(_logo ? "entrance" + (int)_look.Entrance : "frame");
            _opened = true;
        }

        public override void Tick(double delta)
        {
            _since += delta;
            // The entrance is seen again and again while it is being chosen.
            if (_logo && _since > Length)
                _since = 0;
        }

        public override bool Backs => _held;
        public override bool Back()
        {
            bool held = _held;
            _held = false;
            return held;
        }

        public override bool Move(int x, int y)
        {
            if (!_held)
                return base.Move(x, y);
            if (_logo)
                Place(_look.LogoX + x * 0.02f, _look.LogoY + y * 0.03f, snap: false);
            else
                Set(_look.X + x * 0.02f, _look.Y + y * 0.03f);
            return true;
        }

        private void Set(float x, float y)
        {
            // The middle stays where the frame still fits, so the first push back is felt.
            var (_, _, width, height) = _look.Crop(_shape, Shape);
            _look = _look with { X = Math.Clamp(x, width / 2, 1 - width / 2), Y = Math.Clamp(y, height / 2, 1 - height / 2) };
        }

        private float _shape = 1.78f;

        private void Place(float x, float y, bool snap)
        {
            (x, y) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
            // Near the middle it goes to it by itself.
            if (snap)
                (x, y) = (Math.Abs(x - 0.5f) < 0.02f ? 0.5f : x, Math.Abs(y - 0.5f) < 0.03f ? 0.5f : y);
            _look = _look with { LogoX = x, LogoY = y };
        }

        private Vector2 _grip;
        public override void Drag(string key, Vector2 at, WiiHold hold)
        {
            if (key is not ("frame" or "logo") || _view.Size.X < 1)
                return;
            var point = (at - _view.Position) / _view.Size;
            var own = _logo ? new Vector2(_look.LogoX, _look.LogoY) : new Vector2(_look.X, _look.Y);
            if (hold == WiiHold.Begin)
                _grip = own - point;
            if (_logo)
                Place(point.X + _grip.X, point.Y + _grip.Y, snap: true);
            else
                Set(point.X + _grip.X, point.Y + _grip.Y);
        }

        protected override float? Slide(string key, int step) => key switch
        {
            "zoom" => (_look.Zoom - 1) / (WiiLook.MaxZoom - 1) + step * 0.05f,
            "size" => (_look.LogoSize - WiiLook.MinLogo) / (WiiLook.MaxLogo - WiiLook.MinLogo) + step * 0.05f,
            "delay" => _look.LogoDelay / WiiLook.MaxDelay + step * 0.05f,
            _ => null
        };

        private Texture2D? Picture(double time) => Deck.Reel(channel with { Part = _part }) is { Failed: false } reel ? reel.Picture(time) : channel.Media is null ? Deck.Art(game, 2048, ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover) : null;

        private void Again(Action change)
        {
            change();
            Canvas.Sliders.Clear();
            _since = 0;
        }

        private void Save()
        {
            Deck.Data.Wii.SaveChannel(channel with { Part = _part, Look = _look.Validated() });
            Deck.Say(_part == WiiPart.Icon ? T("El cuadro del menú ya usa esta animación.", "The square of the menu now uses this animation.") : T("La presentación del canal ya usa esta animación.", "The presentation of the channel now uses this animation."));
            Deck.Close();
        }

        public override void Draw(WiiCanvas canvas)
        {
            var ink = canvas.Ink;
            WiiSheet(canvas, T("Ajustar animación", "Adjust animation"));
            double time = Deck.Still ? 30 : _since;
            var picture = Picture(time);
            if (picture is not null)
                _shape = picture.GetWidth() / (float)picture.GetHeight();
            if (_part == WiiPart.Banner)
            {
                string crop = T("Encuadre", "Framing"), name = T("Logo animado", "Animated logo");
                float wide = WiiCanvas.Width(name, 27, true) + 60, other = WiiCanvas.Width(crop, 27, true) + 60;
                canvas.Choice("tab0", 1370 - wide - 14 - other, 16, 60, crop, !_logo, () => Again(() => _logo = false));
                canvas.Choice("tab1", 1370 - wide, 16, 60, name, _logo, () => Again(() => _logo = true));
            }
            if (_logo && _part == WiiPart.Banner)
                DrawLogo(canvas, picture, time);
            else
                DrawFrame(canvas, picture);
            canvas.Pill("back", 70, 720, 260, 74, T("Volver", "Back"), 32, () => Deck.Close(), WiiCue.Back);
            canvas.Pill("centre", 430, 720, 260, 74, T("Centrar", "Centre"), 32, () => _look = _logo ? _look with { LogoX = 0.5f, LogoY = 0.5f } : _look with { X = 0.5f, Y = 0.5f });
            if (_logo)
                canvas.Pill("again", 750, 720, 260, 74, T("Repetir", "Repeat"), 32, () => _since = 0);
            canvas.Pill("use", 1110, 720, 260, 74, T("Usar así", "Use it"), 32, Save, WiiCue.Big);
        }

        private void DrawFrame(WiiCanvas canvas, Texture2D? picture)
        {
            var ink = canvas.Ink;
            var room = new Rect2(70, 114, 1300, 420);
            canvas.Fill(room, 14, new Color("0d1016"));
            if (picture is null)
                canvas.Text(720, 324, channel.Media is null ? T("Este juego no tiene imagen de fondo.", "This game has no background picture.") : T("Preparando la animación…", "Preparing the animation…"), 30, Colors.White, WiiAlign.Middle);
            else
            {
                var size = new Vector2(_shape, 1) * Math.Min(room.Size.X / _shape, room.Size.Y);
                _view = new Rect2(room.GetCenter() - size / 2, size);
                canvas.Picture(picture, _view, 0, new Rect2(0, 0, 1, 1));
                var (x, y, width, height) = _look.Crop(_shape, Shape);
                var part = new Rect2(x, y, width, height);
                canvas.Fill(_view, 0, new Color(0, 0, 0, 0.62f));
                var seen = new Rect2(_view.Position + part.Position * _view.Size, part.Size * _view.Size);
                canvas.Picture(picture, seen, 0, part);
                bool on = canvas.Target("frame", seen, T("Recuadro: pulsa para moverlo", "Frame: press to move it"), () => _held = !_held, drag: true);
                float warm = canvas.Warm("frame", on);
                canvas.Edge(seen, 10, 7 + 2 * warm, _held ? new Color("ff9f2e") : ink.Accent);
            }
            float at = 70;
            at += canvas.Choice("part1", at, 552, 60, T("Icono", "Icon"), _part == WiiPart.Icon, () => (_part, _look) = (WiiPart.Icon, _look with { Logo = false })) + 14;
            canvas.Choice("part2", at, 552, 60, T("Presentación", "Presentation"), _part == WiiPart.Banner, () => _part = WiiPart.Banner);
            canvas.Text(70, 660, T("Acercar", "Zoom"), 28, ink.Strong);
            canvas.Slider("zoom", 200, 660, 430, (_look.Zoom - 1) / (WiiLook.MaxZoom - 1), $"{T("Acercar", "Zoom")}: {_look.Zoom * 100:0} %", value =>
            {
                _look = _look with { Zoom = Mathf.Lerp(1, WiiLook.MaxZoom, value) };
                Set(_look.X, _look.Y);
            });
            canvas.Text(840, 604, T("Así", "How it"), 28, ink.Strong, WiiAlign.Right, bold: true);
            canvas.Text(840, 642, T("quedará", "will look"), 28, ink.Strong, WiiAlign.Right, bold: true);
            var result = new Rect2(870, 548, 146 * Shape, 146);
            canvas.Fill(result, 18, new Color("0d1016"));
            if (picture is not null)
            {
                var (x, y, width, height) = _look.Crop(_shape, Shape);
                canvas.Picture(picture, result, 18, new Rect2(x, y, width, height));
            }
            canvas.Edge(result.Grow(-2.5f), 16, 5, ink.Edge);
        }

        private void DrawLogo(WiiCanvas canvas, Texture2D? picture, double time)
        {
            var ink = canvas.Ink;
            _view = new Rect2(70, 114, 900, 388);
            var stage = new Vector2(1440, 1440 * 388 / 900f);
            if (Deck.Face("adjust", stage, canvas.Pixels * 900 / 1440, !Deck.Still, face =>
                {
                    face.Fill(new Rect2(Vector2.Zero, stage), 0, new Color("0d1016"));
                    WiiArt.Presentation(Deck, face, game, new Rect2(Vector2.Zero, stage), time, _look, channel.Media is null ? null : picture);
                }) is { } seen)
                canvas.Picture(seen, _view, 14, new Rect2(0, 0, 1, 1));
            var place = WiiArt.LogoArea(_look, _view);
            if (_look.Logo)
            {
                bool on = canvas.Target("logo", place, T("Logo: pulsa para moverlo", "Logo: press to move it"), () => _held = !_held, drag: true);
                if (on || _held)
                    canvas.Edge(place, 8, 3, _held ? new Color("ff9f2e") : ink.Accent);
                if (_held || canvas.Dragging)
                {
                    if (_look.LogoX == 0.5f)
                        canvas.Line([new(_view.GetCenter().X, _view.Position.Y), new(_view.GetCenter().X, _view.End.Y)], 2, ink.Accent);
                    if (_look.LogoY == 0.5f)
                        canvas.Line([new(_view.Position.X, _view.GetCenter().Y), new(_view.End.X, _view.GetCenter().Y)], 2, ink.Accent);
                }
            }
            canvas.Text(1000, 130, T("Cómo aparece", "How it comes in"), 28, ink.Strong, bold: true);
            string[] names = [T("Fundido", "Fade"), T("Acercar", "Zoom"), T("Golpe", "Punch"), T("Caída", "Drop"), T("Deslizar", "Slide"), T("Barrido", "Wipe"), T("Destello", "Flash"), T("Giro", "Turn"), T("Elástico", "Elastic"), T("Niebla", "Mist")];
            for (int index = 0; index < names.Length; index++)
            {
                var entrance = (WiiEntrance)index;
                canvas.Choice("entrance" + index, 1000 + index % 2 * 191, 156 + index / 2 * 70, 60, names[index], _look.Entrance == entrance, () => Again(() => _look = _look with { Entrance = entrance, Logo = true }), 27, 179);
            }
            canvas.Text(70, 548, T("Tamaño", "Size"), 28, ink.Strong);
            canvas.Slider("size", 210, 548, 285, (_look.LogoSize - WiiLook.MinLogo) / (WiiLook.MaxLogo - WiiLook.MinLogo), $"{T("Tamaño", "Size")}: {_look.LogoSize * 100:0} %",
                value => _look = _look with { LogoSize = Mathf.Lerp(WiiLook.MinLogo, WiiLook.MaxLogo, value) });
            canvas.Text(540, 548, T("Aparece a los", "Comes after"), 28, ink.Strong);
            string seconds = _look.LogoDelay.ToString("0.0", Screen.PlayCulture()) + " s";
            canvas.Slider("delay", 752, 548, 213, _look.LogoDelay / WiiLook.MaxDelay, $"{T("Aparece a los", "Comes after")}: {seconds}", value => Again(() => _look = _look with { LogoDelay = MathF.Round(value * WiiLook.MaxDelay * 10) / 10 }));
            canvas.Text(1000, 548, seconds, 28, ink.Strong, bold: true);
            canvas.Text(70, 636, T("Después", "Then"), 28, ink.Strong);
            float x = 204;
            string[] rests = [T("Quieto", "Still"), T("Flotar", "Float"), T("Latir", "Beat"), T("Brillar", "Shine")];
            for (int index = 0; index < rests.Length; index++)
            {
                var rest = (WiiRest)index;
                x += canvas.Choice("rest" + index, x, 606, 60, rests[index], _look.Rest == rest, () => _look = _look with { Rest = rest }) + 14;
            }
            canvas.Text(1000, 636, "Logo", 28, ink.Strong);
            float yes = canvas.Choice("logoOn", 1080, 606, 60, T("Sí", "Yes"), _look.Logo, () => Again(() => _look = _look with { Logo = true }));
            canvas.Choice("logoOff", 1094 + yes, 606, 60, "No", !_look.Logo, () => _look = _look with { Logo = false });
        }
    }
}
