using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The fifth interface: the menu of the Wii (canvas approved 2026-12-24, https://claude.ai/artifact/Ud26uinx49BwHUjwFpkgkv).
/// Every screen is a <see cref="WiiPage"/> on a <see cref="WiiDeck"/>, which draws it on one surface, keeps the way back and
/// takes the controller, the keyboard and the mouse, that here is the hand of the remote.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The screens open, from the menu to the one in front, each able to build itself again.</summary>
    private sealed record WiiPlace(IReadOnlyList<Func<WiiDeck, WiiPage>> Pages);

    private Func<List<ControlHint>>? _wiiHints;
    private WiiDeck? _wii;

    private void ShowWii(LauncherProfile active, WiiPlace? place = null)
    {
        active = FreshProfile(active);
        bool tutorial = _tutorialRequest == LauncherInterface.Wii || !_store.HasCompletedTutorial(active.Id, LauncherInterface.Wii);
        PrepareTutorial(active, LauncherInterface.Wii);
        var browser = BeginInterface(active, "WiiBrowser", LauncherInterface.Wii);
        Control surface = BuildWii(browser, active, active.Settings.Display, preview: false, tutorial ? null : place);
        if (_windowLayer.Count == 0)
            surface.GrabFocus();
        else
            _windowLayer.Retarget(surface);
        ScheduleInterfaceTutorial(active, LauncherInterface.Wii, browser, surface, "WiiTutorial", InterfaceTutorialText(LauncherInterface.Wii));
    }

    private static WiiPlace WiiMenuAt(long game) => new([deck => new WiiMenu(deck, "g" + game)]);

    private Control BuildWii(VBoxContainer browser, LauncherProfile? profile, DisplayPreferences display, bool preview, WiiPlace? place = null)
    {
        var root = new Control { Name = "WiiRoot", SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        browser.AddChild(root);
        var deck = new WiiDeck(this, profile, display, preview, root, place);
        if (!preview && profile is not null)
        {
            _wii = deck;
            _wiiHints = deck.Hints;
            _inspect = deck.Inspect;
            RegisterInterface(deck.Context!);
            _back = deck.Back;
        }
        return deck.Canvas;
    }

    /// <summary>A channel of the menu: one of the four of the console, or a game.</summary>
    private sealed record WiiTile(string Name, string Title, GameEntry? Game)
    {
        public bool Own => !Name.StartsWith('g');
        public bool Disc => Name == "disc";
    }

    /// <summary>A small screen of its own where a channel is drawn, so nothing leaves its square.</summary>
    private sealed class WiiFace
    {
        public required SubViewport View { get; init; }
        public required WiiCanvas Canvas { get; init; }
        public double Used, Drawn = -1;
        public bool In;
    }

    private sealed partial class WiiDeck : IMusicHost
    {
        private const float ZoomSeconds = 0.42f;
        private readonly List<WiiPage> _pages = [];
        private readonly Dictionary<string, Texture2D?> _pictures = [];
        private readonly HashSet<string> _asked = [];
        private readonly Dictionary<string, WiiFace> _faces = [];
        private readonly Control _stage;
        private readonly Label? _status;
        private readonly ColorRect _dark;
        private readonly AudioStreamPlayer _theme = new() { Name = "WiiTheme", VolumeDb = -10 };
        private readonly VlcStreamPlayer _themeFile = new() { Name = "WiiThemeFile", VolumeDb = -10 };
        private IReadOnlyDictionary<(long, WiiPart), WiiLook> _channels = new Dictionary<(long, WiiPart), WiiLook>();
        private int _channelsVersion = -1, _themeAsked;
        private double _fade = 1, _statusFor, _idle, _held = -1;
        private string _statusShown = "", _hinted = "";
        private WiiInside? _leaving;
        private bool _themed;

        public ProfilesScreen Screen { get; }
        public LauncherProfile? Profile { get; }
        public bool Preview { get; }
        public bool Still { get; }
        public WiiCanvas Canvas { get; }
        public WiiSounds? Sounds { get; }
        public WiiPreferences Look { get; private set; }
        public InterfaceContext? Context { get; }
        public double Clock { get; private set; }
        public WiiPage Page => _pages[^1];
        public string PageName => Page.GetType().Name;
        public long ProfileId => Profile?.Id ?? 0;
        public LauncherDatabase Data => Screen._database;
        /// <summary>Every channel, in the user's order.</summary>
        public List<WiiTile> Tiles { get; }
        public bool Settled => _fade >= 1 && _leaving is null && (Page as WiiInside)?.Zoom is null or >= 1;
        public WiiDeck(ProfilesScreen screen, LauncherProfile? profile, DisplayPreferences display, bool preview, Control root, WiiPlace? place)
        {
            (Screen, Profile, Preview, Still) = (screen, profile, preview, display.ReduceMotion);
            Look = profile is null || preview ? WiiPreferences.Default : Data.Wii.GetPreferences(profile.Id);
            _stage = new Control { Name = "WiiFaces", Visible = false };
            root.AddChild(_stage);
            Canvas = new WiiCanvas { Name = "WiiNavigation", AccessibilityName = T("Canales", "Channels"), TextSize = Math.Min(1.3f, display.TextPercent / 100f) };
            root.AddChild(Canvas);
            Canvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _dark = new ColorRect { Name = "WiiLaunchFade", Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(_dark);
            _dark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            root.AddChild(_theme);
            root.AddChild(_themeFile);
            if (!preview)
            {
                Sounds = new WiiSounds { Quiet = () => Screen.IntroSounding || Screen._music.Playing || Screen._video.Active || Screen._gameRunning || Screen._awaitingReturn || !Screen.GetWindow().HasFocus() };
                root.AddChild(Sounds);
                Pointer = new WiiPointer { Name = "WiiPointer", Still = Still, Holding = () => Canvas.Dragging, Pixels = () => Canvas.Pixels, Wanted = () => Canvas.IsVisibleInTree() && !display.HighContrast };
                root.AddChild(Pointer);
                _status = Screen.AddLaunchStatus(root);
                _status.Modulate = Colors.Transparent;
                _status.MouseFilter = MouseFilterEnum.Ignore;
            }
            _contrast = display.HighContrast;
            ApplyLook(Look);
            Tiles = ReadTiles();
            foreach (var page in place?.Pages ?? [deck => new WiiMenu(deck)])
                _pages.Add(page(this));
            Page.Entered();

            if (!preview && profile is not null)
            {
                InterfaceContext context = null!;
                context = new InterfaceContext(profile, LauncherInterface.Wii, Canvas, () => Page.Game, () => Page.Game is not null, () => Page.Details(), Return)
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
                    SelectionRect = () => Page.Selection is { } place ? (Canvas.OnScreen(place), 22 * Canvas.Pixels) : null,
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
                if (Page.Scroll(step))
                    Sounds?.Play(WiiCue.Page);
                Redraw();
            };
            Canvas.Pressed = cue => Sounds?.Play(cue);
            Canvas.Drag = (key, at, hold) =>
            {
                if (Canvas.Sliders.TryGetValue(key, out var slider))
                    slider.Set(Math.Clamp((at.X - slider.X) / slider.Width, 0, 1));
                else
                    Page.Drag(key, at, hold);
            };
            var tree = Screen.GetTree();
            tree.ProcessFrame += Frame;
            Canvas.TreeExiting += () =>
            {
                tree.ProcessFrame -= Frame;
                Page.Left();
                if (Screen._wii == this)
                    Screen._wii = null;
            };
        }

        private readonly bool _contrast;
        public WiiPointer? Pointer { get; }
        public string T(string spanish, string english) => Screen.T(spanish, english);

        private List<WiiTile> ReadTiles()
        {
            IReadOnlyList<GameEntry> games = Profile is null ? [] : Data.Library.ListAll(Profile.Id);
            if (Preview && games.Count == 0)
                games = [.. new[] { T("Órbita lejana", "Distant orbit"), T("Carrera nocturna", "Night race"), T("Isla cometa", "Comet island"), T("Ciudad en obras", "City at work"), T("Faro del norte", "Northern lighthouse") }
                    .Select((title, index) => new GameEntry(-1 - index, GameSource.Rom, "", title, "Wii", ""))];
            var launched = Profile is null ? [] : Data.Collections.LastLaunches(Profile.Id);
            var last = games.Where(game => launched.ContainsKey(game.Id)).MaxBy(game => launched[game.Id]);
            List<WiiTile> all = [new("disc", T("Último juego", "Last game"), last), new("music", T("Canal Música", "Music Channel"), null), new("videos", T("Canal Vídeos", "Video Channel"), null),
                new("library", T("Biblioteca", "Library"), null), .. games.Select(game => new WiiTile("g" + game.Id, game.Title, game))];
            var order = (Profile is null ? [] : Data.Wii.GetOrder(Profile.Id)).Select((name, index) => (name, index)).DistinctBy(item => item.name).ToDictionary(item => item.name, item => item.index);
            return [.. all.Select((tile, index) => (tile, index)).OrderBy(item => item.tile.Disc ? -1 : order.GetValueOrDefault(item.tile.Name, order.Count + item.index)).Select(item => item.tile)];
        }

        public void SaveOrder()
        {
            if (Profile is not null && !Preview)
                Data.Wii.SaveOrder(Profile.Id, Tiles.Select(tile => tile.Name));
        }

        /// <summary>How the user left a channel, or null while it is the usual one.</summary>
        public WiiLook? Channel(long game, WiiPart part)
        {
            if (_channelsVersion != Data.Wii.Version)
                (_channels, _channelsVersion) = (Preview && Profile is null ? new Dictionary<(long, WiiPart), WiiLook>() : Data.Wii.Channels(), Data.Wii.Version);
            return _channels.GetValueOrDefault((game, part));
        }

        public WiiShow Shows(WiiPart part, WiiLook? look = null) => look?.Show ?? (part == WiiPart.Icon ? Look.IconShows : Look.BannerShows);

        // ---- The pages ----

        public Action Return()
        {
            var place = new WiiPlace([.. _pages.Select(page => page.Again())]);
            var profile = Profile!;
            return () => Screen.ShowWii(profile, place);
        }

        public void Open(WiiPage page)
        {
            Page.Left();
            _leaving = null;
            _pages.Add(page);
            _fade = Still || page is WiiInside ? 1 : 0;
            Canvas.Choose("");
            Page.Entered();
            Changed();
        }

        private void Changed()
        {
            _held = -1;
            Canvas.Sliders.Clear();
            Canvas.Forget();
            Canvas.AccessibilityDescription = "";
            Screen.RefreshInputHints();
        }

        public void Close(int pages = 1)
        {
            pages = Math.Min(pages, _pages.Count - 1);
            if (pages < 1)
                return;
            var from = Page;
            from.Left();
            _pages.RemoveRange(_pages.Count - pages, pages);
            _leaving = !Still && from is WiiInside inside && Page is WiiMenu ? inside : null;
            _fade = Still || _leaving is not null ? 1 : 0;
            Canvas.Choose(from.Origin ?? "");
            Page.Entered();
            Changed();
        }

        public void Back()
        {
            if (_pages.Count == 1 && !Page.Backs)
                return;
            Sounds?.Play(Page is WiiInside ? WiiCue.Close : WiiCue.Back);
            if (!Page.Back())
                Close();
        }

        private void OpenLook()
        {
            if (Page is WiiSettings)
                return;
            Canvas.GrabFocus();
            Open(new WiiSettings(this));
        }

        public void ApplyLook(WiiPreferences look)
        {
            Look = look;
            Canvas.Ink = new WiiInk(look.Colour, look.Dark, _contrast);
            if (Preview)
                return;
            GridKit.Palette = Canvas.Ink.Palette;
            Pointer?.Wear(look.Hand);
            if (Sounds is not null)
                (Sounds.Enabled, Sounds.Music) = (look.Sounds, look.Music);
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

        private string _record = "";
        private IReadOnlySet<long> _recordSongs = new HashSet<long>();

        /// <summary>The record or playlist that is playing, while the song is one of its own.</summary>
        public string PlayingKey => Screen._music.Track is not { } track ? "" : _recordSongs.Contains(track.Id) ? _record : "album" + track.AlbumId;
        public bool Plays(string key) => PlayingKey == key;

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
                Screen.ShowInspection(Profile, game, Canvas, siblings: [.. Tiles.Where(tile => !tile.Own).Select(tile => tile.Game!)]);
        }

        public void Watch(GameEntry game, GameVideo? first = null)
        {
            List<(GameVideo, GameEntry)> queue = [.. Data.Videos.List(game.Id).Select(video => (video, game))];
            if (queue.Count > 0)
                Open(new WiiFilm(this, queue, Math.Max(0, queue.FindIndex(item => item.Item1.Id == first?.Id))));
        }

        /// <summary>The music of the channel: the game's own, or the song chosen for it, unless the user's is playing.</summary>
        public async void PlayTheme(GameEntry? game)
        {
            int asked = ++_themeAsked;
            _themed = false;
            _theme.Stop();
            _themeFile.Close();
            if (game is null || Preview || !Look.Music || Screen._music.Playing || !Profile!.Settings.Resources.Allows(LauncherInterface.Wii, ResourceKind.Music))
                return;
            var (stream, file) = Screen.XmbMusicSource(game.Id);
            if (stream is not null)
            {
                _theme.Stream = stream;
                _theme.Play();
                Rise(_theme);
                return;
            }
            try
            {
                if (file is null && Data.Themes.Get(game.Id) is { } chosen && Screen.YouTube.Backend.Available)
                {
                    await Screen.ToSignal(Screen.GetTree().CreateTimer(0.6), SceneTreeTimer.SignalName.Timeout);
                    if (asked != _themeAsked || !IsInstanceValid(_themeFile))
                        return;
                    file = await Screen.XmbThemeLocation(chosen.VideoId);
                }
                if (file is not null && asked == _themeAsked && IsInstanceValid(_themeFile) && !Screen._music.Playing && _themeFile.Open(file, loop: true))
                    Rise(_themeFile);
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception)
            {
                GD.Print($"Wii channel music unavailable: {error.GetType().Name}");
            }

            void Rise(AudioStreamPlayer player)
            {
                _themed = true;
                player.VolumeDb = -40;
                player.CreateTween().TweenProperty(player, "volume_db", -10f, 1.2);
            }
        }

        // ---- Pictures ----

        /// <summary>A picture of the game, the first kind it has among those the menu may use.</summary>
        public Texture2D? Art(GameEntry game, int limit, params ResourceKind[] kinds)
        {
            string key = $"{game.Id}:{limit}:{string.Join(',', kinds)}:{Data.Resources.Version}";
            if (_pictures.TryGetValue(key, out var texture))
                return texture;
            if (game.Id <= 0 || !_asked.Add(key))
                return null;
            var allowed = kinds.Where(kind => Profile is null || Profile.Settings.Resources.Allows(LauncherInterface.Wii, kind)).ToArray();
            Screen.RequestGameArt(null, game.Id, allowed, limit, (found, _) => _pictures[key] = found);
            return _pictures.GetValueOrDefault(key);
        }

        /// <summary>Draws with another look for a moment: the small menu of the settings.</summary>
        public void With(WiiPreferences look, Action draw)
        {
            var own = Look;
            Look = look;
            draw();
            Look = own;
        }

        public Texture2D? Picture(string key, Func<Texture2D?> load) => _pictures.TryGetValue(key, out var texture) ? texture : _pictures[key] = load();

        /// <summary>
        /// Something drawn in a screen of its own; nothing until its first picture. What does not move is drawn again only
        /// now and then, for the art that arrives.
        /// </summary>
        public Texture2D? Face(string key, Vector2 frame, float pixels, bool moves, Action<WiiCanvas> paint)
        {
            var size = (Vector2I)(frame * pixels).Round().Clamp(new Vector2(16, 16), new Vector2(3840, 2160));
            if (!_faces.TryGetValue(key, out var face))
            {
                var canvas = new WiiCanvas { Frame = frame, Covers = true, FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore };
                var view = new SubViewport { Size = size, TransparentBg = false, Disable3D = true, GuiDisableInput = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
                view.AddChild(canvas);
                _faces[key] = face = new WiiFace { View = view, Canvas = canvas };
                _stage.CallDeferred(Node.MethodName.AddChild, view);
            }
            face.Used = Clock;
            if (!face.View.IsInsideTree())
                return null;
            bool other = face.View.Size != size;
            if (other || !face.In)
                (face.View.Size, face.Canvas.Size, face.In) = (size, size, true);
            if (moves || other || face.Drawn < 0 || Clock - face.Drawn > 0.4)
            {
                bool first = face.Drawn < 0;
                face.Drawn = Clock;
                (face.Canvas.Paint, face.Canvas.Ink) = (paint, Canvas.Ink);
                face.Canvas.QueueRedraw();
                face.View.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                if (first)
                    return null;
            }
            return face.View.GetTexture();
        }

        // ---- Drawing and input ----

        private void Draw(WiiCanvas canvas)
        {
            if (_leaving is { } leaving)
            {
                Page.Draw(canvas);
                leaving.DrawZoomed(canvas);
            }
            else if (Page is WiiInside { Zoom: < 1 } inside && _pages.Count > 1)
            {
                canvas.Asleep = true;
                _pages[^2].Draw(canvas);
                inside.DrawZoomed(canvas);
            }
            else
                Page.Draw(canvas);
            if (_fade < 1)
                canvas.Fill(canvas.Full, 0, new Color(0, 0, 0, 1 - (float)_fade));
            if (_statusShown.Length > 0)
            {
                float width = Math.Min(1100, WiiCanvas.Width(_statusShown, 28) + 100);
                var place = new Rect2(720 - width / 2, 24, width, 66);
                canvas.Shadow(place, 33, 12, 0.35f);
                canvas.Fill(place, 33, canvas.Ink.Contrast ? Colors.Black : Colors.White);
                canvas.Edge(place, 33, 4, canvas.Ink.Accent);
                canvas.Text(720, 57, _statusShown, 28, canvas.Ink.Text, WiiAlign.Middle, max: width - 60);
            }
        }

        private void Frame()
        {
            double delta = Screen.GetProcessDeltaTime();
            if (!Canvas.IsVisibleInTree())
                return;
            Clock += delta;
            Page.Tick(delta);
            _fade = Math.Min(1, _fade + delta / 0.3);
            if (Page is WiiInside inside)
                inside.Zoom = Still ? 1 : Math.Min(1, inside.Zoom + (float)delta / ZoomSeconds);
            if (_leaving is { } leaving && (leaving.Zoom -= (float)delta / ZoomSeconds) <= 0)
                _leaving = null;
            if (_held >= 0 && (_held += delta) > 0.5)
            {
                _held = -1;
                Page.Hold();
            }
            if (Sounds is not null)
                Sounds.Wanted = _themed && !Screen._music.Playing ? "" : Page.Music;
            // The user's own music takes the place of the channel's.
            if (_themed && (Screen._music.Playing || Screen._video.Active || Screen._gameRunning))
                PlayTheme(null);
            foreach (var (key, face) in _faces.Where(item => Clock - item.Value.Used > 1.5).ToArray())
            {
                _faces.Remove(key);
                face.View.QueueFree();
            }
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
        public bool Contrast => _contrast;

        private void Turn(int step)
        {
            if (Page.Turn(step))
                Sounds?.Play(WiiCue.Page);
            Redraw();
        }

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
            int page = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pageup or Key.Q } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Pressed: true, Keycode: Key.Pagedown or Key.E } => 1,
                _ => 0
            };
            if (page != 0)
            {
                Turn(page);
                Canvas.AcceptEvent();
                return;
            }
            foreach (var (action, x, y) in new[] { ("ui_left", -1, 0), ("ui_right", 1, 0), ("ui_up", 0, -1), ("ui_down", 0, 1) })
                if (input.IsActionPressed(action, allowEcho: true, exactMatch: true))
                {
                    _held = -1;
                    if (!Page.Woken() && Settled && Page.Move(x, y))
                        Sounds?.Play(WiiCue.Hover);
                    Redraw();
                    Canvas.AcceptEvent();
                    return;
                }
            if (input.IsActionPressed("ui_accept", exactMatch: true))
            {
                if (!Page.Woken() && Settled)
                {
                    if (Page.Holds)
                        _held = 0;
                    else
                        Page.Accept();
                }
                Redraw();
                Canvas.AcceptEvent();
            }
            else if (_held >= 0 && input.IsActionReleased("ui_accept"))
            {
                _held = -1;
                Page.Accept();
                Redraw();
                Canvas.AcceptEvent();
            }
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
            if (Page is not IMusicPage)
            {
                if (Screen._music.Active)
                    hints.Add(new(Screen.HintKey(ShortcutAction.Music), T("Música", "Music"), () => Screen.OpenMusicControls(Profile!)));
                hints.Add(new(Screen.HintKey(ShortcutAction.Search), T("Buscar", "Search"), () => Screen.OpenSearch(Context!)));
            }
            hints.Add(new(Screen._lastInput == InputKind.Controller ? "≡" : Screen.HintKey(ShortcutAction.Universal), T("Menú", "Menu"),
                () => Screen.ShowUniversalMenu(Profile!, Canvas)));
            return hints;
        }

        public string Day(DateTime day)
        {
            var culture = Screen.PlayCulture();
            string name = day.ToString("ddd", culture).TrimEnd('.');
            return char.ToUpper(name[0], culture) + name[1..] + day.ToString(T(" d'/'M", " M'/'d"), culture);
        }
    }

    /// <summary>One screen of the menu.</summary>
    private abstract class WiiPage(WiiDeck deck)
    {
        protected WiiDeck Deck { get; } = deck;
        protected ProfilesScreen Screen => Deck.Screen;
        protected WiiCanvas Canvas => Deck.Canvas;
        protected string T(string spanish, string english) => Deck.T(spanish, english);

        public abstract void Draw(WiiCanvas canvas);
        public abstract Func<WiiDeck, WiiPage> Again();
        public virtual bool Move(int x, int y)
        {
            // On a slider, left and right change it.
            if (x != 0 && Canvas.Sliders.TryGetValue(Canvas.Selected, out var slider) && Slide(Canvas.Selected, x) is { } value)
            {
                // At its end there is nothing to hear.
                bool more = value is > 0 and < 1 || Math.Abs(Slide(Canvas.Selected, 0)!.Value - Math.Clamp(value, 0, 1)) > 0.001f;
                slider.Set(Math.Clamp(value, 0, 1));
                return more;
            }
            return Canvas.Go(x, y);
        }

        /// <summary>
        /// Goes over the page by its rows: left and right stay in the row and up and down go to the next one that is there, to
        /// what it prefers or else to what is nearest.
        /// </summary>
        protected bool Step(int x, int y, string[][] rows, Func<string[], string?>? prefer = null)
        {
            var there = Canvas.Keys.ToHashSet();
            rows = [.. rows.Select(row => row.Where(there.Contains).ToArray()).Where(row => row.Length > 0)];
            int at = Array.FindIndex(rows, row => row.Contains(Canvas.Selected));
            if (at < 0 || !Canvas.Lit)
                return Canvas.Go(x, y);
            if (x != 0)
            {
                int next = Array.IndexOf(rows[at], Canvas.Selected) + x;
                if (next < 0 || next >= rows[at].Length)
                    return false;
                Canvas.Choose(rows[at][next]);
                return true;
            }
            if (at + y < 0 || at + y >= rows.Length)
                return false;
            var row = rows[at + y];
            float middle = Canvas.MiddleOf(Canvas.Selected).X;
            Canvas.Choose(prefer?.Invoke(row) is { } wanted && row.Contains(wanted) ? wanted : row.MinBy(key => Math.Abs(Canvas.MiddleOf(key).X - middle))!);
            return true;
        }
        protected virtual float? Slide(string key, int step) => null;
        public virtual void Accept() => Canvas.Press();
        /// <summary>The page has its own use for Back even at the bottom of the way.</summary>
        public virtual bool Backs => false;
        public virtual bool Back() => false;
        /// <summary>The shoulders: the next page or the one before.</summary>
        public virtual bool Turn(int step) => false;
        /// <summary>The wheel, that turns the page unless there is a list to go over.</summary>
        public virtual bool Scroll(int step) => Turn(step);
        public virtual void Drag(string key, Vector2 at, WiiHold hold) { }
        /// <summary>Confirm waits here until it is known whether it is held.</summary>
        public virtual bool Holds => false;
        public virtual void Hold() { }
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
        /// <summary>The page is dark, so the hints over it are light.</summary>
        public virtual bool Night => false;
        public virtual string HintKey => "";
        public virtual string Spoken => Canvas.SelectedLabel;
        public virtual string Music => WiiSounds.Menu;
        /// <summary>What is chosen in the page before when this one closes.</summary>
        public string? Origin { get; init; }
    }

    // ---- The menu -------------------------------------------------------------------------------------------------

    /// <summary>The channels, twelve to a page; or those of a collection, over the dark plastic of the SD card menu.</summary>
    private sealed class WiiMenu : WiiPage
    {
        public const float Step = 1216;
        private readonly (string Title, IReadOnlyList<WiiTile> Tiles)? _collection;
        private readonly List<WiiTile> _tiles;
        private readonly string _start;
        private int _page;
        private float _at;
        private string? _lifted;
        private Vector2 _carried;
        private bool _byHand;
        private List<WiiTile>? _before;
        private bool _placed;

        public WiiMenu(WiiDeck deck, string start = "", (string, IReadOnlyList<WiiTile>)? collection = null) : base(deck)
        {
            _collection = collection;
            _tiles = collection is { } own ? [.. own.Item2] : deck.Tiles;
            // The menu opens on a game, as the tutorial and the search expect.
            _start = start.Length > 0 && _tiles.Any(tile => tile.Name == start) ? start : (_tiles.Find(tile => !tile.Own) ?? _tiles.FirstOrDefault())?.Name ?? "";
            _page = start.Length > 0 ? Math.Max(0, _tiles.FindIndex(tile => tile.Name == _start)) / 12 : 0;
            if (start.Length == 0 && _tiles.Take(12).All(tile => tile.Name != _start))
                _start = _tiles.FirstOrDefault()?.Name ?? "";
            _at = _page;
        }

        private int Pages => Math.Max(1, (_tiles.Count + 11) / 12);
        private WiiTile? Chosen => _tiles.Find(tile => tile.Name == Canvas.Selected);
        public override GameEntry? Game => Chosen?.Game;
        public override Rect2? Selection => Chosen is null ? null : Canvas.SelectedArea;
        public override string HintKey => _lifted ?? "";
        public override bool Night => Deck.Look.Dark || _collection is not null;
        public override string? ExtraName => Game is not null ? T("Opciones", "Options") : null;
        public override Func<WiiDeck, WiiPage> Again()
        {
            string at = Chosen?.Name ?? _start;
            var collection = _collection;
            return deck => new WiiMenu(deck, at, collection is { } own ? (own.Title, [.. own.Tiles.Select(tile => deck.Tiles.Find(item => item.Name == tile.Name)).OfType<WiiTile>()]) : null);
        }

        public static Vector2 Place(int index) => new(120 + index / 12 * Step + index % 4 * 304, 72 + index % 12 / 4 * 170);

        public override void Entered()
        {
            if (!_placed)
                Canvas.Choose(_start);
            else if (Chosen is null && Canvas.Selected.Length == 0)
                Canvas.Choose(_tiles.ElementAtOrDefault(_page * 12)?.Name ?? "");
            else if (_tiles.FindIndex(tile => tile.Name == Canvas.Selected) is >= 0 and var index)
                (_page, _at) = (index / 12, index / 12);
            _placed = true;
        }

        public override void Tick(double delta) => _at = Deck.Still ? _page : Mathf.Lerp(_at, _page, 1 - MathF.Exp(-(float)delta * 9)) is var next && Math.Abs(next - _page) < 0.002f ? _page : next;

        public override bool Turn(int step)
        {
            if (_page + step < 0 || _page + step >= Pages || _lifted is not null && !_byHand)
                return false;
            _page += step;
            if (Chosen is not null && !_byHand)
                Canvas.Choose(_tiles[Math.Min(_page * 12, _tiles.Count - 1)].Name);
            return true;
        }

        public override bool Move(int x, int y)
        {
            int index = _tiles.FindIndex(tile => tile.Name == Canvas.Selected);
            if (index < 0 || !Canvas.Lit)
                return Canvas.Go(x, y);
            if (_lifted is not null)
            {
                int to = Beside(index, x, y);
                if (to < 0 || _tiles[to].Disc)
                    return false;
                (_tiles[index], _tiles[to]) = (_tiles[to], _tiles[index]);
                _page = to / 12;
                return true;
            }
            if (x == 0)
                return Canvas.Go(x, y);
            int next = Beside(index, x, 0);
            if (next < 0)
                return false;
            _page = next / 12;
            Canvas.Choose(_tiles[next].Name);
            return true;
        }

        private int Beside(int index, int x, int y)
        {
            int page = index / 12, column = index % 4 + x, row = index % 12 / 4 + y;
            if (row is < 0 or > 2)
                return -1;
            if (column is < 0 or > 3)
            {
                page += x;
                if (page < 0 || page >= Pages)
                    return -1;
                column = x > 0 ? 0 : 3;
            }
            int next = page * 12 + row * 4 + column;
            // A last page that is not full gives its last channel.
            return next < _tiles.Count ? next : page * 12 < _tiles.Count && page != index / 12 ? _tiles.Count - 1 : -1;
        }

        // Held, a channel is lifted and carried with the arrows, as the hand does by dragging it.
        public override bool Holds => _lifted is null && _collection is null && Chosen is { Disc: false } && Canvas.Lit;
        public override void Hold()
        {
            (_lifted, _byHand, _before) = (Canvas.Selected, false, [.. _tiles]);
            Deck.Sounds?.Play(WiiCue.Label);
        }

        public override bool Backs => _lifted is not null;
        public override bool Back()
        {
            if (_lifted is null)
                return false;
            _tiles.Clear();
            _tiles.AddRange(_before!);
            _lifted = null;
            return true;
        }

        public override void Accept()
        {
            if (_lifted is null)
            {
                base.Accept();
                return;
            }
            _lifted = null;
            Deck.SaveOrder();
            Deck.Sounds?.Play(WiiCue.Select);
        }

        public override void Drag(string key, Vector2 at, WiiHold hold)
        {
            if (_collection is not null || _tiles.Find(tile => tile.Name == key) is not { Disc: false })
                return;
            _carried = at;
            if (hold == WiiHold.Begin)
            {
                (_lifted, _byHand, _before) = (key, true, [.. _tiles]);
                Deck.Sounds?.Play(WiiCue.Label);
            }
            if (hold != WiiHold.End || _lifted is null)
                return;
            _lifted = null;
            int from = _tiles.FindIndex(tile => tile.Name == key);
            int to = Enumerable.Range(_page * 12, 12).Where(index => index < _tiles.Count && !_tiles[index].Disc)
                .MinBy(index => (Place(index) + new Vector2(144 - _page * Step, 79)).DistanceSquaredTo(at));
            if (to > 0 && to < _tiles.Count)
                (_tiles[from], _tiles[to]) = (_tiles[to], _tiles[from]);
            Deck.SaveOrder();
            Deck.Sounds?.Play(WiiCue.Select);
        }

        public override bool Extra()
        {
            if (Game is not { } game)
                return true;
            Deck.Sounds?.Play(WiiCue.Open);
            Deck.Open(new WiiGame(Deck, game) { Origin = Canvas.Selected });
            return true;
        }

        public override void Draw(WiiCanvas canvas)
        {
            var (ink, look) = (canvas.Ink, Deck.Look);
            bool dark = look.Dark || _collection is not null, mine = canvas == Canvas;
            canvas.Stripes(dark);
            float shift = _at * Step;
            if (mine && _lifted is not null && _byHand)
                Edge();
            int from = (int)MathF.Floor((shift + canvas.Full.Position.X - 120 - 288) / Step) * 12, to = ((int)MathF.Ceiling((shift + canvas.Full.End.X) / Step) + 1) * 12;
            for (int index = from; index < to; index++)
            {
                int page = (int)Math.Floor(index / 12.0), slot = index - page * 12;
                var at = new Vector2(120 + page * Step + slot % 4 * 304 - shift, 72 + slot / 4 * 170);
                if (at.X > canvas.Full.End.X || at.X + 288 < canvas.Full.Position.X)
                    continue;
                if (index < 0 || index >= _tiles.Count || _tiles[index].Name == _lifted && _byHand)
                {
                    Empty(canvas, at, dark);
                    continue;
                }
                var tile = _tiles[index];
                bool here = page == _page, chosen = false;
                var area = new Rect2(at, new Vector2(288, 158));
                // Also while the page turns: without its place, the choice would go to something else.
                if (here)
                    chosen = canvas.Target(tile.Name, area, tile.Title, () => Enter(tile, area), WiiCue.Open, drag: true);
                float warm = canvas.Warm(tile.Name, chosen);
                bool carried = tile.Name == _lifted;
                using var _ = canvas.Group(at.X, at.Y - (carried ? 8 : 0));
                WiiArt.Tile(Deck, canvas, tile, new Rect2(0, 0, 288, 158), look.Motion == WiiMotion.Always || look.Motion == WiiMotion.Selected && chosen, 4 + 4 * Math.Max(warm, carried ? 1 : 0),
                    carried ? new Color("ff9f2e") : warm > 0.3f ? ink.Accent : ink.Edge);
            }
            if (_tiles.Count == 0)
                canvas.Text(720, 300, T("Esta colección está vacía.", "This collection is empty."), 34, dark ? Colors.White : ink.Soft, WiiAlign.Middle);

            Bar(canvas, dark);
            if (_collection is { } own)
            {
                canvas.Text(720, 634, $"{_page + 1} / {Pages}", 40, Colors.White, WiiAlign.Middle, bold: true);
                canvas.Text(720, 720, own.Title, 40, Colors.White, WiiAlign.Middle, max: 620);
            }
            else
            {
                WiiArt.Clock(canvas, look.Clock24, Deck.Clock, Deck.Still);
                canvas.Text(720, 724, Deck.Day(DateTime.Now), 46, ink.OnBar, WiiAlign.Middle, bold: true);
            }
            canvas.Round("wii", 130, 694, 138, _collection is null ? T("Opciones de Canales", "Channels Options") : T("Volver a las colecciones", "Back to the collections"),
                _collection is null ? () => Deck.Open(new WiiOptions(Deck) { Origin = "wii" }) : Deck.Back, face => face.Text(0, 0, "Wii", 40, ink.Contrast ? Colors.White : new Color("8b9099"), WiiAlign.Middle, bold: true));
            if (_collection is null)
            {
                bool card = canvas.Target("sd", new Rect2(252, 668, 76, 90), T("Colecciones", "Collections"), () => Deck.Open(new WiiCollections(Deck) { Origin = "sd" }));
                WiiArt.Card(canvas, 290, 713, 1 + 0.1f * canvas.Warm("sd", card));
                canvas.Round("mail", 1310, 694, 138, T("Tablón de mensajes", "Message Board"), () => Deck.Open(new WiiBoard(Deck) { Origin = "mail" }), WiiArt.Envelope);
            }
            if (_page < Pages - 1)
                canvas.Arrow("next", true, 1366, 268, T("Página siguiente", "Next page"), () => Turn(1), Deck.Clock);
            if (_page > 0)
                canvas.Arrow("previous", false, 10, 268, T("Página anterior", "Previous page"), () => Turn(-1), Deck.Clock);

            if (mine && _lifted is not null && _byHand && _tiles.Find(tile => tile.Name == _lifted) is { } held)
            {
                using var _ = canvas.Group(_carried.X - 144, _carried.Y - 60);
                canvas.Shadow(new Rect2(0, 0, 288, 158), 22, 20, 0.4f, 12);
                WiiArt.Tile(Deck, canvas, held, new Rect2(0, 0, 288, 158), false, 8, new Color("ff9f2e"));
            }
            else if (look.Names && canvas.Lit && !canvas.Asleep && _tiles.FindIndex(tile => tile.Name == canvas.Selected) is >= 0 and var named && named / 12 == _page && Math.Abs(_at - _page) < 0.05f)
            {
                var at = Place(named) - new Vector2(shift, 0);
                Balloon(canvas, at.X + 144, at.Y + 184, _tiles[named].Title);
            }

            // Carried to a side, the page turns.
            void Edge()
            {
                float x = canvas.MouseAt.X;
                if ((x < 60 || x > 1380) && Math.Abs(_at - _page) < 0.02f && Deck.Clock - _turned > 0.8)
                {
                    _turned = Deck.Clock;
                    Turn(x < 60 ? -1 : 1);
                }
            }
        }

        private double _turned;

        private void Enter(WiiTile tile, Rect2 area)
        {
            if (Deck.Preview)
                return;
            Deck.Open(new WiiInside(Deck, tile.Name, area) { Origin = tile.Name });
        }

        public static void Balloon(WiiCanvas canvas, float x, float y, string text)
        {
            float width = Math.Min(620, WiiCanvas.Width(text, 32) + 76);
            var area = new Rect2(Math.Clamp(x - width / 2, canvas.Full.Position.X + 8, canvas.Full.End.X - width - 8), y - 32, width, 64);
            canvas.Shadow(area, 32, 8, 0.25f, 5);
            canvas.Fill(area, 32, canvas.Ink.Contrast ? Colors.Black : Colors.White);
            canvas.Edge(area.Grow(-2), 30, 4, canvas.Ink.Accent);
            canvas.Text(area.GetCenter().X, y, text, 32, canvas.Ink.Text, WiiAlign.Middle, max: width - 50);
        }

        public static void Empty(WiiCanvas canvas, Vector2 at, bool dark)
        {
            var area = new Rect2(at, new Vector2(288, 158));
            bool contrast = canvas.Ink.Contrast;
            canvas.Fill(area, 22, contrast ? Colors.Black : new Color(dark ? "333335" : "d6d6d8"));
            canvas.Edge(area.Grow(-2), 20, 4, contrast ? new Color("666666") : new Color(dark ? "555555" : "b9babd"));
            canvas.Text(area.GetCenter().X, area.GetCenter().Y, "Wii", 44, contrast ? new Color("666666") : new Color(dark ? "4a4a4c" : "c3c3c6"), WiiAlign.Middle, bold: true);
        }

        private static readonly Vector2[] Curve = Bend(0), Light = Bend(8);
        private static Vector2[] Bend(float down)
        {
            var points = new List<Vector2>();
            void Go(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                for (int step = 0; step <= 24; step++)
                    points.Add(a.BezierInterpolate(b, c, d, step / 24f) + new Vector2(0, 570 + down));
            }
            Go(new(215, 16), new(330, 16), new(350, 102), new(480, 102));
            Go(new(960, 102), new(1090, 102), new(1110, 16), new(1225, 16));
            return [.. points];
        }

        public static void Bar(WiiCanvas canvas, bool dark)
        {
            var ink = canvas.Ink;
            var (left, right, foot) = (canvas.Full.Position.X - 6, canvas.Full.End.X + 6, canvas.Full.End.Y + 6);
            string[] bar = !ink.Contrast && dark ? ["6b6e74", "4b4e54@.5", "33353a"] : ink.Bar;
            canvas.Shape([new(left, 586), .. Curve, new(right, 586), new(right, foot), new(left, foot)], bar);
            canvas.Line([new(left, 594), .. Light, new(right, 594)], 5, new Color(1, 1, 1, ink.Contrast ? 0 : 0.7f));
            canvas.Line([new(left, 586), .. Curve, new(right, 586)], 5, ink.Accent);
        }
    }

    // ---- A channel ------------------------------------------------------------------------------------------------

    /// <summary>A channel open: its presentation over the two buttons.</summary>
    private sealed class WiiInside(WiiDeck deck, string name, Rect2? from = null) : WiiPage(deck)
    {
        private string _name = name;
        private double _since;
        private string _themed = "";
        private double _calm;

        /// <summary>From its square of the menu to the whole screen.</summary>
        public float Zoom { get; set; } = from is null ? 1 : 0;
        private WiiTile Tile => Deck.Tiles.Find(tile => tile.Name == _name) ?? Deck.Tiles[0];
        public override GameEntry? Game => Tile.Game;
        public override string HintKey => _name;
        public override string Spoken => $"{Tile.Title}. {Canvas.SelectedLabel}";
        public override string? ExtraName => Game is not null ? T("Opciones", "Options") : null;
        public override string Music => _name switch { "disc" => WiiSounds.Disc, "music" => WiiSounds.Mii, "videos" => WiiSounds.Photo, "library" => WiiSounds.Shop, _ => WiiSounds.Disc };
        public override Func<WiiDeck, WiiPage> Again()
        {
            string name = _name;
            return deck => new WiiInside(deck, name) { Origin = name };
        }

        public override void Entered()
        {
            Canvas.Choose("start");
            _themed = "";
        }

        public override void Left() => Deck.PlayTheme(null);

        public override void Tick(double delta)
        {
            _since += delta;
            // Its own music waits until the user stays in it.
            if (_themed != _name && (_calm += delta) > 0.5)
            {
                (_themed, _calm) = (_name, 0);
                Deck.PlayTheme(Game);
            }
        }

        public override bool Turn(int step)
        {
            var games = Deck.Tiles.Where(tile => !tile.Own).ToList();
            int at = games.FindIndex(tile => tile.Name == _name);
            if (at < 0 || games.Count < 2)
                return false;
            _name = games[Wrap(at + step, games.Count)].Name;
            (_since, _calm) = (0, 0);
            Deck.PlayTheme(null);
            Canvas.Choose("start");
            return true;
        }

        public override bool Extra()
        {
            if (Game is { } game)
            {
                Deck.Sounds?.Play(WiiCue.Open);
                Deck.Open(new WiiGame(Deck, game));
            }
            return true;
        }

        private void Start()
        {
            switch (_name)
            {
                case "music": Deck.Open(new WiiMusic(Deck)); break;
                case "videos": Deck.Open(new WiiFilms(Deck)); break;
                case "library": Screen.ShowLibrary(Deck.Profile!, returnTo: Deck.Return()); break;
                default:
                    if (Game is { } game)
                        Deck.Launch(game);
                    else
                        Deck.Say(T("Todavía no has jugado a ningún juego.", "You have not played any game yet."));
                    break;
            }
        }

        public void DrawZoomed(WiiCanvas canvas)
        {
            float eased = 1 - MathF.Pow(1 - Math.Clamp(Zoom, 0, 1), 2.6f);
            var small = from ?? new Rect2(576, 326, 288, 158);
            canvas.Asleep = true;
            using var _ = canvas.Group(Mathf.Lerp(small.Position.X, 0, eased), Mathf.Lerp(small.Position.Y, 0, eased), Mathf.Lerp(0.2f, 1, eased), tall: Mathf.Lerp(0.195f, 1, eased), alpha: Math.Min(1, 0.25f + eased * 1.4f));
            Draw(canvas);
        }

        public override void Draw(WiiCanvas canvas)
        {
            var tile = Tile;
            var full = canvas.Full;
            var stage = new Rect2(full.Position.X, full.Position.Y, full.Size.X, 612 - full.Position.Y);
            WiiArt.Banner(Deck, canvas, tile, stage, _since);
            canvas.Foot(610);
            canvas.Pill("menu", 250, 652, 430, 110, T("Canales", "Channels"), 42, () => { if (!Back()) Deck.Close(Deck.Page == this ? 1 : 0); }, WiiCue.Close);
            canvas.Pill("start", 760, 652, 430, 110, T("Comenzar", "Start"), 42, Start, WiiCue.Big);
            if (Game is not null)
                canvas.Round("options", 1330, 707, 84, T("Opciones del juego", "Game options"), () => Extra(), face =>
                {
                    foreach (int dot in new[] { -1, 0, 1 })
                        face.Dot(dot * 16, 0, 5.5f, canvas.Ink.Contrast ? Colors.White : new Color("8b9099"));
                });
            if (!tile.Own)
            {
                canvas.Arrow("previous", false, full.Position.X + 36, 250, T("Canal anterior", "Previous channel"), () => Turn(-1), Deck.Clock);
                canvas.Arrow("next", true, full.End.X - 100, 250, T("Canal siguiente", "Next channel"), () => Turn(1), Deck.Clock);
            }
        }
    }
}
