using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid's two players (2026-12-20): a music panel that slides in from the right without hiding the library, and a
/// dark cinema for the trailers. Neither starts anything on its own.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Shoulders and triggers inside the music panel: songs and volume.</summary>
    private sealed partial class GridShoulders : Control
    {
        public Action<int>? Song { get; set; }
        public Action<int>? Volume { get; set; }

        public override void _Input(InputEvent input)
        {
            if (!IsVisibleInTree() || !input.IsPressed() || input.IsEcho())
                return;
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
        var ink = primary || dark ? Colors.White : GridKit.Ink;
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(colour, primary || colour.Contains("pressed") ? Colors.White : ink);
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

    // ── Music ────────────────────────────────────────────────────────────────

    /// <summary>The Grid's music player: Sonando, Cola and Biblioteca in a panel at the right; Back closes it and the music goes on.</summary>
    private void ShowGridMusicPlayer(LauncherProfile profile, Control opener)
    {
        var previousBack = _back;
        var layer = new CanvasLayer { Name = "GridMusicLayer", Layer = 30 };
        AddChild(layer);
        var root = new GridShoulders { Name = "GridMusicPlayer", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.18f), MouseFilter = Control.MouseFilterEnum.Stop };
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(shade);
        var panel = new PanelContainer { Name = "GridMusicPanel" };
        panel.AddThemeStyleboxOverride("panel", GridKit.Box(new Color(1, 1, 1, 0.97f), 26, 0, null, GridPx(22), 18));
        root.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", GridPx(12));
        panel.AddChild(column);

        var tabs = new HBoxContainer { Name = "GridMusicTabs" };
        tabs.AddThemeConstantOverride("separation", GridPx(8));
        column.AddChild(tabs);
        var body = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", GridPx(8));
        column.AddChild(body);
        var hint = GridPlayerLabel(T("A Pausa · LB RB Canción · LT RT Volumen · B Cerrar", "A Pause · LB RB Song · LT RT Volume · B Close"), GridPx(14), GridKit.InkSoft, 600);
        column.AddChild(hint);

        string[] names = [T("Sonando", "Now playing"), T("Cola", "Queue"), T("Biblioteca", "Library")];
        var tabButtons = new List<Button>();
        int tab = 0;
        bool open = true;
        Label? title = null, artist = null, time = null;
        ProgressBar? progress = null;
        Button? toggle = null;
        TextureRect? cover = null;

        for (int index = 0; index < names.Length; index++)
        {
            int at = index;
            var button = GridPlayerButton($"GridMusicTab{index}", names[index]);
            button.Alignment = HorizontalAlignment.Center;
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.Pressed += () =>
            {
                tab = at;
                Build();
                tabButtons[at].GrabFocus();
            };
            tabs.AddChild(button);
            tabButtons.Add(button);
        }

        void Build()
        {
            foreach (var child in body.GetChildren())
            {
                body.RemoveChild(child);
                child.QueueFree();
            }
            title = artist = time = null;
            progress = null;
            toggle = null;
            cover = null;
            for (int index = 0; index < tabButtons.Count; index++)
                tabButtons[index].AddThemeStyleboxOverride("normal", GridKit.Box(index == tab ? new Color(GridKit.Accent, 0.16f) : new Color("f2f5fb"), 14, 0, null, 10, 0));
            var rows = new List<Control>();
            switch (tab)
            {
                case 0:
                {
                    cover = new TextureRect
                    {
                        Name = "GridMusicCover", CustomMinimumSize = new Vector2(GridPx(240), GridPx(240)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                        Material = RoundedCorners(0.08f), MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    body.AddChild(cover);
                    title = GridPlayerLabel("", GridPx(24), GridKit.Ink, 800);
                    title.Name = "GridMusicTitle";
                    body.AddChild(title);
                    artist = GridPlayerLabel("", GridPx(16), GridKit.InkSoft, 600);
                    body.AddChild(artist);
                    progress = new ProgressBar { Name = "GridMusicProgress", MaxValue = 1, Step = 0.001, ShowPercentage = false, CustomMinimumSize = new Vector2(0, GridPx(8)) };
                    progress.AddThemeStyleboxOverride("background", GridKit.Box(GridKit.Line, 6, 0, null, 0));
                    progress.AddThemeStyleboxOverride("fill", GridKit.Box(GridKit.Accent, 6, 0, null, 0));
                    body.AddChild(progress);
                    time = GridPlayerLabel("", GridPx(14), GridKit.InkSoft, 600);
                    body.AddChild(time);
                    var controls = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
                    controls.AddThemeConstantOverride("separation", GridPx(8));
                    body.AddChild(controls);
                    Button Add(string name, string text, Action run, bool primary = false)
                    {
                        var button = GridPlayerButton(name, text, primary);
                        button.Alignment = HorizontalAlignment.Center;
                        button.CustomMinimumSize = new Vector2(GridPx(primary ? 70 : 54), GridPx(54));
                        button.Pressed += run;
                        controls.AddChild(button);
                        rows.Add(button);
                        return button;
                    }
                    Add("GridMusicShuffle", "⇄", () => _music.SetShuffle(!_music.Queue.Shuffle));
                    Add("GridMusicPrevious", "⏮", _music.Previous);
                    toggle = Add("GridMusicToggle", "⏯", () =>
                    {
                        if (_music.Active)
                            _music.Toggle();
                        else if (_database.Music.AllTracks().Select(track => track.Id).ToArray() is { Length: > 0 } all)
                            _music.Play(all);
                    }, primary: true);
                    Add("GridMusicNext", "⏭", _music.Next);
                    Add("GridMusicRepeat", "↻", () => _music.SetRepeat(_music.Queue.Repeat == MusicRepeat.One ? MusicRepeat.All : MusicRepeat.One));
                    body.AddChild(GridPlayerLabel(T("A CONTINUACIÓN", "UP NEXT"), GridPx(13), GridKit.InkSoft, 800));
                    var upcoming = _database.Music.TracksById(_music.Queue.Upcoming.Skip(1).Take(4).ToHashSet());
                    foreach (long id in _music.Queue.Upcoming.Skip(1).Take(4))
                        if (upcoming.GetValueOrDefault(id) is { } track)
                            body.AddChild(GridPlayerLabel($"{track.Title}  ·  {Clock(track.DurationMs)}", GridPx(16), GridKit.Ink, 600));
                    break;
                }
                case 1:
                {
                    var queue = _music.Queue.Upcoming.Take(40).ToArray();
                    var tracks = _database.Music.TracksById(queue.ToHashSet());
                    var list = new VBoxContainer();
                    var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
                    scroll.AddChild(list);
                    list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                    body.AddChild(scroll);
                    for (int index = 0; index < queue.Length; index++)
                    {
                        if (tracks.GetValueOrDefault(queue[index]) is not { } track)
                            continue;
                        int at = index;
                        var row = GridPlayerButton($"GridMusicQueue{index}", (index == 0 ? "♪  " : "") + $"{track.Title} · {track.Artist}");
                        row.Pressed += () => _music.JumpTo(at);
                        list.AddChild(row);
                        rows.Add(row);
                    }
                    if (rows.Count == 0)
                        body.AddChild(GridPlayerLabel(T("La cola está vacía.", "The queue is empty."), GridPx(16), GridKit.InkSoft, 600));
                    break;
                }
                default:
                {
                    var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                    var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
                    scroll.AddChild(list);
                    body.AddChild(scroll);
                    foreach (var list2 in _database.Music.Playlists(profile.Id))
                    {
                        var playlist = list2;
                        var row = GridPlayerButton($"GridMusicPlaylist{playlist.Id}", "☰  " + playlist.Name);
                        row.Pressed += () => _music.Play([.. _database.Music.PlaylistTracks(playlist.Id).Select(track => track.Id)]);
                        list.AddChild(row);
                        rows.Add(row);
                    }
                    foreach (var album in _database.Music.Albums())
                    {
                        var chosen = album;
                        var row = GridPlayerButton($"GridMusicAlbum{album.Id}", $"◉  {album.Title} · {album.Artist}");
                        row.Pressed += () => _music.Play([.. _database.Music.Tracks(chosen.Id).Select(track => track.Id)]);
                        list.AddChild(row);
                        rows.Add(row);
                    }
                    if (rows.Count == 0)
                        body.AddChild(GridPlayerLabel(T("Añade música desde el menú universal → Música.", "Add music from the universal menu → Music."), GridPx(16), GridKit.InkSoft, 600));
                    break;
                }
            }
            // Focus: the tabs above, the rows below, in order.
            var order = new List<Control>(tabButtons);
            order.AddRange(rows);
            foreach (var tabButton in tabButtons)
                tabButton.FocusNeighborBottom = rows.Count > 0 ? tabButton.GetPathTo(rows[0]) : new NodePath(".");
            if (rows.Count > 0)
                rows[0].FocusNeighborTop = rows[0].GetPathTo(tabButtons[tab]);
            Refresh();
        }

        void Refresh()
        {
            if (!open)
                return;
            if (title is not null && artist is not null)
            {
                title.Text = _music.Track?.Title ?? T("Nada sonando", "Nothing playing");
                artist.Text = _music.Track is { } track ? string.Join(" · ", new[] { track.Artist, _music.Album?.Title ?? "" }.Where(part => part.Length > 0))
                    : T("Elige algo en Biblioteca.", "Choose something in Library.");
            }
            if (cover is not null)
            {
                cover.Texture = _music.Album is { } playing && (playing.Cover ?? playing.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
                cover.Texture ??= UniversalIcons.Get("music", 128);
            }
            if (toggle is not null)
                toggle.Text = _music.Playing ? "❚❚" : "▶";
        }

        void Tick()
        {
            if (!open || progress is null || time is null)
                return;
            progress.Value = _music.LengthMs > 0 ? (double)_music.PositionMs / _music.LengthMs : 0;
            time.Text = $"{Clock(_music.PositionMs)} / {Clock(_music.LengthMs)}";
        }

        void Place()
        {
            var size = GetViewportRect().Size;
            float width = Mathf.Min(size.X * 0.34f, GridPx(560));
            panel.Position = new Vector2(size.X - width - GridPx(24), GridPx(24));
            panel.Size = new Vector2(width, size.Y - GridPx(48));
        }

        void Close()
        {
            if (!open)
                return;
            open = false;
            _music.Changed -= Refresh;
            GetTree().ProcessFrame -= Tick;
            GetViewport().SizeChanged -= Place;
            _back = previousBack;
            layer.QueueFree();
            if (IsInstanceValid(opener) && opener.IsVisibleInTree())
                opener.GrabFocus();
            RefreshInputHints();
        }

        root.Song = step =>
        {
            if (step < 0)
                _music.Previous();
            else
                _music.Next();
        };
        root.Volume = step => _music.SetVolume(Math.Clamp(_music.Volume + step * 5, 0, 100));
        shade.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true })
                Close();
        };
        _music.Changed += Refresh;
        GetTree().ProcessFrame += Tick;
        GetViewport().SizeChanged += Place;
        _back = Close;
        Place();
        Build();
        // Starts on the play button when something plays, otherwise on the library.
        if (!_music.Active)
        {
            tab = 2;
            Build();
        }
        Callable.From(() =>
        {
            if (body.GetChildren().Count > 0 && FindChildrenIn<Button>(body).FirstOrDefault(button => button.Name == "GridMusicToggle") is { } play)
                play.GrabFocus();
            else if (FindChildrenIn<Button>(body).FirstOrDefault() is { } first)
                first.GrabFocus();
            else
                tabButtons[tab].GrabFocus();
        }).CallDeferred();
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
