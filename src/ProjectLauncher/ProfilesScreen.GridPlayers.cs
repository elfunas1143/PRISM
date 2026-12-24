using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid's videos, which start nothing on their own, and the pieces of its music panel.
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

    // ── Videos ───────────────────────────────────────────────────────────────

    /// <summary>
    /// The Grid's videos (look «Proyección» of the canvas approved 2026-12-24): the artwork of the game across the screen
    /// with the chosen video, its videos in a row and, under them, one game of the library after another. Nothing plays
    /// until the user confirms one, which fills the screen; the music pauses while it does (the player handles it).
    /// </summary>
    private void ShowGridCinema(LauncherProfile profile, GameEntry? game, Control opener, Action closed, Action<GameEntry> launch)
    {
        var (previousBack, previousOptions, previousInspect, previousShortcut) = (_back, _viewOptions, _inspect, _interfaceShortcut);
        var under = _interfaceBrowser;
        var library = _database.Library.ListAll(profile.Id).ToDictionary(entry => entry.Id);
        // Opened with no game selected, it starts with the first one that has videos.
        var shown = game ?? _database.Videos.All().Select(video => library.GetValueOrDefault(video.GameId)).FirstOrDefault(entry => entry is not null);
        GameVideo? current = null;
        bool open = true;
        Button? main = null, play = null;
        var ui = NewPrism();
        var layer = new CanvasLayer { Name = "GridCinemaLayer", Layer = 32 };
        AddChild(layer);
        var root = new Control { Name = "GridCinema", MouseFilter = MouseFilterEnum.Stop, Theme = ui.Theme(Theme) };
        layer.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var stage = new PrismStage(ui);
        root.AddChild(stage);
        stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var board = stage.Board;

        // ---- The artwork, darker where the texts are ----
        var art = new PrismPicture(ui, null, 100, 650, 0, ui.PanelMid) { Name = "GridCinemaArt" };
        ui.Pin(board, art, 0, 0, 0, null);
        TextureRect Shade(Vector2 to, float[] offsets, Color[] colors)
        {
            var shade = new TextureRect
            {
                Texture = new GradientTexture2D { Gradient = new Gradient { Offsets = offsets, Colors = colors }, FillFrom = Vector2.Zero, FillTo = to, Width = 256, Height = 256 },
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
                CustomMinimumSize = ui.V(100, 652)
            };
            ui.Pin(board, shade, 0, 0, 0, null);
            return shade;
        }
        float dark = ui.Contrast ? 0.96f : 0.9f;
        Shade(new Vector2(1, 0), [0, 0.7f], [ui.Back with { A = dark }, ui.Back with { A = ui.Contrast ? 0.6f : 0.25f }]);
        Shade(new Vector2(0, 1), [0.45f, 1], [ui.Back with { A = 0 }, ui.Back]);
        var content = new Control { Name = "GridCinemaContent", MouseFilter = MouseFilterEnum.Pass };
        board.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // ---- The keys, with the symbols of the device in use ----
        var hints = PrismHintRow(ui, "GridCinemaHints");
        ui.Pin(board, hints, 72, null, 72, 32);
        var keys = (InputKind)(-1);
        var clock = new Godot.Timer { WaitTime = 0.12, Autostart = true };
        root.AddChild(clock);
        clock.Timeout += () =>
        {
            // Another interface took the place of the Grid: this one leaves with it.
            if (_interfaceBrowser != under)
                Close(false);
            else
                Keys();
        };

        Show(shown, null);
        _inspect = null;
        _interfaceShortcut = false;
        // Y plays the game shown, as in the hints.
        _viewOptions = _ => play?.EmitSignal(BaseButton.SignalName.Pressed);
        _back = () => Close(true);
        Keys();
        Callable.From(() =>
        {
            if (open && main is not null && IsInstanceValid(main))
                main.GrabFocus();
        }).CallDeferred();
        return;

        void Keys()
        {
            if (keys == _lastInput && hints.GetChildCount() > 0)
                return;
            keys = _lastInput;
            foreach (var child in hints.GetChildren())
            {
                hints.RemoveChild(child);
                child.QueueFree();
            }
            bool pad = _lastInput == InputKind.Controller;
            hints.AddChild(PrismHintItem(new(pad ? LauncherInput.ButtonLabel(CurrentSymbols(), _controls.Confirm) : "Enter", T("Confirmar", "Confirm"), null), ui, 17));
            if (play is not null)
                hints.AddChild(PrismHintItem(new(HintKey(ShortcutAction.ViewOptions), T("Jugar", "Play"), () => play?.EmitSignal(BaseButton.SignalName.Pressed)), ui, 17));
            hints.AddChild(PrismHintItem(new(pad ? LauncherInput.ButtonLabel(CurrentSymbols(), _controls.Back) : "Esc", T("Volver", "Back"), () => Close(true)), ui, 17));
        }

        void Show(GameEntry? next, long? select)
        {
            shown = next;
            foreach (var child in content.GetChildren())
            {
                content.RemoveChild(child);
                child.QueueFree();
            }
            art.Show(null);
            var mine = shown is null ? [] : _database.Videos.List(shown.Id);
            current = mine.FirstOrDefault(video => video.Id == select) ?? mine.FirstOrDefault();
            bool empty = mine.Count == 0;
            long wanted = shown?.Id ?? 0;
            RequestGameArt(profile, wanted, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover], 1920, (texture, _) =>
            {
                if (IsInstanceValid(art) && shown?.Id == wanted && texture is not null)
                    art.Show(texture);
            });

            // ---- Header ----
            var header = ui.Row(12, "GridCinemaHeader");
            ui.Pin(content, header, 72, 44, 72, null);
            var heading = ui.Label(T("Vídeos", "Videos"), 34, 700, line: 44);
            SetWide(heading);
            header.AddChild(heading);
            var top = new List<Control>();
            Button Tool(string name, string text, string icon, Action run)
            {
                var button = ui.Button(name, text, icon, height: 56);
                button.Pressed += run;
                header.AddChild(button);
                top.Add(button);
                return button;
            }
            if (!empty)
                Tool("GridCinemaManage", T("Gestionar vídeos", "Manage videos"), "edit", Manage);
            play = shown is { Id: > 0 } playable ? Tool("GridCinemaPlay", T("Jugar", "Play"), "controller", () =>
            {
                Close(false);
                launch(playable);
            }) : null;

            // ---- The chosen video ----
            var info = ui.Column(12, "GridCinemaInfo");
            ui.Place(info, 72, empty ? 170 : 118);
            info.CustomMinimumSize = ui.V(760, 0);
            content.AddChild(info);
            float tall = empty ? 200 : 150;
            var brand = new Control { CustomMinimumSize = ui.V(620, tall), MouseFilter = MouseFilterEnum.Ignore };
            info.AddChild(brand);
            var name = ui.Label(shown?.Title ?? "", 46, 700, ui.Soft, 58, wrap: true, name: "GridCinemaGame");
            name.VerticalAlignment = VerticalAlignment.Center;
            brand.AddChild(name);
            name.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            name.MaxLinesVisible = 2;
            var logo = new TextureRect { Name = "GridCinemaLogo", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspect, MouseFilter = MouseFilterEnum.Ignore };
            brand.AddChild(logo);
            logo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            RequestGameArt(profile, wanted, [ResourceKind.Logo], 1024, (texture, _) =>
            {
                if (IsInstanceValid(logo) && texture is not null)
                    (logo.Texture, name.Visible) = (texture, false);
            });
            var title = ui.Label(T("Todavía no hay vídeos", "There are no videos yet"), 40, 700, line: 52, cut: true, name: "GridCinemaTitle");
            info.AddChild(title);
            var about = ui.Label(T("Búscalos en YouTube o elige un archivo tuyo.", "Find them on YouTube or choose a file of yours."), 22, 400, ui.Contrast ? ui.Text : new Color("#E4DAFF"), 31, cut: true, name: "GridCinemaAbout");
            info.AddChild(about);
            info.AddChild(ui.Gap(6));
            main = null;
            if (!empty || shown is { Id: > 0 })
            {
                main = empty ? ui.Button("GridCinemaAdd", T("Añadir vídeos", "Add videos"), "plus", PrismButton.Main, 68)
                    : ui.Button("GridCinemaWatch", T("Reproducir", "Play"), "play", PrismButton.Main, 68);
                main.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
                main.Pressed += () =>
                {
                    if (empty)
                        Manage();
                    else if (current is not null)
                        Watch(current);
                };
                info.AddChild(main);
            }

            // ---- The videos of the game, and one game of the library after another ----
            var rails = ui.Column(6, "GridCinemaRails");
            ui.Pin(content, rails, 72, empty ? 700 : 566, 0, null);
            var tiles = new List<(PrismCard Tile, PrismPicture Picture, Label Name, GameVideo Video)>();
            if (!empty)
            {
                var row = Rail(T("De este juego", "From this game"), "GridCinemaVideos", 20);
                foreach (var video in mine)
                {
                    var own = video;
                    var (tile, picture, label) = Tile(row, $"GridCinemaVideo{video.Id}", video, video.Title, 300, 169, 14, 19);
                    tile.FocusEntered += () => Choose(own);
                    tile.Pressed += () =>
                    {
                        Choose(own);
                        Watch(own);
                    };
                    tiles.Add((tile, picture, label, own));
                }
            }
            var others = new List<Control>();
            var rest = _database.Videos.All().Where(video => video.GameId != wanted && library.ContainsKey(video.GameId)).DistinctBy(video => video.GameId).Take(24).ToList();
            if (rest.Count > 0)
            {
                var row = Rail(T("De tu biblioteca", "From your library"), "GridCinemaLibrary", 16);
                foreach (var video in rest)
                {
                    var (tile, _, _) = Tile(row, $"GridCinemaShelf{video.Id}", video, library[video.GameId].Title, 176, 64, 12, 17);
                    tile.Pressed += () =>
                    {
                        Show(library[video.GameId], video.Id);
                        main?.GrabFocus();
                    };
                    others.Add(tile);
                }
            }
            SetFocusRows(null, top, [main], tiles.Select(each => (Control)each.Tile), others);
            main ??= others.FirstOrDefault() as Button ?? play;
            if (current is not null)
                Choose(current);
            keys = (InputKind)(-1);

            void Choose(GameVideo video)
            {
                current = video;
                title.Text = video.Title;
                about.Text = VideoKindName(video.Kind) + (video.DurationMs > 0 ? $" · {Clock(video.DurationMs)}" : "");
                foreach (var each in tiles)
                {
                    bool on = each.Video.Id == video.Id;
                    each.Picture.Edge(on ? 4 : 0, ui.Main);
                    ui.Style(each.Name, 19, on ? 700 : 500, 26);
                    if (on && main is not null && main.Name == "GridCinemaWatch")
                        main.FocusNeighborBottom = main.GetPathTo(each.Tile);
                }
            }

            HBoxContainer Rail(string caption, string id, float gap)
            {
                rails.AddChild(ui.Caption(caption));
                var scroll = ui.Scroll(id, horizontal: true, bar: false);
                var row = ui.Row(gap);
                // Room for the ring of the selection, and to the right so the last one is not at the very edge.
                scroll.AddChild(ui.Inset(row, 8, 8, 72, 2));
                rails.AddChild(ui.Inset(scroll, -8, 0, 0, 0));
                return row;
            }
        }

        (PrismCard Tile, PrismPicture Picture, Label Name) Tile(HBoxContainer row, string id, GameVideo video, string text, float width, float height, float radius, float size)
        {
            var column = ui.Column(size > 17 ? 10 : 8);
            column.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            row.AddChild(column);
            var tile = new PrismCard(id) { CustomMinimumSize = ui.V(width, height), AccessibilityName = video.DurationMs > 0 ? $"{text}, {Clock(video.DurationMs)}" : text, TooltipText = text };
            ui.Paint(tile, Colors.Transparent, null, ui.Text, radius, 0, 0, 0);
            column.AddChild(tile);
            var thumbnail = VideoThumbnail(video.Thumbnail, 480);
            // A video without a picture shows the cover of its game.
            var picture = thumbnail is null ? GamePicture(ui, video.GameId, width, height, radius, 480, [ResourceKind.Background, ResourceKind.Card, ResourceKind.FrontCover, ResourceKind.Icon])
                : new PrismPicture(ui, thumbnail, width, height, radius, ui.PanelMid);
            tile.AddChild(picture);
            picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            if (video.DurationMs > 0)
            {
                var time = ui.Panel(ui.Back, 7, 0, null, 8);
                time.AddChild(ui.Label(Clock(video.DurationMs), 15, 700, line: 24));
                ui.Pin(tile, time, null, null, 8, 8);
            }
            var name = ui.Label(text, size, 500, line: size > 17 ? 26 : 23, cut: true);
            name.CustomMinimumSize = new Vector2(ui.Px(width), name.CustomMinimumSize.Y);
            column.AddChild(name);
            return (tile, picture, name);
        }

        // Managing goes over this screen, which shows what changed when it comes back.
        void Manage()
        {
            if (shown is not { } managed)
                return;
            ShowGameVideos(profile, managed, () =>
            {
                if (!open || !IsInstanceValid(root))
                    return;
                Show(managed, current?.Id);
                main?.GrabFocus();
            });
        }

        void Watch(GameVideo video)
        {
            var from = GetViewport().GuiGetFocusOwner();
            PlayVideo(profile, video, VideoSurface.FullScreen, from ?? main, look: ui, closed: () =>
            {
                if (!open || !IsInstanceValid(root))
                    return;
                _back = () => Close(true);
                if (GetViewport().GuiGetFocusOwner() is not { } focus || !root.IsAncestorOf(focus))
                    main?.GrabFocus();
            });
        }

        void Close(bool returnToGrid)
        {
            if (!open)
                return;
            open = false;
            layer.QueueFree();
            if (_interfaceBrowser == under)
                (_back, _viewOptions, _inspect, _interfaceShortcut) = (previousBack, previousOptions, previousInspect, previousShortcut);
            if (returnToGrid)
            {
                if (IsInstanceValid(opener) && opener.IsVisibleInTree())
                    opener.GrabFocus();
                else
                    closed();
            }
            RefreshInputHints();
        }
    }
}
