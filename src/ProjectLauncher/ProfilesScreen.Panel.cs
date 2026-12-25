using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The fourth interface: the panel in the manner of the first Xbox (canvas approved 2026-12-24,
/// https://claude.ai/artifact/8REg7qD9mSSi7cFd67SBYS). Every screen is a <see cref="PanelPage"/> on a <see cref="PanelDeck"/>
/// that draws it on one surface, keeps the way back and takes the controller, the keyboard and the mouse.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The screens open in the panel, from the main menu to the one in front, each able to build itself again.</summary>
    private sealed record PanelPlace(IReadOnlyList<Func<PanelDeck, PanelPage>> Pages);

    /// <summary>What the panel says at the foot of the screen; the rest of its keys are drawn in it.</summary>
    private Func<List<ControlHint>>? _panelHints;
    private PanelDeck? _panel;

    private void ShowPanel(LauncherProfile active, PanelPlace? place = null)
    {
        active = FreshProfile(active);
        bool tutorial = _tutorialRequest == LauncherInterface.Panel || !_store.HasCompletedTutorial(active.Id, LauncherInterface.Panel);
        PrepareTutorial(active, LauncherInterface.Panel);
        var browser = BeginInterface(active, "PanelBrowser", LauncherInterface.Panel);
        // The tutorial points at a game: it starts in the library.
        Control surface = BuildPanel(browser, active, active.Settings.Display, preview: false, place ?? (tutorial ? PanelLibraryAt(0) : null));
        if (_windowLayer.Count == 0)
            surface.GrabFocus();
        else
            _windowLayer.Retarget(surface);
        ScheduleInterfaceTutorial(active, LauncherInterface.Panel, browser, surface, "PanelTutorial", InterfaceTutorialText(LauncherInterface.Panel));
    }

    private static PanelPlace PanelLibraryAt(long game) =>
        new([deck => new PanelMain(deck), deck => new PanelGames(deck, 0), deck => new PanelLibrary(deck, PanelShelf.All, game)]);

    private Control BuildPanel(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview, PanelPlace? place = null)
    {
        var root = new Control { Name = "PanelRoot", SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        browser.AddChild(root);
        var deck = new PanelDeck(this, profile, display, preview, root, place);
        if (!preview && profile is not null)
        {
            _panel = deck;
            _panelHints = deck.Hints;
            _inspect = deck.Inspect;
            RegisterInterface(deck.Context!);
            _back = deck.Back;
        }
        return deck.Canvas;
    }

    /// <summary>Which games the library of the panel lists: the four arms of the screen before it.</summary>
    private enum PanelShelf { All, Recent, Favourites, Collections, Apps }

    private sealed class PanelDeck
    {
        private readonly List<PanelPage> _pages = [];
        private readonly Dictionary<string, Texture2D?> _pictures = [];
        private readonly HashSet<string> _asked = [];
        private readonly Queue<string> _warm = [];
        private readonly Label? _status;
        private readonly ColorRect _dark;
        private double _fade, _statusFor;
        private string _statusShown = "", _hinted = "";
        private double _idle;

        public ProfilesScreen Screen { get; }
        public LauncherProfile? Profile { get; }
        public bool Preview { get; }
        public bool Still { get; }
        public PanelCanvas Canvas { get; }
        public PanelMesh Mesh { get; }
        public PanelSounds? Sounds { get; }
        public PanelPreferences Look { get; private set; }
        public InterfaceContext? Context { get; }
        public double Clock { get; private set; }
        public PanelPage Page => _pages[^1];
        public long ProfileId => Profile?.Id ?? 0;
        public LauncherDatabase Data => Screen._database;
        /// <summary>The page in front is whole on the screen.</summary>
        public bool Settled => _fade >= 1 && Canvas.Complete;
        public string PageName => Page.GetType().Name;


        public PanelDeck(ProfilesScreen screen, LauncherProfile? profile, DisplayPreferences display, bool preview, Control root, PanelPlace? place)
        {
            (Screen, Profile, Preview, Still) = (screen, profile, preview, display.ReduceMotion);
            Look = profile is null || preview ? PanelPreferences.Default : Data.Panel.GetPreferences(profile.Id);
            Mesh = new PanelMesh { Contrast = display.HighContrast };
            root.AddChild(Mesh);
            Mesh.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            Canvas = new PanelCanvas
            {
                Name = "PanelNavigation", AccessibilityName = T("Panel", "Dashboard"), Contrast = display.HighContrast, TextSize = Math.Min(1.3f, display.TextPercent / 100f)
            };
            root.AddChild(Canvas);
            Canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _dark = new ColorRect { Name = "PanelLaunchFade", Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(_dark);
            _dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            if (!preview)
            {
                Sounds = new PanelSounds();
                Sounds.Quiet = () => Screen._music.Playing || Screen._video.Active || Screen._gameRunning || Screen._awaitingReturn
                    || !Screen.GetWindow().HasFocus();
                root.AddChild(Sounds);
                // The launch message is drawn by the panel; the label only carries it.
                _status = Screen.AddLaunchStatus(root);
                _status.Modulate = Colors.Transparent;
                _status.MouseFilter = MouseFilterEnum.Ignore;
            }
            ApplyLook(Look);
            foreach (var page in place?.Pages ?? [deck => new PanelMain(deck)])
                _pages.Add(page(this));
            Page.Entered();
            Mesh.Look(Page.View, instant: true);
            foreach (string name in new[] { "main", "games", "row", "settings", "library", "options", "music", "player", "videos", "look" }.SelectMany(PanelKit.PieceNames))
                _warm.Enqueue(name);

            if (!preview && profile is not null)
            {
                InterfaceContext context = null!;
                context = new InterfaceContext(profile, LauncherInterface.Panel, Canvas, () => Page.Game, () => Page.Game is not null, () => Page.Details(), Return)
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
                    SelectionRect = () => Page.Selection is { } place ? (Canvas.OnScreen(place.Area), place.Radius * Canvas.Pixels) : null,
                    Options = opener =>
                    {
                        // The tutorial shows the options every interface has; the panel's library keeps the key for its search.
                        if (Page.Game is { } game && (Screen._tutorial is not null || !Page.Extra()))
                            Screen.ShowGameOptions(context, game, opener ?? Canvas);
                        else if (Page.Game is null && !Page.Extra())
                            Screen.ShowUniversalMenu(profile, opener ?? Canvas);
                    }
                };
                Context = context;
            }

            Canvas.Paint = Draw;
            Canvas.GuiInput += Input;
            Canvas.Wheel = step =>
            {
                if (Page.Wheel(step))
                    Sounds?.Play(PanelCue.Move);
            };
            var tree = Screen.GetTree();
            tree.ProcessFrame += Frame;
            Canvas.TreeExiting += () =>
            {
                tree.ProcessFrame -= Frame;
                Page.Left();
                if (Screen._panel == this)
                {
                    Screen._panel = null;
                    PanelKit.Forget();
                }
            };
        }

        public string T(string spanish, string english) => Screen.T(spanish, english);

        // ---- The pages ----

        /// <summary>Back to this place, with its selections, from another screen.</summary>
        public Action Return()
        {
            var place = new PanelPlace([.. _pages.Select(page => page.Again())]);
            var profile = Profile!;
            return () => Screen.ShowPanel(profile, place);
        }

        public void Open(PanelPage page)
        {
            Page.Left();
            _pages.Add(page);
            Change(page.Sound.In);
        }

        private void Change(PanelCue cue)
        {
            Page.Entered();
            _fade = 0;
            Mesh.Look(Page.View, instant: Still);
            Sounds?.Play(cue);
            Canvas.AccessibilityDescription = Page.Spoken;
            Screen.RefreshInputHints();
        }

        public void Close()
        {
            if (_pages.Count < 2)
                return;
            var cue = Page.Sound.Out;
            Page.Left();
            _pages.RemoveAt(_pages.Count - 1);
            Change(cue);
        }

        public void Back()
        {
            if (Page.Back())
                return;
            if (_pages.Count > 1)
            {
                Sounds?.Play(PanelCue.Back);
                Close();
            }
        }

        /// <summary>The music shortcut: the player, or the collection when nothing plays; pressed again, back.</summary>
        public void OpenPlayer()
        {
            if (Page is PanelPlayer)
                Back();
            else if (Page is not PanelTrailer)
                Open(Screen._music.Active ? new PanelPlayer(this) : new PanelMusic(this, PanelMusicList.Root));
        }

        private void OpenLook()
        {
            if (Page is PanelLook)
                return;
            Canvas.GrabFocus();
            Open(new PanelLook(this));
        }

        public void ApplyLook(PanelPreferences look)
        {
            Look = look;
            (Canvas.Tone, Mesh.Tone) = (look.Tone, look.Tone);
            Mesh.Moving = look.MovingMesh && !Still;
            if (Sounds is not null)
                // The panel's own switch governs them: the general one, off by default, is for the confirmations of the rest.
                (Sounds.Enabled, Sounds.Ambience) = (look.Sounds, look.Ambience);
        }

        // ---- Actions ----

        public void Launch(GameEntry game)
        {
            if (Profile is null || _status is null)
                return;
            Sounds?.Play(PanelCue.Launch);
            _status.Text = "";
            Screen.PlayGame(Profile, game, Canvas, _status, () => { });
            if (Still)
                return;
            var tween = _dark.CreateTween();
            tween.TweenProperty(_dark, "color:a", 1.0, 0.5).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tween.TweenInterval(0.9);
            tween.TweenProperty(_dark, "color:a", 0.0, 0.45).SetTrans(Tween.TransitionType.Sine);
        }

        public void Say(string text)
        {
            if (_status is not null)
                _status.Text = text;
        }

        public void Inspect()
        {
            if (Page.Game is { } game && Profile is not null)
                Screen.ShowInspection(Profile, game, Canvas, siblings: Page.Siblings);
        }

        public void Watch(GameEntry game, GameVideo? first = null)
        {
            List<(GameVideo, GameEntry)> queue = [.. Data.Videos.List(game.Id).Select(video => (video, game))];
            if (queue.Count > 0)
                Open(new PanelTrailer(this, queue, Math.Max(0, queue.FindIndex(item => item.Item1.Id == first?.Id))));
        }

        /// <summary>A picture of the game, the first kind it has among those the panel may use.</summary>
        public Texture2D? Art(GameEntry game, int limit, params ResourceKind[] kinds)
        {
            string key = $"{game.Id}:{limit}:{string.Join(',', kinds)}:{Data.Resources.Version}";
            if (_pictures.TryGetValue(key, out var texture))
                return texture;
            if (game.Id <= 0 || !_asked.Add(key))
                return null;
            var allowed = kinds.Where(kind => Profile is null || Profile.Settings.Resources.Allows(LauncherInterface.Panel, kind)).ToArray();
            var canvas = Canvas;
            Screen.RequestGameArt(null, game.Id, allowed, limit, (found, _) =>
            {
                _pictures[key] = found;
                if (IsInstanceValid(canvas))
                    canvas.QueueRedraw();
            });
            return _pictures.GetValueOrDefault(key);
        }

        public Texture2D? Picture(string key, Func<Texture2D?> load) => _pictures.TryGetValue(key, out var texture) ? texture : _pictures[key] = load();

        // ---- Drawing and input ----

        private void Draw(PanelCanvas canvas)
        {
            using (canvas.Group(alpha: (float)_fade))
                Page.Draw(canvas);
            if (_statusShown.Length > 0)
            {
                canvas.Fill("#010a02", 0.94f, new(212, 690), new(812, 690), new(812, 732), new(212, 732));
                canvas.Line("#5fae1c", 1.6f, new(212, 690), new(812, 690), new(812, 732), new(212, 732), new(212, 690));
                canvas.Text(512, 718, _statusShown, 20, "#d3e6cf", PanelAlign.Middle, max: 580);
            }
        }

        private void Frame()
        {
            double delta = Screen.GetProcessDeltaTime();
            Clock += delta;
            bool shown = Canvas.IsVisibleInTree();
            Mesh.SetProcess(shown);
            if (!shown)
                return;
            Page.Tick(delta);
            Mesh.Visible = !Page.HidesMesh;
            bool ready = Canvas.Complete;
            if (ready && _fade < 1)
                _fade = Still ? 1 : Math.Min(1, _fade + delta / 0.24);
            // The other screens are drawn ahead, one piece at a time, once the one in front is whole.
            if (_fade >= 1 && _warm.TryPeek(out string? next) && PanelKit.TryPiece(next, Canvas.Pixels, Canvas.Tone, Canvas.Contrast, out _))
                _warm.Dequeue();
            if (_status is not null)
            {
                if (_status.Text != _statusShown)
                    (_statusShown, _statusFor) = (_status.Text, 6);
                else if (_statusShown.Length > 0 && (_statusFor -= delta) <= 0)
                    _status.Text = _statusShown = "";
            }
            string hint = Page.HintKey;
            if (hint != _hinted)
            {
                _hinted = hint;
                Canvas.AccessibilityDescription = Page.Spoken;
                Screen.RefreshInputHints();
            }
            // With nothing moving, four times a second is enough for the clocks and the pictures that arrive.
            _idle += delta;
            if (!Still || _fade < 1 || !ready || _idle > 0.25)
            {
                _idle = 0;
                Canvas.QueueRedraw();
            }
        }

        public void Redraw() => _idle = 1;

        private void Input(InputEvent input)
        {
            Screen._lastInputMs = Time.GetTicksMsec();
            if (input is InputEventMouse)
            {
                Page.Woken();
                if (Canvas.Mouse(input) && input is InputEventMouseButton)
                    Canvas.AcceptEvent();
                Redraw();
                return;
            }
            if (Page.Typed(input))
            {
                Redraw();
                Canvas.AcceptEvent();
                return;
            }
            foreach (var (action, x, y) in new[] { ("ui_left", -1, 0), ("ui_right", 1, 0), ("ui_up", 0, -1), ("ui_down", 0, 1) })
                if (input.IsActionPressed(action, allowEcho: true, exactMatch: true))
                {
                    if (!Page.Woken() && Page.Move(x, y))
                        Sounds?.Play(Page.MoveCue(y));
                    Redraw();
                    Canvas.AcceptEvent();
                    return;
                }
            if (input.IsActionPressed("ui_accept", exactMatch: true))
            {
                if (!Page.Woken())
                    Accept();
                Redraw();
                Canvas.AcceptEvent();
            }
        }

        public void Accept()
        {
            Sounds?.Play(Page.AcceptCue);
            Page.Accept();
        }

        public List<ControlHint> Hints()
        {
            var hints = new List<ControlHint>();
            if (Page.HidesHints)
                return hints;
            if (Page.Game is not null)
                hints.Add(new(Screen.HintKey(ShortcutAction.Inspect), T("Inspeccionar", "Inspect"), Inspect));
            if (Page.ExtraName is { } extra)
                hints.Add(new(Screen.HintKey(ShortcutAction.ViewOptions), extra, () => Screen._viewOptions?.Invoke(Canvas)));
            hints.Add(new(Screen._lastInput == InputKind.Controller ? "≡" : Screen.HintKey(ShortcutAction.Universal), T("Menú", "Menu"),
                () => Screen.ShowUniversalMenu(Profile!, Canvas)));
            return hints;
        }

        /// <summary>A round button of the panel with the key that does it now and its word, as the canvas places them.</summary>
        public void Button(PanelCanvas canvas, char place, float x, float y, float turn, string word, float wordX, float wordY, float size = 21, float slope = 0, float scale = 1)
        {
            bool controller = Screen._lastInput == InputKind.Controller;
            string key = place switch
            {
                'A' => controller ? LauncherInput.ButtonLabel(Screen.CurrentSymbols(), Screen._controls.Confirm) : "Enter",
                'B' => controller ? LauncherInput.ButtonLabel(Screen.CurrentSymbols(), Screen._controls.Back) : "Esc",
                _ => Screen.HintKey(ShortcutAction.ViewOptions)
            };
            if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0]))
                canvas.Title(x, y + 9.5f * scale, key, 19 * scale, "#a6f05a", PanelAlign.Middle, wide: 0.95f, turn: Mathf.DegToRad(turn * 0.4f));
            else
                canvas.Text(x, y + (key.Length == 1 ? 9 : 6) * scale, key, (key.Length == 1 ? 25 : 16) * scale, "#a6f05a", PanelAlign.Middle, wide: 0.86f, max: 38 * scale);
            Action press = place switch { 'A' => Accept, 'B' => Back, _ => () => Page.Extra() };
            canvas.Zone(x - 32 * scale, y - 36 * scale, 64 * scale, 72 * scale, null, press);
            var align = place == 'A' ? PanelAlign.Left : PanelAlign.Right;
            float width = canvas.Text(wordX, wordY, word, size, size < 19 ? "#8fc83a" : "#7fb832", align, slope, 0.86f, 190);
            canvas.Zone(align == PanelAlign.Left ? wordX : wordX - width, wordY - size, width, size * 1.3f, null, press);
        }

        public string BackWord => T("ATRÁS", "BACK");
        public string SelectWord => T("SELECCIONAR", "SELECT");
    }

    /// <summary>One screen of the panel.</summary>
    private abstract class PanelPage(PanelDeck deck)
    {
        protected PanelDeck Deck { get; } = deck;
        protected ProfilesScreen Screen => Deck.Screen;
        protected string T(string spanish, string english) => Deck.T(spanish, english);
        /// <summary>Capitals of the profile's language, as every sign of the original.</summary>
        protected string Capitals(string text) => text.ToUpper(Screen.PlayCulture());

        public abstract PanelView View { get; }
        public abstract void Draw(PanelCanvas canvas);
        /// <summary>Moves the selection; false when there is nothing that way.</summary>
        public abstract bool Move(int x, int y);
        public abstract void Accept();
        public abstract Func<PanelDeck, PanelPage> Again();
        public virtual bool Back() => false;
        public virtual bool Wheel(int step) => Move(0, step);
        public virtual bool Typed(InputEvent input) => false;
        /// <summary>Any input reaches a sleeping page first; true when it only wakes it.</summary>
        public virtual bool Woken() => false;
        /// <summary>The sounds of the way in and out of the page.</summary>
        public virtual (PanelCue In, PanelCue Out) Sound => (PanelCue.Page, PanelCue.PageBack);
        public virtual PanelCue MoveCue(int y) => PanelCue.Move;
        public virtual PanelCue AcceptCue => PanelCue.Confirm;
        public virtual void Tick(double delta) { }
        public virtual void Entered() { }
        public virtual void Left() { }
        public virtual GameEntry? Game => null;
        public virtual IReadOnlyList<GameEntry>? Siblings => null;
        public virtual (Rect2 Area, float Radius)? Selection => null;
        public virtual void Details() { }
        /// <summary>The page's own use of the options key; false when it has none.</summary>
        public virtual bool Extra() => false;
        public virtual string? ExtraName => null;
        public virtual bool HidesMesh => false;
        public virtual bool HidesHints => false;
        public virtual string HintKey => GetType().Name + (Game is null ? "" : "+") + Spoken;
        /// <summary>What a screen reader says: where the selection is.</summary>
        public virtual string Spoken => "";
    }

    // ---- Main menu ------------------------------------------------------------------------------------------------

    private sealed class PanelMain(PanelDeck deck, int at = 0) : PanelPage(deck)
    {
        private static readonly (float X, float Y, float Width, float Slope, Vector2 Pod)[] Bars =
            [(559, 170, 314, -0.012f, new(500, 181)), (588, 267, 316, 0.002f, new(530, 271)), (588, 364, 316, 0.006f, new(530, 362)), (561, 456, 314, 0.012f, new(500, 447))];
        private int _at = at;

        public override PanelView View => new();
        private string Name(int bar) => bar switch { 0 => T("JUEGOS", "GAMES"), 1 => T("MÚSICA", "MUSIC"), 2 => T("VÍDEOS", "VIDEOS"), _ => T("AJUSTES", "SETTINGS") };
        public override string Spoken => Name(_at);
        public override Func<PanelDeck, PanelPage> Again() => deck => new PanelMain(deck, _at);
        public override bool Extra()
        {
            if (Deck.Preview)
                return true;
            Deck.Open(new PanelSearch(Deck));
            return true;
        }
        public override string? ExtraName => T("Buscar", "Search");

        public override PanelCue MoveCue(int y) => y > 0 ? PanelCue.BarDown : PanelCue.BarUp;
        public override bool Move(int x, int y)
        {
            if (y == 0)
                return false;
            _at = Wrap(_at + y, 4);
            return true;
        }

        public override void Accept()
        {
            if (_at == 0)
                Deck.Open(new PanelGames(Deck, 0));
            else if (!Deck.Preview)
                Deck.Open(_at switch { 1 => new PanelMusic(Deck, PanelMusicList.Root), 2 => new PanelVideos(Deck), _ => new PanelSettings(Deck) });
        }

        public override void Draw(PanelCanvas canvas)
        {
            var middle = new Vector2(322, 313);
            float time = (float)Deck.Clock, sway = Deck.Still || !Deck.Look.MovingMesh ? 0 : 1;
            canvas.Piece("main-back");
            canvas.Piece("main-fins", turn: sway * 0.022f * MathF.Sin(time * 0.55f), about: middle);
            canvas.Piece("main-core");
            canvas.Piece(Deck.Look.Emblem == PanelEmblem.Prism ? "main-emblemPrism" : "main-emblemX");
            canvas.Piece("main-shell", turn: sway * 0.012f * MathF.Sin(time * 0.4f + 1), about: middle);
            canvas.Rest("main");
            for (int bar = 0; bar < Bars.Length; bar++)
            {
                var (x, y, width, slope, pod) = Bars[bar];
                bool on = bar == _at;
                canvas.Piece($"main-{(on ? "on" : "off")}{bar}");
                canvas.Title(x + 13, y + 30 + slope * 13, Name(bar), 18.5f, on ? "#1c4a06" : "#8fd63c", slope: slope, wide: 1.14f, max: width - 40);
                int own = bar;
                canvas.Zone(pod.X - 34, y - 12, x + width - pod.X + 34, 62, () => _at = own, Deck.Accept);
            }
            Deck.Button(canvas, 'A', 723, 644, -12, Deck.SelectWord, 764, 657, slope: 0.045f);
        }
    }

    // ---- Choosing the library -------------------------------------------------------------------------------------

    private sealed class PanelGames : PanelPage
    {
        private static readonly Vector2[] Arms = [new(352, 196), new(670, 232), new(352, 376), new(662, 366)];
        private readonly (int Games, string Second, string Label)[] _facts = new (int, string, string)[5];
        private int _at;

        public PanelGames(PanelDeck deck, int at) : base(deck)
        {
            _at = at;
            string Platforms(IReadOnlyList<GameEntry> games)
            {
                int count = games.Select(game => game.Platform).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                return count == 1 ? T("1 plataforma", "1 platform") : T($"{count} plataformas", $"{count} platforms");
            }
            var all = PanelLibrary.Games(deck);
            var favourites = all.Where(game => game.Personal.Favorite).ToArray();
            var recent = PanelLibrary.Recent(deck, all);
            IReadOnlyList<ShelfRow> collections = deck.Profile is null ? [] : [.. deck.Data.Xmb.Categories(deck.ProfileId).Where(row => row.Collection is not null)];
            IReadOnlyList<ExternalApp> apps = deck.Preview ? [] : deck.Data.Apps.List();
            string inside = T("EN:", "ON:"), last = T("ÚLTIMO:", "LAST:");
            _facts[0] = (all.Count, Platforms(all), inside);
            _facts[1] = (recent.Count, recent.Count > 0 ? recent[0].Title : "—", last);
            _facts[2] = (favourites.Length, Platforms(favourites), inside);
            int within = collections.SelectMany(row => row.Games).DistinctBy(game => game.Id).Count();
            _facts[3] = (collections.Count, within == 1 ? T("1 juego", "1 game") : T($"{within} juegos", $"{within} games"), T("CON:", "WITH:"));
            _facts[4] = (apps.Count, apps.Count > 0 ? apps[^1].Name : "—", T("ÚLTIMA:", "LAST:"));
        }

        public override PanelView View => new(Turn: 8, Y: 300);
        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.GamesIn, PanelCue.GamesOut);
        private string Name(int arm) => arm switch
        {
            1 => T("RECIENTES", "RECENT"), 2 => T("FAVORITOS", "FAVOURITES"), 3 => T("COLECCIONES", "COLLECTIONS"), 4 => T("APLICACIONES", "APPLICATIONS"), _ => T("TODOS LOS JUEGOS", "ALL GAMES")
        };
        public override string Spoken => Name(_at);
        public override Func<PanelDeck, PanelPage> Again() => deck => new PanelGames(deck, _at);

        public override bool Move(int x, int y)
        {
            // The console in the middle and an arm in each corner.
            int next = (_at, x, y) switch
            {
                (0, -1, _) => 1, (0, 1, _) => 2, (0, _, -1) => 1, (0, _, 1) => 3,
                (1, 1, _) or (2, -1, _) or (3, 1, _) or (4, -1, _) => 0,
                (1, _, 1) => 3, (2, _, 1) => 4, (3, _, -1) => 1, (4, _, -1) => 2,
                _ => _at
            };
            (bool moved, _at) = (next != _at, next);
            return moved;
        }

        public override void Accept() => Deck.Open(new PanelLibrary(Deck, (PanelShelf)_at));

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("games-back");
            for (int arm = 1; arm < 5; arm++)
                canvas.Piece($"games-{(arm == _at ? "on" : "off")}{arm}");
            canvas.Piece("games-orb");
            canvas.Piece($"games-{(_at == 0 ? "on" : "off")}0");
            canvas.Rest("games");
            var (games, second, label) = _facts[_at];
            string unit = _at switch
            {
                3 => games == 1 ? T("creada", "created") : T("creadas", "created"),
                4 => games == 1 ? T("añadida", "added") : T("añadidas", "added"),
                _ => games == 1 ? T("juego", "game") : T("juegos", "games")
            };
            canvas.Title(360, 548, "PRISM", 16, "#86c832", wide: 1.2f);
            canvas.Title(509, 584, Name(_at), 19, "#b9c8b4", PanelAlign.Middle, wide: 1.1f, max: 370);
            canvas.Text(496, 621, "TOTAL:", 25, "#86c832", PanelAlign.Right, wide: 0.92f);
            canvas.Text(510, 621, $"{games} {unit}", 25, "#b9c8b4", wide: 0.92f, max: 205);
            canvas.Text(496, 649, label, 25, "#86c832", PanelAlign.Right, wide: 0.92f);
            canvas.Text(510, 649, second, 25, "#b9c8b4", wide: 0.92f, max: 205);
            Deck.Button(canvas, 'B', 230, 614, 14, Deck.BackWord, 197, 667, slope: -0.045f);
            Deck.Button(canvas, 'A', 786, 614, -14, Deck.SelectWord, 814, 666, slope: 0.045f);
            canvas.Zone(388, 190, 240, 180, () => _at = 0, Deck.Accept);
            for (int arm = 1; arm < 5; arm++)
            {
                int own = arm;
                var at = Arms[arm - 1];
                canvas.Zone(at.X - (at.X < 500 ? 70 : 52), at.Y - 44, 122, 88, () => _at = own, Deck.Accept);
            }
        }
    }

    // ---- The library ----------------------------------------------------------------------------------------------

    private sealed class PanelLibrary : PanelPage
    {
        private sealed record Item(string Title, GameEntry? Entry, ExternalApp? App);
        private sealed record Section(string Name, string Short, IReadOnlyList<Item> Items)
        {
            public int Rows => Math.Max(1, (Items.Count + 3) / 4);
            public float Height => 41 + 99 * Rows;
        }

        private const float Top = 249;
        private static readonly float[] Discs = [513, 600, 686, 770];
        private readonly PanelShelf _shelf;
        private readonly string _filter;
        private readonly List<Section> _sections = [];
        private readonly Dictionary<long, string[]> _facts = [];
        private readonly int _total;
        private int _section, _item;
        private float _scroll;
        private bool _placed;

        public PanelLibrary(PanelDeck deck, PanelShelf shelf, long selected = 0, string filter = "") : base(deck)
        {
            (_shelf, _filter) = (shelf, filter);
            var all = Games(deck);
            _total = all.Count;
            Section Group(string name, IEnumerable<GameEntry> games) => new(name, Brief(name), [.. games.Select(game => new Item(game.Title, game, null))]);
            IEnumerable<Section> Platforms(IEnumerable<GameEntry> games) => deck.Preview
                ? games.GroupBy(game => game.Platform).Select(group => Group(group.Key, group))
                : games.ToDictionary(game => game.Id) is var wanted
                    ? deck.Data.Xmb.Categories(deck.ProfileId).Where(row => row.Collection is null)
                        .Select(row => Group(row.Name, row.Games.Where(game => wanted.ContainsKey(game.Id))))
                    : [];
            if (filter.Length > 0)
                all = [.. all.Where(game => PanelSearch.Matches(Screen, game, filter))];
            switch (shelf)
            {
                case PanelShelf.Recent:
                    _sections.Add(Group(T("Recientes", "Recent"), Recent(deck, all)));
                    break;
                case PanelShelf.Favourites:
                    _sections.AddRange(Platforms(all.Where(game => game.Personal.Favorite)));
                    break;
                case PanelShelf.Collections:
                    _sections.AddRange(deck.Profile is null ? [] : deck.Data.Xmb.Categories(deck.ProfileId).Where(row => row.Collection is not null).Select(row => Group(row.Name, row.Games)));
                    break;
                case PanelShelf.Apps:
                    var apps = deck.Preview ? [] : deck.Data.Apps.List();
                    _total = apps.Count;
                    _sections.Add(new(T("Aplicaciones", "Applications"), "APP", [.. apps.Select(app => new Item(app.Name, null, app))]));
                    break;
                default:
                    _sections.AddRange(Platforms(all));
                    break;
            }
            _sections.RemoveAll(section => section.Items.Count == 0);
            for (int index = 0; index < _sections.Count && selected != 0; index++)
                for (int item = 0; item < _sections[index].Items.Count; item++)
                    if ((_sections[index].Items[item].Entry?.Id ?? _sections[index].Items[item].App?.Id) == selected)
                    {
                        (_section, _item, selected) = (index, item, 0);
                        break;
                    }
        }

        public static IReadOnlyList<GameEntry> Games(PanelDeck deck)
        {
            if (!deck.Preview && deck.Profile is not null)
                return deck.Data.Library.ListAll(deck.ProfileId);
            return deck.Profile is not null && deck.Data.Library.ListAll(deck.ProfileId) is { Count: > 0 } own ? own :
            [
                new(0, GameSource.Rom, "", deck.T("Órbita lejana", "Distant orbit"), "PlayStation 2", ""), new(0, GameSource.Rom, "", deck.T("Carrera nocturna", "Night race"), "PlayStation 2", ""),
                new(0, GameSource.Rom, "", deck.T("Isla cometa", "Comet island"), "PlayStation 2", ""), new(0, GameSource.Windows, "", deck.T("Ciudad en obras", "City at work"), "Windows", ""),
                new(0, GameSource.Windows, "", deck.T("Faro del norte", "Northern lighthouse"), "Windows", "")
            ];
        }

        public static IReadOnlyList<GameEntry> Recent(PanelDeck deck, IReadOnlyList<GameEntry> games)
        {
            if (deck.Preview)
                return games;
            var launches = deck.Data.Collections.LastLaunches(deck.ProfileId);
            return [.. games.Where(game => launches.ContainsKey(game.Id)).OrderByDescending(game => launches[game.Id]).Take(24)];
        }

        /// <summary>A platform in the few letters that fit its medal.</summary>
        internal static string Brief(string name)
        {
            string plain = name.Trim();
            string? known = plain.ToLowerInvariant() switch
            {
                "playstation" or "playstation 1" => "PS1", "playstation 2" => "PS2", "playstation 3" => "PS3", "playstation 4" => "PS4", "playstation 5" => "PS5",
                "playstation portable" => "PSP", "playstation vita" => "VITA", "windows" => "PC", "gamecube" or "nintendo gamecube" => "GC", "nintendo 64" => "N64",
                "nintendo switch" => "SW", "nintendo switch 2" => "SW2", "nintendo ds" => "DS", "nintendo 3ds" => "3DS", "nintendo wii" => "WII", "nintendo wii u" => "WII U",
                "game boy advance" => "GBA", "game boy color" => "GBC", "game boy" => "GB", "super nintendo" => "SNES", "xbox 360" => "360", "xbox one" => "ONE",
                "xbox series x|s" or "xbox series" => "XS", "mega drive" or "sega genesis" => "MD", "dreamcast" or "sega dreamcast" => "DC", _ => null
            };
            if (known is not null)
                return known;
            if (plain.Length <= 4)
                return plain.ToUpperInvariant();
            var words = plain.Split([' ', '-', '/'], StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 1 ? string.Concat(words.Take(4).Select(word => char.IsDigit(word[0]) ? word : word[..1])).ToUpperInvariant() : plain[..3].ToUpperInvariant();
        }

        private Item? Current => _sections.Count == 0 ? null : _sections[_section].Items[_item];
        public override GameEntry? Game => Deck.Preview ? null : Current?.Entry;
        public override IReadOnlyList<GameEntry>? Siblings => _sections.Count == 0 ? null : [.. _sections[_section].Items.Select(item => item.Entry).OfType<GameEntry>()];
        public override string Spoken => Current is { } item ? $"{item.Title}, {_sections[_section].Name}" : T("Biblioteca vacía", "Library is empty");
        public override PanelView View => new(Turn: 20, Cell: 0.045f, Bright: 0.62f, Line: "4fd63a", Near: "0a5a06", Middle: "0c6a08", Far: "0a5206");
        public override void Details() => Screen.ShowMetadata(Deck.Profile!, Game!, Deck.Return());

        public override Func<PanelDeck, PanelPage> Again()
        {
            var (shelf, filter, id) = (_shelf, _filter, Current?.Entry?.Id ?? Current?.App?.Id ?? 0);
            return deck => new PanelLibrary(deck, shelf, id, filter);
        }

        public override bool Extra()
        {
            if (!Deck.Preview)
                Deck.Open(new PanelSearch(Deck, _filter));
            return true;
        }
        public override string? ExtraName => null;

        public override (PanelCue In, PanelCue Out) Sound => (PanelCue.LibraryIn, PanelCue.LibraryOut);
        public override bool Move(int x, int y)
        {
            if (_sections.Count == 0)
                return false;
            var (section, item) = (_section, _item);
            int count = _sections[section].Items.Count;
            if (x != 0)
                item = Math.Clamp(item + x, 0, count - 1);
            else if (y > 0)
            {
                if (item / 4 < (count - 1) / 4)
                    item = Math.Min(item + 4, count - 1);
                else if (section < _sections.Count - 1)
                    (section, item) = (section + 1, Math.Min(item % 4, _sections[section + 1].Items.Count - 1));
            }
            else if (item >= 4)
                item -= 4;
            else if (section > 0)
            {
                section--;
                int last = _sections[section].Items.Count - 1;
                item = Math.Min(last / 4 * 4 + item % 4, last);
            }
            bool moved = (section, item) != (_section, _item);
            (_section, _item) = (section, item);
            return moved;
        }

        public override void Accept()
        {
            if (Current is not { } item)
            {
                if (_filter.Length == 0 && _shelf == PanelShelf.All && !Deck.Preview)
                    Screen.ShowUniversalMenu(Deck.Profile!, Deck.Canvas);
                return;
            }
            if (item.App is { } app)
                Deck.Say(Screen.LaunchExternalApp(app) ?? T($"Se abrió {app.Name}.", $"{app.Name} opened."));
            else if (!Deck.Preview)
                Deck.Open(new PanelOptions(Deck, item.Entry!));
        }

        /// <summary>How far down the list is: the group chosen under the heading, or its row when the group is longer.</summary>
        private float Goal() => _sections.Take(_section).Sum(section => section.Height) + Math.Max(0, _item / 4 - 1) * 99;

        public override (Rect2 Area, float Radius)? Selection
        {
            get
            {
                if (_sections.Count == 0)
                    return null;
                float y = Top - Goal() + _sections.Take(_section).Sum(section => section.Height) + 83 + _item / 4 * 99;
                var centre = new Vector2(Discs[_item % 4], y) * 1.295f + new Vector2(-151, -113.3f);
                return (new Rect2(centre - Vector2.One * 53, Vector2.One * 106), 53);
            }
        }

        public override void Tick(double delta)
        {
            float goal = Goal();
            _scroll = Deck.Still || !_placed ? goal : Mathf.Lerp(_scroll, goal, 1 - MathF.Exp(-(float)delta * 13));
            _placed = true;
        }

        private string[] Facts(Item item)
        {
            if (item.Entry is not { } game)
                return [T("Aplicación", "Application"), Path.GetFileName(item.App?.Path) ?? ""];
            if (_facts.TryGetValue(game.Id, out var facts))
                return facts;
            if (Deck.Preview)
                return [game.Platform];
            var played = Deck.Data.Sessions.Get(Deck.ProfileId, game.Id);
            return _facts[game.Id] =
            [
                game.Platform, played.Launches == 0 ? T("Sin jugar", "Not played") : T("Jugado: ", "Played: ") + Screen.FormatPlayTime(played.Observed),
                played.LastLaunched is { } last ? T("Última vez: ", "Last time: ") + Screen.XmbAgo(last) : ""
            ];
        }

        public override void Draw(PanelCanvas canvas)
        {
            const float size = 1.295f;
            using (canvas.Group(-151, -113.3f, size))
            {
                float y = Top - _scroll;
                for (int index = 0; index < _sections.Count; index++)
                {
                    var section = _sections[index];
                    if (y + section.Height > 100 && y < 690)
                        DrawSection(canvas, section, index, y, size);
                    y += section.Height;
                }
                if (_sections.Count == 0)
                {
                    canvas.Text(640, 330, _filter.Length > 0 ? T("Ningún juego coincide", "No game matches") : _shelf switch
                    {
                        PanelShelf.Recent => T("Aún no has jugado a nada", "Nothing played yet"), PanelShelf.Favourites => T("Aún no hay favoritos", "No favourites yet"),
                        PanelShelf.Collections => T("Aún no hay colecciones", "No collections yet"), PanelShelf.Apps => T("Aún no hay aplicaciones", "No applications yet"),
                        _ => T("La biblioteca está vacía", "The library is empty")
                    }, 26, "#d3e6cf", PanelAlign.Middle, max: 360);
                    if (_filter.Length == 0 && _shelf == PanelShelf.All)
                        canvas.Text(640, 360, T("Añade juegos desde el menú", "Add games from the menu"), 20, "#8fe04a", PanelAlign.Middle, max: 360);
                }
            }
            canvas.Piece("library-frame");
            canvas.Rest("library");
            using (canvas.Group(-151, -113.3f, size))
            {
                int shown = _sections.Sum(section => section.Items.Count);
                canvas.Text(289, 169, T($"TOTAL: {_total}   MOSTRADOS: {shown}", $"TOTAL: {_total}   SHOWN: {shown}"), 19, "#8fe04a", wide: 0.95f, max: 390);
                string title = _filter.Length > 0 ? $"«{_filter}»" : _shelf switch
                {
                    PanelShelf.Recent => T("RECIENTES", "RECENT"), PanelShelf.Favourites => T("FAVORITOS", "FAVOURITES"), PanelShelf.Collections => T("COLECCIONES", "COLLECTIONS"),
                    PanelShelf.Apps => T("APLICACIONES", "APPLICATIONS"), _ => T("BIBLIOTECA", "LIBRARY")
                };
                canvas.Title(334, 204, title, 20, "#d3e6cf", wide: 1.2f, max: 440);
                if (Current is { } item)
                {
                    canvas.Text(228, 426, item.Title, 21, "#d3e6cf", max: 208);
                    var facts = Facts(item);
                    for (int line = 0; line < facts.Length; line++)
                        canvas.Text(228, 456 + 29 * line, facts[line], 20, "#8fe04a", max: 208);
                }
                Deck.Button(canvas, 'B', 241, 607, 24, "", 0, 0, scale: 0.8f);
                Deck.Button(canvas, 'A', 300, 584, 24, "", 0, 0, scale: 0.8f);
                Deck.Button(canvas, 'Y', 176, 634, 24, T("BUSCAR", "SEARCH"), 148, 662, 17, -0.03f, 0.8f);
            }
        }

        private void DrawSection(PanelCanvas canvas, Section section, int index, float y, float size)
        {
            bool on = index == _section;
            float offset = y * size;
            canvas.Tall("library-body", offset, (section.Height - 95) * size, 46);
            canvas.Piece(on ? "library-headon" : "library-headoff", y: offset);
            canvas.Piece(on ? "library-platon" : "library-platoff", y: offset + 67 * size);
            canvas.Text(484, y + 26, Capitals(section.Name), 20, on ? "#2f4a06" : "#8fe04a", max: 300);
            canvas.Text(403, y + 67 + 12, section.Short, 34, on ? "#eaf03a" : "#8fe04a", PanelAlign.Middle, max: 92);
            for (int number = 0; number < section.Items.Count; number++)
            {
                var item = section.Items[number];
                var centre = new Vector2(Discs[number % 4], y + 83 + number / 4 * 99);
                if (centre.Y is < 130 or > 700)
                    continue;
                bool chosen = on && number == _item;
                float radius = chosen ? 36 : 34;
                if (chosen)
                    canvas.Dot(centre, 40 + (Deck.Still ? 0 : 1.2f * MathF.Sin((float)Deck.Clock * 3)), "#eaf03a", 0.3f);
                canvas.Dot(centre, radius, "#043a06");
                var art = item.Entry is { } game ? Deck.Art(game, 320, ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background)
                    : Deck.Picture("app:" + item.App!.Id, () => Screen.AppIconTexture(item.App!));
                if (art is not null)
                    canvas.Disc(art, centre, item.Entry is null ? radius * 0.62f : radius);
                else
                    canvas.Text(centre.X, centre.Y + 9, Brief(item.Title), 26, "#8fe04a", PanelAlign.Middle, max: 54);
                canvas.Ring(centre, radius, chosen ? 5 : 3, chosen ? "#eaf03a" : "#7fd63a");
                var (own, place) = (index, number);
                canvas.Zone(centre.X - 42, centre.Y - 48, 84, 96, () => (_section, _item) = (own, place), Deck.Accept);
            }
        }
    }

    // ---- The options of a game ------------------------------------------------------------------------------------

    private sealed class PanelOptions(PanelDeck deck, GameEntry game, int at = 0) : PanelPage(deck)
    {
        private static readonly PanelWarp Warp = new(500, -0.00012f, 392);
        private static readonly float[] Rows = [414, 455, 496, 537, 577];
        private readonly int _videos = deck.Data.Videos.List(game.Id).Count, _albums = deck.Data.Music.GameAlbums(game.Id).Count;
        private readonly GamePlayStats _played = deck.Data.Sessions.Get(deck.ProfileId, game.Id);
        private readonly string _year = deck.Data.Metadata.GetDetails(game.Id).ReleaseYear;
        private int _at = at;

        public override PanelView View => new(Turn: 26, Cell: 0.06f, Pitch: 0.05f, Y: 300);
        public override GameEntry Game => game;
        public override string Spoken => $"{Name(_at)}, {game.Title}";
        public override (Rect2 Area, float Radius)? Selection => (new Rect2(386, Rows[_at] - 2, 214, 40), 6);
        public override void Details() => Screen.ShowMetadata(Deck.Profile!, game, Deck.Return());
        public override string? ExtraName => T("Opciones", "Options");

        public override Func<PanelDeck, PanelPage> Again()
        {
            int kept = _at;
            return deck => new PanelOptions(deck, deck.Data.Library.ListAll(deck.ProfileId).FirstOrDefault(item => item.Id == game.Id) ?? game, kept);
        }

        private string Name(int row) => row switch
        {
            0 => game.Availability == GameAvailability.NotInstalled ? T("INSTALAR", "INSTALL") : T("JUGAR", "PLAY"),
            1 => T("TRÁILER", "TRAILER"), 2 => T("MÚSICA", "MUSIC"), 3 => T("FICHA", "DETAILS"), _ => T("AJUSTES", "SETTINGS")
        };

        public override bool Move(int x, int y)
        {
            if (y == 0)
                return false;
            _at = Wrap(_at + y, 5);
            return true;
        }

        public override void Accept()
        {
            switch (_at)
            {
                case 0: Deck.Launch(game); break;
                // Without videos or music, the window where they are added.
                case 1 when _videos > 0: Deck.Watch(game); break;
                case 1: Screen.ShowGameVideos(Deck.Profile!, game, Deck.Return()); break;
                case 2 when _albums > 0: Deck.Open(new PanelMusic(Deck, PanelMusicList.Game, game.Id)); break;
                case 2: Screen.ShowGameSoundtracks(Deck.Profile!, game, Deck.Return()); break;
                case 3: Details(); break;
                default: Screen.ShowGameSettings(Deck.Context!, game, Deck.Canvas); break;
            }
        }

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("options-back");
            canvas.Piece("options-disc");
            var middle = new Vector2(520, 270);
            if (Deck.Art(game, 320, ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background) is { } label)
            {
                canvas.Disc(label, middle, 59, 0.94f, MathF.Tan(Mathf.DegToRad(8)));
                canvas.Ring(middle, 58, 2.5f, "#dfe6ea");
                canvas.Dot(middle, 18, "#c3ccd3");
                canvas.Ring(middle, 18, 1.5f, "#7d8890");
                canvas.Dot(middle, 6, "#0a1a0c");
            }
            canvas.Piece("options-viewer");
            if (Deck.Art(game, 768, ResourceKind.Background, ResourceKind.Card, ResourceKind.Screenshot, ResourceKind.FrontCover, ResourceKind.Icon) is { } view)
                canvas.Picture(view, [new(678, 328), new(814, 333), new(814, 509), new(673, 517)]);
            canvas.Piece("options-panel");
            canvas.Text(358, 392, game.Title, 26, "#b9d08a", slope: 0.01f, wide: 0.9f, max: 272);
            for (int row = 0; row < Rows.Length; row++)
            {
                bool on = row == _at;
                canvas.Piece($"options-{(on ? "on" : "off")}{row}");
                canvas.Text(Warp, 412, Rows[row] + 24, Name(row), 24, on ? "#2a4a06" : "#8fc83a", wide: 0.88f, max: 140);
                int count = row switch { 1 => _videos, 2 => _albums, _ => 0 };
                if (count > 0)
                    canvas.Text(Warp, 580, Rows[row] + 24, count.ToString(), 20, on ? "#2a4a06" : "#6fa82c", PanelAlign.Right, 0.88f);
                int own = row;
                canvas.Zone(388, Rows[row] - 2, 212, 40, () => _at = own, Deck.Accept);
            }
            canvas.Rest("options");
            canvas.Text(676, 552, _year.Length > 0 ? $"{game.Platform} · {_year}" : game.Platform, 20, "#8fc83a", wide: 0.9f, max: 260);
            canvas.Text(676, 577, _played.Launches == 0 ? T("Sin jugar", "Not played") : T($"{Screen.FormatPlayTime(_played.Observed)} jugadas", $"{Screen.FormatPlayTime(_played.Observed)} played"),
                20, "#8fc83a", wide: 0.9f, max: 260);
            Deck.Button(canvas, 'B', 295, 640, 14, Deck.BackWord, 262, 664, slope: -0.045f);
            Deck.Button(canvas, 'A', 700, 643, -14, Deck.SelectWord, 740, 668, slope: 0.045f);
        }
    }

    // ---- The search -----------------------------------------------------------------------------------------------

    private sealed class PanelSearch : PanelPage
    {
        private enum Set { Letters, Accents, Symbols }
        private const int Limit = 40;
        private static readonly string[] Letters = ["abcdefg123", "hijklmn456", "ñopqrst789", "uvwxyz"];
        private static readonly string[] Accents = ["áéíóúüñç¿¡", "àèìòùâêîôû", "äëïöæøåãõß", "ýÿœšžð"];
        private static readonly string[] Symbols = [".,:;!?()-+", "'\"/\\&%$€#@", "*=<>[]{}|~", "0_^ªº™"];
        private static readonly float[] Columns = [400, 447, 494, 541, 589, 636, 687, 734, 781, 828];
        private readonly IReadOnlyList<GameEntry> _games;
        private string _text;
        private int _at, _count;
        private bool _shift, _locked;
        private Set _set;

        public PanelSearch(PanelDeck deck, string text = "") : base(deck)
        {
            _games = PanelLibrary.Games(deck);
            _text = text;
            _at = 5;
            Count();
        }

        public static bool Matches(ProfilesScreen screen, GameEntry game, string text)
        {
            const System.Globalization.CompareOptions loose = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
            var compare = screen.PlayCulture().CompareInfo;
            return text.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => compare.IndexOf(game.Title, word, loose) >= 0 || compare.IndexOf(game.Platform, word, loose) >= 0);
        }

        private void Count() => _count = _text.Trim().Length == 0 ? _games.Count : _games.Count(game => Matches(Screen, game, _text));

        public override PanelView View => new(Turn: 5, Bright: 0.55f, Near: "000400", Middle: "000a01", Far: "011203");
        public override string Spoken => $"{_text} {Key(_at)}";
        public override string HintKey => "search";
        public override PanelCue AcceptCue => PanelCue.Key;
        public override bool HidesHints => false;
        public override Func<PanelDeck, PanelPage> Again()
        {
            string kept = _text;
            return deck => new PanelSearch(deck, kept);
        }

        /// <summary>The keys in the order of their pieces: five words, the letters by rows, delete, space and the two arrows.</summary>
        private string Key(int key)
        {
            switch (key)
            {
                case 0: return T("LISTO", "DONE");
                case 1: return T("MAYÚSCULAS", "SHIFT");
                case 2: return T("BLOQ MAYÚS", "CAPS LOCK");
                case 3: return _set == Set.Accents ? T("LETRAS", "LETTERS") : T("ACENTOS", "ACCENTS");
                case 4: return _set == Set.Symbols ? T("LETRAS", "LETTERS") : T("SÍMBOLOS", "SYMBOLS");
                case 41: return T("BORRAR", "DELETE");
                case 42: return T("ESPACIO", "SPACE");
                case 43: return "‹";
                case 44: return "›";
            }
            int row = (key - 5) / 10, column = (key - 5) % 10;
            string letter = (_set switch { Set.Accents => Accents, Set.Symbols => Symbols, _ => Letters })[row][column].ToString();
            if (letter == "ñ" && _set == Set.Letters && Screen._language == LauncherLanguage.English)
                letter = "0";
            return _shift != _locked && letter != "ß" ? letter.ToUpperInvariant() : letter;
        }

        private static Rect2 Area(int key)
        {
            if (key < 5)
                return new(156, 317 + key * 32, 234, 26);
            if (key < 41)
                return new(Columns[(key - 5) % 10], 317 + (key - 5) / 10 * 32, 40, 26);
            return key switch { 41 => new(687, 413, 182, 26), 42 => new(398, 445, 280, 26), 43 => new(687, 445, 88, 26), _ => new(780, 445, 88, 26) };
        }

        public override bool Move(int x, int y)
        {
            // The nearest key that way, among those of the same row or column first.
            var from = Area(_at);
            var centre = from.GetCenter();
            int best = -1;
            float distance = float.MaxValue;
            for (int key = 0; key < 45; key++)
            {
                if (key == _at)
                    continue;
                var area = Area(key);
                var away = area.GetCenter() - centre;
                float along = x != 0 ? away.X * x : away.Y * y;
                if (along < 8)
                    continue;
                float gap = x != 0 ? Math.Max(0, Math.Max(area.Position.Y - from.End.Y, from.Position.Y - area.End.Y)) : Math.Max(0, Math.Max(area.Position.X - from.End.X, from.Position.X - area.End.X));
                float across = x != 0 ? Math.Abs(away.Y) : Math.Abs(away.X);
                if (x != 0 && across > 10)
                    continue;
                float cost = along + gap * 4 + across * 0.2f;
                if (cost < distance)
                    (best, distance) = (key, cost);
            }
            if (best < 0)
                return false;
            _at = best;
            return true;
        }

        private void Write(string text)
        {
            if (_text.Length + text.Length > Limit)
                return;
            _text += text;
            _shift = false;
            Count();
        }

        private void Erase()
        {
            if (_text.Length > 0)
                _text = _text[..^1];
            Count();
        }

        public override void Accept()
        {
            switch (_at)
            {
                case 0: Done(); break;
                case 1: _shift = !_shift; break;
                case 2: _locked = !_locked; break;
                case 3: _set = _set == Set.Accents ? Set.Letters : Set.Accents; break;
                case 4: _set = _set == Set.Symbols ? Set.Letters : Set.Symbols; break;
                case 41 or 43: Erase(); break;
                case 42: Write(" "); break;
                case 44: Done(); break;
                default: Write(Key(_at)); break;
            }
        }

        private void Done() => Deck.Open(new PanelLibrary(Deck, PanelShelf.All, filter: _text.Trim()));

        public override bool Typed(InputEvent input)
        {
            if (input is not InputEventKey { Pressed: true } key || key.CtrlPressed && !key.AltPressed)
                return false;
            if (key.Keycode == Godot.Key.Backspace)
            {
                Erase();
                return true;
            }
            if (key.Unicode < 32 || key.Unicode == 127)
                return false;
            Write(char.ConvertFromUtf32((int)key.Unicode));
            return true;
        }

        public override void Draw(PanelCanvas canvas)
        {
            canvas.Piece("search-back");
            for (int key = 0; key < 45; key++)
                canvas.Piece($"search-{(key == _at ? "on" : "off")}{key}");
            canvas.Rest("search");
            using (canvas.Group(-358.4f, -269.5f, 1.7f))
            {
                using (canvas.Group(alpha: 0.42f))
                {
                    canvas.Title(212, 206, T("BIBLIOTECA", "LIBRARY"), 17, "#5f9a22", slope: 0.03f, wide: 1.25f);
                    canvas.Text(236, 240, T("Todos los juegos", "All games"), 19, "#1c3a06", slope: 0.03f, max: 156);
                }
                canvas.Title(540, 245, T("BUSCAR JUEGO", "FIND GAME"), 14, "#a6d83a", PanelAlign.Middle, wide: 1.3f);
                bool caret = Deck.Still || (int)(Deck.Clock * 2) % 2 == 0;
                float end = canvas.Text(314, 281, _text, 24, "#c6d8b0", max: 360);
                if (caret)
                    canvas.Line("#c6d8b0", 1.6f, new(316 + end, 263), new(316 + end, 284));
                canvas.Text(776, 280, _count == 1 ? T("1 juego", "1 game") : T($"{_count} juegos", $"{_count} games"), 18, "#8fc83a", PanelAlign.Right);
                for (int key = 0; key < 45; key++)
                {
                    var area = Area(key);
                    bool on = key == _at, held = key == 1 && _shift || key == 2 && _locked || key == 3 && _set == Set.Accents || key == 4 && _set == Set.Symbols;
                    float x = key < 5 ? 272 : key < 41 ? area.Position.X + 20 : key == 41 ? 778 : key == 42 ? 538 : key == 43 ? 730 : 824;
                    float size = key < 5 || key is 41 or 42 ? 18 : key < 41 ? 20 : 22;
                    canvas.Text(x, area.Position.Y + (key > 42 ? 19 : key is 41 or 42 ? 18 : 20), Key(key), size, on ? "#1c3a06" : held ? "#eaf03a" : "#a6cf6a", PanelAlign.Middle, max: area.Size.X - 14);
                    int own = key;
                    canvas.Zone(area.Position.X, area.Position.Y, area.Size.X, area.Size.Y, () => _at = own, Deck.Accept);
                }
                Deck.Button(canvas, 'B', 276, 567, 10, Deck.BackWord, 240, 590, 18, -0.05f, 0.72f);
                Deck.Button(canvas, 'A', 743, 566, -10, Deck.SelectWord, 780, 585, 18, 0.05f, 0.72f);
            }
        }
    }
}
