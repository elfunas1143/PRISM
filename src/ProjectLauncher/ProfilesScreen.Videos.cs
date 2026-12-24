using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Videos of a game, shared by every interface: the list of a game's trailers, advertisements, interviews,
/// documentaries and developer diaries, the YouTube search that leaves gameplay out, manual links and local files,
/// offline copies, and the player. The player opens in a window or full screen (Grid), inside the layout or full
/// screen (XMB), or on the Shelf television, and always pauses the music until it closes.
/// </summary>
public partial class ProfilesScreen
{
    private LauncherVideo _video = null!;
    public const string XmbVideosKey = "video:games";

    /// <summary>Where the player shows the picture.</summary>
    private enum VideoSurface
    {
        /// <summary>A window over the interface (the Grid's default).</summary>
        Window,
        FullScreen,
        /// <summary>Inside a region of the interface (the XMB stage).</summary>
        Embedded,
        /// <summary>On the Shelf television; only the controls float over the room, beside it.</summary>
        Television
    }

    /// <summary>Seconds without input before the player's controls fade away over the television or full screen.</summary>
    private const double VideoControlsHideSeconds = 3;
    /// <summary>Seconds without input before the Shelf's turntable hides its cards and hints (2026-12-14).</summary>
    private const double ShelfIdleSeconds = 5;
    /// <summary>When the user last pressed or moved anything, for the player's controls.</summary>
    private ulong _lastInputMs;

    private void InitializeVideos()
    {
        _video = new LauncherVideo { Name = "LauncherVideo" };
        AddChild(_video);
        _video.Started += () =>
        {
            // A preview behind the XMB's menu has no sound: the music goes on.
            if (!_video.Silent)
                _music.SuspendForVideo();
        };
        _video.Stopped += () => _music.ResumeAfterVideo();
        _video.Resolve = (id, height, token) => YouTube.Backend.ResolveVideoAsync(id, height, token);
    }

    private string VideoKindName(VideoKind kind) => kind switch
    {
        VideoKind.Trailer => T("Tráiler", "Trailer"),
        VideoKind.Advertisement => T("Anuncio", "Advertisement"),
        VideoKind.Interview => T("Entrevista", "Interview"),
        VideoKind.Documentary => T("Documental", "Documentary"),
        VideoKind.DevDiary => T("Diario de desarrollo", "Developer diary"),
        _ => T("Otro", "Other")
    };

    private string VideoWhere(GameVideo video) => !video.IsYouTube ? T("archivo local", "local file")
        : video.Downloaded ? T("YouTube · descargado", "YouTube · downloaded") : "YouTube";

