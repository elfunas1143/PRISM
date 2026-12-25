using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The sixth interface, «Espiral»: the menu of the Dreamcast (canvas approved 2026-12-25). Every screen is a
/// <see cref="SpiralPage"/> on a <see cref="SpiralDeck"/>, drawn on the same surface as the channels (<see cref="WiiCanvas"/>).
/// The memory card chosen in Archivo stays in the corner of every window and opens large over it.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record SpiralPlace(IReadOnlyList<Func<SpiralDeck, SpiralPage>> Pages);

    private Func<List<ControlHint>>? _spiralHints;
    private SpiralDeck? _spiral;

    private void ShowSpiral(LauncherProfile active, SpiralPlace? place = null)
    {
        active = FreshProfile(active);
        bool tutorial = _tutorialRequest == LauncherInterface.Spiral || !_store.HasCompletedTutorial(active.Id, LauncherInterface.Spiral);
        // The start of the console is heard on arriving, not on coming back from a window.
        bool arriving = place is null && _lastInterfaceType != LauncherInterface.Spiral;
        PrepareTutorial(active, LauncherInterface.Spiral);
        var browser = BeginInterface(active, "SpiralBrowser", LauncherInterface.Spiral);
        // The tutorial points at a game: it starts in the library.
        Control surface = BuildSpiral(browser, active, active.Settings.Display, preview: false, tutorial ? SpiralGamesAt(0) : place);
        if (_windowLayer.Count == 0)
            surface.GrabFocus();
        else
            _windowLayer.Retarget(surface);
        if (arriving && _spiral!.Look.Boot)
            _spiral.Sounds?.Boot();
        ScheduleInterfaceTutorial(active, LauncherInterface.Spiral, browser, surface, "SpiralTutorial", InterfaceTutorialText(LauncherInterface.Spiral));
    }

    private static SpiralPlace SpiralGamesAt(long game) => new([deck => new SpiralMain(deck), deck => new SpiralGames(deck, game) { Origin = "play" }]);

    private Control BuildSpiral(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview, SpiralPlace? place = null)
    {
        var root = new Control { Name = "SpiralRoot", SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        browser.AddChild(root);
        var deck = new SpiralDeck(this, profile, display, preview, root, place);
        if (!preview && profile is not null)
        {
            _spiral = deck;
            _spiralHints = deck.Hints;
            _inspect = deck.Inspect;
            RegisterInterface(deck.Context!);
            _back = deck.Back;
        }
        return deck.Canvas;
    }

    /// <summary>The side menu over «Espiral»: the light windows of the Grid in its sky blue, with round white buttons.</summary>
    private Theme SpiralMenuTheme()
    {
        var theme = GridKit.MenuTheme(Theme, XmbKit.Medium, PrismUi.Face(700));
        int round = MenuPx(26);
        theme.SetStylebox("normal", "UniversalRow", GridKit.Box(GridKit.Card, round, 2, GridKit.Line, 0, 2));
        theme.SetStylebox("hover", "UniversalRow", GridKit.Box(GridKit.Hover, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("pressed", "UniversalRow", GridKit.Box(GridKit.Pressed, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("hover_pressed", "UniversalRow", GridKit.Box(GridKit.Pressed, round, 2, GridKit.Glow, 0, 2));
        theme.SetStylebox("disabled", "UniversalRow", GridKit.Box(new Color(GridKit.Card, 0.5f), round, 2, GridKit.Line, 0, 2));
        theme.SetStylebox("focus", "UniversalRow", GridKit.Box(new Color(GridKit.Glow, 0.12f), round, 4, GridKit.Glow, 0));
        theme.SetStylebox("panel", "SelectionIndicator", new StyleBoxEmpty());
        return theme;
    }

    private sealed class SpiralDeck : IMusicHost
    {
        private readonly List<SpiralPage> _pages = [];
        private readonly Dictionary<string, Texture2D?> _pictures = [];
        private readonly HashSet<string> _asked = [];
        private readonly Label? _status;
        private readonly ColorRect _dark;
        private readonly SpiralSky _sky;
        private readonly bool _contrast;
        private double _fade = 1, _statusFor, _idle;
        private string _statusShown = "", _hinted = "";
        private SpiralCardFacts? _facts;
        private double _factsAt = -9;

        public ProfilesScreen Screen { get; }
        public LauncherProfile? Profile { get; }
        public bool Preview { get; }
        public bool Still { get; }
        public WiiCanvas Canvas { get; }
        public SpiralSounds? Sounds { get; }
        public SpiralPreferences Look { get; private set; }
        public SpiralInk Ink { get; private set; } = new(SpiralColour.Blue, false);
        public SpiralCard Card { get; }
        public InterfaceContext? Context { get; }
        public double Clock { get; private set; }
        public SpiralPage Page => _pages[^1];
        public string PageName => Page.GetType().Name;
        public long ProfileId => Profile?.Id ?? 0;
        public LauncherDatabase Data => Screen._database;
        public IReadOnlyList<GameEntry> Games { get; }
        public Dictionary<long, long> Launched { get; }
        public bool Settled => _fade >= 1;
        /// <summary>The background is dark, so the hints over it are light.</summary>
        public bool Dark => Ink.Dark || Page.Black;

        public SpiralDeck(ProfilesScreen screen, LauncherProfile? profile, DisplayPreferences display, bool preview, Control root, SpiralPlace? place)
        {
            (Screen, Profile, Preview, Still, _contrast) = (screen, profile, preview, display.ReduceMotion, display.HighContrast);
            Look = profile is null || preview ? SpiralPreferences.Default : Data.Spiral.GetPreferences(profile.Id);
            Kept = Look;
            _sky = new SpiralSky();
            root.AddChild(_sky);
            _sky.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            Canvas = new WiiCanvas
            {
                Name = "SpiralNavigation", AccessibilityName = T("Espiral", "Spiral"), TextSize = Math.Min(1.2f, display.TextPercent / 100f), Ink = new WiiInk(WiiColour.Blue, false, _contrast),
                TextureFilter = TextureFilterEnum.LinearWithMipmaps, FullShadows = true
            };
            root.AddChild(Canvas);
            Canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _dark = new ColorRect { Name = "SpiralLaunchFade", Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(_dark);
            _dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            if (!preview)
            {
                Sounds = new SpiralSounds { Quiet = () => Screen._music.Playing || Screen._video.Active || Screen._gameRunning || Screen._awaitingReturn };
                root.AddChild(Sounds);
                _status = Screen.AddLaunchStatus(root);
                _status.Modulate = Colors.Transparent;
                _status.MouseFilter = MouseFilterEnum.Ignore;
            }
            Card = new SpiralCard
            {
                Mode = Look.Mode, Record = Look.Record, Still = Still, Spanish = Screen._language == LauncherLanguage.Spanish, Sound = cue => Sounds?.Play(cue),
                Beaten = score => Keep(look => look with { Record = score }), Music = ToggleMusic
            };
            ApplyLook(Look);
            Games = profile is null ? [] : Data.Library.ListAll(profile.Id);
            if (preview && Games.Count == 0)
                Games = [.. new[] { T("Órbita lejana", "Distant orbit"), T("Carrera nocturna", "Night race"), T("Isla cometa", "Comet island"), T("Ciudad en obras", "City at work"), T("Faro del norte", "Northern lighthouse") }
                    .Select((title, index) => new GameEntry(-1 - index, GameSource.Rom, "", title, "Dreamcast", ""))];
            Launched = profile is null ? [] : Data.Collections.LastLaunches(profile.Id);
            foreach (var page in place?.Pages ?? [deck => new SpiralMain(deck)])
                _pages.Add(page(this));
            Page.Entered();

            if (!preview && profile is not null)
            {
                InterfaceContext context = null!;
                context = new InterfaceContext(profile, LauncherInterface.Spiral, Canvas, () => Page.Game, () => Page.Game is not null, () => Page.Details(), Return)
                {
                    Play = () =>
                    {
                        if (Page.Game is { } game)
                            Launch(game);
                    },
                    Videos = opener =>
                    {
                        if (Page.Game is { } game)
                            Screen.ShowVideoPicker(profile, game, opener, video => Watch(game, video), Return());
                    },
                    EditInterface = _ => OpenLook(),
                    EditInterfaceAt = _ => OpenLook(),
                    SelectionRect = () => Page.Selection is { } spot ? (Canvas.OnScreen(spot), 18 * Canvas.Pixels) : null,
                    Options = opener =>
                    {
                        if (!Page.Extra() && Page.Game is { } game)
                            Screen.ShowGameOptions(context, game, opener ?? Canvas);
                    }
                };
                Context = context;
            }

            Canvas.Paint = Draw;
            Canvas.GuiInput += Input;
            Canvas.Wheel = step =>
            {
                Page.Scroll(step);
                Redraw();
            };
            Canvas.Pressed = cue =>
            {
                if (!Page.Quiet(cue))
                    Sounds?.Play(cue);
            };
            var tree = Screen.GetTree();
            tree.ProcessFrame += Frame;
            Canvas.TreeExiting += () =>
            {
                tree.ProcessFrame -= Frame;
                Page.Left();
                if (Screen._spiral == this)
                    Screen._spiral = null;
            };
        }

        public string T(string spanish, string english) => Screen.T(spanish, english);

        // ---- The pages ----

        public Action Return()
        {
            var place = new SpiralPlace([.. _pages.Where(page => page is not SpiralBig).Select(page => page.Again())]);
            var profile = Profile!;
            return () => Screen.ShowSpiral(profile, place);
        }

        public void Open(SpiralPage page)
        {
            Page.Left();
            _pages.Add(page);
            _fade = Still || page is SpiralBig ? 1 : 0;
            Canvas.Choose("");
            Page.Entered();
            Changed();
        }

        private void Changed()
        {
            Canvas.Forget();
            Canvas.AccessibilityDescription = "";
            Screen.RefreshInputHints();
        }

        public void Close()
        {
            if (_pages.Count < 2)
                return;
            var from = Page;
            from.Left();
            _pages.RemoveAt(_pages.Count - 1);
            _fade = Still || from is SpiralBig ? 1 : 0;
            Canvas.Choose(from.Origin ?? "");
            Page.Entered();
            Changed();
        }

        public void Back()
        {
            if (Page.Back())
            {
                Sounds?.Play(WiiCue.Back);
                return;
            }
            if (_pages.Count == 1)
                return;
            Sounds?.Play(WiiCue.Back);
            Close();
        }

        private void OpenLook()
        {
            if (Page is SpiralSettings)
                return;
            Canvas.GrabFocus();
            Open(new SpiralSettings(this));
        }

        /// <summary>What is kept: the settings show their changes before keeping them.</summary>
        public SpiralPreferences Kept { get; private set; }

        public void SaveLook(SpiralPreferences look)
        {
            Kept = look;
            if (Profile is not null && !Preview)
                Data.Spiral.SavePreferences(ProfileId, look);
            ApplyLook(look);
        }

        public void ApplyLook(SpiralPreferences look)
        {
            Look = look;
            Ink = new SpiralInk(look.Colour, _contrast);
            _sky.Wear(Ink, look.Backdrop);
            if (Preview)
                return;
            GridKit.Palette = Ink.Palette;
            if (Sounds is not null)
                Sounds.Enabled = look.Sounds;
        }

        /// <summary>Keeps what changes in the card, apart from the settings.</summary>
        public void Keep(Func<SpiralPreferences, SpiralPreferences> change)
        {
            (Look, Kept) = (change(Look), change(Kept));
            (Card.Mode, Card.Record, _factsAt) = (Look.Mode, Look.Record, -9);
            if (Profile is not null && !Preview)
                Data.Spiral.SavePreferences(ProfileId, Kept);
        }

        // ---- The card in the corner ----

        public bool CardHere => Look.Corner != SpiralCorner.Hidden && Page.ShowsCard;
        /// <summary>The trailers show it, but there it does not open (instrucción del usuario, 2026-12-25).</summary>
        public bool CardOpens => CardHere && Page.CardOpens;
        public Rect2 Corner => new(Look.Corner == SpiralCorner.Left ? 6 : 1326, 5, 108, 147);

        public void OpenCard()
        {
            if (!CardOpens)
                return;
            Open(new SpiralBig(this) { Origin = Canvas.Selected == "card" ? "card" : Canvas.Selected });
        }

        public GameEntry? CardGame => Games.FirstOrDefault(game => game.Id == Look.Game) ?? LastPlayed;
        public GameEntry? LastPlayed => Games.Where(game => Launched.ContainsKey(game.Id)).MaxBy(game => Launched[game.Id]) ?? Games.FirstOrDefault();

        public void TurnCardGame(int step)
        {
            if (Games.Count == 0)
                return;
            int at = Games.ToList().FindIndex(game => game.Id == CardGame?.Id);
            Keep(look => look with { Game = Math.Max(0, Games[Wrap(at + step, Games.Count)].Id) });
        }

        public SpiralCardFacts Facts()
        {
            var music = Screen._music;
            if (_facts is null || Clock - _factsAt > 5)
            {
                var most = Profile is null || Look.Mode != SpiralCardMode.Game ? TimeSpan.Zero : Data.Sessions.MostPlayed(ProfileId, 100).Select(item => item.Observed).DefaultIfEmpty().Max();
                var game = CardGame;
                _facts = new(DateTime.Now, Look.Clock24, game?.Title ?? T("Sin juegos", "No games"), game is null || Profile is null ? TimeSpan.Zero : Data.Sessions.Get(ProfileId, game.Id).Observed, most, 0, false, []);
                _factsAt = Clock;
            }
            return _facts with
            {
                Now = DateTime.Now, Clock24 = Look.Clock24, Song = music.Active ? music.Queue.Current + 1 : 0, Playing = music.Playing,
                Levels = Look.Mode == SpiralCardMode.Music && music.Playing ? music.Spectrum(12) : []
            };
        }

        private void DrawCard(WiiCanvas canvas)
        {
            var place = Corner;
            float warm = canvas.Warm("card", CardOpens && canvas.Target("card", place, T("Tarjeta. Verla en grande", "Card. See it large"), OpenCard, WiiCue.Letter));
            using var _ = canvas.Group(place.GetCenter().X, place.GetCenter().Y, 1 + 0.06f * warm);
            if (warm > 0.02f)
                canvas.Edge(new Rect2(-place.Size / 2, place.Size).Grow(5), 26, 6, Ink.Focus with { A = warm });
            using var __ = canvas.Group(-place.Size.X / 2, -place.Size.Y / 2, place.Size.X / 440);
            Card.Draw(canvas, Facts(), Look.Card, canvas.Pixels * place.Size.X / 440, "");
        }

        // ---- Actions ----

        public void Launch(GameEntry game)
        {
            if (Profile is null || _status is null)
                return;
            Sounds?.Play(WiiCue.Start);
            _status.Text = "";
            Screen.PlayGame(Profile, game, Canvas, _status, () => { });
            if (Still)
                return;
            var tween = _dark.CreateTween();
            tween.TweenProperty(_dark, "color:a", 1.0, 0.9).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tween.TweenInterval(0.7);
            tween.TweenProperty(_dark, "color:a", 0.0, 0.45).SetTrans(Tween.TransitionType.Sine);
        }

        public void ToggleMusic()
        {
            var music = Screen._music;
            if (music.Active)
                music.Toggle();
            else if (music.Queue.Tracks.Count > 0)
                music.Resume();
            else if (Data.Music.Albums().FirstOrDefault(album => album.TrackCount > 0) is { } album)
                music.Play([.. Data.Music.Tracks(album.Id).Select(track => track.Id)]);
        }

        private string _record = "";
        private IReadOnlySet<long> _recordSongs = new HashSet<long>();

        /// <summary>The record or playlist that is playing, while the song is one of its own.</summary>
        public string PlayingKey => Screen._music.Track is not { } track ? "" : _recordSongs.Contains(track.Id) ? _record : "album" + track.AlbumId;

        public bool PlayRecord(WiiRecord record, int start = 0)
        {
            long[] songs = [.. record.Songs().Select(song => song.Id)];
            if (songs.Length == 0)
                return false;
            (_record, _recordSongs) = (record.Key, songs.ToHashSet());
            Screen._music.Play(songs, Math.Clamp(start, 0, songs.Length - 1));
            return true;
        }

        public void Say(string text)
        {
            if (_status is not null)
                _status.Text = text;
        }

        public void Inspect()
        {
            if (Page is IMusicPage { Room: var room })
            {
                room.Toggle();
                return;
            }
            if (Page.Game is { } game && Profile is not null)
                Screen.ShowInspection(Profile, game, Canvas, siblings: [.. Games]);
        }

        public void Watch(GameEntry game, GameVideo? video = null)
        {
            if ((video ?? Data.Videos.List(game.Id).FirstOrDefault()) is { } chosen)
                Open(new SpiralFilms(this, chosen.Id, play: true) { Origin = Canvas.Selected });
        }

        // ---- Pictures ----

        /// <summary>A picture of the game, the first kind it has among those the interface may use.</summary>
        public Texture2D? Art(GameEntry game, int limit, params ResourceKind[] kinds)
        {
            string key = $"{game.Id}:{limit}:{string.Join(',', kinds)}:{Data.Resources.Version}";
            if (_pictures.TryGetValue(key, out var texture))
                return texture;
            if (game.Id <= 0 || !_asked.Add(key))
                return null;
            var allowed = kinds.Where(kind => Profile is null || Profile.Settings.Resources.Allows(LauncherInterface.Spiral, kind)).ToArray();
            Screen.RequestGameArt(null, game.Id, allowed, limit, (found, _) => _pictures[key] = found);
            return _pictures.GetValueOrDefault(key);
        }

        public Texture2D? Picture(string key, Func<Texture2D?> load) => _pictures.TryGetValue(key, out var texture) ? texture : _pictures[key] = load();

        // ---- Drawing and input ----

        private void Draw(WiiCanvas canvas)
        {
            if (Page is SpiralBig && _pages.Count > 1)
            {
                canvas.Asleep = true;
                _pages[^2].Draw(canvas);
                canvas.Asleep = false;
                Page.Draw(canvas);
            }
            else
            {
                // The new window comes forward a little, over the same sky.
                float eased = 1 - (1 - (float)_fade) * (1 - (float)_fade);
                using (canvas.Group(720 * 0.04f * (1 - eased), 405 * 0.04f * (1 - eased), 0.96f + 0.04f * eased, alpha: eased))
                    Page.Draw(canvas);
                if (CardHere)
                    DrawCard(canvas);
            }
            if (_statusShown.Length == 0)
                return;
            float width = Math.Min(1080, WiiCanvas.Width(_statusShown, 28) + 100);
            var place = new Rect2(720 - width / 2, 20, width, 70);
            canvas.Shadow(place, 35, 14, 0.35f);
            canvas.Fill(place, 35, Ink.Contrast ? Colors.Black : Colors.White);
            canvas.Edge(place.Grow(-2), 33, 4, Ink.Focus);
            canvas.Text(720, 55, _statusShown, 28, Ink.Ink, WiiAlign.Middle, max: width - 60);
        }

        private void Frame()
        {
            double delta = Screen.GetProcessDeltaTime();
            if (!Canvas.IsVisibleInTree())
                return;
            Clock += delta;
            Page.Tick(delta);
            // Behind a window or a game, the card waits.
            if (Screen._windowLayer.Count == 0 && !Screen._gameRunning)
                Card.Step(delta, Page is SpiralBig or SpiralFile);
            _fade = Math.Min(1, _fade + delta / 0.26);
            if (!Still && Look.Motion)
                _sky.Tell(Clock);
            if (_status is not null)
            {
                if (_status.Text != _statusShown)
                    (_statusShown, _statusFor) = (_status.Text, 6);
                else if (_statusShown.Length > 0 && (_statusFor -= delta) <= 0)
                    _status.Text = _statusShown = "";
            }
            string hint = PageName + Canvas.Selected + (Page.Game?.Id ?? 0) + Page.HintKey;
            if (hint != _hinted)
            {
                _hinted = hint;
                Canvas.AccessibilityDescription = Page.Spoken;
                Screen.RefreshInputHints();
            }
            _idle += delta;
            if (!Still || !Settled || _idle > 0.2 || Page is SpiralBig or SpiralFile)
            {
                _idle = 0;
                Canvas.QueueRedraw();
            }
        }

        public void Redraw() => _idle = 1;
        public void Sound(WiiCue cue) => Sounds?.Play(cue);
        public bool Contrast => _contrast;

        private void Input(InputEvent input)
        {
            Screen._lastInputMs = Time.GetTicksMsec();
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
            {
                Screen._viewOptions?.Invoke(Canvas);
                Canvas.AcceptEvent();
                return;
            }
            if (input is InputEventMouse)
            {
                Page.Woken();
                if (Canvas.Mouse(input) && input is InputEventMouseButton)
                    Canvas.AcceptEvent();
                Redraw();
                return;
            }
            if (Page is IMusicPage { Room: var room } && room.Input(input))
            {
                Canvas.AcceptEvent();
                return;
            }
            // The stick of the Grid's jump sees the card large from anywhere.
            if (GridJumpPressed(input))
            {
                if (Page is SpiralBig)
                    Back();
                else if (CardOpens)
                {
                    Sounds?.Play(WiiCue.Letter);
                    OpenCard();
                }
                Canvas.AcceptEvent();
                return;
            }
            int turn = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pageup or Key.Q } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pagedown or Key.E } => 1,
                _ => 0
            };
            if (turn != 0)
            {
                if (Page.Turn(turn))
                    Sounds?.Play(WiiCue.Page);
                Redraw();
                Canvas.AcceptEvent();
                return;
            }
            foreach (var (action, x, y) in new[] { ("ui_left", -1, 0), ("ui_right", 1, 0), ("ui_up", 0, -1), ("ui_down", 0, 1) })
                if (input.IsActionPressed(action, allowEcho: true, exactMatch: true))
                {
                    if (!Page.Woken() && Settled && Page.Move(x, y))
                        Sounds?.Play(WiiCue.Hover);
                    Redraw();
                    Canvas.AcceptEvent();
                    return;
                }
            if (!input.IsActionPressed("ui_accept", exactMatch: true))
                return;
            if (!Page.Woken() && Settled)
                Page.Accept();
            Redraw();
            Canvas.AcceptEvent();
        }

        public List<ControlHint> Hints()
        {
            var hints = new List<ControlHint>();
            if (Page.HidesHints)
                return hints;
            if (Page is IMusicPage { Room: var room })
                hints.AddRange(room.Hints());
            if (Page.Game is not null)
                hints.Add(new(Screen.HintKey(ShortcutAction.Inspect), T("Inspeccionar", "Inspect"), Inspect));
            if (Page is not IMusicPage && Page.ExtraName is { } extra)
                hints.Add(new(Screen.HintKey(ShortcutAction.ViewOptions), extra, () => Screen._viewOptions?.Invoke(Canvas)));
            if (CardOpens)
                hints.Add(new(Screen.GridJumpKey(), T("Tarjeta", "Card"), OpenCard));
            if (Page is not IMusicPage)
            {
                if (Screen._music.Active)
                    hints.Add(new(Screen.HintKey(ShortcutAction.Music), T("Música", "Music"), () => Screen.OpenMusicControls(Profile!)));
                hints.Add(new(Screen.HintKey(ShortcutAction.Search), T("Buscar", "Search"), () => Screen.OpenSearch(Context!)));
            }
            hints.Add(new(Screen._lastInput == InputKind.Controller ? "≡" : Screen.HintKey(ShortcutAction.Universal), T("Menú", "Menu"), () => Screen.ShowUniversalMenu(Profile!, Canvas)));
            return hints;
        }

        // ---- The pieces of the console ----

        /// <summary>The white strip across the top, with the name of the window and the date.</summary>
        public void Strip(WiiCanvas canvas, string title, float max = 560)
        {
            canvas.Fill(new Rect2(canvas.Full.Position.X, 40, canvas.Full.Size.X, 62), 0, Ink.Contrast ? Colors.Black : new Color(1, 1, 1, 0.88f));
            if (Ink.Contrast)
                foreach (float y in new[] { 40f, 100f })
                    canvas.Fill(new Rect2(canvas.Full.Position.X, y, canvas.Full.Size.X, 2), 0, Colors.White);
            canvas.Text(StripLeft, 71, title, 31, Ink.Ink, bold: true, max: max);
            var now = DateTime.Now;
            string time = Look.Clock24 ? now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : now.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
            canvas.Text(Look.Corner == SpiralCorner.Right ? 1304 : 1360, 71, now.ToString(T("dd'/'MM'/'yyyy", "MM'/'dd'/'yyyy"), System.Globalization.CultureInfo.InvariantCulture) + "   " + time, 31, Ink.Ink, WiiAlign.Right, bold: true);
        }

        public float StripLeft => Look.Corner == SpiralCorner.Left ? 136 : 80;

        public void Glass(WiiCanvas canvas, Rect2 area, float radius = 34)
        {
            canvas.Fill(area, radius, Ink.Glass);
            if (Ink.Contrast)
                canvas.Edge(area, radius, 3, Colors.White);
        }

        /// <summary>A coloured pill with its white edge; chosen, it grows inside an orange line.</summary>
        public void Pill(WiiCanvas canvas, string key, Rect2 area, string text, string[] colour, float size, Action press, WiiCue cue = WiiCue.Select, string? label = null, bool on = false)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area, (label ?? text) + (on ? T(", elegido", ", chosen") : ""), press, cue));
            using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.06f * warm);
            DrawPill(canvas, new Rect2(-area.Size / 2, area.Size), text, colour, size, warm, on);
        }

        public void DrawPill(WiiCanvas canvas, Rect2 own, string text, string[] colour, float size, float warm, bool on = false)
        {
            float round = own.Size.Y / 2;
            canvas.Shadow(own, round, 8, 0.24f, 5);
            canvas.Fill(own, round, Ink.Contrast ? on ? ["505000", "505000"] : ["000000", "000000"] : colour);
            canvas.Edge(own.Grow(-2), round - 2, 4, Colors.White);
            if (warm > 0.02f)
                canvas.Edge(own.Grow(5), round + 5, 6, Ink.Focus with { A = warm });
            bool light = colour == SpiralInk.White && !Ink.Contrast;
            canvas.Text(own.GetCenter().X, own.GetCenter().Y, text, size, light ? Ink.Ink : Colors.White, WiiAlign.Middle, bold: true, max: own.Size.X - round * 0.9f, halo: light || Ink.Contrast ? 0 : 1.6f, rim: new Color(0.12f, 0.14f, 0.3f, 0.35f));
        }

        /// <summary>A button of the players, with its drawing.</summary>
        public void Button(WiiCanvas canvas, string key, Rect2 area, string icon, string label, Action press, string[] lit, bool on = false, WiiCue cue = WiiCue.Select)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area, label, press, cue));
            using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.07f * warm);
            var own = new Rect2(-area.Size / 2, area.Size);
            float round = Math.Min(own.Size.X, own.Size.Y) / 2, side = own.Size.Y * 0.5f;
            canvas.Shadow(own, round, 8, 0.24f, 5);
            canvas.Fill(own, round, Ink.Contrast ? on ? ["404000", "404000"] : ["000000", "000000"] : on ? lit : SpiralInk.White);
            canvas.Edge(own.Grow(-2), round - 2, 4, Colors.White);
            if (warm > 0.02f)
                canvas.Edge(own.Grow(5), round + 5, 6, Ink.Focus with { A = warm });
            var ink = on || Ink.Contrast ? Colors.White : Ink.Ink;
            if (icon == "stop")
                canvas.Fill(new Rect2(-side * 0.36f, -side * 0.36f, side * 0.72f, side * 0.72f), 4, ink);
            else if (icon.StartsWith('='))
                canvas.Text(0, 0, icon[1..], area.Size.Y * 0.38f, ink, WiiAlign.Middle, bold: true, max: area.Size.X - 20);
            else
                canvas.Fit(UniversalIcons.Get(icon, (int)(side * canvas.Pixels * 1.25f)), new Rect2(-side / 2, -side / 2, side, side), ink);
        }

        public void BackPill(WiiCanvas canvas, float y = 702) => Pill(canvas, "back", new Rect2(80, y, 190, 60), "‹ " + T("Volver", "Back"), SpiralInk.Lilac, 27, () =>
        {
            if (!Page.Back())
                Close();
        }, WiiCue.Back);
    }

    /// <summary>One window of the interface.</summary>
    private abstract class SpiralPage(SpiralDeck deck)
    {
        protected SpiralDeck Deck { get; } = deck;
        protected ProfilesScreen Screen => Deck.Screen;
        protected WiiCanvas Canvas => Deck.Canvas;
        protected SpiralInk Ink => Deck.Ink;
        protected string T(string spanish, string english) => Deck.T(spanish, english);

        public abstract void Draw(WiiCanvas canvas);
        public abstract Func<SpiralDeck, SpiralPage> Again();
        public virtual bool Move(int x, int y) => Canvas.Go(x, y);
        public virtual void Accept() => Canvas.Press();
        /// <summary>True when the page used Back for something of its own.</summary>
        public virtual bool Back() => false;
        public virtual bool Turn(int step) => false;
        public virtual void Scroll(int step) { }
        /// <summary>The place chosen makes a sound of its own when pressed.</summary>
        public virtual bool Quiet(WiiCue cue) => false;
        /// <summary>Any input reaches a sleeping page first; true when it only wakes it.</summary>
        public virtual bool Woken() => false;
        public virtual void Tick(double delta) { }
        public virtual void Entered() { }
        public virtual void Left() { }
        public virtual GameEntry? Game => null;
        public virtual Rect2? Selection => null;
        public virtual void Details()
        {
            if (Game is { } game)
                Screen.ShowMetadata(Deck.Profile!, game, Deck.Return());
        }
        public virtual bool Extra() => false;
        public virtual string? ExtraName => null;
        public virtual bool HidesHints => false;
        public virtual bool Black => false;
        public virtual bool ShowsCard => true;
        public virtual bool CardOpens => true;
        public virtual string HintKey => "";
        public virtual string Spoken => Canvas.SelectedLabel;
        public string? Origin { get; init; }

        protected bool Go(string to)
        {
            if (!Canvas.Keys.Contains(to))
                return false;
            Canvas.Choose(to);
            return true;
        }
    }

    // ---- The menu -------------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, Texture2D> SpiralIcons = [];

    /// <summary>The icons of the menu, drawn large once.</summary>
    private static Texture2D? SpiralIcon(string name)
    {
        if (SpiralIcons.Count == 0)
        {
            using var stream = typeof(ProfilesScreen).Assembly.GetManifestResourceStream("Branding.spiral.svgs");
            if (stream is null)
                return null;
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                if (line.Split('\t') is not [var key, var drawing])
                    continue;
                var image = new Image();
                if (image.LoadSvgFromString(drawing, 3) != Error.Ok)
                    continue;
                image.GenerateMipmaps();
                SpiralIcons[key] = ImageTexture.CreateFromImage(image);
            }
        }
        return SpiralIcons.GetValueOrDefault(name);
    }

    private sealed class SpiralMain(SpiralDeck deck) : SpiralPage(deck)
    {
        private readonly int _albums = deck.Profile is null ? 0 : deck.Data.Music.Albums().Count, _videos = deck.Profile is null ? 0 : deck.Data.Videos.All().Count;
        private bool _low, _right;

        public override Func<SpiralDeck, SpiralPage> Again()
        {
            string kept = Canvas.Selected;
            return deck =>
            {
                deck.Canvas.Choose(kept);
                return new SpiralMain(deck);
            };
        }

        public override void Entered()
        {
            if (Canvas.Selected.Length == 0)
                Canvas.Choose("play");
        }

        /// <summary>The alarm clock is in the middle: left and right go through it.</summary>
        public override bool Move(int x, int y)
        {
            string at = Canvas.Selected;
            if (!Canvas.Lit || at == "card" && y >= 0)
                return Canvas.Lit ? Go(Deck.Look.Corner == SpiralCorner.Left ? "play" : "music") : Canvas.Go(x, y);
            if (at == "settings")
                return x != 0 ? Go((x < 0, _low) switch { (true, false) => "play", (true, true) => "file", (false, false) => "music", _ => "films" }) : Go((_right, y < 0) switch { (false, true) => "play", (false, false) => "file", (true, true) => "music", _ => "films" });
            (_low, _right) = (at is "file" or "films", at is "music" or "films");
            if (x != 0)
                return x > 0 != _right && Go("settings");
            if (y < 0 && !_low)
                return Go("card");
            return y > 0 != _low && Go((_low, _right) switch { (false, false) => "file", (false, true) => "films", (true, false) => "play", _ => "music" });
        }

        public override void Draw(WiiCanvas canvas)
        {
            Deck.Strip(canvas, T("Elige una opción", "Choose an option"));
            Option("play", 445, 278, T("Jugar", "Play"), SpiralInk.Orange, () => new SpiralGames(Deck) { Origin = "play" });
            Option("music", 995, 278, T("Música", "Music"), SpiralInk.Cyan, () => new SpiralMusic(Deck) { Origin = "music" });
            Option("file", 445, 582, T("Archivo", "File"), SpiralInk.Green, () => new SpiralFile(Deck) { Origin = "file" });
            Option("films", 995, 582, T("Tráileres", "Trailers"), SpiralInk.Pink, () => new SpiralFilms(Deck) { Origin = "films" });
            Option("settings", 720, 428, T("Ajustes", "Settings"), null, () => new SpiralSettings(Deck) { Origin = "settings" });
            string Count(int count, string one, string many) => count == 1 ? "1 " + one : $"{count} {many}";
            canvas.Text(720, 748, string.Join(" · ", Count(Deck.Games.Count, T("juego", "game"), T("juegos", "games")), Count(_albums, T("banda sonora", "soundtrack"), T("bandas sonoras", "soundtracks")),
                Count(_videos, T("tráiler", "trailer"), T("tráileres", "trailers"))), 27, Ink.OnSky, WiiAlign.Middle, bold: true);

            void Option(string key, float x, float y, string text, string[]? colour, Func<SpiralPage> page)
            {
                bool small = colour is null;
                var area = small ? new Rect2(x - 103, y - 100, 206, 200) : new Rect2(x - 145, y - 142, 290, 284);
                float warm = canvas.Warm(key, canvas.Target(key, area, text, () =>
                {
                    if (!Deck.Preview)
                        Deck.Open(page());
                }));
                float beat = (float)Deck.Clock * MathF.Tau / 2.2f;
                bool moves = Deck.Look.Swing && !Deck.Still;
                using var _ = canvas.Group(x, y, 1 + 0.12f * warm);
                float size = small ? 0.62f : 0.95f, high = small ? -36 : -40;
                if (!Ink.Contrast)
                    using (canvas.Group(0, high + 97 * size, size, tall: size * 0.13f))
                        for (int layer = 0; layer < 6; layer++)
                            canvas.Dot(0, 0, 44 + layer * 7, new Color(0.1f, 0.12f, 0.25f, 0.05f));
                if (SpiralIcon(key) is { } icon)
                    using (canvas.Group(0, high - (moves ? 6 * warm * (1 - MathF.Cos(beat)) : 0), size * (moves ? 1 - warm * (1 - MathF.Cos(0.56f * MathF.Sin(beat))) : 1), tall: size))
                        canvas.Fit(icon, new Rect2(-120, -100, 240, 200));
                if (small)
                {
                    canvas.Text(0, 62, text, 27, Ink.OnSky, WiiAlign.Middle, bold: true, max: 200);
                    if (warm > 0.02f)
                        canvas.Edge(new Rect2(-96, 38, 192, 48), 24, 5, Ink.Focus with { A = warm });
                    return;
                }
                float width = WiiCanvas.Width(text, 33, true) + 84;
                Deck.DrawPill(canvas, new Rect2(-width / 2, 74, width, 62), text, colour!, 33, warm);
            }
        }
    }

    // ---- The library ------------------------------------------------------------------------------------------------

    private sealed class SpiralGames : SpiralPage
    {
        private const int Columns = 5, Rows = 3;
        private sealed record Shelf(string Key, string Name, IReadOnlyList<GameEntry> Games);
        private readonly List<Shelf> _shelves = [];
        private int _shelf, _at, _first;
        private float _shown;
        private double _since;
        private long _facts;
        private string _about = "";
        private bool _opened;

        public SpiralGames(SpiralDeck deck, long game = 0, string shelf = "") : base(deck)
        {
            _shelves.Add(new("all", T("Todos los juegos", "All games"), deck.Games));
            if (deck.Games.Where(item => deck.Launched.ContainsKey(item.Id)).OrderByDescending(item => deck.Launched[item.Id]).ToArray() is { Length: > 0 } recent)
                _shelves.Add(new("recent", T("Recientes", "Recent"), recent));
            if (deck.Games.Where(item => item.Personal.Favorite).ToArray() is { Length: > 0 } favourites)
                _shelves.Add(new("favourites", T("Favoritos", "Favourites"), favourites));
            if (deck.Profile is not null)
                // One that only filters by platform would repeat the platform.
                foreach (var own in deck.Data.UserCollections.List(deck.ProfileId).Where(item => item.Filter is not { PlatformsOnly: true }))
                    _shelves.Add(new("own" + own.Id, own.Name, deck.Data.UserCollections.Games(deck.ProfileId, own, deck.Games)));
            var platforms = deck.Games.GroupBy(item => item.Platform).OrderByDescending(group => group.Count()).ToArray();
            if (platforms.Length > 1)
                _shelves.AddRange(platforms.Select(group => new Shelf("platform" + group.Key, group.Key, [.. group])));
            _shelf = Math.Max(0, _shelves.FindIndex(item => item.Key == shelf));
            int at = Games.ToList().FindIndex(item => item.Id == game);
            if (at < 0 && game > 0)
                (_shelf, at) = (0, deck.Games.ToList().FindIndex(item => item.Id == game));
            _at = Math.Max(0, at);
            Follow();
            _shown = _first;
        }

        private IReadOnlyList<GameEntry> Games => _shelves[_shelf].Games;
        private int Lines => (Games.Count + Columns - 1) / Columns;
        public override GameEntry? Game => Games.ElementAtOrDefault(_at);
        public override bool Quiet(WiiCue cue) => cue == WiiCue.Start;
        public override string HintKey => _shelves[_shelf].Key;
        public override string? ExtraName => Game is null ? null : T("Opciones", "Options");
        public override string Spoken => Canvas.Selected.StartsWith('t') && Game is { } game ? $"{game.Title}. {_about}" : Canvas.SelectedLabel;
        public override Rect2? Selection => Canvas.Selected == "t" + _at ? Canvas.SelectedArea : null;
        public override Func<SpiralDeck, SpiralPage> Again()
        {
            var (game, shelf, origin) = (Game?.Id ?? 0, _shelves[_shelf].Key, Origin);
            return deck => new SpiralGames(deck, game, shelf) { Origin = origin };
        }

        public override void Entered()
        {
            if (!_opened || Canvas.Selected.Length == 0)
                Canvas.Choose(Games.Count > 0 ? "t" + _at : "back");
            _opened = true;
        }

        private void Follow() => _first = Math.Clamp(Math.Clamp(_first, _at / Columns - Rows + 1, _at / Columns), 0, Math.Max(0, Lines - Rows));

        private void Take(int at)
        {
            if (at == _at)
                return;
            (_at, _since) = (at, 0);
            Follow();
        }

        public override void Tick(double delta)
        {
            _since += delta;
            _shown = Deck.Still || Math.Abs(_shown - _first) < 0.004f ? _first : Mathf.Lerp(_shown, _first, 1 - MathF.Exp(-(float)delta * 13));
        }

        public override bool Turn(int step)
        {
            if (_shelves.Count < 2)
                return false;
            _shelf = Wrap(_shelf + step, _shelves.Count);
            (_at, _first, _shown, _since) = (0, 0, 0, 0);
            if (Canvas.Selected.StartsWith('t'))
                Canvas.Choose(Games.Count > 0 ? "t0" : "group");
            return true;
        }

        public override void Scroll(int step)
        {
            int at = Math.Clamp(_at + step * Columns, 0, Math.Max(0, Games.Count - 1));
            if (at / Columns == _at / Columns)
                return;
            Take(at);
            Canvas.Choose("t" + _at);
        }

        public override bool Move(int x, int y)
        {
            string key = Canvas.Selected;
            if (!Canvas.Lit)
                return Canvas.Go(x, y);
            if (key == "group")
                return x != 0 ? Turn(x) : y > 0 ? Go("t" + _at) || Go("back") : Go("card");
            if (key == "card" && y > 0)
                return Go("t" + _at) || Go("back");
            if (!key.StartsWith('t'))
                return y < 0 && key is "options" or "file" && y < 0 || x > 0 && key == "start" ? Go("t" + _at) : Canvas.Go(x, y);
            if (x != 0)
            {
                if (x < 0 && _at % Columns == 0)
                    return Go("start");
                if (x > 0 && (_at % Columns == Columns - 1 || _at + 1 >= Games.Count))
                    return false;
                Take(_at + x);
            }
            else if (y < 0)
            {
                if (_at < Columns)
                    return Go("group");
                Take(_at - Columns);
            }
            else if (_at / Columns >= Lines - 1)
                return Go(_at % Columns < 3 ? "options" : "file");
            else
                Take(Math.Min(Games.Count - 1, _at + Columns));
            Canvas.Choose("t" + _at);
            return true;
        }

        public override bool Extra()
        {
            if (Game is { } game)
            {
                Deck.Sounds?.Play(WiiCue.Select);
                Deck.Open(SpiralSheet.Of(Deck, game, Canvas.Selected));
            }
            return true;
        }

        public override void Draw(WiiCanvas canvas)
        {
            if (canvas.Selected.StartsWith('t') && int.TryParse(canvas.Selected[1..], out int pointed) && pointed < Games.Count && !canvas.Asleep)
                Take(pointed);
            Deck.Strip(canvas, T("Jugar", "Play"), 180);
            string name = $"‹  {_shelves[_shelf].Name} · {Games.Count}  ›";
            float wide = Math.Clamp(WiiCanvas.Width(name, 26, true) + 60, 260, 560);
            Deck.Pill(canvas, "group", new Rect2(620 - wide / 2, 46, wide, 50), name, SpiralInk.White, 26, () => Turn(1), WiiCue.Page, T("Grupo: ", "Group: ") + _shelves[_shelf].Name);

            if (Game is not { } game)
            {
                canvas.Text(720, 380, T("Aquí todavía no hay juegos.", "There are no games here yet."), 38, Ink.OnSky, WiiAlign.Middle, bold: true);
                Deck.Pill(canvas, "options", new Rect2(590, 440, 260, 64), T("Biblioteca", "Library"), SpiralInk.Orange, 29, () => Screen.ShowLibrary(Deck.Profile!, returnTo: Deck.Return()));
                Deck.BackPill(canvas);
                return;
            }

            // The disc comes in from the side, turning, as when the lid closes.
            float come = Deck.Still ? 1 : 1 - MathF.Pow(1 - Math.Clamp((float)_since / 0.45f, 0, 1), 3);
            using (canvas.Group(312 - (1 - come) * 120, 366, alpha: Math.Clamp(come * 1.6f, 0, 1)))
            {
                canvas.Shadow(new Rect2(-228, -228, 456, 456), 228, 34, 0.32f, 16);
                var small = Tile(game);
                // The large picture waits until the user stops at a game.
                var label = _since > 0.15 ? Deck.Art(game, 768, ResourceKind.Disc, ResourceKind.Icon, ResourceKind.FrontCover) ?? small : small;
                float turn = Deck.Still ? 0 : (float)Deck.Clock * 0.9f - (1 - come) * 1.6f;
                canvas.Disc(label, 0, 0, 230, turn, Blank(game));
                for (int ray = 0; ray < 2; ray++)
                    canvas.Shape([Vector2.Zero, .. Enumerable.Range(0, 11).Select(step => Vector2.Right.Rotated(ray * MathF.PI - 0.95f + step * 0.07f) * 229)], new Color(1, 1, 1, 0.17f));
                canvas.Ring(0, 0, 230, 3, new Color(1, 1, 1, 0.75f));
                canvas.Dot(0, 0, 58, new Color(1, 1, 1, 0.9f));
                canvas.Dot(0, 0, 53, new Color("dde4f6"));
                canvas.Dot(0, 0, 25, Ink.Sky[2]);
            }
            Deck.Pill(canvas, "start", new Rect2(202, 616, 220, 66), game.Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Empezar", "Start"), SpiralInk.Orange, 33, () => Deck.Launch(game), WiiCue.Start);

            if (_facts != game.Id)
            {
                _facts = game.Id;
                var details = Deck.Profile is null ? null : Deck.Data.Metadata.GetDetails(game.Id);
                var played = Deck.Profile is null ? TimeSpan.Zero : Deck.Data.Sessions.Get(Deck.ProfileId, game.Id).Observed;
                _about = string.Join(" · ", new[] { details?.Developer ?? "", game.Platform, details?.ReleaseYear ?? "",
                    Deck.Launched.ContainsKey(game.Id) ? played > TimeSpan.Zero ? T($"{Screen.FormatPlayTime(played)} jugadas", $"{Screen.FormatPlayTime(played)} played") : T("Jugado", "Played") : T("Sin jugar", "Not played") }.Where(text => text.Length > 0));
            }
            canvas.Text(590, 160, game.Title, 50, Ink.OnSky, bold: true, max: 710);
            canvas.Text(590, 218, _about, 27, Ink.OnSky, max: 710);

            for (int index = Math.Max(0, (int)MathF.Floor(_shown) * Columns); index < Math.Min(Games.Count, ((int)MathF.Ceiling(_shown) + Rows) * Columns); index++)
            {
                float line = index / Columns - _shown, seen = Math.Clamp(1 - Math.Max(-line, line - Rows + 1) * 1.6f, 0, 1);
                if (seen <= 0.01f)
                    continue;
                var item = Games[index];
                string key = "t" + index;
                var area = new Rect2(590 + index % Columns * 152, 264 + line * 142, 124, 124);
                bool here = index / Columns >= _first && index / Columns < _first + Rows;
                if (here)
                    canvas.Target(key, area, item.Title, () => Deck.Launch(item), WiiCue.Start);
                float warm = canvas.Warm(key, index == _at);
                using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.09f * warm, alpha: seen);
                var own = new Rect2(-62, -62, 124, 124);
                canvas.Shadow(own, 18, 7, 0.22f, 4);
                bool chosen = index == _at, on = chosen && canvas.Lit && canvas.Selected == key;
                canvas.Fill(own, 18, Ink.Contrast ? ["000000", "000000"] : chosen ? ["ffc766", "ee7a10"] : ["ffffff", "e8edfa"]);
                if (on || Ink.Contrast)
                    canvas.Edge(own.Grow(on ? 5 : 0), 21, on ? 5 : 2, on ? Ink.Contrast ? Ink.Focus : Colors.White : Colors.White);
                var place = own.Grow(-9);
                if (Tile(item) is { } picture)
                    canvas.Picture(picture, place, 11);
                else
                {
                    canvas.Fill(place, 11, Blank(item));
                    canvas.Words(0, -22, 98, item.Title, 19, Colors.White, 3, bold: true, gap: 1.15f);
                }
            }
            if (Lines > Rows)
            {
                float all = 408, size = Math.Max(40, all * Rows / Lines);
                canvas.Fill(new Rect2(1346, 264, 8, all), 4, new Color(1, 1, 1, 0.5f));
                canvas.Fill(new Rect2(1346, 264 + (all - size) * _shown / (Lines - Rows), 8, size), 4, Ink.Focus);
            }
            Deck.BackPill(canvas);
            Deck.Pill(canvas, "options", new Rect2(590, 702, 210, 60), T("Opciones", "Options"), SpiralInk.Cyan, 27, () => Extra(), WiiCue.Hover);
            Deck.Pill(canvas, "file", new Rect2(1112, 702, 210, 60), T("Archivo", "File"), SpiralInk.Green, 27, () => Deck.Open(new SpiralFile(Deck, game.Id) { Origin = "file" }), WiiCue.Select);
        }

        private Texture2D? Tile(GameEntry game) => Deck.Art(game, 256, ResourceKind.Icon, ResourceKind.FrontCover);
        private static Color Blank(GameEntry game) => Color.FromHsv(Math.Abs(game.Title.Aggregate(17, (sum, letter) => unchecked(sum * 31 + letter)) % 360) / 360f, 0.42f, 0.66f);
    }

    /// <summary>What can be done with a game, a record or a song: a white sheet with its buttons.</summary>
    private sealed class SpiralSheet(SpiralDeck deck, Func<SpiralDeck, (string Title, string About, IReadOnlyList<SpiralSheet.Choice> Choices)> read, GameEntry? game = null) : SpiralPage(deck)
    {
        public sealed record Choice(string Key, string Text, Action Press, bool On = false);
        private (string Title, string About, IReadOnlyList<Choice> Choices) _shown = read(deck);

        public override GameEntry? Game => game;
        public override string Spoken => $"{_shown.Title}. {Canvas.SelectedLabel}";
        public override Func<SpiralDeck, SpiralPage> Again()
        {
            var origin = Origin;
            return deck => new SpiralSheet(deck, read, game) { Origin = origin };
        }

        public override void Entered()
        {
            _shown = read(Deck);
            if (Canvas.Selected.Length == 0)
                Canvas.Choose(_shown.Choices[0].Key);
        }

        public static SpiralSheet Of(SpiralDeck deck, GameEntry game, string origin) => new(deck, deck =>
        {
            var (screen, data, profile) = (deck.Screen, deck.Data, deck.ProfileId);
            string T(string spanish, string english) => deck.T(spanish, english);
            var played = data.Sessions.Get(profile, game.Id);
            var personal = screen._library.GetPersonalDetails(profile, game.Id);
            var canvas = deck.Canvas;
            return (game.Title, string.Join(" · ", new[] { game.Source == GameSource.Rom ? game.Platform : game.Platform + " · " + screen.SourceName(game.Source), data.Metadata.GetDetails(game.Id).ReleaseYear,
                played.Launches == 0 ? T("Sin jugar", "Not played") : T($"{screen.FormatPlayTime(played.Observed)} jugadas", $"{screen.FormatPlayTime(played.Observed)} played") }.Where(text => text.Length > 0)),
            [
                new("start", game.Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Empezar", "Start"), () => deck.Launch(game)),
                new("inspect", T("Ver en 3D", "View in 3D"), deck.Inspect),
                new("videos", T("Vídeos", "Videos"), () => { if (data.Videos.List(game.Id).Count > 0) deck.Watch(game); else screen.ShowGameVideos(deck.Profile!, game, deck.Return()); }),
                new("music", T("Banda sonora", "Soundtrack"), () => { if (data.Music.GameAlbums(game.Id) is { Count: > 0 } albums) deck.Open(new SpiralMusic(deck, MusicSpot.Of(albums[0])) { Origin = "music" }); else screen.ShowGameSoundtracks(deck.Profile!, game, deck.Return()); }),
                new("manual", "Manual", () => { if (screen.HasManual(game)) screen.ShowManual(profile, game, canvas); else deck.Say(T("Este juego todavía no tiene manual. Se añade en su ficha.", "This game has no manual yet. It is added in its details.")); }),
                new("details", T("Ficha y recursos", "Details and resources"), () => screen.ShowMetadata(deck.Profile!, game, deck.Return())),
                new("favourite", personal.Favorite ? T("Favorito ★", "Favourite ★") : T("Marcar favorito", "Mark as favourite"), () =>
                {
                    screen._library.SavePersonalDetails(profile, game.Id, personal with { Favorite = !personal.Favorite });
                    deck.Page.Entered();
                }, personal.Favorite),
                new("collections", T("Colecciones", "Collections"), () =>
                {
                    var all = data.UserCollections.List(profile).ToArray();
                    void Done() => deck.Say(T("Añadido a la colección.", "Added to the collection."));
                    if (all.Length > 0)
                        screen.ShowAddToCollection(profile, canvas, game, all, Done);
                    else
                        screen.ShowCollectionEditor(profile, canvas, null, id =>
                        {
                            data.UserCollections.Add(profile, id, game.Id);
                            Done();
                        });
                }),
                new("card", T("Ponerlo en la tarjeta", "Put it in the card"), () =>
                {
                    deck.Keep(look => look with { Game = game.Id, Mode = SpiralCardMode.Game });
                    deck.Say(T("La tarjeta muestra ahora este juego.", "The card now shows this game."));
                }, deck.Look.Mode == SpiralCardMode.Game && deck.CardGame?.Id == game.Id),
                new("settings", T("Ajustes del juego", "Game settings"), () => screen.ShowGameSettings(deck.Context!, game, canvas))
            ]);
        }, game) { Origin = origin };

        public override void Draw(WiiCanvas canvas)
        {
            Deck.Strip(canvas, T("Opciones", "Options"));
            var choices = _shown.Choices;
            int lines = (choices.Count + 1) / 2;
            float tall = 142 + lines * 82, top = 402 - tall / 2;
            Deck.Glass(canvas, new Rect2(210, top, 1020, tall));
            canvas.Text(720, top + 48, _shown.Title, 40, Ink.Ink, WiiAlign.Middle, bold: true, max: 920);
            canvas.Text(720, top + 94, _shown.About, 26, Ink.Soft, WiiAlign.Middle, max: 920);
            for (int index = 0; index < choices.Count; index++)
            {
                var choice = choices[index];
                Deck.Pill(canvas, choice.Key, new Rect2(250 + index % 2 * 480, top + 126 + index / 2 * 82, 460, 62), choice.Text, choice.On ? SpiralInk.Green : index == 0 ? SpiralInk.Orange : SpiralInk.White, 28, choice.Press, on: choice.On);
            }
            Deck.BackPill(canvas);
        }
    }
}
