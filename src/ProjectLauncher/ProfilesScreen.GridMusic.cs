using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid's music panel (canvas approved 2026-12-23, https://claude.ai/artifact/PMUy1stmtA6kjTGMFsnwpz): Sonando, Cola and
/// Tu música at the right of the Grid, in the colours and the type of its theme, with the music library always one button away.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What the Grid on screen looks like, so the panel can follow a theme of the day, the night or a collection.</summary>
    private (GridAppearance Look, bool Dark, bool HighContrast) _gridMusicLook = (GridAppearance.Default, false, false);

    /// <summary>Closes the panel; null while it is not open.</summary>
    private Action? _gridMusicClose;

    /// <summary>The music shortcut: the panel over any of the three interfaces, in its own look; the quick menu everywhere else.</summary>
    private void OpenMusicControls(LauncherProfile profile)
    {
        // The panel has its own player, drawn as the rest of it.
        if (FrontInterface()?.Type == LauncherInterface.Panel && _panel is { } panel)
        {
            panel.OpenPlayer();
            return;
        }
        if (FrontInterface()?.Type == LauncherInterface.Spiral && _spiral is { } spiral)
        {
            spiral.OpenPlayer();
            return;
        }
        if (FrontInterface()?.Type.IsConsole() == true && _consoleDeck is { } console)
        {
            console.OpenPlayer();
            return;
        }
        if (FrontInterface()?.Type == LauncherInterface.Wii && _wii is { } wii)
        {
            wii.OpenPlayer();
            return;
        }
        if (FrontInterface() is { } front && !_gridEditing && (front.Type != LauncherInterface.Shelf || _shelfEditState?.Invoke() is null))
            ShowGridMusicPlayer(profile, GetViewport().GuiGetFocusOwner() ?? front.Surface, front.Type);
        else
            ShowMusicQuickMenu(profile);
    }

    private void ShowGridMusicPlayer(LauncherProfile profile, Control opener, LauncherInterface over = LauncherInterface.Grid)
    {
        _gridMusicClose?.Invoke();
        bool shelf = over == LauncherInterface.Shelf, xmb = over == LauncherInterface.Xmb;
        var colours = !shelf && !xmb ? GridMusicColours.From(_gridMusicLook.Look, _gridMusicLook.Dark, _gridMusicLook.HighContrast)
            : _display.HighContrast ? GridMusicColours.From(GridAppearance.Default, true, true) : shelf ? GridMusicColours.Shelf : GridMusicColours.Xmb;
        // The corners of each interface: round in the Grid, of furniture in the Shelf, almost square in the XMB.
        float corners = shelf ? 0.45f : xmb ? 0.18f : 1;
        Font Face(int weight) => shelf ? weight >= 800 ? EditKit.ShelfSerif : PrismUi.Face(weight) : xmb ? weight >= 700 ? XmbKit.Medium : XmbKit.Regular : GridFont(weight);
        var art = GridServices().Art;
        var previousBack = _back;
        var previousOptions = _viewOptions;
        var layer = new CanvasLayer { Name = "GridMusicLayer", Layer = 30 };
        AddChild(layer);
        var root = new GridShoulders { Name = "GridMusicPlayer", MouseFilter = MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.AddChild(root);
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.18f), MouseFilter = MouseFilterEnum.Stop };
        shade.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddChild(shade);
        var panel = new PanelContainer { Name = "GridMusicPanel" };
        root.AddChild(panel);

        string[] names = [T("Sonando", "Now playing"), T("Cola", "Queue"), T("Tu música", "Your music")];
        int tab = _music.Active ? 0 : _database.Music.Albums().Count > 0 ? 0 : 2;
        bool open = true, waiting = false;
        float u = 1;
        var tabButtons = new List<GridBarButton>();
        var lines = new List<Control[]>();
        GridBarButton library = null!;
        ScrollContainer scroll = null!;
        HBoxContainer hints = null!;
        GridMusicBar? progress = null, volume = null;
        Label? elapsed = null, total = null, percent = null;
        string shown = "";

        int Px(float value) => (int)Mathf.Round(value * u);
        Label Text(string text, float size, int weight, Color ink)
        {
            var label = GridBarLabel(text, Face(weight), size, u, ink);
            label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            label.ClipText = true;
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            return label;
        }
        Label Fixed(string text, float size, int weight, Color ink) => GridBarLabel(text, Face(weight), size, u, ink);
        GridBarButton Make(string name, string tip, float extent, float radius, Color fill, bool wide, float left = 0, float right = 0, float gap = 14)
        {
            var button = new GridBarButton
            {
                Name = name, AccessibilityName = tip, Unit = u, Extent = extent, Radius = radius >= extent / 2 ? radius : radius * corners, Fill = fill, Ink = colours.Ink, SelectedFill = colours.Accent,
                SelectedInk = colours.OnAccent, Wide = wide, PadLeft = left, PadRight = right, Gap = gap, RingOuter = colours.Accent, RingInner = colours.Panel, Halo = colours.Halo
            };
            if (wide)
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            return button;
        }
        MarginContainer Inset(Control content, int top = 0, int bottom = 0)
        {
            // The room the outline of a selected row needs at each side.
            var holder = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            holder.AddThemeConstantOverride("margin_left", Px(10));
            holder.AddThemeConstantOverride("margin_right", Px(10));
            holder.AddThemeConstantOverride("margin_top", Px(top));
            holder.AddThemeConstantOverride("margin_bottom", Px(bottom));
            holder.AddChild(content);
            return holder;
        }
        static T Spaced<T>(T box, int separation) where T : BoxContainer
        {
            box.MouseFilter = MouseFilterEnum.Ignore;
            box.AddThemeConstantOverride("separation", separation);
            return box;
        }
        VBoxContainer Lines(Label first, Label second, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            var pair = GridBarLines(first, second, align);
            // The classic type has shorter lines of its own.
            if (!shelf && !xmb && _gridTypography == GridTypography.Classic)
                pair.AddThemeConstantOverride("separation", Px(1));
            return pair;
        }
        Control Picture(string? media, float side, float radius, string icon = "grid-music")
        {
            var size = Vector2.One * Px(side);
            var plate = new Panel { CustomMinimumSize = size, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            plate.AddThemeStyleboxOverride("panel", GridKit.Box(colours.Card, Px(radius * corners), 0, null, 0));
            var sign = GridBarIcon(icon, side * 0.52f, u, colours.Ink);
            sign.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            plate.AddChild(sign);
            if (media is null)
                return plate;
            var picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = MouseFilterEnum.Ignore, Size = size, Material = GridTile.MaskFor(size, radius * corners * u) };
            plate.AddChild(picture);
            int limit = side > 160 ? 768 : 320;
            art.Request($"music-{limit}:{media}", () => LoadGridMediaImage(media, limit), texture =>
            {
                if (!IsInstanceValid(picture) || texture is null)
                    return;
                picture.Texture = texture;
                sign.Visible = false;
            });
            return plate;
        }
        GridBarButton Row(string name, Control picture, string title, string detail, string right, bool now = false)
        {
            var row = Make(name, $"{title}, {detail}", 58, 18, now ? colours.Card : Colors.Transparent, wide: true, 8, 14);
            row.Put(picture);
            Label first = Text(title, 17, 700, Colors.White), second = Text(detail, 14, 600, Colors.White);
            row.Inked(first);
            row.Inked(second, 0.78f);
            var words = row.Put(Lines(first, second));
            words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (now)
                row.Put(new GridEqualizer { Unit = u, Tint = colours.Accent, Playing = _music.Playing, Still = profile.Settings.Display.ReduceMotion });
            else if (right.Length > 0)
                row.Put(Fixed(right, 15, 600, Colors.White), inked: true, alpha: 0.78f);
            return row;
        }
        Control Heading(string text, string right = "")
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddChild(Text(text, 15, 700, colours.Soft));
            row.AddChild(Fixed(right, 15, 700, colours.Soft));
            return row;
        }
        string Songs(int count) => count == 1 ? T("1 canción", "1 song") : T($"{count} canciones", $"{count} songs");

        void ShuffleAll()
        {
            if (_database.Music.AllTracks().Select(track => track.Id).ToArray() is not { Length: > 0 } all)
                return;
            _music.SetShuffle(true);
            _music.Play(all, Random.Shared.Next(all.Length));
        }

        void OpenLibrary()
        {
            var back = FrontInterface()?.ReturnToSelection() ?? CurrentScreen(profile);
            Close();
            ShowMusic(profile, back);
        }

        // ---- The frame: tabs above, the library and the keys below. It is rebuilt when the window changes its size. ----
        void Frame()
        {
            string? focused = GetViewport().GuiGetFocusOwner() is { } owner && panel.IsAncestorOf(owner) ? owner.Name.ToString() : null;
            foreach (var child in panel.GetChildren())
            {
                panel.RemoveChild(child);
                child.QueueFree();
            }
            tabButtons.Clear();
            var box = GridKit.Box(colours.Panel, xmb ? 0 : Px(32 * corners), colours.Border.A > 0 ? Px(2) : 0, colours.Border, 0);
            box.ContentMarginLeft = box.ContentMarginRight = Px(18);
            box.ContentMarginTop = Px(24);
            box.ContentMarginBottom = Px(22);
            box.ShadowColor = new Color(0.04f, 0.055f, 0.118f, 0.3f);
            box.ShadowSize = Px(22);
            box.ShadowOffset = new Vector2(0, Px(10));
            panel.AddThemeStyleboxOverride("panel", box);
            var column = Spaced(new VBoxContainer(), Px(8));
            panel.AddChild(column);

            var strip = new PanelContainer { Name = "GridMusicTabs", MouseFilter = MouseFilterEnum.Ignore };
            var plate = GridKit.Box(colours.Card, Px(20 * corners), 0, null, 0);
            plate.ContentMarginLeft = plate.ContentMarginRight = plate.ContentMarginTop = plate.ContentMarginBottom = Px(5);
            strip.AddThemeStyleboxOverride("panel", plate);
            var tabs = Spaced(new HBoxContainer(), Px(4));
            strip.AddChild(tabs);
            for (int index = 0; index < names.Length; index++)
            {
                int at = index;
                var button = Make($"GridMusicTab{index}", names[index], 46, 15, Colors.Transparent, wide: true);
                var word = Text(names[index], 18, 700, Colors.White);
                word.HorizontalAlignment = HorizontalAlignment.Center;
                button.Put(word, inked: true);
                button.Pressed += () =>
                {
                    tab = at;
                    Build();
                };
                tabs.AddChild(button);
                tabButtons.Add(button);
            }
            column.AddChild(Inset(strip));

            scroll = new ScrollContainer { Name = "GridMusicScroll", SizeFlagsVertical = SizeFlags.ExpandFill, FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever };
            column.AddChild(scroll);

            library = Make("GridMusicLibrary", T("Abrir la biblioteca de música", "Open the music library"), 68, 22, colours.Card, wide: true, 12, 16);
            var badge = new PanelContainer { CustomMinimumSize = Vector2.One * Px(44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            void Badge(bool on) => badge.AddThemeStyleboxOverride("panel", GridKit.Box(on ? colours.Accent.Lerp(colours.OnAccent, 0.2f) : colours.Accent, Px(14), 0, null, 0));
            Badge(false);
            library.FocusEntered += () => Badge(true);
            library.FocusExited += () => Badge(false);
            badge.AddChild(GridBarIcon("music-library", 26, u, colours.OnAccent));
            library.Put(badge);
            Label heading = Text(T("Biblioteca de música", "Music library"), 18, 800, Colors.White), detail = Text(T("Álbumes, listas y canciones", "Albums, playlists and songs"), 15, 600, Colors.White);
            library.Inked(heading);
            library.Inked(detail, 0.78f);
            library.Put(Lines(heading, detail)).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var key = Key(HintKey(ShortcutAction.ViewOptions), Colors.White);
            library.Put(key);
            library.Inked(key);
            library.Inked((CanvasItem)key.GetChild(0));
            library.Put(GridBarIcon("chevron", 22, u), inked: true);
            library.Pressed += OpenLibrary;
            column.AddChild(Inset(library, 6, 8));
            hints = Spaced(new HBoxContainer { Name = "GridMusicHints" }, 0);
            column.AddChild(Inset(hints));
            Build(focused);
        }

        PanelContainer Key(string text, Color ink)
        {
            // Border and letters are white and take their colour together, so a key inside a button follows its ink.
            var holder = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, SelfModulate = ink };
            var frame = GridKit.Box(Colors.Transparent, Px(8), Math.Max(1, Px(1.5f)), Colors.White, 0);
            frame.ContentMarginLeft = frame.ContentMarginRight = Px(8);
            holder.AddThemeStyleboxOverride("panel", frame);
            var letters = Fixed(text, 14, 700, Colors.White);
            letters.SelfModulate = ink;
            holder.AddChild(letters);
            return holder;
        }

        void Hints()
        {
            foreach (var child in hints.GetChildren())
            {
                hints.RemoveChild(child);
                child.QueueFree();
            }
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            string confirm = controller ? LauncherInput.ButtonName((JoyButton)_controls.Confirm, symbols) : "Enter", back = controller ? LauncherInput.ButtonName((JoyButton)_controls.Back, symbols) : "Esc";
            string songs = controller ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols)} {LauncherInput.ButtonName(JoyButton.RightShoulder, symbols)}" : "Q E";
            string sound = !controller ? "− +" : symbols switch { ControllerSymbols.PlayStation => "L2 R2", ControllerSymbols.Nintendo => "ZL ZR", _ => "LT RT" };
            string act = GetViewport().GuiGetFocusOwner()?.Name.ToString() switch
            {
                "GridMusicToggle" => _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play"),
                "GridMusicLibrary" => T("Abrir", "Open"),
                { } name when name.StartsWith("GridMusicQueue") || name.StartsWith("GridMusicPlaylist") || name.StartsWith("GridMusicAlbum") || name is "GridMusicShuffleAll" or "GridMusicFavorites" => T("Reproducir", "Play"),
                _ => T("Elegir", "Choose")
            };
            List<(string Key, string Text)> items = [(confirm, act)];
            items.Add((songs, T("Pestañas", "Tabs")));
            items.Add((sound, T("Volumen", "Volume")));
            items.Add((back, T("Cerrar", "Close")));
            for (int index = 0; index < items.Count; index++)
            {
                if (index > 0)
                    hints.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                var pair = Spaced(new HBoxContainer(), Px(7));
                pair.AddChild(Key(items[index].Key, colours.Ink));
                pair.AddChild(Fixed(items[index].Text, 14, 600, colours.Soft));
                hints.AddChild(pair);
            }
        }

        // ---- The page of the chosen tab ----
        void Build(string? focus = null)
        {
            foreach (var child in scroll.GetChildren().Where(child => child is not ScrollBar))
            {
                scroll.RemoveChild(child);
                child.QueueFree();
            }
            progress = volume = null;
            elapsed = total = percent = null;
            lines.Clear();
            for (int index = 0; index < tabButtons.Count; index++)
            {
                bool on = index == tab;
                tabButtons[index].Fill = on ? colours.Accent : Colors.Transparent;
                tabButtons[index].Ink = on ? colours.OnAccent : colours.Soft;
                tabButtons[index].Refresh();
            }
            var body = Spaced(new VBoxContainer { Name = "GridMusicBody", SizeFlagsVertical = SizeFlags.ExpandFill }, Px(16));
            var holder = Inset(body, 10, 10);
            holder.SizeFlagsVertical = SizeFlags.ExpandFill;
            scroll.AddChild(holder);
            if (tab == 0 && _music.Active)
                Playing(body);
            else if (tab == 0)
                Quiet(body);
            else if (tab == 1)
                Queue(body);
            else
                Mine(body);
            Link();
            shown = Signature();
            var all = tabButtons.Cast<Control>().Concat(lines.SelectMany(line => line)).Append(library).ToArray();
            var target = focus is null ? null : all.FirstOrDefault(item => item.Name == focus);
            target ??= focus is null && GetViewport().GuiGetFocusOwner() is { } held && tabButtons.Contains(held) ? tabButtons[tab]
                : all.FirstOrDefault(item => item.Name == "GridMusicToggle") ?? lines.FirstOrDefault()?[0] ?? library;
            target.GrabFocus();
            Hints();
            Tick();
        }

        void Playing(VBoxContainer body)
        {
            var track = _music.Track;
            var album = _music.Album;
            var stage = new Control { Name = "GridMusicCover", CustomMinimumSize = new Vector2(Px(324), Px(250)), SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            stage.AddChild(new GridVinyl { Position = new Vector2(Px(92), Px(9)), Size = Vector2.One * Px(232), Label = colours.Accent, Hole = colours.Panel, MouseFilter = MouseFilterEnum.Ignore });
            var cover = Picture(album?.Cover ?? album?.Cd, 250, 22);
            cover.Size = cover.CustomMinimumSize;
            stage.AddChild(cover);
            body.AddChild(stage);
            Label title = Text(track?.Title ?? T("Cargando…", "Loading…"), 27, 800, colours.Ink),
                artist = Text(string.Join(" · ", new[] { track?.Artist ?? "", album?.Title ?? "" }.Where(part => part.Length > 0)), 17, 600, colours.Soft);
            title.Name = "GridMusicTitle";
            body.AddChild(Lines(title, artist, HorizontalAlignment.Center));

            var times = Spaced(new HBoxContainer(), Px(12));
            elapsed = Fixed("0:00", 15, 700, colours.Soft);
            total = Fixed("0:00", 15, 700, colours.Soft);
            progress = new GridMusicBar { Name = "GridMusicProgress", Thickness = Px(8), Track = colours.Line, Fill = colours.Accent, Picked = value => _music.Seek((long)(value * _music.LengthMs)) };
            times.AddChild(elapsed);
            times.AddChild(progress);
            times.AddChild(total);
            body.AddChild(times);

            var controls = Spaced(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }, Px(16));
            body.AddChild(controls);
            var row = new List<Control>();
            void Add(string name, string icon, string tip, Action run, bool lit = false, bool main = false)
            {
                var button = Make(name, tip, main ? 80 : 58, main ? 40 : 29, main ? colours.Accent : colours.Card, wide: false);
                button.TooltipText = tip;
                button.Ink = main ? colours.OnAccent : lit ? colours.Accent : colours.Ink;
                button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                button.Put(GridBarIcon(icon, main ? 36 : 26, u), inked: true);
                button.Pressed += run;
                controls.AddChild(button);
                row.Add(button);
            }
            Add("GridMusicShuffle", "music-shuffle", _music.Queue.Shuffle ? T("Aleatorio: activado", "Shuffle: on") : T("Aleatorio: desactivado", "Shuffle: off"),
                () => _music.SetShuffle(!_music.Queue.Shuffle), _music.Queue.Shuffle);
            Add("GridMusicPrevious", "music-previous", T("Anterior", "Previous"), _music.Previous);
            Add("GridMusicToggle", _music.Playing ? "music-pause" : "music-play", _music.Playing ? T("Pausar", "Pause") : T("Reanudar", "Resume"), _music.Toggle, main: true);
            Add("GridMusicNext", "music-next", T("Siguiente", "Next"), _music.Next);
            var repeat = _music.Queue.Repeat;
            Add("GridMusicRepeat", repeat == MusicRepeat.One ? "music-repeat-one" : "music-repeat",
                repeat switch { MusicRepeat.One => T("Repetir: canción", "Repeat: song"), MusicRepeat.All => T("Repetir: todo", "Repeat: all"), _ => T("Repetir: desactivado", "Repeat: off") },
                () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)), repeat != MusicRepeat.Off);
            lines.Add([.. row]);

            var sound = new PanelContainer { CustomMinimumSize = new Vector2(0, Px(44)), MouseFilter = MouseFilterEnum.Ignore };
            var pill = GridKit.Box(colours.Card, Px(22), 0, null, 0);
            pill.ContentMarginLeft = pill.ContentMarginRight = Px(18);
            sound.AddThemeStyleboxOverride("panel", pill);
            var level = Spaced(new HBoxContainer(), Px(12));
            sound.AddChild(level);
            level.AddChild(GridBarIcon("music-volume", 22, u, colours.Ink));
            volume = new GridMusicBar { Name = "GridMusicVolume", Thickness = Px(6), Track = colours.Line, Fill = colours.Accent, Picked = value => _music.SetVolume((int)Math.Round(value * 100)) };
            level.AddChild(volume);
            percent = Fixed("100 %", 15, 700, colours.Ink);
            percent.HorizontalAlignment = HorizontalAlignment.Right;
            percent.CustomMinimumSize = new Vector2(Px(50), 0);
            level.AddChild(percent);
            body.AddChild(sound);

            var upcoming = _music.Queue.Upcoming;
            if (upcoming.Count > 1)
                body.AddChild(Following(upcoming, 3, T("A continuación", "Up next"), T($"{upcoming.Count - 1} en la cola", $"{upcoming.Count - 1} in the queue"), 2));
        }

        void Quiet(VBoxContainer body)
        {
            bool any = _database.Music.Albums().Count > 0;
            body.Alignment = BoxContainer.AlignmentMode.Center;
            var disc = new PanelContainer { CustomMinimumSize = Vector2.One * Px(190), SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            disc.AddThemeStyleboxOverride("panel", GridKit.Box(colours.Card, Px(95), 0, null, 0));
            disc.AddChild(GridBarIcon("grid-music", 84, u, colours.Accent));
            body.AddChild(disc);
            body.AddChild(Lines(Text(T("No suena nada", "Nothing is playing"), 27, 800, colours.Ink),
                Text(any ? T("Pon toda tu música o elige un álbum.", "Play all your music or choose an album.") : T("Añade música desde la biblioteca.", "Add music from the library."), 17, 600, colours.Soft),
                HorizontalAlignment.Center));
            if (!any)
                return;
            var play = Make("GridMusicShuffleAll", T("Reproducir al azar", "Shuffle all"), 60, 30, colours.Accent, wide: true, 28, 28, 12);
            play.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            play.Ink = colours.OnAccent;
            play.Put(GridBarIcon("music-shuffle", 24, u), inked: true);
            play.Put(Fixed(T("Reproducir al azar", "Shuffle all"), 19, 800, Colors.White), inked: true);
            play.Pressed += ShuffleAll;
            body.AddChild(play);
            lines.Add([play]);
        }

        Control Following(IReadOnlyList<long> upcoming, int limit, string text, string right, int gap)
        {
            var list = Spaced(new VBoxContainer(), Px(gap));
            list.AddChild(Heading(text, right));
            var albums = _database.Music.Albums().ToDictionary(album => album.Id);
            var tracks = _database.Music.TracksById(upcoming.Skip(1).Take(limit));
            for (int index = 1; index < upcoming.Count && index <= limit; index++)
            {
                if (tracks.GetValueOrDefault(upcoming[index]) is not { } track)
                    continue;
                int ahead = index;
                var album = albums.GetValueOrDefault(track.AlbumId);
                var row = Row($"GridMusicQueue{index}", Picture(album?.Cover ?? album?.Cd, 42, 11), track.Title, track.Artist.Length > 0 ? track.Artist : album?.Title ?? "", Clock(track.DurationMs));
                row.Pressed += () => _music.JumpAhead(ahead);
                list.AddChild(row);
                lines.Add([row]);
            }
            return list;
        }

        void Queue(VBoxContainer body)
        {
            var upcoming = _music.Queue.Upcoming;
            if (_music.Track is not { } track || upcoming.Count == 0)
            {
                body.Alignment = BoxContainer.AlignmentMode.Center;
                body.AddChild(Lines(Text(T("La cola está vacía", "The queue is empty"), 22, 800, colours.Ink),
                    Text(T("Elige una lista o un álbum en Tu música.", "Choose a playlist or an album in Your music."), 17, 600, colours.Soft), HorizontalAlignment.Center));
                return;
            }
            var now = Spaced(new VBoxContainer(), Px(8));
            now.AddChild(Heading(T("Suena ahora", "Now playing")));
            var current = Row("GridMusicQueue0", Picture(_music.Album?.Cover ?? _music.Album?.Cd, 42, 11), track.Title, track.Artist.Length > 0 ? track.Artist : _music.Album?.Title ?? "", "", now: true);
            current.Pressed += _music.Toggle;
            now.AddChild(current);
            lines.Add([current]);
            body.AddChild(now);
            if (upcoming.Count > 1)
                body.AddChild(Following(upcoming, 40, T("Después", "Next"), Songs(upcoming.Count - 1), 8));
        }

        void Mine(VBoxContainer body)
        {
            void Start(IEnumerable<long> tracks)
            {
                if (tracks.ToArray() is { Length: > 0 } ids)
                    _music.Play(ids);
            }
            var favorites = _database.Music.FavoriteTracks(profile.Id);
            var playlists = _database.Music.Playlists(profile.Id);
            if (favorites.Count > 0 || playlists.Count > 0)
            {
                var list = Spaced(new VBoxContainer(), Px(6));
                list.AddChild(Heading(T("Listas", "Playlists")));
                void Entry(string name, string? image, string icon, string title, int count, Func<IEnumerable<long>> tracks)
                {
                    var row = Row(name, Picture(image, 42, 11, icon), title, Songs(count), "");
                    row.Pressed += () => Start(tracks());
                    list.AddChild(row);
                    lines.Add([row]);
                }
                if (favorites.Count > 0)
                    Entry("GridMusicFavorites", null, "music-heart", T("Favoritas", "Favourites"), favorites.Count,
                        () => _database.Music.AllTracks().Where(track => favorites.Contains(track.Id)).Select(track => track.Id));
                foreach (var playlist in playlists)
                    Entry($"GridMusicPlaylist{playlist.Id}", playlist.Image, "music-list", playlist.Name, playlist.TrackCount,
                        () => _database.Music.PlaylistTracks(playlist.Id).Select(track => track.Id));
                body.AddChild(list);
            }
            // The last ones added; the whole collection is in the library, one button below.
            var recent = _database.Music.Albums().OrderByDescending(album => album.Id).Take(24).ToArray();
            if (recent.Length > 0)
            {
                var list = Spaced(new VBoxContainer(), Px(10));
                list.AddChild(Heading(T("Álbumes recientes", "Recent albums")));
                foreach (var three in recent.Chunk(3))
                {
                    var row = Spaced(new HBoxContainer(), Px(6));
                    list.AddChild(row);
                    var line = new List<Control>();
                    foreach (var album in three)
                    {
                        var tile = Make($"GridMusicAlbum{album.Id}", $"{album.Title}, {album.Artist}", 212, 24, Colors.Transparent, wide: true, 8, 8);
                        tile.CustomMinimumSize = new Vector2(Px(160), 0);
                        var stack = tile.Put(Spaced(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }, Px(6)));
                        stack.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                        stack.AddChild(Picture(album.Cover ?? album.Cd, 146, 18));
                        Label title = Text(album.Title, 16, 700, Colors.White), artist = Text(album.Artist, 14, 600, Colors.White);
                        tile.Inked(title);
                        tile.Inked(artist, 0.78f);
                        stack.AddChild(Lines(title, artist));
                        tile.Pressed += () => Start(_database.Music.Tracks(album.Id).Select(track => track.Id));
                        row.AddChild(tile);
                        line.Add(tile);
                    }
                    for (int empty = three.Length; empty < 3; empty++)
                        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(Px(160), 0), MouseFilter = MouseFilterEnum.Ignore });
                    lines.Add([.. line]);
                }
                body.AddChild(list);
            }
            if (lines.Count == 0)
            {
                body.Alignment = BoxContainer.AlignmentMode.Center;
                body.AddChild(Lines(Text(T("Todavía no hay música", "No music yet"), 22, 800, colours.Ink),
                    Text(T("Añádela desde la biblioteca.", "Add it from the library."), 17, 600, colours.Soft), HorizontalAlignment.Center));
            }
        }

        // Up and down go through the lines, left and right along one; nothing leads out of the panel.
        void Link()
        {
            List<Control[]> all = [[.. tabButtons], .. lines, [library]];
            for (int line = 0; line < all.Count; line++)
                for (int at = 0; at < all[line].Length; at++)
                {
                    var item = all[line][at];
                    Control Near(int other)
                    {
                        if (other < 0 || other >= all.Count)
                            return item;
                        if (other == 0)
                            return tabButtons[tab];
                        var row = all[other];
                        // From the tabs and the single rows, a row of controls is entered by its middle; a row of albums, by its start.
                        return row.Length == all[line].Length ? row[at] : row.FirstOrDefault(control => control.Name == "GridMusicToggle")
                            ?? row[Math.Min(all[line].Length == 1 || line == 0 ? 0 : at, row.Length - 1)];
                    }
                    item.FocusNeighborTop = item.GetPathTo(Near(line - 1));
                    item.FocusNeighborBottom = item.GetPathTo(Near(line + 1));
                    item.FocusNeighborLeft = item.GetPathTo(all[line][Math.Max(0, at - 1)]);
                    item.FocusNeighborRight = item.GetPathTo(all[line][Math.Min(all[line].Length - 1, at + 1)]);
                }
        }

        // What the page shows: when it changes, the page is drawn again with the same button selected.
        string Signature() => tab == 2 ? "" : $"{_music.Active} {_music.Playing} {_music.Track?.Id} {_music.Album?.Id} {_music.Queue.Shuffle} {_music.Queue.Repeat} {string.Join(',', _music.Queue.Upcoming.Take(41))}";

        void Changed()
        {
            if (!open || waiting || Signature() == shown)
                return;
            // Later: the change may come from a button of the page itself.
            waiting = true;
            Callable.From(() =>
            {
                waiting = false;
                if (open && Signature() != shown)
                    Build(GetViewport().GuiGetFocusOwner() is { } owner && panel.IsAncestorOf(owner) ? owner.Name.ToString() : null);
            }).CallDeferred();
        }

        void Tick()
        {
            if (!open)
                return;
            if (progress is not null && elapsed is not null && total is not null)
            {
                progress.Value = _music.LengthMs > 0 ? _music.PositionMs / (float)_music.LengthMs : 0;
                elapsed.Text = Clock(_music.PositionMs);
                total.Text = Clock(_music.LengthMs);
            }
            if (volume is not null && percent is not null)
            {
                volume.Value = _music.Volume / 100f;
                percent.Text = $"{_music.Volume} %";
            }
        }

        void Place()
        {
            var size = GetViewportRect().Size;
            float unit = Mathf.Clamp(size.Y / 1080f, 0.55f, 2.4f);
            bool first = tabButtons.Count == 0;
            if (first || !Mathf.IsEqualApprox(unit, u))
            {
                u = unit;
                Frame();
            }
            float width = Mathf.Min(560 * u, size.X - 48 * u);
            // The XMB's options are a band from top to bottom; the others float.
            float around = xmb ? 0 : 24 * u;
            panel.Position = new Vector2(size.X - width - around, around);
            panel.Size = new Vector2(width, size.Y - around * 2);
        }

        void FocusMoved(Control control)
        {
            if (open && panel.IsAncestorOf(control))
                Hints();
        }

        void InputKindMoved()
        {
            if (open)
                Frame();
        }

        void Close()
        {
            if (!open)
                return;
            open = false;
            _gridMusicClose = null;
            _music.Changed -= Changed;
            GetTree().ProcessFrame -= Tick;
            GetViewport().SizeChanged -= Place;
            GetViewport().GuiFocusChanged -= FocusMoved;
            InputKindChanged -= InputKindMoved;
            _back = previousBack;
            _viewOptions = previousOptions;
            layer.QueueFree();
            if (IsInstanceValid(opener) && opener.IsVisibleInTree())
                opener.GrabFocus();
            RefreshInputHints();
        }

        root.Tab = step =>
        {
            int next = Math.Clamp(tab + step, 0, names.Length - 1);
            if (next == tab)
                return;
            tab = next;
            Build();
        };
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
        Place();
        _music.Changed += Changed;
        GetTree().ProcessFrame += Tick;
        GetViewport().SizeChanged += Place;
        GetViewport().GuiFocusChanged += FocusMoved;
        InputKindChanged += InputKindMoved;
        _back = Close;
        _viewOptions = _ => OpenLibrary();
        _gridMusicClose = Close;
        RefreshInputHints();
    }
}
