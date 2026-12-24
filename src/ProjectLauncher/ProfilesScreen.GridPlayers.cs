using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid's dark cinema for the trailers (2026-12-20), which starts nothing on its own, and the pieces it shares with the
/// music panel.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Shoulders and triggers inside the music panel: songs and volume.</summary>
    private sealed partial class GridShoulders : Control
    {
        public Action<int>? Song { get; set; }
        /// <summary>With tabs, LB, RB, Q and E go along them and the song keeps only Page Up and Page Down.</summary>
        public Action<int>? Tab { get; set; }
        public Action<int>? Volume { get; set; }

        public override void _Input(InputEvent input)
        {
            if (!IsVisibleInTree() || !input.IsPressed() || input.IsEcho())
                return;
            int tab = Tab is null ? 0 : input switch
            {
                InputEventJoypadButton { ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Keycode: Key.Q } => -1,
                InputEventJoypadButton { ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Keycode: Key.E } => 1,
                _ => 0
            };
            if (tab != 0)
            {
                Tab!(tab);
                GetViewport().SetInputAsHandled();
                return;
            }
            int song = input switch
            {
                InputEventJoypadButton { ButtonIndex: JoyButton.LeftShoulder } or InputEventKey { Keycode: Key.Pageup } => -1,
                InputEventJoypadButton { ButtonIndex: JoyButton.RightShoulder } or InputEventKey { Keycode: Key.Pagedown } => 1,
                _ => 0
            };
            int volume = input switch
            {
                InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft, AxisValue: > 0.6f } or InputEventKey { Keycode: Key.Minus } => -1,
                InputEventJoypadMotion { Axis: JoyAxis.TriggerRight, AxisValue: > 0.6f } or InputEventKey { Keycode: Key.Equal } => 1,
                _ => 0
            };
            if (song != 0)
                Song?.Invoke(song);
            else if (volume != 0)
                Volume?.Invoke(volume);
            else
                return;
            GetViewport().SetInputAsHandled();
        }
    }

    private Label GridPlayerLabel(string text, int size, Color colour, int weight = 700)
    {
        var label = new Label { Text = text, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", GridFont(weight));
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        return label;
    }

    private Button GridPlayerButton(string name, string text, bool primary = false, bool dark = false)
    {
        var button = new Button { Name = name, Text = text, AccessibilityName = text, Alignment = HorizontalAlignment.Left };
        var fill = primary ? GridKit.Accent : dark ? new Color(1, 1, 1, 0.08f) : new Color("f2f5fb");
        button.AddThemeStyleboxOverride("normal", GridKit.Box(fill, 14, 0, null, 10, 0));
        button.AddThemeStyleboxOverride("hover", GridKit.Box(primary ? fill.Lightened(0.1f) : dark ? new Color(1, 1, 1, 0.16f) : Colors.White, 14, 0, null, 10, 0));
        button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Accent, 14, 0, null, 10, 0));
        button.AddThemeStyleboxOverride("focus", GridKit.Focus(14, 10));
        var ink = primary ? GridKit.OnAccent : dark ? Colors.White : GridKit.Ink;
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(colour, colour.Contains("pressed") ? GridKit.OnAccent : ink);
        button.AddThemeFontOverride("font", GridFont(700));
        button.AddThemeFontSizeOverride("font_size", GridPx(18));
        return button;
    }

    private int GridPx(float value) => LibraryPx(value);

    private static string Clock(long milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    // ── Cinema ───────────────────────────────────────────────────────────────

    /// <summary>
    /// The trailers' cinema: the game's trailers at the right with Jugar, the library's trailers below, and the picture
    /// in the middle. Nothing plays until the user confirms one; the music pauses while it does (the player handles it).
    /// </summary>
    private void ShowGridCinema(LauncherProfile profile, GameEntry? game, Control opener, Action closed, Action<GameEntry> launch)
    {
        var previousBack = _back;
        var previousOptions = _viewOptions;
        var everything = _database.Videos.All();
        var library = _database.Library.ListAll(profile.Id).ToDictionary(entry => entry.Id);
        var own = game is null ? [] : _database.Videos.List(game.Id);
        // Without trailers of its own, the cinema starts with the library's.
        if (own.Count == 0)
            own = [.. everything.Where(video => library.ContainsKey(video.GameId)).Take(1)];
        var current = own.FirstOrDefault();
        var shown = current is not null && library.TryGetValue(current.GameId, out var owner) ? owner : game;

        var layer = new CanvasLayer { Name = "GridCinemaLayer", Layer = 32 };
        AddChild(layer);
        var root = new Control { Name = "GridCinema" };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);
        var backdrop = new ColorRect { Color = new Color("07080c") };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(backdrop);
        var stage = new PanelContainer { Name = "GridCinemaStage" };
        stage.AddThemeStyleboxOverride("panel", GridKit.Box(new Color("111319"), 14, 0, null, 0));
        root.AddChild(stage);
        var stageColumn = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        stage.AddChild(stageColumn);
        var stageTitle = GridPlayerLabel("", GridPx(30), Colors.White, 800);
        stageTitle.HorizontalAlignment = HorizontalAlignment.Center;
        stageColumn.AddChild(stageTitle);
        var stageCaption = GridPlayerLabel("", GridPx(18), new Color(1, 1, 1, 0.65f), 600);
        stageCaption.HorizontalAlignment = HorizontalAlignment.Center;
        stageColumn.AddChild(stageCaption);
        var watch = GridPlayerButton("GridCinemaWatch", "▶  " + T("Ver tráiler", "Watch trailer"), primary: true);
        watch.Alignment = HorizontalAlignment.Center;
        watch.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        stageColumn.AddChild(watch);

        var side = new VBoxContainer { Name = "GridCinemaSide" };
        side.AddThemeConstantOverride("separation", GridPx(8));
        root.AddChild(side);
        var shelf = new HBoxContainer { Name = "GridCinemaLibrary" };
        shelf.AddThemeConstantOverride("separation", GridPx(10));
        var shelfScroll = new ScrollContainer { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        shelfScroll.AddChild(shelf);
        root.AddChild(shelfScroll);
        var shelfTitle = GridPlayerLabel(T("TRÁILERES DE TU BIBLIOTECA", "TRAILERS IN YOUR LIBRARY"), GridPx(15), new Color(1, 1, 1, 0.7f), 800);
        root.AddChild(shelfTitle);
        var hint = GridPlayerLabel(T("A Ver · Y Jugar · B Cerrar", "A Watch · Y Play · B Close"), GridPx(15), new Color(1, 1, 1, 0.55f), 600);
        root.AddChild(hint);
        bool open = true;

        var sideButtons = new List<Button>();
        var shelfButtons = new List<Button>();
        Button? play = null;

        void Select(GameVideo? video)
        {
            current = video;
            shown = video is not null && library.TryGetValue(video.GameId, out var entry) ? entry : game;
            stageTitle.Text = shown?.Title ?? T("Sin tráileres", "No trailers");
            stageCaption.Text = video is null ? T("Añade tráileres desde las opciones del juego → Vídeos.", "Add trailers from the game's options → Videos.")
                : $"{video.Title}" + (video.DurationMs > 0 ? $" · {Clock(video.DurationMs)}" : "");
            watch.Visible = video is not null;
            BuildSide();
        }

        void BuildSide()
        {
            foreach (var child in side.GetChildren())
            {
                side.RemoveChild(child);
                child.QueueFree();
            }
            sideButtons.Clear();
            side.AddChild(GridPlayerLabel(T("DE ESTE JUEGO", "FROM THIS GAME"), GridPx(15), new Color(1, 1, 1, 0.7f), 800));
            var mine = shown is null ? [] : _database.Videos.List(shown.Id);
            foreach (var video in mine.Take(8))
            {
                var chosen = video;
                var row = GridPlayerButton($"GridCinemaVideo{video.Id}", (video.Id == current?.Id ? "▶  " : "") + video.Title + (video.DurationMs > 0 ? $"  {Clock(video.DurationMs)}" : ""), dark: true);
                row.Pressed += () => Watch(chosen);
                side.AddChild(row);
                sideButtons.Add(row);
            }
            play = null;
            if (shown is { } playable && playable.Id > 0)
            {
                play = GridPlayerButton("GridCinemaPlay", "▶  " + T("Jugar", "Play"), primary: true);
                play.Alignment = HorizontalAlignment.Center;
                play.Pressed += () =>
                {
                    Close(false);
                    launch(playable);
                };
                side.AddChild(play);
                sideButtons.Add(play);
            }
            side.AddChild(GridPlayerLabel(T("El tráiler nunca empieza solo.", "Trailers never start on their own."), GridPx(13), new Color(1, 1, 1, 0.5f), 600));
            Link();
        }

        foreach (var video in everything.Where(video => library.ContainsKey(video.GameId)).DistinctBy(video => video.GameId).Take(24))
        {
            var chosen = video;
            var button = GridPlayerButton($"GridCinemaShelf{video.Id}", library[video.GameId].Title + (video.DurationMs > 0 ? $"\n{Clock(video.DurationMs)}" : ""), dark: true);
            button.CustomMinimumSize = new Vector2(GridPx(220), GridPx(84));
            button.Pressed += () =>
            {
                Select(chosen);
                watch.GrabFocus();
            };
            shelf.AddChild(button);
            shelfButtons.Add(button);
        }

        void Link()
        {
            var stageButton = (Control)watch;
            if (sideButtons.Count > 0)
            {
                watch.FocusNeighborRight = watch.GetPathTo(sideButtons[0]);
                foreach (var button in sideButtons)
                    button.FocusNeighborLeft = button.GetPathTo(stageButton);
                for (int index = 0; index < sideButtons.Count; index++)
                {
                    sideButtons[index].FocusNeighborTop = sideButtons[index].GetPathTo(sideButtons[Math.Max(0, index - 1)]);
                    sideButtons[index].FocusNeighborBottom = index + 1 < sideButtons.Count ? sideButtons[index].GetPathTo(sideButtons[index + 1])
                        : shelfButtons.Count > 0 ? sideButtons[index].GetPathTo(shelfButtons[0]) : new NodePath(".");
                }
            }
            if (shelfButtons.Count > 0)
            {
                watch.FocusNeighborBottom = watch.GetPathTo(shelfButtons[0]);
                foreach (var button in shelfButtons)
                    button.FocusNeighborTop = button.GetPathTo(stageButton);
            }
        }

        void Watch(GameVideo video)
        {
            Select(video);
            PlayVideo(profile, video, VideoSurface.Embedded, watch, region: () => stage.GetGlobalRect(), closed: () =>
            {
                if (open && IsInstanceValid(watch))
                {
                    _back = () => Close(true);
                    watch.GrabFocus();
                }
            });
        }

        void Place()
        {
            var size = GetViewportRect().Size;
            float margin = GridPx(36), sideWidth = Mathf.Min(size.X * 0.24f, GridPx(420)), shelfHeight = GridPx(96);
            stage.Position = new Vector2(margin, margin);
            stage.Size = new Vector2(size.X - margin * 3 - sideWidth, size.Y - margin * 4 - shelfHeight - GridPx(30));
            side.Position = new Vector2(size.X - margin - sideWidth, margin);
            side.Size = new Vector2(sideWidth, stage.Size.Y);
            shelfTitle.Position = new Vector2(margin, stage.Position.Y + stage.Size.Y + margin * 0.6f);
            shelfScroll.Position = new Vector2(margin, shelfTitle.Position.Y + GridPx(28));
            shelfScroll.Size = new Vector2(size.X - margin * 2, shelfHeight);
            hint.Position = new Vector2(margin, size.Y - margin);
        }

        void Close(bool returnToGrid)
        {
            if (!open)
                return;
            open = false;
            GetViewport().SizeChanged -= Place;
            _back = previousBack;
            _viewOptions = previousOptions;
            layer.QueueFree();
            if (returnToGrid)
            {
                if (IsInstanceValid(opener) && opener.IsVisibleInTree())
                    opener.GrabFocus();
                else
                    closed();
            }
            RefreshInputHints();
        }

        watch.Pressed += () =>
        {
            if (current is not null)
                Watch(current);
        };
        // Y plays the game shown, as in the hints.
        _viewOptions = _ => play?.EmitSignal(BaseButton.SignalName.Pressed);
        _back = () => Close(true);
        GetViewport().SizeChanged += Place;
        Place();
        Select(current);
        Callable.From(() =>
        {
            if (watch.Visible)
                watch.GrabFocus();
            else if (shelfButtons.FirstOrDefault() is { } first)
                first.GrabFocus();
            else if (play is not null)
                play.GrabFocus();
        }).CallDeferred();
    }
}