    private void DeleteVideoFiles(IEnumerable<string> files)
    {
        string root = Path.GetFullPath(Path.Combine(_dataDirectory, "video-downloads")) + Path.DirectorySeparatorChar;
        foreach (string file in files)
        {
            // Only copies the launcher downloaded are deleted.
            if (!Path.GetFullPath(file).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                continue;
            try { File.Delete(file); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { GD.Print($"A video copy could not be deleted: {error.Message}"); }
        }
    }

    private static Texture2D? VideoThumbnail(byte[]? bytes, int width = 128)
    {
        if (bytes is not { Length: > 0 })
            return null;
        var image = new Image();
        var loaded = YouTubeMusic.ImageExtension(bytes) switch
        {
            ".jpg" => image.LoadJpgFromBuffer(bytes),
            ".png" => image.LoadPngFromBuffer(bytes),
            ".webp" => image.LoadWebpFromBuffer(bytes),
            _ => Error.FileUnrecognized
        };
        if (loaded != Error.Ok)
            return null;
        if (image.GetWidth() > width)
            image.Resize(width, Math.Max(1, image.GetHeight() * width / image.GetWidth()), Image.Interpolation.Bilinear);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    // ---- Search --------------------------------------------------------------------------------------------------

    /// <summary>
    /// The Shelf television's "Add a trailer": chooses the game of the library (filtered as the user types, the game
    /// selected in the bookcase first) and opens its YouTube search. Back, here or after adding, runs <paramref name="returnTo"/>.
    /// </summary>
    private void ShowTrailerGamePicker(LauncherProfile active, GameEntry? selected, Action returnTo)
    {
        var counts = _database.Videos.Counts();
        ShowGamePicker(active, new GamePicker("TrailerGame", T("Añadir un tráiler", "Add a trailer"), T("Elige el juego", "Choose the game"), T("Buscar sus tráilers", "Find its trailers"), "search",
            game => counts.TryGetValue(game.Id, out int count) && count > 0 ? T($"Ya tiene {count} {(count == 1 ? "vídeo" : "vídeos")}", $"It already has {count} {(count == 1 ? "video" : "videos")}")
                : T("Todavía no tiene vídeos", "It has no videos yet"),
            game => ShowVideoSearch(active, game, returnTo)), selected, returnTo);
    }

    /// <summary>What a game is chosen for: the names of its controls, its texts and what happens with the one chosen.</summary>
    private sealed record GamePicker(string Name, string Title, string About, string Action, string Icon, Func<GameEntry, string> State, Action<GameEntry> Chosen);

    /// <summary>
    /// Chooses a game of the library by its cover (look «Vitrina» of the canvas approved 2026-12-24): the one selected, large
    /// in the violet panel, and the rest in five columns with a filter.
    /// </summary>
    private void ShowGamePicker(LauncherProfile active, GamePicker what, GameEntry? selected, Action returnTo)
    {
        var (ui, board) = BeginPrism(what.Name + "Picker", returnTo, active: active, hintBottom: 26);
        var page = LayPrismPage(ui, board, what.Title, what.About, what.Name);
        var games = _library.ListAll(active.Id).OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(game => game.Platform, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (selected is not null && games.FindIndex(game => game.Id == selected.Id) is int at and > 0)
        {
            var first = games[at];
            games.RemoveAt(at);
            games.Insert(0, first);
        }

        var card = ui.Column(16, what.Name + "Card");
        page.Side.AddChild(card);
        var title = ui.Label("", 27, 700, line: 35, wrap: true, align: HorizontalAlignment.Center, name: what.Name + "Title");
        var state = ui.Label("", 19, 400, ui.Soft, 28, wrap: true, align: HorizontalAlignment.Center, name: what.Name + "State");
        page.Side.AddChild(PrismUi.Spring(vertical: true));
        var choose = WideButton(ui, what.Name + "Choose", what.Action, what.Icon, PrismButton.Main, 64);
        page.Side.AddChild(choose);
        var back = WideButton(ui, what.Name + "Back", T("Volver", "Back"), "prism-back");
        back.Pressed += () => _back!();
        page.Side.AddChild(back);

        var top = ui.Row(16);
        page.Main.AddChild(top);
        var query = ui.Input(what.Name + "Query", placeholder: T("Filtrar por nombre o consola", "Filter by name or console"), height: 58, padLeft: 54);
        var glass = ui.Icon("search", 22, ui.Main);
        query.AddChild(glass);
        glass.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft);
        glass.OffsetLeft = ui.Px(20);
        glass.OffsetRight = ui.Px(42);
        SetWide(query);
        top.AddChild(query);
        var status = ui.Label("", 18, 400, ui.Dim, name: what.Name + "Status");
        top.AddChild(status);
        var scroll = ui.Scroll(what.Name + "Scroll");
        page.Main.AddChild(ScrollRoom(ui, scroll));
        var grid = PrismGrid(ui, what.Name + "s", 5, 24);
        var inset = ui.Inset(grid, 8, 8, 8, 8);
        SetWide(inset);
        scroll.AddChild(inset);
        var shown = new List<(GameEntry Game, PrismCard Tile, Label Name)>();
        GameEntry? chosen = null;
        const int pageSize = 60;
        query.TextChanged += _ => Filter();
        query.TextSubmitted += _ => shown.FirstOrDefault().Tile?.GrabFocus();
        choose.Pressed += () =>
        {
            if (chosen is not null)
                what.Chosen(chosen);
        };
        Filter();
        ((Control?)shown.FirstOrDefault().Tile ?? query).GrabFocus();
        RefreshInputHints();

        void Filter()
        {
            string text = SoundtrackQueries.Normalize(query.Text);
            var found = text.Length == 0 ? games : games.Where(game => SoundtrackQueries.Normalize(game.Title + " " + game.Platform).Contains(text, StringComparison.Ordinal)).ToList();
            Empty(grid);
            shown.Clear();
            Add(found, 0);
            Select(found.FirstOrDefault());
            status.Text = games.Count == 0 ? T("Tu biblioteca no tiene juegos todavía", "Your library has no games yet") : found.Count == 0 ? T("Ningún juego coincide", "No game matches")
                : found.Count == 1 ? T("1 juego", "1 game") : T($"{found.Count} juegos", $"{found.Count} games");
            choose.Disabled = found.Count == 0;
            Wire();
        }

        // The covers come in groups as the selection goes down, so a large library opens as quickly as a small one.
        void Add(List<GameEntry> found, int from)
        {
            foreach (var game in found.Skip(from).Take(pageSize))
            {
                var tile = new PrismCard($"{what.Name}{shown.Count}") { AccessibilityName = game.Title, SizeFlagsHorizontal = SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.ShrinkBegin };
                tile.CustomMinimumSize = ui.V(200, 0);
                ui.Paint(tile, Colors.Transparent, null, ui.Text, 14, 0);
                var stack = ui.Column(10);
                tile.Content.AddChild(stack);
                stack.AddChild(GamePicture(ui, game.Id, 200, 298, 12, 420));
                var name = ui.Label(game.Title, 18, 500, line: 24, cut: true);
                stack.AddChild(name);
                int index = shown.Count;
                tile.FocusEntered += () =>
                {
                    Select(game);
                    if (index >= shown.Count - 10 && shown.Count < found.Count)
                    {
                        Add(found, shown.Count);
                        Wire();
                    }
                };
                tile.Pressed += () => what.Chosen(game);
                grid.AddChild(tile);
                shown.Add((game, tile, name));
            }
            for (int blank = shown.Count; blank < 5; blank++)
                grid.AddChild(new Control { CustomMinimumSize = ui.V(200, 0), MouseFilter = MouseFilterEnum.Ignore });
        }

        void Select(GameEntry? game)
        {
            if (chosen == game && card.GetChildCount() > 0)
                return;
            chosen = game;
            card.GetChildren().ToList().ForEach(child =>
            {
                card.RemoveChild(child);
                if (child != title && child != state)
                    child.QueueFree();
            });
            foreach (var (each, _, name) in shown)
                ui.Style(name, 18, each == game ? 700 : 500, 24);
            if (game is null)
                return;
            var picture = GamePicture(ui, game.Id, 270, 402, 14, 640);
            picture.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            card.AddChild(picture);
            (title.Text, state.Text) = (game.Title, what.State(game));
            card.AddChild(title);
            card.AddChild(state);
        }

        void Wire()
        {
            var rows = shown.Select(item => (Control)item.Tile).Chunk(5).Select(row => (IReadOnlyList<Control>)row).ToList();
            SetFocusRows(null, [[query], .. rows, choose.Disabled ? [back] : [choose, back]]);
            LinkPanel(choose.Disabled ? [back] : [choose, back], () => choose.Disabled ? back : choose, rows);
        }
    }

    // ---- Player --------------------------------------------------------------------------------------------------

    /// <summary>
    /// Plays a video. Back stops it; at its end the player closes and the interface returns to the selected game.
    /// <paramref name="region"/> gives the XMB stage for the embedded surface, and <paramref name="television"/> receives
    /// the picture for the Shelf television (null when the player closes).
    /// </summary>
    private void PlayVideo(LauncherProfile active, GameVideo video, VideoSurface surface, Control? opener, Func<Rect2>? region = null,
        Action<Texture2D?>? television = null, Action? closed = null, bool rememberGrid = false)
    {
        var preferences = _database.GetVideoPreferences(active.Id);
        var previousBack = _back;
        var previousInspect = _inspect;
        var previousOptions = _viewOptions;
        bool previousShortcut = _interfaceShortcut;
        var focus = GetViewport().GuiGetFocusOwner() ?? opener;
        var original = surface;
        bool open = true;
        var layer = new CanvasLayer { Name = "VideoPlayerLayer", Layer = 40 };
        AddChild(layer);
        var root = new Control { Name = "VideoPlayer", MouseFilter = MouseFilterEnum.Ignore };
        layer.AddChild(root);
        var backdrop = new ColorRect { Name = "VideoBackdrop", Color = new Color(0, 0, 0, 0.78f) };
        root.AddChild(backdrop);
        var frame = new PanelContainer { Name = "VideoFrame" };
        var frameStyle = new StyleBoxFlat { BgColor = new Color(0.03f, 0.03f, 0.04f, 0.92f), ContentMarginLeft = 10, ContentMarginRight = 10,
            ContentMarginTop = 8, ContentMarginBottom = 8 };
        frameStyle.SetCornerRadiusAll(8);
        frame.AddThemeStyleboxOverride("panel", frameStyle);
        root.AddChild(frame);
        var column = new VBoxContainer();
        frame.AddChild(column);
        var heading = new Label { Name = "VideoTitle", Text = video.Title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        column.AddChild(heading);
        var picture = new TextureRect
        {
            Name = "VideoPicture", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(160, 90), MouseFilter = MouseFilterEnum.Stop
        };
        column.AddChild(picture);
        var status = new Label { Name = "VideoStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(status);
        var progress = new HSlider { Name = "VideoProgress", MinValue = 0, MaxValue = 1, Step = 0.001, FocusMode = FocusModeEnum.None,
            AccessibilityName = T("Posición", "Position") };
        column.AddChild(progress);
        // The controls wrap onto a second line in a narrow panel, such as the one beside the Shelf's television.
        var controls = new HFlowContainer { Name = "VideoControls" };
        column.AddChild(controls);
        Button Control(string name, string text, string tip, Action pressed)
        {
            var button = new Button { Name = name, Text = text, TooltipText = tip, AccessibilityName = tip };
            button.Pressed += pressed;
            controls.AddChild(button);
            return button;
        }
        Button full = null!;
        Label time = null!;
        bool dragging = false, ended = false;
        float chrome = 1;
        Button toggle = null!;
        toggle = Control("VideoToggle", "⏸", T("Pausa o reproducir", "Pause or play"), TogglePlay);
        Control("VideoBack10", "⏪ 10 s", T("Atrás 10 segundos", "Back 10 seconds"), () => _video.SeekBy(-10_000));
        Control("VideoForward10", "10 s ⏩", T("Adelante 10 segundos", "Forward 10 seconds"), () => _video.SeekBy(10_000));
        full = Control("VideoFullScreen", "⛶", T("Pantalla completa", "Full screen"), () => SetSurface(surface == VideoSurface.FullScreen ? original : VideoSurface.FullScreen));
        Control("VideoStop", "⏹", T("Detener y volver", "Stop and return"), () => Close());
        time = new Label { Name = "VideoTime", SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right };
        controls.AddChild(time);
        progress.DragStarted += () => dragging = true;
        progress.DragEnded += changed =>
        {
            dragging = false;
            if (_video.LengthMs > 0)
                _video.SeekBy((long)(progress.Value * _video.LengthMs) - _video.PositionMs);
        };
        picture.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            {
                if (click.DoubleClick)
                    full.EmitSignal(BaseButton.SignalName.Pressed);
                else
                    TogglePlay();
                picture.AcceptEvent();
            }
        };

        _back = Close;
        _inspect = null;
        _viewOptions = null;
        _interfaceShortcut = false;
        _video.Volume = preferences.Volume;
        _video.Changed += Changed;
        _video.Finished += Ended;
        GetViewport().SizeChanged += Layout;
        GetTree().ProcessFrame += Tick;
        SetSurface(surface);
        _video.Play(video, preferences.Height);
        toggle.GrabFocus();
        GD.Print($"Video player opened: {surface}");
        return;

        // R11: at the end the player stays; Confirm plays the video again.
        void TogglePlay()
        {
            if (!ended)
            {
                _video.Toggle();
                return;
            }
            ended = false;
            _video.Play(video, preferences.Height);
            Changed();
        }

        // The controls fade away after a while without input, except in the window, where the picture is framed anyway.
        void Chrome(float alpha)
        {
            if (Math.Abs(chrome - alpha) < 0.001f)
                return;
            chrome = alpha;
            foreach (var part in new CanvasItem[] { heading, status, progress, controls })
                part.Modulate = part.Modulate with { A = alpha };
            frame.SelfModulate = frame.SelfModulate with { A = picture.Visible ? 1 : alpha };
        }

        void SetSurface(VideoSurface next)
        {
            surface = next;
            full.Text = surface == VideoSurface.FullScreen ? "🗗" : "⛶";
            full.TooltipText = surface == VideoSurface.FullScreen ? T("Salir de pantalla completa", "Leave full screen") : T("Pantalla completa", "Full screen");
            backdrop.Visible = surface is VideoSurface.Window or VideoSurface.FullScreen;
            backdrop.Color = surface == VideoSurface.FullScreen ? Colors.Black : new Color(0, 0, 0, 0.78f);
            backdrop.MouseFilter = backdrop.Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            bool outside = surface == VideoSurface.Television;
            picture.Visible = !outside;
            heading.Visible = surface != VideoSurface.FullScreen;
            television?.Invoke(outside ? _video.Texture : null);
            chrome = -1;
            Chrome(1);
            Layout();
        }

        void Layout()
        {
            if (!IsInstanceValid(root))
                return;
            var size = GetViewport().GetVisibleRect().Size;
            root.Size = size;
            backdrop.Size = size;
            Rect2 area = surface switch
            {
                VideoSurface.FullScreen => new Rect2(Vector2.Zero, size),
                VideoSurface.Embedded when region?.Invoke() is { } stage && stage.Size.X > 100 && stage.Size.Y > 80 => stage,
                // Beside the television when the Shelf says where; otherwise along the bottom.
                VideoSurface.Television when region?.Invoke() is { } beside && beside.Size.X > 100 => beside,
                VideoSurface.Television => new Rect2(new Vector2(size.X * 0.2f, size.Y - 120), new Vector2(size.X * 0.6f, 110)),
                _ => new Rect2(size * 0.12f, size * 0.76f)
            };
            frame.Position = area.Position;
            frame.Size = area.Size;
            frame.CustomMinimumSize = Vector2.Zero;
        }

        void Changed()
        {
            if (!IsInstanceValid(root))
                return;
            picture.Texture = _video.Texture;
            if (surface == VideoSurface.Television)
                television?.Invoke(_video.Texture);
            toggle.Text = ended ? "↻" : _video.Playing || _video.Loading ? "⏸" : "▶";
            toggle.TooltipText = ended ? T("Ver de nuevo", "Watch again") : T("Pausa o reproducir", "Pause or play");
            status.Text = _video.Error is { } error
                ? error switch
                {
                    "missing" => T("El archivo del vídeo ya no existe.", "The video file no longer exists."),
                    "unavailable" or "decoder" => T("No se pudo reproducir el vídeo.", "The video could not be played."),
                    _ => T($"No se pudo reproducir el vídeo: {error}", $"The video could not be played: {error}")
                }
                : ended ? T("Terminado · Confirmar para verlo de nuevo", "Finished · Confirm to watch it again")
                : _video.Loading ? T("Cargando…", "Loading…")
                : _video.Local ? VideoKindName(video.Kind)
                : $"{VideoKindName(video.Kind)} · YouTube · {VideoQuality.Describe(_video.Height)}";
        }

        void Tick()
        {
            if (!IsInstanceValid(root) || !open)
                return;
            long length = _video.LengthMs;
            if (!dragging)
                progress.Value = length > 0 ? Math.Clamp(_video.PositionMs / (double)length, 0, 1) : 0;
            time.Text = $"{MusicTime(_video.PositionMs)} / {MusicTime(length)}";
            bool hides = surface is VideoSurface.Television or VideoSurface.FullScreen;
            bool idle = Time.GetTicksMsec() - _lastInputMs > VideoControlsHideSeconds * 1000;
            Chrome(hides && idle && _video.Playing ? 0 : 1);
        }

        void Ended()
        {
            // R11: the player stays on its last picture; the music that paused for the video continues.
            GD.Print("Video finished; the player stays.");
            ended = true;
            _music.ResumeAfterVideo();
            Changed();
            Chrome(1);
            if (IsInstanceValid(toggle) && toggle.IsInsideTree())
                toggle.GrabFocus();
        }

        void Close()
        {
            if (!open)
                return;
            open = false;
            _video.Changed -= Changed;
            _video.Finished -= Ended;
            GetViewport().SizeChanged -= Layout;
            GetTree().ProcessFrame -= Tick;
            double measured = _video.Local ? 0 : _video.MeasuredBitsPerSecond;
            _video.Stop();
            television?.Invoke(null);
            var saved = _database.GetVideoPreferences(active.Id);
            if (measured > 0)
                saved = saved with { MeasuredBitsPerSecond = measured };
            // The full-screen choice is remembered per interface.
            if (rememberGrid)
                saved = saved with { GridFullScreen = surface == VideoSurface.FullScreen };
            _database.SaveVideoPreferences(active.Id, saved);
            layer.QueueFree();
            _back = previousBack;
            _inspect = previousInspect;
            _viewOptions = previousOptions;
            _interfaceShortcut = previousShortcut;
            GD.Print("Video player closed.");
            if (focus is not null && IsInstanceValid(focus) && focus.IsInsideTree())
                focus.GrabFocus();
            closed?.Invoke();
        }
    }
}
