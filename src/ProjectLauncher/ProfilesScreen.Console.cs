using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The interfaces after a console that share one frame (canvases approved 2026-12-25): «Espectro», «Torres», «Cubo»,
/// «Plaza», «Nave» and «Burbujas». Every screen is a <see cref="ConsolePage"/> on a <see cref="ConsoleDeck"/>, drawn on a
/// <see cref="WiiCanvas"/>; what is of each console (its colours, letters, pieces and screens) is in its
/// <see cref="ConsoleSkin"/>, and what they all do (library, options, music, trailers and settings) is written once.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record ConsolePlace(IReadOnlyList<Func<ConsoleDeck, ConsolePage>> Pages);

    private Func<List<ControlHint>>? _consoleHints;
    private ConsoleDeck? _consoleDeck;

    private static string ConsoleSlug(LauncherInterface type) => ConsoleSounds.Slug(type);

    private string ConsoleHelp(LauncherInterface type) => type switch
    {
        LauncherInterface.Spectrum => T("El menú lleva a Juegos, Lector de CD, Vídeos y Visor de sonido; en Juegos, los hombros cambian de grupo. ", "The menu leads to Games, CD player, Videos and Sound viewer; in Games, the shoulders change the group. "),
        LauncherInterface.Towers => T("El menú lleva a Biblioteca, Música, Tráileres y la Ciudad de horas; en la biblioteca, los hombros cambian de grupo. ", "The menu leads to Library, Music, Trailers and the City of hours; in the library, the shoulders change the group. "),
        LauncherInterface.Cube => T("Cada cara del cubo es una sección: Juegos, Calendario, Música y Vídeos. En Juegos, los hombros cambian de grupo. ", "Each face of the cube is a section: Games, Calendar, Music and Videos. In Games, the shoulders change the group. "),
        LauncherInterface.Plaza => T("Cada icono es un juego y los hombros cambian de página. Abajo están la música, los vídeos, el inicio rápido y la plaza. ", "Each icon is a game and the shoulders change the page. Below are the music, the videos, the quick start and the square. "),
        LauncherInterface.Ship => T("Los botones del panel llevan a cada sección; en Viaje, cada juego es un planeta: izquierda y derecha viajan. ", "The buttons of the dashboard lead to each section; in Journey, each game is a planet: left and right travel. "),
        _ => T("Cada burbuja es un juego y los hombros cambian de página. Al abrirla, su ventana se cierra tirando de la esquina. ", "Each bubble is a game and the shoulders change the page. Once open, its window closes by pulling the corner. ")
    };

    private void ShowConsole(LauncherProfile active, LauncherInterface type, ConsolePlace? place = null)
    {
        active = FreshProfile(active);
        bool tutorial = _tutorialRequest == type || !_store.HasCompletedTutorial(active.Id, type);
        // The start of the console is heard on arriving, not on coming back from a window.
        bool arriving = place is null && _lastInterfaceType != type;
        PrepareTutorial(active, type);
        var browser = BeginInterface(active, "ConsoleBrowser", type);
        // The tutorial points at a game: it starts in the library.
        Control surface = BuildConsole(browser, type, active, active.Settings.Display, preview: false, tutorial ? ConsoleGamesAt(type, 0) : place);
        if (_windowLayer.Count == 0)
            surface.GrabFocus();
        else
            _windowLayer.Retarget(surface);
        if (arriving && _consoleDeck!.Look.Boot)
            _consoleDeck.Sounds?.Boot();
        ScheduleInterfaceTutorial(active, type, browser, surface, $"{type}Tutorial", InterfaceTutorialText(type));
    }

    private static ConsolePlace ConsoleGamesAt(LauncherInterface type, long game) => type is LauncherInterface.Plaza or LauncherInterface.Bubbles
        ? new([deck => deck.Skin.Games(game)]) : new([deck => deck.Skin.Main(), deck => deck.Skin.Games(game)]);

    private Control BuildConsole(VBoxContainer browser, LauncherInterface type, LauncherProfile? profile, DisplayPreferences display, bool preview, ConsolePlace? place = null)
    {
        var root = new Control { Name = "ConsoleRoot", SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        browser.AddChild(root);
        var deck = new ConsoleDeck(this, type, profile, display, preview, root, place);
        if (!preview && profile is not null)
        {
            _consoleDeck = deck;
            _consoleHints = deck.Hints;
            _inspect = deck.Inspect;
            RegisterInterface(deck.Context!);
            _back = deck.Back;
        }
        return deck.Canvas;
    }

    // ---- What is of each console ------------------------------------------------------------------------------------

    /// <summary>The role of a button in the look of a console.</summary>
    private enum Plate { Usual, Main, Second, Back, Red, Green, Blue, Gold }

    private abstract class ConsoleSkin(ConsoleDeck deck)
    {
        protected ConsoleDeck Deck { get; } = deck;
        protected ConsolePreferences Look => Deck.Look;
        public bool Contrast => Deck.Contrast;
        protected string T(string spanish, string english) => Deck.T(spanish, english);
        /// <summary>The colours the profile can choose: how far they turn from the console's own, and how full they are.</summary>
        protected abstract (string Name, float Turn, float Full)[] Shades { get; }
        public string[] Tones => [.. Shades.Select(shade => shade.Name)];
        public abstract string[] Scenes { get; }
        public int Scene => Look.Scene % Scenes.Length;
        public virtual string SceneName => T("Fondo", "Background");
        public virtual (string Name, string[] Values)? Detail => null;
        public int Extra => Detail is { } own ? Look.Detail % own.Values.Length : 0;
        public abstract (Font Plain, Font Strong) Letters { get; }
        public abstract Color Ink { get; }
        public abstract Color Soft { get; }
        public abstract Color Focus { get; }
        /// <summary>What is written straight on the background, as the hints at the foot.</summary>
        public virtual Color Over => Ink;
        public virtual Color OverSoft => Soft;
        public abstract GridPalette Palette { get; }

        public abstract ConsolePage Main();
        public abstract ConsolePage Games(long game = 0, string shelf = "");
        public abstract MusicRoom Room(MusicSpot spot);
        public ConsoleMusic Music(MusicSpot? spot = null) => new(Deck, spot ?? new());
        public abstract ConsoleFilms Films(long video = 0, bool play = false);

        private int _tone = -1;
        private readonly Dictionary<string, Color> _colours = [];

        /// <summary>A colour of the canvas in the shade chosen; black in high contrast, as every surface.</summary>
        public Color C(string hex, float alpha = 1)
        {
            if (Contrast)
                return Colors.Black with { A = alpha };
            return Turned(hex) with { A = alpha };
        }

        /// <summary>The same for letters and lines: white in high contrast.</summary>
        public Color I(string hex, float alpha = 1) => Contrast ? Colors.White : Turned(hex) with { A = alpha };

        private Color Turned(string hex)
        {
            if (_tone != Look.Tone)
            {
                _tone = Look.Tone;
                _colours.Clear();
            }
            if (_colours.TryGetValue(hex, out var known))
                return known;
            var (_, turn, full) = Shades[Look.Tone % Shades.Length];
            var colour = new Color(hex);
            if (turn != 0 || full != 1)
                colour = Color.FromHsv(Mathf.PosMod(colour.H + turn / 360, 1), Math.Min(1, colour.S * full), colour.V);
            return _colours[hex] = colour;
        }

        /// <summary>The stops of a vertical gradient, «colour@place» as in the canvas, in the shade chosen.</summary>
        public string[] S(params string[] stops) => Contrast ? ["000000", "000000"] : [.. stops.Select(stop =>
        {
            var parts = stop.Split('@');
            string alpha = parts[0].Length == 8 ? parts[0][6..] : "";
            return Turned(parts[0][..6]).ToHtml(false) + alpha + (parts.Length > 1 ? "@" + parts[1] : "");
        })];

        /// <summary>The background, over the whole window.</summary>
        public void Back(WiiCanvas canvas)
        {
            if (Contrast)
                canvas.Fill(canvas.Full, 0, Colors.Black);
            else
                DrawBack(canvas);
        }
        protected abstract void DrawBack(WiiCanvas canvas);

        public void Panel(WiiCanvas canvas, Rect2 area)
        {
            if (Contrast)
            {
                canvas.Fill(area, 8, Colors.Black);
                canvas.Edge(area, 8, 3, Colors.White);
            }
            else
                DrawPanel(canvas, area);
        }
        protected abstract void DrawPanel(WiiCanvas canvas, Rect2 area);

        /// <summary>Draws a button around its middle and says the colour of its letters.</summary>
        public Color Button(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role)
        {
            if (!Contrast)
                return DrawButton(canvas, own, warm, on, role);
            canvas.Fill(own, 8, on ? new Color("404000") : Colors.Black);
            canvas.Edge(own, 8, 2, Colors.White);
            if (warm > 0.02f)
                canvas.Edge(own.Grow(4), 10, 6, Colors.Yellow with { A = warm });
            return Colors.White;
        }
        protected abstract Color DrawButton(WiiCanvas canvas, Rect2 own, float warm, bool on, Plate role);

        public virtual void Head(WiiCanvas canvas, string title) => canvas.Text(720, 72, title, 44, Over, WiiAlign.Middle, bold: true, max: 900);

        /// <summary>The chosen or playing row of a list; says the colour of its letters.</summary>
        public virtual Color Row(WiiCanvas canvas, Rect2 area, float warm, bool on)
        {
            if (on)
                canvas.Fill(area, 8, Contrast ? new Color("404000") : new Color(Focus, 0.28f));
            if (warm > 0.02f)
                canvas.Edge(area.Grow(-2), 8, 4, Focus with { A = warm });
            return Ink;
        }

        /// <summary>The bar of a song or a video: its bed and what is played.</summary>
        public virtual (Color Bed, string[] Fill, float Radius) Bar => (I("ffffff", 0.25f), [Focus.ToHtml(false), Focus.ToHtml(false)], 6);

        protected static GridPalette Dark(string back, string card, string hover, string line, string ink, string soft, string accent, string onAccent) => new(new Color(back) { A = 0.97f }, new Color(back) { A = 0.97f },
            new(line), new(card), new(hover), new(hover), new(line), new(line), new(back), new(card), new(card), new(ink), new(soft), new(accent), new(onAccent), new(accent), new("ff7a6e"));
        protected static GridPalette Pale(string back, string card, string hover, string line, string ink, string soft, string accent) => new(new Color(back) { A = 0.97f }, new Color(back) { A = 0.97f },
            new("ffffff"), new(card), new(hover), new(hover), new(line), new(line), new(back), new("ffffff"), new(ink), new(ink), new(soft), new(accent), Colors.White, new(accent), new("c0362a"));
    }

    private static ImageTexture? _softLight;

    /// <summary>A round light that fades towards its edge.</summary>
    private static void Light(WiiCanvas canvas, float x, float y, float width, float height, Color colour)
    {
        if (_softLight is null)
        {
            const int side = 128;
            var data = new byte[side * side * 2];
            for (int row = 0; row < side; row++)
                for (int column = 0; column < side; column++)
                {
                    float far = new Vector2((column + 0.5f) / side * 2 - 1, (row + 0.5f) / side * 2 - 1).Length(), near = Math.Clamp(1 - far, 0, 1);
                    int at = (row * side + column) * 2;
                    (data[at], data[at + 1]) = (255, (byte)(255 * near * near * (3 - 2 * near)));
                }
            _softLight = ImageTexture.CreateFromImage(Image.CreateFromData(side, side, false, Image.Format.La8, data));
        }
        canvas.Region(_softLight, new Rect2(x - width, y - height, width * 2, height * 2), new Rect2(0, 0, 128, 128), colour);
    }

    /// <summary>A glass cube seen turned, its faces from the farthest to the nearest.</summary>
    private static void Solid(WiiCanvas canvas, float x, float y, float size, float turnX, float turnY, Color light, Color deep, Color edge, float width = 2)
    {
        Span<int> sides = [0, 1, 3, 2, 4, 5, 7, 6, 0, 1, 5, 4, 2, 3, 7, 6, 0, 2, 6, 4, 1, 3, 7, 5];
        var points = new Vector2[8];
        var depth = new float[8];
        for (int corner = 0; corner < 8; corner++)
        {
            var at = new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2 & 1) * 2 - 1).Rotated(Vector3.Up, turnY).Rotated(Vector3.Right, turnX) * size / 2;
            float near = size * 4.4f / (size * 4.4f - at.Z);
            (points[corner], depth[corner]) = (new Vector2(x + at.X * near, y + at.Y * near), at.Z);
        }
        var faces = new (float Depth, Vector2[] Points)[6];
        for (int face = 0; face < 6; face++)
        {
            var own = new Vector2[4];
            float far = 0;
            for (int corner = 0; corner < 4; corner++)
                (own[corner], far) = (points[sides[face * 4 + corner]], far + depth[sides[face * 4 + corner]]);
            faces[face] = (far, own);
        }
        Array.Sort(faces, (one, other) => one.Depth.CompareTo(other.Depth));
        foreach (var (far, own) in faces)
        {
            float area = Math.Abs((own[1] - own[0]).Cross(own[3] - own[0]));
            if (area > 4)
                canvas.Mesh(own, [light, deep, light.Lerp(deep, 0.35f), deep]);
            canvas.Line([.. own, own[0]], width, edge with { A = edge.A * (far > 0 ? 1 : 0.45f) });
        }
    }

    private static readonly Dictionary<bool, ImageTexture> Rounds = [];

    /// <summary>The light over something round: a planet with its night, or a bubble with its shine and rim.</summary>
    private static void Rounded(WiiCanvas canvas, float x, float y, float radius, bool bubble)
    {
        const int side = 256;
        if (!Rounds.TryGetValue(bubble, out var made))
        {
            var data = new byte[side * side * 4];
            for (int row = 0; row < side; row++)
                for (int column = 0; column < side; column++)
                {
                    var at = new Vector2((column + 0.5f) / side * 2 - 1, (row + 0.5f) / side * 2 - 1);
                    float far = at.Length(), inside = Math.Clamp((1 - far) * side / 2 + 0.5f, 0, 1);
                    float white, black;
                    if (bubble)
                    {
                        float shine = Math.Clamp(1 - new Vector2(at.X / 0.78f, (at.Y + 0.72f) / 0.5f).Length(), 0, 1), rim = Math.Clamp((far - 0.8f) / 0.2f, 0, 1);
                        (white, black) = (Math.Max(MathF.Min(1, shine * 1.5f) * 0.8f, rim * rim * 0.5f), Math.Clamp(at.Y - 0.35f, 0, 1) * 0.55f * (1 - rim));
                    }
                    else
                    {
                        float light = new Vector2(at.X + 0.32f, at.Y + 0.36f).Length();
                        (white, black) = (Math.Clamp(1 - light / 0.6f, 0, 1) * 0.5f, Math.Clamp((light - 0.62f) / 0.72f, 0, 1) * 0.94f);
                    }
                    float all = white + black * (1 - white);
                    int place = (row * side + column) * 4;
                    byte tone = (byte)(all <= 0 ? 255 : 255 * white / all);
                    (data[place], data[place + 1], data[place + 2], data[place + 3]) = (tone, tone, (byte)Math.Min(255, tone + 14), (byte)(255 * all * inside));
                }
            var image = Image.CreateFromData(side, side, false, Image.Format.Rgba8, data);
            image.GenerateMipmaps();
            Rounds[bubble] = made = ImageTexture.CreateFromImage(image);
        }
        canvas.Region(made, new Rect2(x - radius, y - radius, radius * 2, radius * 2), new Rect2(0, 0, side, side), Colors.White);
    }

    private static readonly Dictionary<string, Font> ConsoleFonts = [];

    private static Font ConsoleFont(string file, int weight = 0, int width = 0, float bold = 0)
    {
        string key = $"{file}{weight}{width}{bold}";
        if (ConsoleFonts.TryGetValue(key, out var made))
            return made;
        if (!ConsoleFonts.TryGetValue(file, out var raw))
        {
            var loaded = XmbKit.LoadFont($"Fonts.{file}.ttf");
            // What the letter does not have (other alphabets, signs) comes from the usual one.
            loaded.Fallbacks = [XmbKit.Medium];
            ConsoleFonts[file] = raw = loaded;
        }
        var face = new FontVariation { BaseFont = raw, VariationEmbolden = bold };
        var places = new Godot.Collections.Dictionary();
        var server = TextServerManager.GetPrimaryInterface();
        if (weight > 0)
            places[server.NameToTag("wght")] = weight;
        if (width > 0)
            places[server.NameToTag("wdth")] = width;
        if (places.Count > 0)
            face.VariationOpentype = places;
        return ConsoleFonts[key] = face;
    }

    private static readonly Dictionary<string, Texture2D> ConsoleDrawings = [];

    /// <summary>The drawings of the consoles, made large once.</summary>
    private static Texture2D? ConsoleDrawing(string name)
    {
        if (ConsoleDrawings.Count == 0)
        {
            using var stream = typeof(ProfilesScreen).Assembly.GetManifestResourceStream("Branding.consoles.svgs");
            if (stream is null)
                return null;
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                if (line.Split('\t') is not [var key, var size, var drawing])
                    continue;
                var image = new Image();
                if (image.LoadSvgFromString(drawing, float.Parse(size, System.Globalization.CultureInfo.InvariantCulture)) != Error.Ok)
                    continue;
                image.GenerateMipmaps();
                ConsoleDrawings[key] = ImageTexture.CreateFromImage(image);
            }
        }
        return ConsoleDrawings.GetValueOrDefault(name);
    }

    private static ConsoleSkin ConsoleSkinOf(LauncherInterface type, ConsoleDeck deck) => type switch
    {
        LauncherInterface.Spectrum => new SpectrumSkin(deck), LauncherInterface.Towers => new TowersSkin(deck), LauncherInterface.Cube => new CubeSkin(deck), LauncherInterface.Plaza => new PlazaSkin(deck),
        LauncherInterface.Ship => new ShipSkin(deck), _ => new BubblesSkin(deck)

    };

    // ---- The frame --------------------------------------------------------------------------------------------------

    private sealed class ConsoleDeck : IMusicHost
    {
        private readonly List<ConsolePage> _pages = [];
        private readonly Dictionary<string, Texture2D?> _pictures = [];
        private readonly HashSet<string> _asked = [];
        private readonly Dictionary<long, TimeSpan> _played = [];
        private readonly Label? _status;
        private readonly ColorRect _dark;
        private double _fade = 1, _statusFor, _idle;
        private string _statusShown = "", _hinted = "";

        public ProfilesScreen Screen { get; }
        public LauncherInterface Type { get; }
        public LauncherProfile? Profile { get; }
        public bool Preview { get; }
        public bool Contrast { get; }
        /// <summary>Nothing moves: the profile reduces motion or the look has it off.</summary>
        public bool Still => _still || !Look.Motion;
        private readonly bool _still;
        public WiiCanvas Canvas { get; }
        public ConsoleSounds? Sounds { get; }
        public ConsolePreferences Look { get; private set; }
        public ConsolePreferences Kept { get; private set; }
        public ConsoleSkin Skin { get; }
        public InterfaceContext? Context { get; }
        public double Clock { get; private set; }
        public ConsolePage Page => _pages[^1];
        public string PageName => Page.GetType().Name;
        public int Depth => _pages.Count;
        public long ProfileId => Profile?.Id ?? 0;
        public LauncherDatabase Data => Screen._database;
        public IReadOnlyList<GameEntry> Games { get; }
        public Dictionary<long, long> Launched { get; }
        public bool Settled => _fade >= 1;
        public Color HintInk => Page.Hints ?? (Page.Black || Page.Dark ? Colors.White : Skin.Over);

        public ConsoleDeck(ProfilesScreen screen, LauncherInterface type, LauncherProfile? profile, DisplayPreferences display, bool preview, Control root, ConsolePlace? place)
        {
            (Screen, Type, Profile, Preview, _still, Contrast) = (screen, type, profile, preview, display.ReduceMotion, display.HighContrast);
            Look = Kept = profile is null || preview ? ConsolePreferences.Default : Data.Consoles.GetPreferences(profile.Id, type);
            Skin = ConsoleSkinOf(type, this);
            Canvas = new WiiCanvas
            {
                Name = "ConsoleNavigation", AccessibilityName = Screen.InterfaceName(type), TextSize = Math.Min(1.2f, display.TextPercent / 100f), Ink = new WiiInk(WiiColour.Blue, false, Contrast),
                TextureFilter = TextureFilterEnum.LinearWithMipmaps, FullShadows = true
            };
            (Canvas.Plain, Canvas.Strong) = Contrast ? (null, null) : Skin.Letters;
            root.AddChild(Canvas);
            Canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _dark = new ColorRect { Name = "ConsoleLaunchFade", Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(_dark);
            _dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            if (!preview)
            {
                Sounds = new ConsoleSounds(type) { Name = "ConsoleSounds", Quiet = () => Screen._music.Playing || Screen._video.Active || Screen._gameRunning || Screen._awaitingReturn };
                root.AddChild(Sounds);
                _status = Screen.AddLaunchStatus(root);
                _status.Modulate = Colors.Transparent;
                _status.MouseFilter = MouseFilterEnum.Ignore;
            }
            ApplyLook(Look);
            Games = profile is null ? [] : Data.Library.ListAll(profile.Id);
            if (preview && Games.Count == 0)
                Games = [.. new[] { T("Órbita lejana", "Distant orbit"), T("Carrera nocturna", "Night race"), T("Isla cometa", "Comet island"), T("Ciudad en obras", "City at work"), T("Faro del norte", "Northern lighthouse") }
                    .Select((title, index) => new GameEntry(-1 - index, GameSource.Rom, "", title, "PRISM", ""))];
            Launched = profile is null ? [] : Data.Collections.LastLaunches(profile.Id);
            if (profile is not null)
                foreach (var item in Data.Sessions.MostPlayed(profile.Id, 1000))
                    _played[item.GameId] = item.Observed;
            foreach (var page in place?.Pages ?? [deck => deck.Skin.Main()])
                _pages.Add(page(this));
            Page.Entered();

            if (!preview && profile is not null)
            {
                InterfaceContext context = null!;
                context = new InterfaceContext(profile, type, Canvas, () => Page.Game, () => Page.Game is not null, () => Page.Details(), Return)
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
                    SelectionRect = () => Page.Selection is { } spot ? (Canvas.OnScreen(spot), 12 * Canvas.Pixels) : null,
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
            Canvas.Pressed = cue => Sounds?.Play(cue);
            var tree = Screen.GetTree();
            tree.ProcessFrame += Frame;
            Canvas.TreeExiting += () =>
            {
                tree.ProcessFrame -= Frame;
                Page.Left();
                if (Screen._consoleDeck == this)
                    Screen._consoleDeck = null;
            };
        }

        public string T(string spanish, string english) => Screen.T(spanish, english);
        public TimeSpan Played(GameEntry game) => _played.GetValueOrDefault(game.Id);
        public string Hours(GameEntry game) => Played(game) is { Ticks: > 0 } time ? Screen.FormatPlayTime(time) : Launched.ContainsKey(game.Id) ? T("Jugado", "Played") : T("Sin jugar", "Not played");
        public string Last(GameEntry game) => !Launched.TryGetValue(game.Id, out long when) ? T("Nunca", "Never")
            : (DateTime.Today - DateTimeOffset.FromUnixTimeSeconds(when).LocalDateTime.Date).Days switch { <= 0 => T("Hoy", "Today"), 1 => T("Ayer", "Yesterday"), < 30 and var days => T($"Hace {days} días", $"{days} days ago"), _ => DateTimeOffset.FromUnixTimeSeconds(when).LocalDateTime.ToString(T("dd'/'MM'/'yyyy", "MM'/'dd'/'yyyy"), System.Globalization.CultureInfo.InvariantCulture) };
        public GameEntry? LastPlayed => Games.Where(game => Launched.ContainsKey(game.Id)).MaxBy(game => Launched[game.Id]) ?? Games.FirstOrDefault();
        public string Hour => DateTime.Now.ToString(Look.Clock24 ? "HH:mm" : "h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        public string Day => DateTime.Now.ToString(T("dd'/'MM", "MM'/'dd"), System.Globalization.CultureInfo.InvariantCulture);

        private long _aboutOf;
        private string _about = "";

        /// <summary>Who made the game, for what and when.</summary>
        public string About(GameEntry game)
        {
            if (_aboutOf != game.Id)
            {
                var details = Profile is null || game.Id <= 0 ? null : Data.Metadata.GetDetails(game.Id);
                (_aboutOf, _about) = (game.Id, string.Join(" · ", new[] { details?.Developer ?? "", game.Platform, details?.ReleaseYear ?? "" }.Where(text => text.Length > 0)));
            }
            return _about;
        }

        // ---- The pages ----

        public Action Return()
        {
            var place = new ConsolePlace([.. _pages.Select(page => page.Again())]);
            var (profile, type) = (Profile!, Type);
            return () => Screen.ShowConsole(profile, type, place);
        }

        public void Open(ConsolePage page)
        {
            if (Preview)
                return;
            page.Origin ??= Canvas.Selected;
            Page.Left();
            _pages.Add(page);
            Arrive("");
        }

        private void Arrive(string at)
        {
            _fade = Still ? 1 : 0;
            Canvas.Choose(at);
            Page.Entered();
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
            Arrive(from.Origin ?? "");
        }

        public void Back()
        {
            if (!Page.Back())
            {
                if (_pages.Count == 1)
                    return;
                Close();
            }
            Sounds?.Play(WiiCue.Back);
        }

        private void OpenLook()
        {
            if (Page is ConsoleSettings)
                return;
            Canvas.GrabFocus();
            Open(new ConsoleSettings(this));
        }

        public void SaveLook(ConsolePreferences look)
        {
            Kept = look;
            if (Profile is not null && !Preview)
                Data.Consoles.SavePreferences(ProfileId, Type, look);
            ApplyLook(look);
        }

        public void ApplyLook(ConsolePreferences look)
        {
            Look = look;
            if (Preview)
                return;
            GridKit.Palette = Skin.Palette;
            if (Sounds is not null)
                (Sounds.Enabled, Sounds.Music) = (look.Sounds, look.Ambient);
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
                Open(Skin.Films(chosen.Id, play: true));
            else if (Profile is not null)
                Screen.ShowGameVideos(Profile, game, Return());
        }

        public void Listen(GameEntry game)
        {
            if (Data.Music.GameAlbums(game.Id) is { Count: > 0 } albums)
                Open(Skin.Music(MusicSpot.Of(albums[0])));
            else if (Profile is not null)
                Screen.ShowGameSoundtracks(Profile, game, Return());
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
            var allowed = kinds.Where(kind => Profile is null || Profile.Settings.Resources.Allows(Type, kind)).ToArray();
            Screen.RequestGameArt(null, game.Id, allowed, limit, (found, _) => _pictures[key] = found);
            return _pictures.GetValueOrDefault(key);
        }

        public Texture2D? Tile(GameEntry game) => Art(game, 256, ResourceKind.Icon, ResourceKind.FrontCover);
        public Texture2D? Large(GameEntry game) => Art(game, 768, ResourceKind.Icon, ResourceKind.FrontCover) ?? Tile(game);
        public Texture2D? Wide(GameEntry game) => Art(game, 1280, ResourceKind.Background, ResourceKind.FrontCover) ?? Tile(game);
        public Texture2D? Picture(string key, Func<Texture2D?> load) => _pictures.TryGetValue(key, out var texture) ? texture : _pictures[key] = load();
        public static Color Blank(string title) => Color.FromHsv(Math.Abs(title.Aggregate(17, (sum, letter) => unchecked(sum * 31 + letter)) % 360) / 360f, 0.42f, 0.6f);

        // ---- Drawing and input ----

        private void Draw(WiiCanvas canvas)
        {
            Page.Backdrop(canvas);
            float eased = 1 - (1 - (float)_fade) * (1 - (float)_fade);
            using (canvas.Group(720 * 0.03f * (1 - eased), 405 * 0.03f * (1 - eased), 0.97f + 0.03f * eased, alpha: eased))
                Page.Draw(canvas);
            if (_statusShown.Length == 0)
                return;
            float width = Math.Min(1080, canvas.Wide(_statusShown, 28) + 100);
            var place = new Rect2(720 - width / 2, 20, width, 70);
            canvas.Shadow(place, 14, 14, 0.35f);
            canvas.Fill(place, 14, Contrast ? Colors.Black : Colors.White);
            canvas.Edge(place.Grow(-2), 13, 4, Contrast ? Colors.Yellow : new Color("26324a"));
            canvas.Text(720, 55, _statusShown, 28, Contrast ? Colors.White : new Color("1c2436"), WiiAlign.Middle, max: width - 60);
        }

        private void Frame()
        {
            double delta = Screen.GetProcessDeltaTime();
            if (!Canvas.IsVisibleInTree())
                return;
            Clock += delta;
            Page.Tick(delta);
            _fade = Math.Min(1, _fade + delta / 0.24);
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
            if (!Still || !Settled || _idle > 0.2)
            {
                _idle = 0;
                Canvas.QueueRedraw();
            }
        }

        public void Redraw() => _idle = 1;
        public void Sound(WiiCue cue) => Sounds?.Play(cue);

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
            // The stick of the Grid's jump opens what makes the console different.
            if (GridJumpPressed(input))
            {
                if (Page.Special() is { } page)
                {
                    Sounds?.Play(WiiCue.Open);
                    Open(page);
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
                Canvas.Press();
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
            if (Page.SpecialName is { } special)
                hints.Add(new(Screen.GridJumpKey(), special, () =>
                {
                    if (Page.Special() is { } page)
                        Open(page);
                }));
            if (Page is not IMusicPage)
            {
                if (Screen._music.Active)
                    hints.Add(new(Screen.HintKey(ShortcutAction.Music), T("Música", "Music"), () => Screen.OpenMusicControls(Profile!)));
                hints.Add(new(Screen.HintKey(ShortcutAction.Search), T("Buscar", "Search"), () => Screen.OpenSearch(Context!)));
            }
            hints.Add(new(Screen._lastInput == InputKind.Controller ? "≡" : Screen.HintKey(ShortcutAction.Universal), T("Menú", "Menu"), () => Screen.ShowUniversalMenu(Profile!, Canvas)));
            return hints;
        }
    }

    /// <summary>A list or a grid of places that scrolls or turns by pages, chosen by keys like «g12».</summary>
    private sealed class ConsoleList(string prefix, int columns, int rows, bool paged = false, bool across = false)
    {
        public string Prefix => prefix;
        public int Columns => columns;
        public int Rows => rows;
        public int Room => columns * rows;
        public int Count { get; set; }
        public int At { get; private set; }
        /// <summary>The first line in sight; in a strip, the first place.</summary>
        public int First { get; private set; }
        public float Shown { get; private set; }
        public string Key => prefix + At;
        public int Lines => across ? Count : (Count + columns - 1) / columns;
        private int Seen => across ? columns : rows;
        public int Page => Room == 0 ? 0 : At / Room;
        public int Pages => Math.Max(1, (Count + Room - 1) / Room);
        public int From => across ? First : First * columns;
        public int Until => Math.Min(Count, From + Room);

        public int? Of(string key) => key.Length > prefix.Length && key.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(key[prefix.Length..], out int at) ? at : null;

        public void Take(int at)
        {
            At = Math.Clamp(at, 0, Math.Max(0, Count - 1));
            int line = across ? At : At / columns;
            First = paged ? line / rows * rows : Math.Clamp(Math.Clamp(First, line - Seen + 1, line), 0, Math.Max(0, Lines - Seen));
        }

        public void Jump(int at)
        {
            First = 0;
            Take(at);
            Shown = First;
        }

        public void Sync(WiiCanvas canvas)
        {
            if (!canvas.Asleep && Of(canvas.Selected) is { } at && at < Count)
                Take(at);
            else
                Take(At);
        }

        public void Tick(double delta, bool still) => Shown = still || Math.Abs(Shown - First) < 0.004f ? First : Mathf.Lerp(Shown, First, 1 - MathF.Exp(-(float)delta * 13));

        public bool Step(int x, int y)
        {
            int to = At;
            if (across)
                to += x;
            else if (x != 0)
            {
                int column = At % columns + x;
                if (column >= 0 && column < columns)
                    to += x;
                else if (!paged || Page + x < 0 || Page + x >= Pages)
                    return false;
                else
                    to = Math.Min(Count - 1, At + x * (Room - columns + 1));
            }
            else
            {
                to += y * columns;
                if (paged && to >= 0 && to / Room != Page)
                    return false;
                // The last line may be short.
                if (to >= Count && At / columns < Lines - 1)
                    to = Count - 1;
            }
            if (to < 0 || to >= Count || to == At)
                return false;
            Take(to);
            return true;
        }

        public bool TurnPage(int step)
        {
            if (Pages < 2)
                return false;
            Take(Wrap(Page + step, Pages) * Room);
            return true;
        }
    }

    /// <summary>One window of an interface after a console.</summary>
    private abstract class ConsolePage(ConsoleDeck deck)
    {
        private bool _opened;
        protected ConsoleDeck Deck { get; } = deck;
        protected ConsoleSkin Skin => Deck.Skin;
        protected ProfilesScreen Screen => Deck.Screen;
        protected WiiCanvas Canvas => Deck.Canvas;
        protected float Clock => Deck.Still ? 0 : (float)Deck.Clock;
        protected string T(string spanish, string english) => Deck.T(spanish, english);
        internal List<ConsoleList> Lists { get; } = [];

        public string? Origin { get; set; }
        public abstract void Draw(WiiCanvas canvas);
        protected abstract Func<ConsoleDeck, ConsolePage> Remake();
        public Func<ConsoleDeck, ConsolePage> Again()
        {
            var (make, origin, kept) = (Remake(), Origin, Canvas.Selected);
            return deck =>
            {
                var page = make(deck);
                (page.Origin, page._kept) = (origin, kept);
                return page;
            };
        }
        private string? _kept;

        public virtual void Backdrop(WiiCanvas canvas) => Skin.Back(canvas);
        /// <summary>Where the page starts.</summary>
        protected virtual string Start => Lists.Count > 0 && Lists[0].Count > 0 ? Lists[0].Key : "";
        public virtual void Entered()
        {
            if (!_opened && _kept is { Length: > 0 })
                Canvas.Choose(_kept);
            else if (!_opened || Canvas.Selected.Length == 0)
                Canvas.Choose(Start);
            _opened = true;
        }
        public virtual void Left() { }
        public virtual void Tick(double delta)
        {
            foreach (var list in Lists)
                list.Tick(delta, Deck.Still);
        }

        public virtual bool Move(int x, int y)
        {
            if (Canvas.Lit)
                foreach (var list in Lists)
                    if (list.Of(Canvas.Selected) is { } at)
                    {
                        list.Take(at);
                        if (!list.Step(x, y))
                            break;
                        Canvas.Choose(list.Key);
                        return true;
                    }
            if (!Canvas.Go(x, y))
                return false;
            // Coming back to a list is coming back to its chosen place.
            foreach (var list in Lists)
                if (Returns(list) && list.Of(Canvas.Selected) is not null && Canvas.Keys.Contains(list.Key))
                    Canvas.Choose(list.Key);
            return true;
        }
        protected virtual bool Returns(ConsoleList list) => false;

        public virtual bool Back() => false;
        public virtual bool Turn(int step) => false;
        public virtual void Scroll(int step)
        {
            foreach (var list in Lists)
                if (list.Of(Canvas.Selected) is not null)
                {
                    Move(list.Lines == list.Count && list.Rows == 1 ? step : 0, list.Rows == 1 ? 0 : step);
                    return;
                }
        }
        /// <summary>Any input reaches a sleeping page first; true when it only wakes it.</summary>
        public virtual bool Woken() => false;
        public virtual GameEntry? Game => null;
        public virtual Rect2? Selection => null;
        public virtual void Details()
        {
            if (Game is { } game)
                Screen.ShowMetadata(Deck.Profile!, game, Deck.Return());
        }
        /// <summary>The options button.</summary>
        public virtual bool Extra()
        {
            if (Game is not { } game)
                return false;
            Deck.Sounds?.Play(WiiCue.Open);
            Deck.Open(ConsoleSheet.Of(Deck, game));
            return true;
        }
        public virtual string? ExtraName => Game is null ? null : T("Opciones", "Options");
        public virtual ConsolePage? Special() => null;
        public virtual string? SpecialName => null;
        public virtual bool HidesHints => false;
        /// <summary>The background of this page is black, or dark, whatever the console's.</summary>
        /// <summary>The colour of the control hints, when the page needs its own.</summary>
        public virtual Color? Hints => null;
        public virtual bool Black => false;
        public virtual bool Dark => false;
        public virtual string HintKey => "";
        public virtual string Spoken => Canvas.SelectedLabel;

        protected bool Go(string to)
        {
            if (!Canvas.Keys.Contains(to))
                return false;
            Canvas.Choose(to);
            return true;
        }

        // ---- The pieces every page uses ----

        /// <summary>A button with the look of the console: a word, or the name of a drawing after «=».</summary>
        protected float Press(WiiCanvas canvas, string key, Rect2 area, string face, string label, Action press, Plate role = Plate.Usual, bool on = false, WiiCue cue = WiiCue.Select, float size = 0)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area, label + (on ? T(", activado", ", on") : ""), press, cue));
            using var _ = canvas.Group(area.GetCenter().X, area.GetCenter().Y, 1 + 0.05f * warm);
            var own = new Rect2(-area.Size / 2, area.Size);
            var ink = Skin.Button(canvas, own, warm, on, role);
            if (face.StartsWith('='))
                Glyph(canvas, face[1..], size > 0 ? size : Math.Min(area.Size.X, area.Size.Y) * 0.5f, ink);
            else
                canvas.Text(0, 0, face, size > 0 ? size : Math.Clamp(area.Size.Y * 0.42f, 22, 32), ink, WiiAlign.Middle, bold: true, max: area.Size.X - Math.Min(26, area.Size.X * 0.12f));
            return warm;
        }

        /// <summary>Words alone that can be chosen, lit when they are.</summary>
        protected float Word(WiiCanvas canvas, string key, float x, float y, string text, float size, Color idle, Color lit, Action press, WiiAlign align = WiiAlign.Left, float max = 0, WiiCue cue = WiiCue.Select, string? label = null, bool bold = false)
        {
            float wide = canvas.Wide(text, size, bold);
            wide = max > 0 ? Math.Min(max, wide) : wide;
            var area = new Rect2(x - (align == WiiAlign.Left ? 0 : align == WiiAlign.Right ? wide : wide / 2), y - size * 0.7f, wide, size * 1.4f);
            float warm = canvas.Warm(key, canvas.Target(key, area.Grow(6), label ?? text, press, cue));
            if (warm > 0.02f && !Skin.Contrast)
                Light(canvas, area.GetCenter().X, y, wide * 0.62f + 40, size * 1.5f, lit with { A = 0.35f * warm });
            else if (warm > 0.02f)
                canvas.Edge(area.Grow(8), 6, 5, Colors.Yellow with { A = warm });
            canvas.Text(x, y, text, size, idle.Lerp(lit, warm), align, bold, max);
            return warm;
        }

        protected void BackPlate(WiiCanvas canvas, Rect2 area, string? text = null) => Press(canvas, "back", area, text ?? T("Volver", "Back"), T("Volver", "Back"), () =>
        {
            if (!Back())
                Deck.Close();
        }, Plate.Back, cue: WiiCue.Back);

        /// <summary>The signs of a player, whole; any other drawing is one of the program's.</summary>
        protected void Glyph(WiiCanvas canvas, string name, float size, Color ink)
        {
            float r = size / 2;
            void Triangle(float x, float side, float wide = 1) => canvas.Shape([new(x - r * 0.62f * side * wide, -r * 0.78f), new(x + r * 0.72f * side * wide, 0), new(x - r * 0.62f * side * wide, r * 0.78f)], ink, smooth: true);
            switch (name)
            {
                case "play": Triangle(r * 0.08f, 1); break;
                case "pause":
                    canvas.Fill(new Rect2(-r * 0.62f, -r * 0.78f, r * 0.42f, r * 1.56f), 2, ink);
                    canvas.Fill(new Rect2(r * 0.2f, -r * 0.78f, r * 0.42f, r * 1.56f), 2, ink);
                    break;
                case "stop": canvas.Fill(new Rect2(-r * 0.68f, -r * 0.68f, r * 1.36f, r * 1.36f), 3, ink); break;
                case "next" or "previous":
                    float side = name == "next" ? 1 : -1;
                    Triangle(-r * 0.14f * side, side);
                    canvas.Fill(new Rect2(side > 0 ? r * 0.58f : -r * 0.8f, -r * 0.78f, r * 0.22f, r * 1.56f), 1, ink);
                    break;
                case "less" or "more":
                    float way = name == "more" ? 1 : -1;
                    Triangle(-r * 0.38f, way, 0.6f);
                    Triangle(r * 0.38f, way, 0.6f);
                    break;
                default:
                    canvas.Fit(UniversalIcons.Get(name, Math.Max(8, (int)(size * canvas.Pixels * 1.25f))), new Rect2(-r, -r, size, size), ink);
                    break;
            }
        }

        /// <summary>The picture of a game in a place, or its name over a colour of its own.</summary>
        protected void Tile(WiiCanvas canvas, GameEntry game, Rect2 area, float radius = 0, bool large = false)
        {
            if ((large ? Deck.Large(game) : Deck.Tile(game)) is { } picture)
                canvas.Picture(picture, area, radius);
            else
            {
                canvas.Fill(area, radius, ConsoleDeck.Blank(game.Title));
                float size = Math.Clamp(area.Size.X * 0.15f, 12, 40);
                if (area.Size.X > 60)
                    canvas.Words(area.GetCenter().X, area.GetCenter().Y - size * 1.1f, area.Size.X * 0.86f, game.Title, size, Colors.White, 3, bold: true, gap: 1.15f);
            }
        }

        protected void Orb(WiiCanvas canvas, GameEntry game, float x, float y, float radius, float turn = 0, bool large = false) =>
            canvas.Disc(large ? Deck.Large(game) : Deck.Tile(game), x, y, radius, turn, ConsoleDeck.Blank(game.Title));

        protected void Bar(WiiCanvas canvas, string key, Rect2 area, float part, string label, Action<float> to, Action accept)
        {
            float warm = canvas.Warm(key, canvas.Target(key, area.Grow(9), label, () =>
            {
                // The mouse goes to where it points; with the controller, confirming pauses.
                if (Screen._lastInput == InputKind.Mouse)
                    to(Math.Clamp((canvas.MouseAt.X - area.Position.X) / area.Size.X, 0, 1));
                else
                    accept();
            }));
            var (bed, fill, radius) = Skin.Bar;
            canvas.Fill(area, radius, Skin.Contrast ? Colors.DimGray : bed);
            if (part > 0.002f)
                canvas.Fill(area with { Size = new(Math.Max(Math.Min(area.Size.Y, 8), area.Size.X * Math.Clamp(part, 0, 1)), area.Size.Y) }, radius, Skin.Contrast ? ["ffff00", "ffff00"] : fill);
            if (warm > 0.02f)
                canvas.Edge(area.Grow(5), radius + 4, 4, Skin.Focus with { A = warm });
        }

        protected void ScrollMark(WiiCanvas canvas, ConsoleList list, Rect2 area)
        {
            int seen = list.Rows == 1 ? list.Columns : list.Rows;
            if (list.Lines <= seen)
                return;
            bool flat = area.Size.X > area.Size.Y;
            float all = flat ? area.Size.X : area.Size.Y, size = Math.Max(32, all * seen / list.Lines), at = (all - size) * list.Shown / (list.Lines - seen);
            canvas.Fill(area, 3, Skin.Over with { A = 0.25f });
            canvas.Fill(flat ? new Rect2(area.Position.X + at, area.Position.Y, size, area.Size.Y) : new Rect2(area.Position.X, area.Position.Y + at, area.Size.X, size), 3, Skin.Focus);
        }
    }

    // ---- The library of any of them -----------------------------------------------------------------------------------

    private abstract class ConsoleGames : ConsolePage
    {
        private sealed record Shelf(string Key, string Name, IReadOnlyList<GameEntry> Games);
        private readonly List<Shelf> _shelves = [];
        private int _shelf;
        protected ConsoleList List { get; }

        protected ConsoleGames(ConsoleDeck deck, long game, string shelf, int columns, int rows, bool paged = false, bool across = false, int ahead = 0) : base(deck)
        {
            Ahead = ahead;
            List = new ConsoleList("g", columns, rows, paged, across);
            Lists.Add(List);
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
            List.Count = Games.Count + Ahead;
            List.Jump(Math.Max(0, at) + (at >= 0 && game > 0 ? Ahead : 0));
        }

        /// <summary>Places at the start of the list that are not games.</summary>
        protected int Ahead { get; }
        protected IReadOnlyList<GameEntry> Games => _shelves[_shelf].Games;
        protected string Group => _shelves[_shelf].Name;
        protected string GroupKey => _shelves[_shelf].Key;
        protected bool Grouped => _shelves.Count > 1;
        public override GameEntry? Game => List.At < Ahead ? null : Games.ElementAtOrDefault(List.At - Ahead);
        public override string HintKey => GroupKey;
        public override Rect2? Selection => List.Of(Canvas.Selected) is not null ? Canvas.SelectedArea : null;
        public override string Spoken => List.Of(Canvas.Selected) is not null && Game is { } game ? $"{game.Title}. {Deck.About(game)}. {Deck.Hours(game)}" : Canvas.SelectedLabel;
        protected override bool Returns(ConsoleList list) => list == List;
        protected override string Start => List.Count > 0 ? List.Key : "group";

        protected bool TurnGroup(int step)
        {
            if (!Grouped)
                return false;
            _shelf = Wrap(_shelf + step, _shelves.Count);
            List.Count = Games.Count + Ahead;
            List.Jump(0);
            if (List.Of(Canvas.Selected) is not null)
                Canvas.Choose(List.Count > 0 ? List.Key : "group");
            return true;
        }

        public override bool Turn(int step) => TurnGroup(step);

        /// <summary>The button with the group, which the shoulders change too.</summary>
        protected void GroupPlate(WiiCanvas canvas, Rect2 area, float size = 0) => Press(canvas, "group", area, $"{Group} · {Games.Count}", T("Grupo: ", "Group: ") + Group, () => TurnGroup(1), Plate.Second, cue: WiiCue.Page, size: size);

        protected string StartName => Game?.Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Jugar", "Play");

        /// <summary>Declares the place of a game and says how chosen it is.</summary>
        protected float Place(WiiCanvas canvas, int index, Rect2 area, Action? press = null, WiiCue cue = WiiCue.Start)
        {
            var game = Games[index - Ahead];
            string key = List.Prefix + index;
            // Launching brings its own sound.
            canvas.Target(key, area, game.Title, press ?? (() => Deck.Launch(game)), press is null ? WiiCue.Label : cue);
            return canvas.Warm(key, index == List.At && (canvas.Selected == key || !canvas.Lit || List.Of(canvas.Selected) is null));
        }

        protected bool On(WiiCanvas canvas, int index) => canvas.Lit && canvas.Selected == List.Prefix + index;

        protected bool Empty(WiiCanvas canvas, float y = 380)
        {
            if (Games.Count > 0)
                return false;
            canvas.Text(720, y, T("Aquí todavía no hay juegos.", "There are no games here yet."), 38, Skin.Over, WiiAlign.Middle, bold: true);
            Press(canvas, "library", new Rect2(580, y + 60, 280, 66), T("Biblioteca", "Library"), T("Abrir la biblioteca", "Open the library"), () => Screen.ShowLibrary(Deck.Profile!, returnTo: Deck.Return()), Plate.Main);
            return true;
        }
    }

    // ---- What can be done with a game, a record or a song ---------------------------------------------------------------

    private sealed class ConsoleSheet(ConsoleDeck deck, Func<ConsoleDeck, (string Title, string About, IReadOnlyList<ConsoleSheet.Choice> Choices)> read, GameEntry? game = null) : ConsolePage(deck)
    {
        public sealed record Choice(string Key, string Text, Action Press, bool On = false);
        private (string Title, string About, IReadOnlyList<Choice> Choices) _shown = read(deck);

        public override GameEntry? Game => game;
        public override string? ExtraName => null;
        public override bool Extra() => true;
        public override string Spoken => $"{_shown.Title}. {Canvas.SelectedLabel}";
        protected override string Start => _shown.Choices[0].Key;
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new ConsoleSheet(deck, read, game);

        public override void Entered()
        {
            _shown = read(Deck);
            base.Entered();
        }

        public static ConsoleSheet Of(ConsoleDeck deck, GameEntry game) => new(deck, deck =>
        {
            var (screen, data, profile) = (deck.Screen, deck.Data, deck.ProfileId);
            string T(string spanish, string english) => deck.T(spanish, english);
            var played = data.Sessions.Get(profile, game.Id);
            var personal = screen._library.GetPersonalDetails(profile, game.Id);
            var canvas = deck.Canvas;
            return (game.Title, string.Join(" · ", new[] { game.Source == GameSource.Rom ? game.Platform : game.Platform + " · " + screen.SourceName(game.Source), data.Metadata.GetDetails(game.Id).ReleaseYear,
                played.Launches == 0 ? T("Sin jugar", "Not played") : T($"{screen.FormatPlayTime(played.Observed)} jugadas", $"{screen.FormatPlayTime(played.Observed)} played") }.Where(text => text.Length > 0)),
            [
                new("start", game.Availability == GameAvailability.NotInstalled ? T("Instalar", "Install") : T("Jugar", "Play"), () => deck.Launch(game)),
                new("inspect", T("Ver en 3D", "View in 3D"), deck.Inspect),
                new("videos", T("Tráileres y vídeos", "Trailers and videos"), () => deck.Watch(game)),
                new("music", T("Banda sonora", "Soundtrack"), () => deck.Listen(game)),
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
                new("settings", T("Ajustes del juego", "Game settings"), () => screen.ShowGameSettings(deck.Context!, game, canvas))
            ]);
        }, game);

        public override void Draw(WiiCanvas canvas)
        {
            Skin.Head(canvas, T("Opciones", "Options"));
            var choices = _shown.Choices;
            int lines = (choices.Count + 1) / 2;
            float tall = 150 + lines * 80, top = 404 - tall / 2;
            Skin.Panel(canvas, new Rect2(210, top, 1020, tall));
            canvas.Text(720, top + 50, _shown.Title, 38, Skin.Ink, WiiAlign.Middle, bold: true, max: 920);
            canvas.Text(720, top + 98, _shown.About, 25, Skin.Soft, WiiAlign.Middle, max: 920);
            for (int index = 0; index < choices.Count; index++)
            {
                var choice = choices[index];
                Press(canvas, choice.Key, new Rect2(250 + index % 2 * 480, top + 134 + index / 2 * 80, 460, 62), choice.Text, choice.Text, choice.Press, index == 0 ? Plate.Main : Plate.Usual, choice.On, size: 26);
            }
            BackPlate(canvas, new Rect2(80, 712, 190, 58));
        }
    }

    // ---- The settings of the interface: only its own look ---------------------------------------------------------------

    private sealed class ConsoleSettings(ConsoleDeck deck) : ConsolePage(deck)
    {
        private ConsolePreferences Look => Deck.Look;
        protected override string Start => "row0";
        protected override Func<ConsoleDeck, ConsolePage> Remake() => deck => new ConsoleSettings(deck);
        private string Yes(bool on) => on ? T("Sí", "Yes") : "No";

        public override bool Back()
        {
            Deck.ApplyLook(Deck.Kept);
            return false;
        }

        private List<(string Name, string Value, Func<int, ConsolePreferences> Turn)> Rows()
        {
            var (tones, scenes) = (Skin.Tones, Skin.Scenes);
            List<(string, string, Func<int, ConsolePreferences>)> rows =
            [
                (T("Color", "Colour"), tones[Look.Tone % tones.Length], step => Look with { Tone = Wrap(Look.Tone % tones.Length + step, tones.Length) }),
                (Skin.SceneName, scenes[Look.Scene % scenes.Length], step => Look with { Scene = Wrap(Look.Scene % scenes.Length + step, scenes.Length) })
            ];
            if (Skin.Detail is { } own)
                rows.Add((own.Name, own.Values[Look.Detail % own.Values.Length], step => Look with { Detail = Wrap(Look.Detail % own.Values.Length + step, own.Values.Length) }));
            rows.Add((T("Movimiento", "Motion"), Yes(Look.Motion), _ => Look with { Motion = !Look.Motion }));
            rows.Add((T("Reloj", "Clock"), Look.Clock24 ? T("24 horas", "24 hours") : T("12 horas", "12 hours"), _ => Look with { Clock24 = !Look.Clock24 }));
            if (ConsoleSounds.HasMusic(Deck.Type))
                rows.Add((T("Música del menú", "Menu music"), Yes(Look.Ambient), _ => Look with { Ambient = !Look.Ambient }));
            rows.Add((T("Sonidos", "Sounds"), Yes(Look.Sounds), _ => Look with { Sounds = !Look.Sounds }));
            if (Deck.Type != LauncherInterface.Bubbles)
                rows.Add((T("Sonido de arranque", "Start sound"), Yes(Look.Boot), _ => Look with { Boot = !Look.Boot }));
            return rows;
        }

        public override bool Move(int x, int y)
        {
            if (Canvas.Lit && x != 0 && Canvas.Selected.StartsWith("row"))
            {
                Deck.ApplyLook(Rows()[Canvas.Selected[3] - '0'].Turn(x));
                return true;
            }
            return Canvas.Go(x, y);
        }

        public override void Draw(WiiCanvas canvas)
        {
            Skin.Head(canvas, T("Ajustes de ", "Settings of ") + Screen.InterfaceName(Deck.Type));
            var rows = Rows();
            Skin.Panel(canvas, new Rect2(270, 130, 900, rows.Count * 64 + 28));
            for (int index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var area = new Rect2(284, 144 + index * 64, 872, 60);
                string key = "row" + index;
                float warm = canvas.Warm(key, canvas.Target(key, area, $"{row.Name}: {row.Value}", () => Deck.ApplyLook(row.Turn(1)))), y = area.GetCenter().Y;
                var ink = Skin.Row(canvas, area, warm, false);
                canvas.Text(area.Position.X + 30, y, row.Name, 28, ink, max: 440);
                canvas.Text(area.End.X - 190, y, row.Value, 28, ink, WiiAlign.Middle, bold: true, max: 260);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = area.End.X - 190 + side * 152;
                    canvas.Shape([new(x - 5 * side, y - 11), new(x + 8 * side, y), new(x - 5 * side, y + 11)], warm > 0.3f ? ink.Luminance < 0.3f ? ink : Skin.Focus : Skin.Soft);
                }
            }
            BackPlate(canvas, new Rect2(80, 712, 190, 58));
            Press(canvas, "reset", new Rect2(560, 712, 260, 58), T("Restablecer", "Reset"), T("Restablecer", "Reset"), () => Deck.ApplyLook(ConsolePreferences.Default));
            Press(canvas, "save", new Rect2(850, 712, 230, 58), T("Guardar", "Save"), T("Guardar", "Save"), () =>
            {
                Deck.SaveLook(Look);
                Deck.Say(T("Ajustes guardados.", "Settings saved."));
                Deck.Close();
            }, Plate.Main);
        }
    }
}
