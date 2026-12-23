using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid (R3), inspired by iiSU and Cocoon: a light, soft console home screen over the whole window. Distribution A
/// presents the selected game above the grid (its artwork fading into the background, its logo, name and details);
/// distribution B is the grid alone with the selected name in a small pill. Games, folders, widgets and shortcuts share
/// one modular grid of rounded icons with a luminous selection outline.
/// </summary>
public partial class ProfilesScreen
{
    private bool _gridEditing;
    private const Key GridEditKey = Key.F4;
    private static bool GridEditKeyAvailable => LauncherInput.Shortcuts.Values.All(shortcut => shortcut.Key != (long)GridEditKey);
    /// <summary>A widget just made in the widget editor, lifted on the next Grid so it can be placed (2026-12-15).</summary>
    private long _gridLiftWidget;
    /// <summary>Opens the widget editor from the Grid on screen (the panel's «Añadir widget» after it closes).</summary>
    private Action? _gridOpenWidgetEditor;
    private GridSurface? _gridSurface;

    /// <summary>Opens the Grid with <paramref name="selected"/> (or a folder) selected.</summary>
    /// <remarks>
    /// With <paramref name="folder"/> the Grid shows that folder full screen; Back returns to the main Grid. A page,
    /// when given without a selection, selects the first item of that page.
    /// </remarks>
    private void ShowGrid(LauncherProfile active, int page = -1, long selected = 0, long folder = 0, long selectedFolder = 0, int slot = -1)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "GridBrowser", LauncherInterface.Grid);
        var firstFocus = BuildGrid(browser, active, preview: false, page, selected, folder: folder, selectedFolder: selectedFolder, slot: slot);
        var exit = _back;
        var surface = _gridSurface;
        _back = () =>
        {
            if (surface is not null && IsInstanceValid(surface) && (surface.CancelHold() || surface.CollapseFolder()))
                return;
            if (_gridEditing)
            {
                _gridEditing = false;
                long current = surface?.SelectedSlot is int slot ? surface.GameAt(slot) ?? 0 : 0;
                long currentFolder = surface?.SelectedSlot is int at ? surface.FolderAt(at) ?? 0 : 0;
                int widgetSlot = surface?.SelectedSlot is int widgetAt && surface.WidgetAt(widgetAt) is not null ? widgetAt : -1;
                _gridSounds?.Play(GridSounds.Cue.Back);
                ShowGrid(active, -1, current, selectedFolder: currentFolder, slot: widgetSlot);
                return;
            }
            if (folder != 0)
            {
                _gridSounds?.Play(GridSounds.Cue.Back);
                ShowGrid(active, -1, 0, selectedFolder: folder);
                return;
            }
            if (_database.Collections.GetGridPreferences(active.Id).CollectionId is not null)
            {
                SetGridCollection(active.Id, null);
                _gridSounds?.Play(GridSounds.Cue.Back);
                ShowGrid(active, selected: surface?.SelectedSlot is int slot ? surface.GameAt(slot) ?? 0 : 0);
                return;
            }
            exit?.Invoke();
        };
        Control? focus = firstFocus ?? WindowLayer.FirstFocusable(browser);
        // Rebuilt under a window that previews on it (Editar interfaz), the window keeps the focus; it returns to the
        // Grid when the window closes.
        if (_windowLayer.Count == 0)
            focus?.GrabFocus();
        else if (focus is not null)
            _windowLayer.Retarget(focus);
        ScheduleInterfaceTutorial(active, LauncherInterface.Grid, browser, focus ?? browser, "GridTutorial", InterfaceTutorialText(LauncherInterface.Grid));
    }

    private Control? BuildGrid(VBoxContainer browser, LauncherProfile? profile, bool preview, int page = -1, long selected = 0,
        Control? above = null, long folder = 0, long selectedFolder = 0, int slot = -1)
    {
        var (art, sounds) = GridServices();
        art.CancelPending();
        if (!preview && profile is not null)
        {
            // 2026-12-15: every folder is manual and the Grid shows a named collection; earlier data is brought along.
            _database.GridLayouts.ConvertAutomaticFolders(profile.Id);
            _database.Collections.AdoptGridFilter(profile.Id, T("Colección de la Cuadrícula", "Grid collection"));
        }
        var preferences = preview || profile is null
            ? new GridPreferences(GameFilter.All)
            : _database.Collections.GetGridPreferences(profile.Id);
        // A collection's theme, or the day or night theme, replaces the look while it applies (2026-12-20).
        var appearance = preferences.Appearance.Effective(preferences.CollectionId, DateTime.Now);
        _gridTypography = appearance.Typography;
        _gridJumpButton = appearance.Jump;
        bool reduce = profile?.Settings.Display.ReduceMotion ?? _display.ReduceMotion;
        bool highContrast = profile?.Settings.Display.HighContrast ?? false;
        sounds.Enabled = !preview && appearance.Sounds && _controls.Sounds && appearance.SoundVolume > 0;
        sounds.Level = appearance.SoundVolume / 100f;
        IReadOnlyList<GridFolder> folders = preview || profile is null ? [] : _database.GridLayouts.Folders(profile.Id);
        var openFolder = folders.FirstOrDefault(item => item.Id == folder);
        var collection = preview || profile is null || preferences.CollectionId is not long collectionId ? null
            : _database.UserCollections.Get(profile.Id, collectionId);
        IReadOnlyList<GameEntry> matching = preview || profile is null
            ? _library.ListPage().Entries
            : openFolder is not null ? _database.GridLayouts.FolderGames(profile.Id, openFolder)
            : collection is not null ? _database.UserCollections.Games(profile.Id, collection)
            : _database.Collections.List(profile.Id, GameFilter.All);
        bool filtered = collection is not null && openFolder is null;
        // A: the tabs Recientes, Favoritos and Pendientes show part of the library in their own order; Todos keeps the
        // free layout (2026-12-20).
        int tab = !preview && profile is not null && openFolder is null && collection is null && appearance.Distribution == GridDistribution.Presentation
            && appearance.Shows(GridChrome.Tabs) ? _gridTab : 3;
        if (tab == 0)
        {
            var launches = _database.Collections.LastLaunches(profile!.Id);
            matching = [.. matching.Where(game => launches.ContainsKey(game.Id)).OrderByDescending(game => launches[game.Id])];
        }
        else if (tab == 1)
            matching = [.. matching.Where(game => game.Personal.Favorite)];
        else if (tab == 2)
            matching = [.. matching.Where(game => game.Personal.Status == GameStatus.Pending)];
        bool tabbed = tab < 3;
        bool samples = preview && matching.Count == 0;
        IReadOnlyList<GameEntry> games = samples
            ? [new(-1, GameSource.Windows, "", T("Carrera nocturna", "Night race"), "Windows", ""),
                new(-2, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                new(-3, GameSource.Windows, "", T("Bosque de niebla", "Forest of mist"), "Windows", "")]
            : matching;
        // The free layout belongs to the whole library; a collection or a folder is shown in its own order.
        bool freeLayout = !preview && profile is not null && !filtered && openFolder is null && !tabbed;
        // In a collection, edit mode shows the rest of the library faded after it, to drag any game in (2026-12-15).
        bool collectionLayout = !preview && profile is not null && filtered;
        if (!freeLayout && !collectionLayout)
            _gridEditing = false;
        bool editing = (freeLayout || collectionLayout) && _gridEditing;
        var members = games.Select(game => game.Id).ToHashSet();
        if (editing && collectionLayout)
            games = [.. games, .. _database.Library.ListAll(profile!.Id).Where(game => !members.Contains(game.Id))];
        IReadOnlyList<GridItem?> arrangement = freeLayout ? _database.GridLayouts.Arrange(profile!.Id, games) : games.Select(GridItem.Of).ToArray();
        var manualFolders = folders.Where(item => !item.Automatic).ToArray();
        var icons = preview || profile is null ? new Dictionary<long, GridGameIcon>() : _database.GridLayouts.GameIcons(profile.Id);
        bool hasItems = arrangement.Any(item => item is not null);
        // A, C and D show the selected game above the library; B gives the library the whole window (2026-12-20).
        var layout = appearance.Distribution;
        bool presentationShown = layout != GridDistribution.Full;
        bool panelLayout = layout == GridDistribution.Panel, handheld = layout == GridDistribution.Handheld, barLayout = layout == GridDistribution.Full;
        var font = GridFont();

        // ---- Composition: background, presentation, grid and pills, all drawn over the whole window ----
        var root = new Control { Name = "GridRoot", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore, ClipContents = true };
        browser.AddChild(root);
        var backdrop = new GridBackdrop { Appearance = appearance, ReduceMotion = reduce };
        root.AddChild(backdrop);
        bool dark = backdrop.Dark || highContrast;
        if (highContrast)
            backdrop.Appearance = appearance with { Background = GridBackgroundKind.Solid, Color = "000000", Color2 = "000000", Dots = false };
        var ink = dark ? Colors.White : new Color("26304a");
        var inkSoft = dark ? new Color(1, 1, 1, 0.72f) : new Color("5d6782");
        if (!highContrast && appearance.ImageMode == GridBackgroundImage.Custom && appearance.BackgroundImage is { } custom)
            art.Request("grid-background:" + custom, () => LoadGridMediaImage(custom, 2560), texture =>
            {
                if (IsInstanceValid(backdrop) && backdrop.IsInsideTree())
                    backdrop.Show(texture);
            });

        bool imageBackground = !highContrast && appearance.ImageMode != GridBackgroundImage.None;
        bool gameBackground = imageBackground && appearance.ImageMode == GridBackgroundImage.Game;
        var hero = new GridHero { Name = "GridPresentation", Visible = presentationShown && hasItems, ReduceMotion = reduce,
            BlendIntoImageBackground = imageBackground, Card = panelLayout || handheld,
            Fade = new Color(appearance.Color).Lerp(new Color(appearance.Color2), appearance.PresentationHeight / 100f), Dark = dark };
        if (highContrast)
            hero.Fade = Colors.Black;
        root.AddChild(hero);
        var details = new Control { Name = "GridPresentationDetails", MouseFilter = MouseFilterEnum.Ignore };
        hero.AddChild(details);
        var logo = new TextureRect
        {
            Name = "GridPresentationLogo", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Visible = false, MouseFilter = MouseFilterEnum.Ignore
        };
        details.AddChild(logo);
        var title = new Label { Name = "GridSelectionTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Bottom };
        title.AddThemeFontOverride("font", font);
        title.AddThemeColorOverride("font_color", panelLayout || handheld ? Colors.White : ink);
        details.AddChild(title);
        // The game's data and, on a line of their own, its actions (2026-12-20).
        var metadataRow = new VBoxContainer { Name = "GridPresentationRow", MouseFilter = MouseFilterEnum.Ignore };
        hero.AddChild(metadataRow);
        var actionsRow = new HBoxContainer { Name = "GridActions", MouseFilter = MouseFilterEnum.Ignore };
        var chips = new HBoxContainer { Name = "GridPresentationChips", MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter };
        metadataRow.AddChild(chips);
        // With the presentation, the trailer plays inside it from its own button (2026-12-15); up from the first row reaches it.
        var trailerButton = new Button
        {
            Name = "GridTrailerButton", Text = "▶  " + T("Tráiler", "Trailer"), Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Ver el tráiler", "Watch the trailer")
        };
        // A: Jugar, Tráiler and Más; C: Continuar, Tráiler and Más; D: Tráiler and the blue Abrir (2026-12-20).
        var playButton = new Button
        {
            Name = "GridPlayButton", Text = "▶  " + (panelLayout ? T("Continuar", "Continue") : handheld ? T("Abrir", "Open") : T("Jugar", "Play")),
            Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Jugar al juego seleccionado", "Play the selected game")
        };
        var moreButton = new Button
        {
            Name = "GridMoreButton", Text = "•••", Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            TooltipText = T("Más opciones", "More options"), AccessibilityName = T("Más opciones", "More options")
        };
        trailerButton.Text = "⊡  " + T("Tráiler", "Trailer");
        bool onPicture = panelLayout;
        var softFill = onPicture ? new Color(1, 1, 1, 0.2f) : dark ? new Color(1, 1, 1, 0.16f) : Colors.White;
        var softInk = onPicture || dark ? Colors.White : GridKit.Ink;
        var playFill = handheld ? new Color("2f8cff") : GridKit.Accent;
        foreach (var (button, fill, text) in new[] { (playButton, playFill, Colors.White), (trailerButton, softFill, softInk), (moreButton, softFill, softInk) })
        {
            button.AddThemeFontOverride("font", GridFont(800));
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var box = GridKit.Box(state.Contains("hover") ? fill.Lightened(0.1f) : fill, 30, 0, null, 18, 8);
                box.ShadowColor = new Color(0.1f, 0.14f, 0.3f, 0.16f);
                box.ShadowSize = 6;
                box.ShadowOffset = new Vector2(0, 2);
                button.AddThemeStyleboxOverride(state, box);
            }
            button.AddThemeStyleboxOverride("focus", GridKit.Focus(30, 18));
            foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
                button.AddThemeColorOverride(colour, text);
        }
        if (handheld)
        {
            actionsRow.AddChild(trailerButton);
            actionsRow.AddChild(playButton);
        }
        else
        {
            actionsRow.AddChild(playButton);
            actionsRow.AddChild(trailerButton);
            actionsRow.AddChild(moreButton);
            metadataRow.AddChild(actionsRow);
        }
        var caseView = presentationShown && appearance.ShowCases && !preview && profile is not null
            ? new PresentationTurntable("GridCase") { FocusMode = FocusModeEnum.None }
            : null;
        if (caseView is not null)
            hero.AddChild(caseView);
        var caption = new Label { Name = "GridSelectionCaption", Visible = false, MouseFilter = MouseFilterEnum.Ignore };

        // Distribution B: the selected name in a small pill at the top; the grid takes the rest.
        var namePill = Pill("GridNamePill", dark);
        var nameLabel = new Label { Name = "GridNameText", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center };
        nameLabel.AddThemeFontOverride("font", font);
        nameLabel.AddThemeColorOverride("font_color", ink);
        namePill.AddChild(nameLabel);
        namePill.Visible = !presentationShown && hasItems && appearance.Names == GridNameMode.OnSelect;
        if (!preview)
            _gridHintsHidden = !appearance.Shows(GridChrome.Hints);
        if (barLayout)
        {
            var tag = GridKit.Box(new Color("1f2434"), 14, 0, null, 14, 6);
            tag.ShadowColor = new Color(0, 0, 0, 0.25f);
            tag.ShadowSize = 8;
            namePill.AddThemeStyleboxOverride("panel", tag);
            nameLabel.AddThemeColorOverride("font_color", Colors.White);
            nameLabel.AddThemeFontOverride("font", GridFont(700));
        }
        root.AddChild(namePill);
        if (!presentationShown)
        {
            title.Name = "GridPresentationTitle";
            nameLabel.Name = "GridSelectionTitle";
            title = nameLabel;
        }

        var surface = new GridSurface
        {
            Name = "GridTiles", Visible = hasItems || editing, ReduceMotion = reduce, Indicators = appearance.Indicators, TileFont = font,
            AccessibilityName = T("Cuadrícula de juegos", "Game grid"),
            Sounds = preview ? null : sounds, DotColor = ink
        };
        root.AddChild(surface);
        if (!preview)
        {
            _gridSurface = surface;
            // The library handles its own edges (EdgeReached): the engine never moves the focus out of it by itself.
            var stay = new NodePath(".");
            surface.FocusNeighborTop = surface.FocusNeighborBottom = surface.FocusNeighborLeft = surface.FocusNeighborRight = stay;
            // D: grey frames round the icons, as on the handheld consoles. The frame, corners, shadow and names follow
            // Personalizar Cuadrícula.
            var selectionColour = appearance.SelectionColor.Length > 0 ? new Color("#" + appearance.SelectionColor) : (Color?)null;
            GridTile.FrameColour = appearance.IconFrame == GridIconFrame.Colour ? selectionColour ?? GridKit.Accent
                : handheld ? new Color("c7ccd6") : Colors.White;
            GridTile.Frameless = appearance.IconFrame == GridIconFrame.None;
            GridTile.Corners = appearance.IconCorners;
            GridTile.Shadow = appearance.IconShadow;
            GridTile.Names = appearance.Names == GridNameMode.Always;
            surface.Spacing = appearance.Spacing / 100f;
            surface.SelectedScale = appearance.SelectionScale / 100f;
            surface.SelectionStyle = appearance.Selection;
            surface.SelectionColour = selectionColour;
        }

        // ---- Chrome of each layout, as in the approved mock-ups (2026-12-20) ----
        // A: profile and collection at the top left; music, videos, search and the clock at the top right; tabs above the
        // library. B: one floating bar at the foot. C: a dark rail at the left. D: a dark status strip, round shortcuts
        // and a zoom bar.
        float chromeUnit = Mathf.Clamp(GetViewportRect().Size.Y / 1080f, 0.55f, 2.4f);
        bool chromeShown = !preview && !editing;
        // The bars were redrawn on 2026-12-23 (canvas approved): one family of icons and the same measures in every window.
        var clockPill = Pill("GridClockPill", dark);
        var (clockSize, dateSize) = layout switch { GridDistribution.Panel => (34, 16), GridDistribution.Handheld => (26, 17), _ => (26, 15) };
        bool onDark = dark || panelLayout || handheld;
        var clock = GridBarLabel("", GridFont(800), clockSize, chromeUnit, onDark ? Colors.White : ink);
        clock.Name = "GridClock";
        var clockDate = GridBarLabel("", GridFont(600), dateSize, chromeUnit, panelLayout ? new Color("b8c0d8") : handheld ? new Color("c3cade") : dark ? new Color("cfd6ea") : GridKit.InkSoft);
        clockDate.Name = "GridClockDate";
        clockPill.Visible = !preview && layout == GridDistribution.Presentation;
        root.AddChild(clockPill);

        int libraryCount = matching.Count;
        string scopeName = openFolder is not null ? T("Carpeta: ", "Folder: ") + openFolder.Name
            : collection?.Name ?? (_gridTab < 3 && layout == GridDistribution.Presentation ? T("Todos los juegos", "All games") : T("Todos los juegos", "All games"));
        var avatar = profile is null ? null : ProfileAvatarTexture(profile.Id, 128);
        string countText = libraryCount == 1 ? T("1 juego", "1 game") : T($"{libraryCount} juegos", $"{libraryCount} games");
        string profileTip = T("Perfil y menú", "Profile and menu"), collectionTip = T("Cambiar de colección", "Change collection");
        var clear = Colors.Transparent;

        // The collection: its name, how many games it has and the arrow; in B two lines with its icon.
        GridBarButton CollectionButton()
        {
            var button = new GridBarButton
            {
                Name = "GridCollectionButton", AccessibilityName = collectionTip, TooltipText = collectionTip, Unit = chromeUnit, Wide = true,
                Extent = barLayout ? 60 : handheld ? 48 : 52, Radius = barLayout ? 19 : handheld ? 24 : 26, Gap = barLayout ? 14 : 12,
                PadLeft = barLayout ? 16 : handheld ? 12 : 10, PadRight = barLayout ? 16 : handheld ? 12 : 14,
                Fill = barLayout ? dark ? new Color(1, 1, 1, 0.1f) : new Color("f1f3fa") : clear, Ink = onDark ? Colors.White : ink
            };
            if (barLayout)
            {
                var (tone, plate) = GridShortcutColours("grid-collection");
                button.Put(GridBarIcon("grid-collection", 28, chromeUnit, dark ? plate : tone));
                var name = GridBarLabel(Shorten(scopeName, 28), GridFont(700), 19, chromeUnit);
                button.Inked(name);
                button.Put(GridBarLines(name, GridBarLabel(countText, GridFont(600), 14, chromeUnit, dark ? new Color("cfd6ea") : GridKit.InkSoft)));
            }
            else
            {
                button.Put(GridBarLabel(Shorten(scopeName, 32), GridFont(700), handheld ? 19 : 20, chromeUnit), inked: true);
                var count = GridBarLabel(libraryCount.ToString(PlayCulture()), GridFont(700), handheld ? 15 : 16, chromeUnit);
                var plate = GridKit.Box(handheld ? new Color("3b4160") : dark ? new Color(1, 1, 1, 0.14f) : new Color("e8ebf8"), (int)(14 * chromeUnit), 0, null, 0);
                plate.ContentMarginLeft = plate.ContentMarginRight = 11 * chromeUnit;
                plate.ContentMarginTop = plate.ContentMarginBottom = 2 * chromeUnit;
                // The plate is drawn apart from the number, which takes the button's ink.
                var badge = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
                badge.AddThemeStyleboxOverride("panel", plate);
                badge.AddChild(count);
                button.Inked(count);
                button.Put(badge);
            }
            button.Put(GridBarIcon("grid-down", 20, chromeUnit), inked: true);
            return button;
        }

        // The shortcut of each layout: open with its name in A, a coloured plate in B, a line in C and a round button in D.
        GridBarButton Shortcut(string name, string icon, string text)
        {
            var (tone, plate) = GridShortcutColours(icon);
            return layout switch
            {
                GridDistribution.Full => GridIconButton(name, icon, text, GridFont(700), chromeUnit, 60, 28, 19, dark ? new Color(tone.Lightened(0.25f), 0.38f) : plate,
                    dark ? plate : tone, tone, Colors.White, tipped: true, lift: 8),
                GridDistribution.Handheld => GridIconButton(name, icon, text, GridFont(700), chromeUnit, 76, 34, 38, Colors.White, tone, tone, Colors.White, shadow: true),
                _ => GridIconButton(name, icon, text, GridFont(700), chromeUnit, 52, 26, 26, clear, ink, GridKit.Accent, Colors.White, named: true)
            };
        }
        var profileButton = GridAvatarButton(avatar, profileTip, barLayout ? 60 : handheld ? 48 : 52, chromeUnit, dark);
        var collectionButton = CollectionButton();
        var musicButton = Shortcut("GridMusicButton", "grid-music", T("Música", "Music"));
        var videosButton = Shortcut("GridVideosButton", "grid-video", T("Vídeos", "Videos"));
        var searchButton = Shortcut("GridSearchButton", "grid-search", T("Buscar", "Search"));
        var editButton = Shortcut("GridEditButton", "grid-edit", T("Editar", "Edit"));

        // What plays: in the music button in A and B, in a card at the foot of the rail in C and in the strip in D.
        BoxContainer? songHolder = null;
        PanelContainer? songCard = null;
        (long Track, bool Playing)? songShown = null;
        void MusicLook()
        {
            if (!IsInstanceValid(root) || preview)
                return;
            bool active = _music.Active && _music.Track is not null && appearance.Shows(GridChrome.Song);
            var now = active ? (_music.Track!.Id, _music.Playing) : (-1L, false);
            if (songShown == now)
                return;
            songShown = now;
            string title = active ? _music.Track!.Title : "", detail = active ? GridSongDetail() : "";
            GridEqualizer Bars(Color tint) => new() { Unit = chromeUnit, Tint = tint, Playing = _music.Playing, Still = reduce };
            if (songHolder is not null)
            {
                foreach (var child in songHolder.GetChildren())
                {
                    songHolder.RemoveChild(child);
                    child.QueueFree();
                }
                songHolder.Visible = active;
                if (songCard is not null)
                    songCard.Visible = active;
                if (!active)
                    return;
                var pink = new Color("ff8ba3");
                if (handheld)
                {
                    songHolder.AddChild(GridSongCover(32, 8, chromeUnit));
                    songHolder.AddChild(GridBarLabel(Shorten(title, 34), GridFont(700), 17, chromeUnit));
                    songHolder.AddChild(Bars(pink));
                    return;
                }
                var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                head.AddChild(GridSongCover(48, 12, chromeUnit));
                head.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                head.AddChild(Bars(pink));
                songHolder.AddChild(head);
                var first = GridBarLabel(title, GridFont(700), 16, chromeUnit);
                var second = GridBarLabel(detail, GridFont(600), 14, chromeUnit, new Color("c3cade"));
                foreach (var line in new[] { first, second })
                    line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                second.Visible = detail.Length > 0;
                songHolder.AddChild(GridBarLines(first, second));
                return;
            }
            var (tone, plate) = GridShortcutColours("grid-music");
            musicButton.Clear();
            musicButton.Wide = active;
            musicButton.AccessibilityName = active ? T($"Música: suena {title}", $"Music: playing {title}") : T("Música", "Music");
            musicButton.TooltipText = musicButton.AccessibilityName;
            if (!active)
            {
                (musicButton.PadLeft, musicButton.PadRight) = (16, 20);
                musicButton.Fill = barLayout ? dark ? new Color(tone.Lightened(0.25f), 0.38f) : plate : clear;
                musicButton.Ink = barLayout ? dark ? plate : tone : ink;
                musicButton.SelectedFill = barLayout ? tone : GridKit.Accent;
                musicButton.SelectedInk = Colors.White;
                musicButton.Put(GridBarIcon("grid-music", barLayout ? 28 : 26, chromeUnit), inked: true);
                if (!barLayout)
                    musicButton.NameWhenSelected(GridBarLabel(T("Música", "Music"), GridFont(700), 18, chromeUnit));
            }
            else
            {
                (musicButton.PadLeft, musicButton.PadRight) = (6, 18);
                musicButton.Fill = dark ? new Color(1, 0.49f, 0.592f, 0.2f) : plate;
                musicButton.Ink = ink;
                musicButton.SelectedFill = null;
                musicButton.SelectedInk = null;
                musicButton.Put(GridSongCover(barLayout ? 48 : 40, barLayout ? 14 : 20, chromeUnit));
                var name = GridBarLabel(Shorten(title, 26), GridFont(700), 17, chromeUnit);
                if (barLayout && detail.Length > 0)
                {
                    musicButton.Inked(name);
                    musicButton.Put(GridBarLines(name, GridBarLabel(Shorten(detail, 28), GridFont(600), 14, chromeUnit, dark ? new Color("e6cfd8") : new Color("5d4a5c"))));
                }
                else
                    musicButton.Put(name, inked: true);
                musicButton.Put(Bars(new Color(dark ? "ff7d97" : "d93c5c")));
            }
            musicButton.Refresh();
        }

        Control Divider(float height, float left, float right)
        {
            var space = new MarginContainer { Name = "GridDivider", MouseFilter = MouseFilterEnum.Ignore };
            space.AddThemeConstantOverride("margin_left", (int)(left * chromeUnit));
            space.AddThemeConstantOverride("margin_right", (int)(right * chromeUnit));
            space.AddChild(new ColorRect
            {
                Color = dark ? new Color(1, 1, 1, 0.2f) : new Color("d9deec"), CustomMinimumSize = new Vector2(Mathf.Max(1, 2 * chromeUnit), height * chromeUnit),
                MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter
            });
            return space;
        }
        StyleBoxFlat Frame(Color fill, float radius, float left, float top, float right, float bottom, int shadow)
        {
            var box = GridKit.Box(fill, (int)(radius * chromeUnit), 0, null, 0, (int)(shadow * chromeUnit));
            (box.ContentMarginLeft, box.ContentMarginTop, box.ContentMarginRight, box.ContentMarginBottom) =
                (left * chromeUnit, top * chromeUnit, right * chromeUnit, bottom * chromeUnit);
            box.CornerDetail = 16;
            return box;
        }

        var shortcuts = new List<Button>();
        Control shortcutHolder;
        Control? topLeft = null;
        PanelContainer? whiteStrip = null;
        Label? stripName = null, stripCaption = null, sectionTitle = null;
        TextureRect? stripIcon = null;
        ProgressBar? scrollBar = null;
        HBoxContainer? tabsRow = null;
        var statusStrip = new ColorRect { Name = "GridStatusStrip", Color = new Color("232838"), Visible = handheld && !preview, MouseFilter = MouseFilterEnum.Ignore };
        switch (layout)
        {
            case GridDistribution.Full:
            {
                var bar = new HBoxContainer { Name = "GridShortcuts", MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
                bar.AddThemeConstantOverride("separation", (int)(12 * chromeUnit));
                foreach (var item in new Control[] { profileButton, collectionButton, Divider(40, 6, 6), searchButton, musicButton, videosButton, editButton })
                    bar.AddChild(item);
                if (appearance.Shows(GridChrome.Clock))
                {
                    bar.AddChild(Divider(40, 6, 6));
                    bar.AddChild(GridBarLines(clock, clockDate, HorizontalAlignment.Right));
                }
                shortcuts.AddRange([profileButton, collectionButton, searchButton, musicButton, videosButton, editButton]);
                var dock = new PanelContainer { Name = "GridDock", MouseFilter = MouseFilterEnum.Ignore };
                dock.AddThemeStyleboxOverride("panel", Frame(dark ? new Color(0.1f, 0.12f, 0.18f, 0.94f) : Colors.White, 32, 16, 16, 28, 16, 18));
                dock.AddChild(bar);
                shortcutHolder = dock;
                break;
            }
            case GridDistribution.Panel:
            {
                var column = new VBoxContainer { Name = "GridShortcuts", MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Begin };
                column.AddThemeConstantOverride("separation", (int)(10 * chromeUnit));
                column.CustomMinimumSize = new Vector2(188 * chromeUnit, 0);
                foreach (var unused in new Control[] { profileButton, collectionButton, musicButton, videosButton, searchButton, editButton })
                    unused.QueueFree();
                // The names of the lines fill the rail, so all of them start at the same place.
                GridBarButton Line(string name, string icon, string text, bool active = false)
                {
                    var button = new GridBarButton
                    {
                        Name = name, AccessibilityName = text, Unit = chromeUnit, Extent = 60, Radius = 18, Wide = true, PadLeft = 16, PadRight = 14, Gap = 14,
                        Fill = active ? GridKit.Accent : clear, SelectedFill = active ? GridKit.Accent : new Color("3b4160"),
                        Ink = active ? Colors.White : new Color("d5dbec"), SelectedInk = Colors.White
                    };
                    button.Put(GridBarIcon(icon, 26, chromeUnit), inked: true);
                    button.Put(GridBarLabel(text, GridFont(700), 18, chromeUnit), inked: true).SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    return button;
                }
                profileButton = new GridBarButton
                {
                    Name = "GridProfileButton", AccessibilityName = profileTip, TooltipText = profileTip, Unit = chromeUnit, Extent = 64, Radius = 32, Wide = true,
                    PadLeft = 4, PadRight = 8, Gap = 12, SelectedFill = new Color("3b4160")
                };
                profileButton.Put(GridAvatar(avatar, 56, chromeUnit, dark));
                var profileName = GridBarLabel(profile?.Name ?? "", GridFont(800), 18, chromeUnit);
                profileName.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                profileButton.Put(GridBarLines(profileName, GridBarLabel(T("Ver menú", "Open menu"), GridFont(600), 14, chromeUnit, new Color("b8c0d8"))))
                    .SizeFlagsHorizontal = SizeFlags.ExpandFill;
                column.AddChild(profileButton);
                column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2 * chromeUnit), MouseFilter = MouseFilterEnum.Ignore });
                GridBarButton[] rail =
                [
                    Line("GridHomeButton", "grid-home", T("Inicio", "Home"), active: true),
                    Line("GridCollectionButton", "grid-collection", T("Colección", "Collection")),
                    Line("GridSearchButton", "grid-search", T("Buscar", "Search")),
                    Line("GridMusicButton", "grid-music", T("Música", "Music")),
                    Line("GridVideosButton", "grid-video", T("Vídeos", "Videos")),
                    Line("GridEditButton", "grid-edit", T("Editar", "Edit"))
                ];
                foreach (var button in rail)
                    column.AddChild(button);
                column.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                songCard = new PanelContainer { Name = "GridRailSong", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
                songCard.AddThemeStyleboxOverride("panel", Frame(new Color("343a57"), 18, 12, 12, 12, 10, 0));
                songHolder = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                songHolder.AddThemeConstantOverride("separation", (int)(6 * chromeUnit));
                songCard.AddChild(songHolder);
                column.AddChild(songCard);
                if (appearance.Shows(GridChrome.Clock))
                {
                    var foot = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
                    foreach (string edge in new[] { "left", "right" })
                        foot.AddThemeConstantOverride($"margin_{edge}", (int)(6 * chromeUnit));
                    var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                    lines.AddThemeConstantOverride("separation", (int)(8 * chromeUnit));
                    lines.AddChild(new ColorRect { Color = new Color("3b4160"), CustomMinimumSize = new Vector2(0, Mathf.Max(1, 2 * chromeUnit)), MouseFilter = MouseFilterEnum.Ignore });
                    lines.AddChild(GridBarLines(clock, clockDate));
                    foot.AddChild(lines);
                    column.AddChild(foot);
                }
                shortcuts.Add(profileButton);
                shortcuts.AddRange(rail);
                var frame = new PanelContainer { Name = "GridRail", MouseFilter = MouseFilterEnum.Stop };
                frame.AddThemeStyleboxOverride("panel", Frame(new Color("262a3d"), 28, 12, 16, 12, 16, 16));
                frame.AddChild(column);
                shortcutHolder = frame;
                sectionTitle = new Label { Name = "GridSectionTitle", MouseFilter = MouseFilterEnum.Ignore,
                    Text = Shorten(scopeName, 40) + $"   {libraryCount}" };
                sectionTitle.AddThemeFontOverride("font", GridFont(800));
                sectionTitle.AddThemeColorOverride("font_color", ink);
                sectionTitle.Visible = !preview && hasItems;
                root.AddChild(sectionTitle);
                break;
            }
            case GridDistribution.Handheld:
            {
                var row = new HBoxContainer { Name = "GridShortcuts", Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
                row.AddThemeConstantOverride("separation", (int)(18 * chromeUnit));
                (string Name, string Icon, string Text)[] round =
                [
                    ("GridMusicButton", "grid-music", T("Música", "Music")), ("GridVideosButton", "grid-video", T("Vídeos", "Videos")),
                    ("GridSearchButton", "grid-search", T("Buscar", "Search")), ("GridCollectionButton", "grid-collection", T("Colección", "Collection")),
                    ("GridEditButton", "grid-edit", T("Editar", "Edit")), ("GridMenuButton", "grid-more", T("Más", "More"))
                ];
                foreach (var item in round)
                {
                    var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center, CustomMinimumSize = new Vector2(100 * chromeUnit, 0) };
                    column.AddThemeConstantOverride("separation", (int)(8 * chromeUnit));
                    var button = Shortcut(item.Name, item.Icon, item.Text);
                    button.TooltipText = "";
                    button.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
                    column.AddChild(button);
                    var word = GridBarLabel(item.Text, GridFont(600), 18, chromeUnit, ink);
                    word.HorizontalAlignment = HorizontalAlignment.Center;
                    button.FocusEntered += () => word.AddThemeFontOverride("font", GridFont(800));
                    button.FocusExited += () => word.AddThemeFontOverride("font", GridFont(600));
                    column.AddChild(word);
                    row.AddChild(column);
                    shortcuts.Add(button);
                }
                foreach (var unused in new Control[] { musicButton, videosButton, searchButton, editButton })
                    unused.QueueFree();
                shortcutHolder = row;

                // The status strip: profile and collection at the left; the song and the clock at the right.
                var stripRow = new HBoxContainer { Name = "GridStatusRow", MouseFilter = MouseFilterEnum.Ignore };
                stripRow.AddThemeConstantOverride("separation", (int)(8 * chromeUnit));
                stripRow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                statusStrip.AddChild(stripRow);
                stripRow.AddChild(new Control { CustomMinimumSize = new Vector2(10, 0) * chromeUnit, MouseFilter = MouseFilterEnum.Ignore });
                profileButton.SizeFlagsVertical = collectionButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                stripRow.AddChild(profileButton);
                collectionButton.FocusMode = FocusModeEnum.Click;
                profileButton.FocusMode = FocusModeEnum.Click;
                stripRow.AddChild(collectionButton);
                stripRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                songHolder = new HBoxContainer { Name = "GridStatusMusic", MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, Visible = false };
                songHolder.AddThemeConstantOverride("separation", (int)(12 * chromeUnit));
                stripRow.AddChild(songHolder);
                if (appearance.Shows(GridChrome.Clock))
                {
                    var when = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
                    when.AddThemeConstantOverride("separation", (int)(12 * chromeUnit));
                    when.AddChild(new Control { CustomMinimumSize = new Vector2(4 * chromeUnit, 0), MouseFilter = MouseFilterEnum.Ignore });
                    when.AddChild(clockDate);
                    when.AddChild(clock);
                    stripRow.AddChild(when);
                }
                stripRow.AddChild(new Control { CustomMinimumSize = new Vector2(20, 0) * chromeUnit, MouseFilter = MouseFilterEnum.Ignore });

                // The white strip under the game: its icon, name and data, with Tráiler and Abrir at the right.
                whiteStrip = new PanelContainer { Name = "GridHandheldStrip", MouseFilter = MouseFilterEnum.Ignore, Visible = !preview && hasItems };
                whiteStrip.AddThemeStyleboxOverride("panel", GridKit.Box(new Color(1, 1, 1, 0.97f), 0, 0, null, (int)(22 * chromeUnit), 10));
                var inside = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                inside.AddThemeConstantOverride("separation", (int)(14 * chromeUnit));
                whiteStrip.AddChild(inside);
                stripIcon = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    CustomMinimumSize = new Vector2(54, 54) * chromeUnit, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
                stripIcon.Material = GridTile.MaskFor(stripIcon.CustomMinimumSize, 10 * chromeUnit);
                inside.AddChild(stripIcon);
                var words = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
                words.AddThemeConstantOverride("separation", 0);
                inside.AddChild(words);
                stripName = new Label { Name = "GridHandheldName", MouseFilter = MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
                stripName.AddThemeFontOverride("font", GridFont(800));
                stripName.AddThemeColorOverride("font_color", GridKit.Ink);
                words.AddChild(stripName);
                stripCaption = new Label { Name = "GridHandheldCaption", MouseFilter = MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
                stripCaption.AddThemeFontOverride("font", GridFont(600));
                stripCaption.AddThemeColorOverride("font_color", new Color("6b7489"));
                words.AddChild(stripCaption);
                actionsRow.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                actionsRow.AddThemeConstantOverride("separation", (int)(12 * chromeUnit));
                inside.AddChild(actionsRow);
                root.AddChild(whiteStrip);

                // The blue bar shows where the view is. The icon size changes only in Personalizar Cuadrícula (2026-12-23).
                scrollBar = new ProgressBar { Name = "GridScrollBar", MaxValue = 1, Step = 0.001, ShowPercentage = false, MouseFilter = MouseFilterEnum.Ignore,
                    Visible = chromeShown && hasItems };
                scrollBar.AddThemeFontSizeOverride("font_size", 1);
                scrollBar.AddThemeStyleboxOverride("background", Frame(new Color("cfd6e6"), 5, 0, 0, 0, 0, 0));
                scrollBar.AddThemeStyleboxOverride("fill", Frame(new Color("2f7bea"), 5, 0, 0, 0, 0, 0));
                root.AddChild(scrollBar);
                break;
            }
            default:
            {
                // Two capsules: the profile with the collection, and the shortcuts with the clock.
                var capsule = dark ? new Color("1c2132e6") : new Color(1, 1, 1, 0.95f);
                bool profileOn = appearance.Shows(GridChrome.Profile), collectionOn = appearance.Shows(GridChrome.Collection);
                var left = new PanelContainer { Name = "GridTopLeft", MouseFilter = MouseFilterEnum.Ignore };
                left.AddThemeStyleboxOverride("panel", Frame(capsule, 34, 8, 8, 8, 8, 10));
                var leftRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                leftRow.AddThemeConstantOverride("separation", (int)(8 * chromeUnit));
                leftRow.AddChild(profileButton);
                leftRow.AddChild(collectionButton);
                left.AddChild(leftRow);
                topLeft = profileOn || collectionOn ? left : null;
                left.Visible = false;
                root.AddChild(left);
                var right = new HBoxContainer { Name = "GridShortcuts", MouseFilter = MouseFilterEnum.Ignore };
                right.AddThemeConstantOverride("separation", (int)(6 * chromeUnit));
                bool clockOn = appearance.Shows(GridChrome.Clock), buttonsOn = chromeShown && new[] { GridChrome.Music, GridChrome.Videos, GridChrome.Search }.Any(appearance.Shows);
                foreach (var button in new[] { musicButton, videosButton, searchButton })
                {
                    button.Visible = chromeShown;
                    right.AddChild(button);
                }
                if (clockOn)
                {
                    if (buttonsOn)
                        right.AddChild(Divider(34, 8, 8));
                    right.AddChild(GridBarLines(clock, clockDate, HorizontalAlignment.Right));
                }
                clockPill.AddThemeStyleboxOverride("panel", Frame(capsule, 34, buttonsOn ? 8 : 26, 8, clockOn ? 26 : 8, 8, 10));
                clockPill.AddChild(right);
                clockPill.Visible = !preview && (clockOn || buttonsOn);
                editButton.QueueFree();
                shortcuts.AddRange([profileButton, collectionButton, musicButton, videosButton, searchButton]);
                shortcutHolder = right;
                // The tabs: Recientes, Favoritos, Pendientes and Todos; LB and RB change them.
                if (!preview && openFolder is null && collection is null)
                {
                    tabsRow = new HBoxContainer { Name = "GridTabs", MouseFilter = MouseFilterEnum.Ignore };
                    tabsRow.AddThemeConstantOverride("separation", (int)(22 * chromeUnit));
                    string[] tabNames = [T("Recientes", "Recent"), T("Favoritos", "Favourites"), T("Pendientes", "Backlog"), T("Todos", "All")];
                    for (int index = 0; index < tabNames.Length; index++)
                    {
                        int at = index;
                        bool on = index == _gridTab;
                        var tabButton = new Button { Name = $"GridTab{index}", Text = tabNames[index], FocusMode = FocusModeEnum.None, Flat = true };
                        var line = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0), BorderColor = on ? GridKit.Accent : new Color(0, 0, 0, 0), BorderWidthBottom = (int)Mathf.Max(2, 3 * chromeUnit),
                            ContentMarginBottom = 4 * chromeUnit, ContentMarginTop = 2 };
                        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                            tabButton.AddThemeStyleboxOverride(state, line);
                        foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                            tabButton.AddThemeColorOverride(colour, on ? ink : inkSoft);
                        tabButton.AddThemeFontOverride("font", GridFont(on ? 800 : 600));
                        tabButton.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(13, 20 * chromeUnit));
                        tabButton.Pressed += () => _gridShoulders?.Invoke(at - _gridTab);
                        tabsRow.AddChild(tabButton);
                    }
                    root.AddChild(tabsRow);
                }
                break;
            }
        }
        // Personalizar Cuadrícula › Barra y botones: hidden buttons leave the bar, the rail or the row (2026-12-20).
        (string Name, GridChrome Item)[] optional =
        [
            ("GridProfileButton", GridChrome.Profile), ("GridCollectionButton", GridChrome.Collection), ("GridSearchButton", GridChrome.Search),
            ("GridMusicButton", GridChrome.Music), ("GridVideosButton", GridChrome.Videos)
        ];
        foreach (var (name, item) in optional.Where(entry => !appearance.Shows(entry.Item)))
        {
            foreach (var button in root.FindChildren(name, "Button", true, false).OfType<Button>())
            {
                button.Visible = false;
                // A round button carries its word in a label beside it.
                if (button.GetParent() is VBoxContainer column && column.GetParent() is Node row && row.Name == "GridShortcuts")
                    column.Visible = false;
            }
            shortcuts.RemoveAll(button => button.Name == name);
        }
        if (layout != GridDistribution.Presentation)
            shortcutHolder.Visible = chromeShown;
        if (topLeft is not null)
            topLeft.Visible = chromeShown;
        if (shortcutHolder.GetParent() is null)
            root.AddChild(shortcutHolder);
        root.AddChild(statusStrip);
        // Without its clock the label still tells the time to the timer, outside the bars.
        foreach (var label in new[] { clock, clockDate })
            if (label.GetParent() is null)
            {
                label.Visible = false;
                root.AddChild(label);
            }
        MusicLook();
        _music.Changed += MusicLook;
        root.TreeExiting += () => _music.Changed -= MusicLook;

        // LB and RB: the tabs in A.
        _gridShoulders = null;
        _gridShouldersLabel = "";
        if (!preview && profile is not null && layout == GridDistribution.Presentation && tabsRow is not null)
        {
            _gridShouldersLabel = T("Pestañas", "Tabs");
            _gridShoulders = step =>
            {
                int next = Math.Clamp(_gridTab + step, 0, 3);
                if (next == _gridTab)
                    return;
                _gridTab = next;
                sounds.Play(GridSounds.Cue.Page);
                ShowGrid(profile);
            };
        }
        if (_gridShoulders is not null)
        {
            var keys = new GridShoulderKeys { Name = "GridShoulderKeys", MouseFilter = MouseFilterEnum.Ignore,
                Enabled = () => _windowLayer.Count == 0 && _menu is null && !_gridEditing, Step = step => _gridShoulders?.Invoke(step) };
            root.AddChild(keys);
        }
        // D: soft diagonal stripes over the background, as in the handheld console menus.
        if (handheld && !preview)
        {
            var stripes = new GridStripes { Name = "GridStripes", Ink = ink, MouseFilter = MouseFilterEnum.Ignore };
            root.AddChild(stripes);
            root.MoveChild(stripes, backdrop.GetIndex() + 1);
        }

        // The scope label (read by the tests and screen readers); the collection button shows it.
        var scopePill = Pill("GridScopePill", dark);
        var scope = new Label
        {
            // No overrun trimming: it would let the pill shrink to nothing. Long names are shortened instead.
            Name = "GridCollection", MouseFilter = MouseFilterEnum.Ignore,
            Text = Shorten(openFolder is not null ? T("Carpeta: ", "Folder: ") + openFolder.Name : T("Colección: ", "Collection: ") + (collection?.Name ?? ""), 64)
        };
        scope.AddThemeFontOverride("font", GridFont(600));
        scope.AddThemeColorOverride("font_color", ink);
        scopePill.AddChild(scope);
        scopePill.Visible = false;
        root.AddChild(scopePill);
        var editPill = Pill("GridEditPill", dark: false, accent: true);
        var editHint = new Label
        {
            Name = "GridEditHint", MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center,
            Text = collectionLayout
                ? T("Modo edición · Lleva un juego atenuado a la colección para añadirlo · Opciones: widgets, carpetas y colecciones · Atrás termina",
                    "Edit mode · Bring a faded game into the collection to add it · Options: widgets, folders and collections · Back finishes")
                : T("Modo edición · Confirmar levanta y suelta · Sobre una carpeta, entra en ella · Opciones: widgets, carpetas y colecciones · Atrás termina",
                    "Edit mode · Confirm lifts and drops · Over a folder, it goes in · Options: widgets, folders and collections · Back finishes")
        };
        editHint.AddThemeColorOverride("font_color", Colors.White);
        editPill.AddChild(editHint);
        editPill.Visible = editing;
        root.AddChild(editPill);
        var empty = new Label
        {
            Name = "GridEmpty", Visible = !hasItems && !editing, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center,
            Text = openFolder is not null ? T("La carpeta no tiene juegos. Atrás vuelve a la cuadrícula.", "The folder has no games. Back returns to the grid.")
                : filtered ? T("La colección no tiene juegos. Cámbiala o añade juegos desde el menú universal → Editar interfaz → Carpetas y colecciones.",
                "The collection has no games. Change it or add games from the universal menu → Edit interface → Folders and collections.")
                : tabbed ? T("No hay juegos en esta pestaña. LB y RB cambian de pestaña.", "No games in this tab. LB and RB change tabs.")
                : T("Importa juegos desde el menú universal → Biblioteca.", "Import games from the universal menu → Library.")
        };
        empty.AddThemeFontOverride("font", font);
        empty.AddThemeColorOverride("font_color", ink);
        root.AddChild(empty);
        var statusPill = Pill("GridStatusPill", dark);
        statusPill.Visible = false;
        root.AddChild(statusPill);
        var launchStatus = AddLaunchStatus(statusPill);
        launchStatus.AddThemeColorOverride("font_color", ink);
        launchStatus.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;

        // The capsules of A and the bar of B grow with the name of the selected button and with the song.
        void PlaceCapsules()
        {
            clockPill.Size = Vector2.Zero;
            clockPill.Size = clockPill.GetCombinedMinimumSize();
            clockPill.Position = new Vector2(root.Size.X - clockPill.Size.X - 32 * chromeUnit, 24 * chromeUnit);
            if (topLeft is null)
                return;
            topLeft.Size = Vector2.Zero;
            topLeft.Size = topLeft.GetCombinedMinimumSize();
            topLeft.Position = new Vector2(32 * chromeUnit, 24 * chromeUnit);
        }
        float dockHints = 0;
        void PlaceDock(float hints)
        {
            dockHints = hints;
            shortcutHolder.Size = Vector2.Zero;
            shortcutHolder.Size = shortcutHolder.GetCombinedMinimumSize();
            shortcutHolder.Position = new Vector2((root.Size.X - shortcutHolder.Size.X) / 2, root.Size.Y - hints - shortcutHolder.Size.Y - 22 * chromeUnit);
        }
        if (layout == GridDistribution.Presentation)
            clockPill.MinimumSizeChanged += PlaceCapsules;
        else if (barLayout)
            shortcutHolder.MinimumSizeChanged += () => PlaceDock(dockHints);

        // ---- Layout: proportions of the window, so every resolution and aspect looks alike ----
        void Arrange()
        {
            var size = root.Size;
            if (size.X < 10 || size.Y < 10)
                return;
            float unit = Mathf.Clamp(GetViewportRect().Size.Y / 1080f, 0.55f, 2.4f);
            if (preview)
                unit = Mathf.Clamp(size.Y / 1080f, 0.3f, 1);
            int text = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
            float textScale = Mathf.Max(1, text / 18f);
            // Room for the control hints at the foot; tiny windows (the headless test window is 64 pixels) keep most of it for the grid.
            float hints = preview ? 8 : Mathf.Min(Mathf.Max(52, 58 * unit * Mathf.Min(textScale, 1.4f)), size.Y * 0.12f);
            float margin = Mathf.Max(24, size.X * 0.035f);
            backdrop.Size = size;
            foreach (var child in root.GetChildren())
                if (child is GridStripes stripes)
                    stripes.Size = size;
            surface.IconScale = unit * (handheld ? 0.66f : 1);
            clockPill.Size = Vector2.Zero;
            clockPill.Size = clockPill.GetCombinedMinimumSize();
            float inset = 0, strip = 0, top, bottom = hints;
            bool chrome = shortcutHolder.Visible;

            // The bars around the library.
            if (panelLayout && !preview)
            {
                shortcutHolder.Visible = true;
                shortcutHolder.Size = Vector2.Zero;
                float railWidth = shortcutHolder.GetCombinedMinimumSize().X;
                shortcutHolder.Position = new Vector2(14 * unit, 14 * unit);
                shortcutHolder.Size = new Vector2(railWidth, size.Y - 28 * unit);
                inset = railWidth + 28 * unit;
            }
            // The mini player stands beside the rail of C, not over its clock.
            if (!preview && _gridRailInset != inset)
            {
                _gridRailInset = inset;
                PlaceMiniPlayer();
            }
            if (handheld && !preview)
            {
                strip = 64 * unit;
                statusStrip.Position = Vector2.Zero;
                statusStrip.Size = new Vector2(size.X, strip);
            }
            if (layout == GridDistribution.Presentation)
            {
                PlaceCapsules();
            }
            if (barLayout && chrome)
            {
                PlaceDock(hints);
                bottom = hints + shortcutHolder.Size.Y + 30 * unit;
            }
            if (scrollBar is { Visible: true })
            {
                scrollBar.Size = new Vector2(size.X - 2 * margin, 10 * unit);
                scrollBar.Position = new Vector2(margin, size.Y - hints - scrollBar.Size.Y - 24 * unit);
                bottom = hints + scrollBar.Size.Y + 34 * unit;
            }
            float span = size.X - inset;

            if (presentationShown && hasItems)
            {
                float height = Mathf.Round(size.Y * appearance.PresentationHeight / 100f);
                int gap = Math.Max(4, (int)(10 * unit));
                metadataRow.AddThemeConstantOverride("separation", (int)(14 * unit));
                actionsRow.AddThemeConstantOverride("separation", gap);
                chips.AddThemeConstantOverride("separation", gap);
                foreach (var button in new[] { playButton, trailerButton, moreButton })
                    button.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
                // In a short window the actions share the data's line, so the presentation keeps room for the case.
                if (!handheld)
                {
                    Node home = height < 380 ? chips : metadataRow;
                    if (actionsRow.GetParent() != home)
                    {
                        actionsRow.GetParent()?.RemoveChild(actionsRow);
                        home.AddChild(actionsRow);
                    }
                }
                var labels = chips.GetChildren().OfType<Label>().ToArray();
                chips.Visible = (labels.Length > 0 || actionsRow.GetParent() == chips) && !handheld;
                int chipFont = (int)Mathf.Max(text * 0.85f, 18 * unit);
                var widths = new float[labels.Length];
                float available = span - 2 * margin - gap * Math.Max(0, labels.Length - 1) - (panelLayout ? span * 0.3f : 0);
                for (int index = 0; index < labels.Length; index++)
                {
                    var chip = labels[index];
                    chip.AddThemeFontSizeOverride("font_size", chipFont);
                    var padding = (StyleBoxFlat)chip.GetThemeStylebox("normal");
                    padding.ContentMarginLeft = padding.ContentMarginRight = panelLayout ? 0 : Mathf.Clamp(size.X / 100f, 4, 14 * unit);
                    available -= padding.GetMinimumSize().X;
                    widths[index] = Mathf.Ceil(chip.GetThemeFont("font").GetStringSize(chip.Text, fontSize: chipFont).X);
                }
                float fit = Mathf.Clamp(available / Math.Max(1, widths.Sum()), 0, 1);
                for (int index = 0; index < labels.Length; index++)
                    labels[index].CustomMinimumSize = new Vector2(Mathf.Floor(widths[index] * fit) + labels[index].GetThemeStylebox("normal").GetMinimumSize().X, 0);
                title.AddThemeFontSizeOverride("font_size", (int)Mathf.Clamp(Mathf.Max(text * 1.6f, 56 * unit), 18, 140));

                if (panelLayout)
                {
                    // C: the game in a card of its own beside the rail.
                    hero.Position = new Vector2(inset, 14 * unit);
                    hero.Size = new Vector2(span - 14 * unit, height - 14 * unit);
                    hero.Material = GridTile.MaskFor(hero.Size, 26 * unit);
                    metadataRow.Size = Vector2.Zero;
                    metadataRow.Size = metadataRow.GetCombinedMinimumSize();
                    float pad = 44 * unit;
                    metadataRow.Position = new Vector2(pad, hero.Size.Y - metadataRow.Size.Y - pad * 0.8f);
                    float width = Mathf.Min(hero.Size.X * 0.5f, 900 * unit);
                    float headingHeight = Mathf.Max(1, Mathf.Min(hero.Size.Y * 0.38f, metadataRow.Position.Y - pad * 0.6f));
                    details.Size = new Vector2(width, headingHeight);
                    details.Position = new Vector2(pad, metadataRow.Position.Y - headingHeight - 8 * unit);
                    if (caseView is not null)
                    {
                        float side = Mathf.Max(1, Mathf.Min(hero.Size.Y - 2 * pad * 0.6f, hero.Size.X * 0.3f));
                        caseView.Position = new Vector2(hero.Size.X - side - pad, (hero.Size.Y - side) / 2);
                        caseView.Size = new Vector2(side, side);
                    }
                    float sectionY = hero.Position.Y + hero.Size.Y + 18 * unit;
                    if (sectionTitle is not null)
                    {
                        sectionTitle.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text, 24 * unit));
                        sectionTitle.Size = Vector2.Zero;
                        sectionTitle.Position = new Vector2(inset + 18 * unit, sectionY);
                        sectionY += sectionTitle.GetCombinedMinimumSize().Y;
                    }
                    top = sectionY;
                }
                else if (handheld)
                {
                    // D: the game's picture as a band under the status strip, the logo in the middle; a white strip below.
                    float band = Mathf.Round(height * 0.62f);
                    hero.Position = new Vector2(0, strip);
                    hero.Size = new Vector2(size.X, band);
                    hero.Material = null;
                    float width = Mathf.Min(size.X * 0.42f, 860 * unit);
                    float headingHeight = band * 0.62f;
                    details.Size = new Vector2(width, headingHeight);
                    details.Position = new Vector2((size.X - width) / 2, (band - headingHeight) / 2);
                    title.HorizontalAlignment = HorizontalAlignment.Center;
                    title.VerticalAlignment = VerticalAlignment.Center;
                    if (caseView is not null)
                    {
                        float side = band * 0.86f;
                        caseView.Position = new Vector2(size.X - side - margin, (band - side) / 2);
                        caseView.Size = new Vector2(side, side);
                    }
                    metadataRow.Visible = false;
                    float y = strip + band;
                    if (whiteStrip is not null)
                    {
                        stripName?.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 1.05f, 24 * unit));
                        stripCaption?.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.8f, 16 * unit));
                        whiteStrip.Size = Vector2.Zero;
                        whiteStrip.Size = new Vector2(size.X, whiteStrip.GetCombinedMinimumSize().Y);
                        whiteStrip.Position = new Vector2(0, y);
                        y += whiteStrip.Size.Y;
                    }
                    top = y;
                }
                else
                {
                    // A: the picture bleeds behind everything; data and actions at the lower left, the tabs at its foot.
                    hero.Position = Vector2.Zero;
                    hero.Size = new Vector2(size.X, height + 40 * unit);
                    hero.Material = null;
                    top = height - 8 * unit;
                    float tabsHeight = 0;
                    if (tabsRow is not null)
                    {
                        tabsRow.Size = Vector2.Zero;
                        tabsRow.Size = tabsRow.GetCombinedMinimumSize();
                        tabsHeight = tabsRow.Size.Y + 6 * unit;
                        tabsRow.Position = new Vector2(margin, top - tabsHeight + 4 * unit);
                    }
                    metadataRow.Size = Vector2.Zero;
                    metadataRow.Size = metadataRow.GetCombinedMinimumSize();
                    metadataRow.Position = new Vector2(margin, top - tabsHeight - metadataRow.Size.Y - 12 * unit);
                    float width = Mathf.Min(size.X * 0.46f, 980 * unit);
                    float headingHeight = Mathf.Min(Mathf.Clamp(height * 0.36f, 40, 300 * unit), Mathf.Max(1, metadataRow.Position.Y - 28 * unit));
                    details.Size = new Vector2(width, headingHeight);
                    details.Position = new Vector2(margin, metadataRow.Position.Y - headingHeight - 10 * unit);
                    if (caseView is not null)
                    {
                        float y = clockPill.Position.Y + clockPill.Size.Y + 6 * unit;
                        float side = Mathf.Max(1, Mathf.Min(metadataRow.Position.Y - y - 6 * unit, Mathf.Min(size.X * 0.3f, 370 * unit)));
                        float center = size.X - 160 * unit;
                        caseView.Position = new Vector2(Mathf.Min(center - side / 2, size.X - margin * 0.6f - side), y);
                        caseView.Size = new Vector2(side, side);
                    }
                }
                title.Size = details.Size;
                if (logo.Texture is { } texture)
                {
                    float aspect = (float)texture.GetWidth() / Math.Max(1, texture.GetHeight());
                    float logoWidth = Mathf.Min(details.Size.X, details.Size.Y * aspect);
                    float logoHeight = logoWidth / aspect;
                    logo.Size = new Vector2(logoWidth, logoHeight);
                    logo.Position = handheld ? (details.Size - logo.Size) / 2 : new Vector2(0, details.Size.Y - logoHeight);
                }
            }
            else
            {
                // B (and an empty library): the name travels with the selected game; the grid takes the window.
                nameLabel.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.8f, 18 * unit));
                namePill.Size = Vector2.Zero;
                namePill.CustomMinimumSize = Vector2.Zero;
                int nameSize = (int)Mathf.Max(text * 0.8f, 18 * unit);
                float measured = nameLabel.GetThemeFont("font").GetStringSize(nameLabel.Text, HorizontalAlignment.Left, -1, nameSize).X;
                namePill.CustomMinimumSize = new Vector2(Mathf.Min(size.X * 0.42f, measured + namePill.GetCombinedMinimumSize().X + 8 * unit), 0);
                namePill.Size = namePill.GetCombinedMinimumSize();
                namePill.Position = new Vector2((size.X - namePill.Size.X) / 2, 22 * unit);
                top = strip + (barLayout ? 36 * unit : 24 * unit + clockPill.Size.Y + 8 * unit);
                if (panelLayout)
                    top = 20 * unit;
            }
            if (handheld && chrome && hasItems)
            {
                shortcutHolder.Size = Vector2.Zero;
                shortcutHolder.Size = new Vector2(size.X, shortcutHolder.GetCombinedMinimumSize().Y);
                shortcutHolder.Position = new Vector2(0, top + 20 * unit);
                top = shortcutHolder.Position.Y + shortcutHolder.Size.Y + 4 * unit;
            }
            top = Mathf.Min(top, size.Y * 0.72f);
            surface.Position = new Vector2(inset, top);
            surface.Size = new Vector2(span, Mathf.Max(size.Y - top - bottom, size.Y * 0.2f));
            // B: the name below the selected game, dark like a tooltip.
            if (!presentationShown && surface.SelectedScreenRect() is { } picked && namePill.Visible)
            {
                if (namePill.GetIndex() < surface.GetIndex())
                    root.MoveChild(namePill, root.GetChildCount() - 1);
                var local = picked.Position - root.GetGlobalRect().Position;
                float y = local.Y + picked.Size.Y + 6 * unit;
                if (y + namePill.Size.Y > size.Y - bottom)
                    y = local.Y - namePill.Size.Y - 6 * unit;
                namePill.Position = new Vector2(Mathf.Clamp(local.X + (picked.Size.X - namePill.Size.X) / 2, margin * 0.4f, size.X - namePill.Size.X - margin * 0.4f), y);
            }
            scope.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
            editHint.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
            editPill.CustomMinimumSize = new Vector2(Mathf.Min(size.X * 0.62f, 1200 * unit), 0);
            editPill.Size = Vector2.Zero;
            editPill.Size = editPill.GetCombinedMinimumSize();
            editPill.Position = new Vector2((size.X - editPill.Size.X) / 2, 22 * unit);
            empty.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 1.2f, 28 * unit));
            empty.Position = new Vector2(size.X * 0.2f, size.Y * 0.4f);
            empty.Size = new Vector2(size.X * 0.6f, size.Y * 0.2f);
            launchStatus.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(text * 0.9f, 20 * unit));
            statusPill.CustomMinimumSize = Vector2.Zero;
            statusPill.Size = Vector2.Zero;
            statusPill.Size = statusPill.GetCombinedMinimumSize();
            statusPill.Position = new Vector2(margin * 0.6f + inset, size.Y - bottom - statusPill.Size.Y - 4 * unit);
        }
        root.Resized += Arrange;
        launchStatus.Draw += () =>
        {
            bool shown = launchStatus.Text.Length > 0;
            if (statusPill.Visible != shown)
                Callable.From(() =>
                {
                    statusPill.Visible = shown;
                    Arrange();
                }).CallDeferred();
        };

        // ---- Cells ----
        var byId = games.ToDictionary(game => game.Id);
        var byFolder = folders.ToDictionary(item => item.Id);
        var byWidget = arrangement.Where(item => item?.Widget is not null).Select(item => item!.Widget!).ToDictionary(widget => widget.Id);
        var folderGames = new Dictionary<long, IReadOnlyList<GameEntry>>();
        IReadOnlyList<GameEntry> GamesOf(GridFolder item)
        {
            if (!folderGames.TryGetValue(item.Id, out var list))
                folderGames[item.Id] = list = profile is null ? [] : _database.GridLayouts.FolderGames(profile.Id, item);
            return list;
        }
        var widgetMedia = new Dictionary<long, GridWidgetMedia?>();
        surface.Binder = (tile, cell) =>
        {
            switch (cell.Kind)
            {
                case GridTileKind.Folder when byFolder.TryGetValue(cell.Id, out var cellFolder):
                    BindFolderTile(tile, cellFolder, profile!, GamesOf(cellFolder));
                    break;
                case GridTileKind.Widget when byWidget.TryGetValue(cell.Id, out var widget):
                    BindWidgetTile(tile, widget, profile!, appearance, widgetMedia);
                    break;
                default:
                    if (byId.TryGetValue(cell.Id, out var game))
                        BindGameTile(tile, game, profile, appearance, icons, samples);
                    break;
            }
        };
        surface.Configure(arrangement.Select(item => item is null ? null
                : item.Folder is { } cellFolder ? new GridSurface.Tile(cellFolder.Id, cellFolder.Name, Folder: true)
                : item.Widget is { } widget ? new GridSurface.Tile(widget.Id, WidgetText(profile!, widget), Widget: true,
                    Image: widget.Kind == GridWidgetKind.Image, Width: widget.Width, Height: widget.Height)
                : new GridSurface.Tile(item.Game!.Id, item.Game.Title, Faded: collectionLayout && editing && !members.Contains(item.Game.Id))).ToArray(),
            preferences.Navigation, preferences.TileSize, editing);
        var clockTimer = new Godot.Timer { Name = "GridClockTimer", WaitTime = 15, Autostart = true };
        void Tick()
        {
            clock.Text = DateTime.Now.ToString("t", PlayCulture());
            clockDate.Text = DateTime.Now.ToString("ddd d MMM", PlayCulture());
        }
        clockTimer.Timeout += () =>
        {
            Tick();
            Arrange();
        };
        browser.AddChild(clockTimer);
        Tick();

        // ---- The selected item: presentation, name and background ----
        var debounce = new Godot.Timer { Name = "GridPresentationDelay", WaitTime = 0.09, OneShot = true };
        browser.AddChild(debounce);
        GameEntry? pending = null;
        GridFolder? pendingFolder = null;
        var caseDelay = caseView is null ? null : new Godot.Timer { Name = "GridCaseDelay", WaitTime = 0.35, OneShot = true };
        if (caseDelay is not null && caseView is not null && profile is not null)
        {
            caseView.AddChild(caseDelay);
            caseDelay.Timeout += () =>
            {
                if (pending is not { } game)
                    return;
                var built = BuildPhysicalModel(caseView.Pivot, "GridCaseModel", profile, game,
                    _database.PhysicalFormats.Assign(game), _database.Metadata.GetDetails(game.Id));
                caseView.ShowModel(built.Size, reduce);
            };
        }
        int lastSlot = -1;
        void ShowPresentationLogo(Texture2D? texture)
        {
            logo.Texture = texture;
            logo.Visible = texture is not null;
            title.Visible = texture is null;
        }

        // D: the white strip names the selected game with its icon and its data in one line.
        void SyncStrip()
        {
            if (stripName is null || stripCaption is null || stripIcon is null || !IsInstanceValid(stripName))
                return;
            stripName.Text = pending?.Title ?? title.Text;
            stripCaption.Text = string.Join("  ·  ", chips.GetChildren().OfType<Label>().Select(label => label.Text));
            if (pending is { } named && profile is not null && !samples && stripIcon.GetMeta("game", 0L).AsInt64() != named.Id)
            {
                var icon = stripIcon;
                icon.SetMeta("game", named.Id);
                icon.Texture = null;
                RequestGameArt(profile, named.Id, [ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card], 160, (texture, _) =>
                {
                    if (IsInstanceValid(icon) && icon.GetMeta("game", 0L).AsInt64() == named.Id)
                        icon.Texture = texture;
                });
            }
        }
        if (scrollBar is not null)
        {
            void Scrolled()
            {
                if (IsInstanceValid(scrollBar) && IsInstanceValid(surface))
                    scrollBar.Value = Mathf.Max(0.04f, surface.ScrollProgress);

            }
            GetTree().ProcessFrame += Scrolled;
            root.TreeExiting += () => GetTree().ProcessFrame -= Scrolled;
        }

        void ShowSelection(int slot)
        {
            lastSlot = slot;
            long? previousGame = pending?.Id;
            pending = null;
            pendingFolder = null;
            bool widgetSelected = false;
            chips.GetChildren().OfType<Label>().ToList().ForEach(child =>
            {
                chips.RemoveChild(child);
                child.QueueFree();
            });
            if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game))
            {
                title.Text = game.Title;
                caption.Text = samples ? T("Juego de ejemplo", "Sample game") : game.Edition.Length == 0 ? game.Platform : $"{game.Platform} · {game.Edition}";
                pending = game;
            }
            else if (surface.FolderAt(slot) is { } folderId && byFolder.TryGetValue(folderId, out var cellFolder))
            {
                title.Text = cellFolder.Name;
                caption.Text = FolderCaption(cellFolder, GamesOf(cellFolder).Count);
                pendingFolder = cellFolder;
            }
            else if (surface.WidgetAt(slot) is { } widgetId && byWidget.TryGetValue(widgetId, out var widget))
            {
                widgetSelected = true;
                title.Text = widget.Kind is GridWidgetKind.App or GridWidgetKind.Music ? surface.TileNode(slot)?.Title ?? WidgetName(widget.Kind) : WidgetName(widget.Kind);
                caption.Text = WidgetCaption(widget);
            }
            else
            {
                title.Text = T("Hueco libre", "Empty cell");
                caption.Text = surface.Holding is null ? "" : T("Confirma para mover aquí", "Confirm to move it here");
            }
            if (presentationShown && previousGame != pending?.Id)
            {
                ShowPresentationLogo(null);
                ChangeCaseSelection();
            }
            SyncStrip();
            Callable.From(SyncStrip).CallDeferred();
            // Screen readers name the selected cell.
            surface.AccessibilityName = caption.Text.Length > 0 ? $"{title.Text}, {caption.Text}" : title.Text;
            bool actions = presentationShown && pending is not null && !samples && !editing;
            if (playButton.Visible != actions || moreButton.Visible != actions)
            {
                playButton.Visible = moreButton.Visible = actions;
                Callable.From(Arrange).CallDeferred();
            }
            if (presentationShown)
            {
                title.Visible = !widgetSelected && !logo.Visible;
                if (widgetSelected)
                    trailerButton.Hide();
                else if (caption.Text.Length > 0)
                    AddChip(caption.Text);
            }
            else
            {
                // B: the tag below the game names its platform too.
                if (pending is { } named && caption.Text.Length > 0)
                    title.Text = $"{named.Title} · {caption.Text}";
                namePill.Visible = hasItems && !widgetSelected;
                Callable.From(Arrange).CallDeferred();
            }
            // Artwork and statistics wait until the selection rests, so holding a direction stays smooth.
            if (debounce.IsInsideTree())
                debounce.Start(reduce ? 0.02 : 0.09);
        }

        void ChangeCaseSelection()
        {
            if (caseView is null || caseDelay is null || !caseDelay.IsInsideTree())
                return;
            caseDelay.Stop();
            caseView.ClearModel();
            if (pending is not null)
                caseDelay.Start();
        }

        void AddChip(string text, string? icon = null)
        {
            var chip = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                VerticalAlignment = VerticalAlignment.Center };
            var box = new StyleBoxFlat { BgColor = panelLayout ? new Color(0, 0, 0, 0) : dark ? new Color(1, 1, 1, 0.14f) : new Color(1, 1, 1, 0.82f),
                ShadowColor = new Color(0, 0, 0, panelLayout ? 0 : 0.06f), ShadowSize = panelLayout ? 0 : 4 };
            box.SetCornerRadiusAll(40);
            box.ContentMarginLeft = box.ContentMarginRight = 16;
            box.ContentMarginTop = box.ContentMarginBottom = 4;
            chip.AddThemeStyleboxOverride("normal", box);
            chip.AddThemeColorOverride("font_color", panelLayout ? new Color(1, 1, 1, 0.85f) : ink);
            chip.AddThemeFontOverride("font", GridFont(panelLayout ? 700 : 600));
            if (panelLayout && chips.GetChildCount() > 0)
                chip.Text = "·  " + chip.Text;
            chips.AddChild(chip);
            if (actionsRow.GetParent() == chips)
                chips.MoveChild(actionsRow, chips.GetChildCount() - 1);
            SyncStrip();
            Callable.From(Arrange).CallDeferred();
        }

        debounce.Timeout += () =>
        {
            bool hasTrailer = presentationShown && !samples && profile is not null && pending is { } shown && _database.Videos.List(shown.Id).Count > 0;
            if (trailerButton.Visible != hasTrailer)
            {
                trailerButton.Visible = hasTrailer;
                Callable.From(Arrange).CallDeferred();
            }
            if (pending is { } game)
            {
                if (!samples && profile is not null)
                {
                    var details = appearance.Details;
                    var stats = _database.Sessions.Get(profile.Id, game.Id);
                    if (stats.Observed > TimeSpan.Zero && details.HasFlag(GridDetails.PlayTime))
                        AddChip(T("Jugado: ", "Played: ") + FormatPlayTime(stats.Observed));
                    if (stats.LastLaunched is { } last && details.HasFlag(GridDetails.LastPlayed))
                        AddChip(T("Última vez: ", "Last played: ") + last.ToLocalTime().ToString("d MMM yyyy", PlayCulture()));
                    var metadata = _database.Metadata.GetDetails(game.Id);
                    string facts = string.Join(" · ", new[]
                    {
                        details.HasFlag(GridDetails.Year) ? metadata.ReleaseYear : "",
                        details.HasFlag(GridDetails.Genre) ? metadata.Genre.Split(',', ';')[0].Trim() : ""
                    }.Where(value => value.Length > 0));
                    if (facts.Length > 0 && presentationShown)
                        AddChip(facts);
                    if (game.Personal.Rating is int rating and > 0 && details.HasFlag(GridDetails.Rating))
                        AddChip(new string('★', Math.Clamp(rating, 1, 5)) + new string('☆', 5 - Math.Clamp(rating, 1, 5)));
                    if (game.Availability == GameAvailability.NotInstalled)
                        AddChip(T("No instalado", "Not installed"));
                    else if (details.HasFlag(GridDetails.Installed))
                        AddChip(T("Instalado", "Installed"));
                }
                if (samples)
                    return;
                if (gameBackground)
                {
                    hero.Show(null);
                    RequestGameArt(profile, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover, ResourceKind.Icon], 1920, (texture, _) =>
                    {
                        if (IsInstanceValid(backdrop) && backdrop.IsInsideTree() && pending?.Id == game.Id)
                            backdrop.Show(texture);
                    });
                }
                else
                {
                    RequestGameArt(profile, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card], 1920, (texture, _) =>
                    {
                        if (IsInstanceValid(hero) && hero.IsInsideTree() && pending?.Id == game.Id)
                            hero.Show(texture);
                    });
                }
                if (presentationShown && appearance.TitleLogo)
                    RequestGameArt(profile, game.Id, [ResourceKind.Logo], 1024, (texture, _) =>
                    {
                        if (!IsInstanceValid(logo) || !logo.IsInsideTree() || pending?.Id != game.Id)
                            return;
                        ShowPresentationLogo(texture);
                        Arrange();
                    });
            }
            else
            {
                hero.Show(null);
                if (appearance.ImageMode == GridBackgroundImage.Game)
                    backdrop.Show(null);
                if (pendingFolder is { } shownFolder && GamesOf(shownFolder).FirstOrDefault() is { } firstGame)
                    RequestGameArt(profile, firstGame.Id, [ResourceKind.Background, ResourceKind.Screenshot], 1920, (texture, _) =>
                    {
                        if (IsInstanceValid(hero) && pendingFolder?.Id == shownFolder.Id)
                            hero.Show(texture);
                    });
            }
        };
        surface.Focused += ShowSelection;
        // Leaving a random game widget forgets its pick, so coming back and confirming picks again.
        surface.Focused += focusedSlot =>
        {
            foreach (long widgetId in _randomPicks.Keys.ToArray())
            {
                if (surface.SlotOfWidget(widgetId) is not int pickSlot || pickSlot == focusedSlot)
                    continue;
                _randomPicks.Remove(widgetId);
                if (surface.TileNode(pickSlot) is { } pickTile)
                {
                    pickTile.Lines = [WidgetName(GridWidgetKind.RandomGame), T("Confirma para elegir", "Confirm to pick")];
                    if (pickTile.Design is { } design)
                        design.Data.Title = "";
                    pickTile.Title = string.Join("\n", pickTile.Lines);
                    pickTile.Refresh();
                }
            }
        };

        // ---- Folders opened inside the grid ----
        GridFolder? expanded = null;
        IReadOnlyList<GameEntry> expandedGames = [];
        surface.BandBinder = (tile, cell) =>
        {
            if (expandedGames.FirstOrDefault(game => game.Id == cell.Id) is { } game)
                BindGameTile(tile, game, profile, appearance, icons);
        };
        surface.BandFocused += index =>
        {
            if (index < expandedGames.Count)
            {
                var game = expandedGames[index];
                long? previousGame = pending?.Id;
                title.Text = game.Title;
                surface.AccessibilityName = $"{game.Title}, {game.Platform}";
                pending = game;
                pendingFolder = null;
                if (presentationShown && previousGame != game.Id)
                {
                    ShowPresentationLogo(null);
                    ChangeCaseSelection();
                }
                chips.GetChildren().OfType<Label>().ToList().ForEach(child =>
                {
                    chips.RemoveChild(child);
                    child.QueueFree();
                });
                if (presentationShown && appearance.Details.HasFlag(GridDetails.Platform))
                    AddChip(game.Platform);
                debounce.Start(reduce ? 0.02 : 0.09);
            }
        };
        surface.BandActivated += index =>
        {
            if (index < expandedGames.Count)
                LaunchFromGrid(expandedGames[index]);
        };
        surface.BandClosed += () =>
        {
            expanded = null;
            expandedGames = [];
        };

        void OpenFolder(GridFolder item, Control opener)
        {
            var open = appearance.FolderOpen;
            if (open == GridFolderOpen.Inline)
            {
                expanded = item;
                expandedGames = GamesOf(item);
                foreach (var game in expandedGames)
                    byId.TryAdd(game.Id, game);
                surface.ExpandFolder(surface.SlotOf(tile => tile.Folder && tile.Id == item.Id),
                    expandedGames.Select(game => new GridSurface.Tile(game.Id, game.Title)).ToArray());
                return;
            }
            sounds.Play(GridSounds.Cue.Open);
            OpenGridFolder(profile!, item, opener);
        }

        // ---- Launching, with the game's logo for a moment ----
        void LaunchFromGrid(GameEntry game)
        {
            if (samples || profile is null)
                return;
            sounds.Play(GridSounds.Cue.Launch);
            var opener = GetViewport().GuiGetFocusOwner() ?? surface;
            bool installing = game.Availability == GameAvailability.NotInstalled;
            var curtain = installing ? null : LaunchCurtain(root, game, profile, appearance, reduce, dark);
            // The curtain never delays the launch: the game starts on the next frame.
            Callable.From(() =>
            {
                if (!IsInstanceValid(surface))
                    return;
                PlayGame(profile, game, opener, launchStatus, () => { });
                curtain?.Invoke(_gameRunning);
            }).CallDeferred();
        }

        // ---- Initial selection ----
        int initialSlot = slot;
        if (initialSlot < 0 && selectedFolder != 0)
            initialSlot = surface.SlotOf(tile => tile.Folder && tile.Id == selectedFolder);
        else if (initialSlot < 0 && selected != 0)
            initialSlot = surface.SlotOf(tile => tile.Kind == GridTileKind.Game && tile.Id == selected);
        if (initialSlot < 0)
            initialSlot = surface.SlotOf(_ => true);
        Control? initialTile = null;
        if (hasItems || editing)
        {
            initialTile = surface;
            Callable.From(() =>
            {
                if (!IsInstanceValid(surface))
                    return;
                if (page > 0 && selected == 0 && selectedFolder == 0)
                    surface.SelectPage(page);
                else if (initialSlot >= 0)
                    surface.Select(initialSlot);
                if (surface.SelectedSlot is int slot)
                    ShowSelection(slot);
            }).CallDeferred();
            if (initialSlot >= 0)
            {
                lastSlot = initialSlot;
                if (initialSlot < arrangement.Count && arrangement[initialSlot]?.Game is { } start)
                    title.Text = start.Title;
            }
        }
        else
        {
            title.Text = openFolder is not null ? openFolder.Name : filtered ? T("Colección vacía", "Empty collection") : T("Biblioteca vacía", "Library is empty");
            // R16: the empty state in the Grid's own pills, saying where games come from.
            if (openFolder is null)
                AddChip(filtered ? T("Ningún juego en esta vista", "No games in this view")
                    : T("Añade juegos en Menú › Biblioteca de juegos", "Add games in Menu › Game library"));
        }
        Callable.From(Arrange).CallDeferred();

        if (!preview)
        {
            _inspect = Inspect;
            Func<Control, InterfaceActionSet> gridActions = opener => GridActions(opener);
            // The trailer plays inside the presentation when it is shown, otherwise in a window (2026-12-15).
            void GridVideos(Control opener)
            {
                if (!byId.TryGetValue(SelectedGame(), out var watched))
                    return;
                bool inside = presentationShown && hero.Visible;
                ShowVideoPicker(profile!, watched, opener, video => PlayVideo(profile!, video, inside ? VideoSurface.Embedded : VideoSurface.Window, opener,
                        region: inside ? () => hero.GetGlobalRect() : null),
                    () => ShowGameVideos(profile!, watched, () => ShowGrid(profile!, -1, watched.Id)));
            }
            trailerButton.Pressed += () => GridVideos(trailerButton);
            playButton.Pressed += () =>
            {
                if (byId.TryGetValue(SelectedGame(), out var chosen))
                    LaunchFromGrid(chosen);
            };
            moreButton.Pressed += () =>
            {
                if (FrontInterface() is { } context && byId.TryGetValue(SelectedGame(), out var chosen))
                    ShowGameOptions(context, chosen, moreButton);
            };
            // The game's actions: left and right between them, down or Back to the library (2026-12-20).
            Button[] actionButtons = handheld ? [trailerButton, playButton] : [playButton, trailerButton, moreButton];
            Control? FirstAction() => actionButtons.FirstOrDefault(button => button.IsVisibleInTree()) is { } first
                ? handheld && playButton.IsVisibleInTree() ? playButton : first : null;
            void BackToLibrary(Control from, InputEvent input, bool down)
            {
                // With an empty library there is nothing to go back to: Back does what it does elsewhere.
                if (!surface.IsVisibleInTree() || surface.FocusMode == FocusModeEnum.None || !hasItems)
                    return;
                if ((down && input.IsActionPressed("ui_down")) || input.IsActionPressed("ui_cancel") || GridJumpPressed(input))
                {
                    from.AcceptEvent();
                    sounds.Play(GridSounds.Cue.Back);
                    surface.GrabFocus();
                }
            }
            foreach (var button in actionButtons)
            {
                var self = button;
                self.GuiInput += input => BackToLibrary(self, input, down: !handheld);
                self.FocusEntered += () =>
                {
                    LinkGridButtons(actionButtons, surface, vertical: false, GridSurface.Side.Down);
                    // A: up from the actions reaches the top bar.
                    if (layout == GridDistribution.Presentation && shortcuts.Count > 2 && shortcuts[2].IsVisibleInTree())
                        foreach (var action in actionButtons)
                            action.FocusNeighborTop = action.GetPathTo(shortcuts[2]);
                };
                if (handheld)
                    self.FocusNeighborBottom = self.GetPathTo(shortcuts[0]);
            }
            // The shortcuts: what each one opens. In D the profile and the collection sit in the status strip.
            foreach (var button in handheld ? [.. shortcuts, profileButton, collectionButton] : shortcuts)
            {
                var self = button;
                self.Pressed += () =>
                {
                    sounds.Play(GridSounds.Cue.Open);
                    switch (self.Name.ToString())
                    {
                        case "GridMusicButton": ShowGridMusicPlayer(profile!, self); break;
                        case "GridVideosButton": ShowGridCinema(profile!, byId.GetValueOrDefault(SelectedGame()), self, () => ShowGrid(profile!, -1, SelectedGame()), LaunchFromGrid); break;
                        case "GridSearchButton": ShowGlobalSearch(profile!, self, LauncherInterface.Grid); break;
                        case "GridCollectionButton": ShowGridCollection(profile!, self, () => ShowGrid(profile!)); break;
                        case "GridEditButton": EditInterface(self); break;
                        case "GridHomeButton": surface.GrabFocus(); break;
                        default: ShowUniversalMenu(profile!, self); break;
                    }
                };
                self.GuiInput += input => BackToLibrary(self, input, down: false);
            }
            var libraryAt = layout switch { GridDistribution.Full => GridSurface.Side.Up, GridDistribution.Panel => GridSurface.Side.Right, _ => GridSurface.Side.Down };
            if (shortcuts.Count > 0)
                Callable.From(() =>
                {
                    if (!IsInstanceValid(surface))
                        return;
                    LinkGridButtons(shortcuts, surface, panelLayout, libraryAt);
                    if (handheld)
                        foreach (var button in shortcuts)
                            button.FocusNeighborTop = button.GetPathTo(playButton);
                    if (layout == GridDistribution.Presentation)
                        foreach (var button in shortcuts)
                            if (FirstAction() is { } action)
                                button.FocusNeighborBottom = button.GetPathTo(action);
                }).CallDeferred();
            surface.EdgeReached += side =>
            {
                if (surface.Editing || surface.FolderExpanded)
                    return;
                Control? next = (layout, side) switch
                {
                    (GridDistribution.Full, GridSurface.Side.Down) => shortcuts.FirstOrDefault(),
                    (GridDistribution.Panel, GridSurface.Side.Left) => shortcuts.ElementAtOrDefault(1),
                    (GridDistribution.Handheld, GridSurface.Side.Up) => shortcuts.FirstOrDefault(),
                    (_, GridSurface.Side.Up) when presentationShown => FirstAction(),
                    _ => null
                };
                if (next is not null && next.IsVisibleInTree())
                {
                    sounds.Play(GridSounds.Cue.Move);
                    next.GrabFocus();
                }
            };
            // L3 (or F6) jumps out of the library: to the game's actions in A, the bar in B, the rail in C and the round
            // buttons in D; L3 or Back there returns to the same game.
            void Jump()
            {
                Control? next = layout switch
                {
                    GridDistribution.Presentation => FirstAction(),
                    GridDistribution.Panel => shortcuts.ElementAtOrDefault(1),
                    _ => shortcuts.FirstOrDefault()
                };
                if (next is null || !next.IsVisibleInTree())
                    return;
                sounds.Play(GridSounds.Cue.Move);
                next.GrabFocus();
            }
            _gridJump = editing ? null : Jump;
            _gridJumpLabel = GridJumpLabel(layout);
            surface.GuiInput += input =>
            {
                if (_gridJump is not null && !surface.Editing && GridJumpPressed(input))
                {
                    surface.AcceptEvent();
                    Jump();
                }
            };
            // On a light background the control hints turn dark, so they stay readable over the Grid.
            // Over a picture they keep the light text with a shadow, which reads over light and dark images alike.
            if (appearance.ImageMode != GridBackgroundImage.None && !highContrast)
                _style = _style with { HintShadow = true, HintBackground = new Color(0, 0, 0, 0.45f) };
            else if (!dark)
                _style = _style with { Text = new Color("#2b3448"), TextDim = new Color("#5b667c"), HintKey = new Color("#2b3448"),
                    HintBackground = new Color(1, 1, 1, 0.75f), HintShadow = false };
            RegisterInterface(new InterfaceContext(profile!, LauncherInterface.Grid, surface,
                () => byId.TryGetValue(SelectedGame(), out var chosen) ? chosen : null,
                () => byId.ContainsKey(SelectedGame()),
                OpenDetails,
                () =>
                {
                    long game = SelectedGame();
                    long selectedFolderId = surface.SelectedSlot is int at ? surface.FolderAt(at) ?? 0 : 0;
                    return () => ShowGrid(profile!, -1, game, folder: openFolder?.Id ?? 0, selectedFolder: game == 0 ? selectedFolderId : 0);
                })
            {
                Play = () =>
                {
                    if (byId.TryGetValue(SelectedGame(), out var game))
                        LaunchFromGrid(game);
                },
                Videos = GridVideos,
                InterfaceActions = gridActions,
                EditInterface = EditInterface
            });
            // Y: a game opens its options; a folder, a widget or an empty cell, and anything in edit mode, the Grid's menu.
            _interfaceOptions = GridMenu;
            _gridCustomize = EditInterface;
            if (editing)
                _viewOptions = GridMenu;
            _gridOpenWidgetEditor = freeLayout ? () => AddWidget(surface) : null;
            _gridHoldStart = freeLayout || collectionLayout ? StartEditing : null;
            if (editing && _gridLiftWidget != 0)
            {
                long lift = _gridLiftWidget;
                _gridLiftWidget = 0;
                Callable.From(() =>
                {
                    if (IsInstanceValid(surface) && surface.SlotOfWidget(lift) is int liftSlot)
                    {
                        surface.Lift(liftSlot);
                        surface.GrabFocus();
                    }
                }).CallDeferred();
            }
            surface.Activated += slot =>
            {
                // A: the first confirmation on a game goes to Jugar, the second plays it (2026-12-20).
                if (surface.GameAt(slot) is { } id && byId.TryGetValue(id, out var game) && layout == GridDistribution.Presentation
                    && playButton.IsVisibleInTree() && !surface.Editing && _lastInput != InputKind.Mouse)
                {
                    sounds.Play(GridSounds.Cue.Move);
                    playButton.GrabFocus();
                }
                else if (surface.GameAt(slot) is { } gameId && byId.TryGetValue(gameId, out var chosen))
                    LaunchFromGrid(chosen);
                else if (surface.FolderAt(slot) is { } folderId && byFolder.TryGetValue(folderId, out var cellFolder))
                    OpenFolder(cellFolder, surface);
                else if (surface.WidgetAt(slot) is { } widgetId && byWidget.TryGetValue(widgetId, out var widget))
                    ActivateWidget(widget);
            };
            surface.HoldingChanged += RefreshInputHints;
            surface.MoveRequested += (fromSlot, toCell) =>
            {
                if (collectionLayout)
                {
                    // In a collection a faded game brought among its games goes in; a hand-added one taken out to the
                    // faded games leaves it (2026-12-15).
                    long game = surface.GameAt(fromSlot) ?? 0;
                    var (cx, cy) = surface.Plan.CellOf(toCell);
                    int onto = surface.Plan.ItemAt(cx, cy);
                    long ontoGame = onto >= 0 ? surface.GameAt(surface.Plan.Slots[onto]) ?? 0 : 0;
                    bool landsInside = ontoGame != 0 ? members.Contains(ontoGame) : onto < 0 && members.Count == 0;
                    if (game != 0 && !members.Contains(game) && landsInside && collection is not null)
                    {
                        _database.UserCollections.Add(profile!.Id, collection.Id, game);
                        sounds.Play(GridSounds.Cue.Confirm);
                    }
                    else if (game != 0 && members.Contains(game) && ontoGame != 0 && !members.Contains(ontoGame) && collection is not null
                        && _database.UserCollections.AddedGames(collection.Id).Contains(game))
                    {
                        _database.UserCollections.Remove(collection.Id, game);
                        sounds.Play(GridSounds.Cue.Back);
                    }
                    else
                        sounds.Play(GridSounds.Cue.Edge);
                    ShowGrid(profile!, -1, game);
                    return;
                }
                long moved = surface.GameAt(fromSlot) ?? 0;
                long movedFolder = surface.FolderAt(fromSlot) ?? 0;
                long movedWidget = surface.WidgetAt(fromSlot) ?? 0;
                var (tx, ty) = surface.Plan.CellOf(toCell);
                int target = surface.Plan.ItemAt(tx, ty);
                // A game dropped on a manual folder goes inside it.
                if (moved != 0 && target >= 0 && surface.FolderAt(surface.Plan.Slots[target]) is { } into && byFolder.TryGetValue(into, out var intoFolder)
                    && !intoFolder.Automatic)
                {
                    _database.GridLayouts.AddToFolder(profile!.Id, intoFolder.Id, moved);
                    sounds.Play(GridSounds.Cue.Confirm);
                    ShowGrid(profile!, -1, 0, selectedFolder: intoFolder.Id);
                    return;
                }
                if (surface.PlacementAfterMove(fromSlot, toCell) is not { } placement)
                {
                    sounds.Play(GridSounds.Cue.Edge);
                    ShowGrid(profile!, -1, moved, selectedFolder: movedFolder);
                    return;
                }
                _database.GridLayouts.SavePlaced(profile!.Id, arrangement, placement);
                if (movedWidget != 0)
                    ShowGrid(profile!, slot: placement.First(cell => cell.Slot == fromSlot).Cell);
                else
                    ShowGrid(profile!, -1, moved, selectedFolder: movedFolder);
            };
        }
        return initialTile;

        long SelectedGame()
        {
            if (surface.FolderExpanded && surface.FocusedBand is int band && band < expandedGames.Count)
                return expandedGames[band].Id;
            return (surface.SelectedSlot ?? (lastSlot >= 0 ? lastSlot : null)) is int slot ? surface.GameAt(slot) ?? 0 : 0;
        }

        void ActivateWidget(GridWidget widget)
        {
            switch (widget.Kind)
            {
                case GridWidgetKind.PlayTime:
                    sounds.Play(GridSounds.Cue.Open);
                    ShowStatistics(profile!);
                    break;
                case GridWidgetKind.LastGame when _database.Sessions.History(profile!.Id, limit: 1, libraryOnly: true).FirstOrDefault() is { } last
                    && _database.Library.ListAll(profile.Id).FirstOrDefault(game => game.Id == last.GameId) is { } lastGame:
                    LaunchFromGrid(lastGame);
                    break;
                case GridWidgetKind.RandomGame:
                    ShuffleRandomGame(widget);
                    break;
                case GridWidgetKind.App when widget.TargetId("app") is long appId && _database.Apps.Get(appId) is { } app:
                    sounds.Play(GridSounds.Cue.Launch);
                    launchStatus.Text = LaunchExternalApp(app) ?? T($"Se abrió {app.Name}.", $"{app.Name} opened.");
                    break;
                case GridWidgetKind.Music:
                    var tracks = MusicWidgetTracks(widget, profile!.Id);
                    if (tracks.Length > 0)
                    {
                        sounds.Play(GridSounds.Cue.Confirm);
                        _music.Play(tracks);
                        launchStatus.Text = T("Reproduciendo música.", "Playing music.");
                    }
                    break;
            }
        }

        // The random game widget: confirming flicks through the Grid's games until one is picked; confirming again on
        // the pick plays it (2026-12-16).
        void ShuffleRandomGame(GridWidget widget)
        {
            if (surface.SlotOfWidget(widget.Id) is not int widgetSlot || surface.TileNode(widgetSlot) is not { } tile || tile.Shuffling)
                return;
            var played = _database.Sessions.History(profile!.Id, limit: 2000, libraryOnly: true).Select(session => session.GameId).ToHashSet();
            var choices = RandomPool(matching, widget.Look, played.Contains);
            if (_randomPicks.TryGetValue(widget.Id, out long pickedId) && choices.FirstOrDefault(game => game.Id == pickedId) is { } picked)
            {
                LaunchFromGrid(picked);
                return;
            }
            if (choices.Count == 0 || samples)
            {
                launchStatus.Text = T("Todavía no hay juegos para elegir.", "There are no games to pick from yet.");
                return;
            }
            var pick = choices[Random.Shared.Next(choices.Count)];
            // A run of other games before the pick, never the same one twice in a row.
            var run = new List<GameEntry>();
            for (int index = 0; index < 16; index++)
            {
                var previous = run.Count > 0 ? run[^1] : null;
                var next = choices[Random.Shared.Next(choices.Count)];
                if (choices.Count > 1 && next.Id == previous?.Id)
                    next = choices[(choices.ToList().IndexOf(next) + 1) % choices.Count];
                run.Add(next);
            }
            if (choices.Count > 1 && run[^1].Id == pick.Id)
                run[^1] = choices.First(game => game.Id != pick.Id);
            run.Add(pick);
            _randomPicks.Remove(widget.Id);
            sounds.Play(GridSounds.Cue.Page);
            launchStatus.Text = "";
            tile.Shuffle([.. run.Select(game => game.Title)], WidgetName(widget.Kind), reduce, () =>
            {
                if (!IsInstanceValid(tile) || tile.WidgetId != widget.Id)
                    return;
                _randomPicks[widget.Id] = pick.Id;
                if (tile.Design is { } design)
                    design.Data.Title = pick.Title;
                tile.Lines = [T("¡Te toca!", "Your pick!"), pick.Title];
                tile.Title = string.Join("\n", tile.Lines);
                tile.Refresh();
                sounds.Play(GridSounds.Cue.Confirm);
                launchStatus.Text = T($"Te toca {pick.Title}. Confirma otra vez para jugar.", $"It's {pick.Title}. Confirm again to play.");
            });
            for (int index = 0; index < run.Count; index++)
            {
                int step = index;
                RequestGameArt(profile!, run[index].Id, RandomGameArt, Mathf.Max(256, (int)tile.Size.X), (texture, _) =>
                {
                    if (IsInstanceValid(tile) && tile.WidgetId == widget.Id)
                        tile.SetShufflePicture(step, texture);
                });
            }
        }

        // The organisation of the selected game, for its game options. The Grid's own options are «Editar interfaz».
        InterfaceActionSet GridActions(Control opener)
        {
            var organize = new List<(string Text, Action Run)>();
            var focusedGame = byId.GetValueOrDefault(SelectedGame());
            if (focusedGame is not null && members.Contains(focusedGame.Id))
                organize.Add((T("Icono en la Cuadrícula…", "Icon in the Grid…"), () => ShowGridGameIcon(profile!, focusedGame, opener, () => Reopen(focusedGame.Id))));
            if (TakeOut(focusedGame) is { } takeOut)
                organize.Add((T("Sacar de la carpeta", "Take out of the folder"), takeOut));
            if (freeLayout && focusedGame is not null && manualFolders.Length > 0 && !surface.FolderExpanded)
                organize.Add((T("Mover a carpeta", "Move to folder"), () => ShowMoveToFolder(profile!, focusedGame, manualFolders, opener,
                    () => ShowGrid(profile!))));
            var own = GridMenuEntries().Select(entry => (entry.Text, entry.Run)).ToList();
            return new InterfaceActionSet(own, organize);
        }

        Action? TakeOut(GameEntry? game)
        {
            if (game is null)
                return null;
            if (openFolder is not null)
                return () =>
                {
                    _database.GridLayouts.RemoveFromFolder(openFolder.Id, game.Id);
                    ShowGrid(profile!, -1, 0, folder: openFolder.Id);
                };
            if (expanded is { } inline && surface.FolderExpanded)
                return () =>
                {
                    _database.GridLayouts.RemoveFromFolder(inline.Id, game.Id);
                    ShowGrid(profile!, -1, game.Id);
                };
            return null;
        }

        // Y on a folder, a widget or an empty cell, and in edit mode: the Grid's own menu in its look (2026-12-15).
        List<(string Text, string? Description, Action Run)> GridMenuEntries()
        {
            var entries = new List<(string Text, string? Description, Action Run)>();
            int? focusedSlot = surface.SelectedSlot ?? (lastSlot >= 0 ? lastSlot : null);
            var focusedFolder = focusedSlot is int folderSlot && surface.FolderAt(folderSlot) is { } folderId ? byFolder.GetValueOrDefault(folderId) : null;
            var focusedWidget = focusedSlot is int widgetSlot && surface.WidgetAt(widgetSlot) is { } widgetId ? byWidget.GetValueOrDefault(widgetId) : null;
            var focusedGame = byId.GetValueOrDefault(SelectedGame());
            var opener = (Control)surface;
            if (!editing && focusedFolder is not null)
                entries.Add((T("Abrir carpeta", "Open folder"), null, () => OpenFolder(focusedFolder, opener)));
            if (focusedFolder is not null)
            {
                entries.Add((T("Editar carpeta", "Edit folder"), T("Nombre y aspecto.", "Name and look."), () => ShowGridFolderEditor(profile!, focusedFolder, opener, null, null,
                    _ => ShowGrid(profile!, -1, 0, selectedFolder: focusedFolder.Id))));
                entries.Add((T("Eliminar carpeta", "Delete folder"), T("Sus juegos vuelven a la cuadrícula.", "Its games return to the grid."), () => ConfirmDataChange(
                    T("¿Eliminar la carpeta?", "Delete the folder?"), T("Sus juegos volverán a la cuadrícula.", "Its games return to the grid."),
                    T("Eliminar", "Delete"), () =>
                    {
                        _database.GridLayouts.DeleteFolder(profile!.Id, focusedFolder.Id);
                        ShowGrid(profile!);
                    })));
            }
            if (focusedWidget is not null)
            {
                entries.Add((T("Editar widget", "Edit widget"), T("Su contenido y su tamaño, con vista previa.", "Its content and size, with a preview."),
                    () => ShowGridWidgetEditor(profile!, focusedWidget, opener, PlacedArrangement(), null, id => ShowGrid(profile!, slot: focusedSlot ?? -1))));
                entries.Add((T("Quitar widget", "Remove widget"), null, () =>
                {
                    _database.GridLayouts.DeleteWidget(profile!.Id, focusedWidget.Id);
                    ShowGrid(profile!);
                }));
            }
            if (editing && TakeOut(focusedGame) is { } takeOut)
                entries.Add((T("Sacar de la carpeta", "Take out of the folder"), null, takeOut));
            if (editing)
            {
                if (freeLayout)
                {
                    entries.Add((T("Añadir widget", "Add widget"), T("Elige uno, ajústalo y colócalo donde quieras.", "Choose one, adjust it and place it wherever you like."),
                        () => AddWidget(opener)));
                    entries.Add((T("Nueva carpeta", "New folder"), T("Se crea en la casilla seleccionada.", "It is created in the selected cell."), () => ShowGridFolderEditor(profile!, null, opener,
                        PlacedArrangement(), surface.SelectedCell, id => ShowGrid(profile!, -1, 0, selectedFolder: id))));
                }
                entries.Add((T("Nueva colección", "New collection"), T("Agrupa juegos con un nombre; la Cuadrícula pasa a mostrarla.", "Groups games under a name; the Grid then shows it."),
                    () => ShowCollectionEditor(profile!.Id, opener, null, id =>
                    {
                        _database.Collections.SaveGridPreferences(profile.Id, _database.Collections.GetGridPreferences(profile.Id) with { CollectionId = id });
                        ShowGrid(profile);
                    })));
                int? cell = surface.SelectedCell;
                if (freeLayout && cell is int at && focusedSlot is int occupied && (surface.GameAt(occupied) ?? surface.FolderAt(occupied) ?? surface.WidgetAt(occupied)) is not null)
                    entries.Add((T("Insertar hueco aquí", "Insert gap here"), T("Lo de aquí en adelante se desplaza un sitio.", "Everything from here moves along one place."),
                        () => EditLayout(placed => _database.GridLayouts.InsertGap(profile!.Id, placed, at), at)));
                if (freeLayout && cell is int gap && focusedSlot is int selectedSlot && surface.GameAt(selectedSlot) is null && surface.FolderAt(selectedSlot) is null
                    && surface.WidgetAt(selectedSlot) is null)
                    entries.Add((T("Quitar este hueco", "Remove this gap"), null, () => EditLayout(placed =>
                    {
                        if (gap < placed.Count && placed[gap] is null)
                            _database.GridLayouts.RemoveGap(profile!.Id, placed, gap);
                    }, gap)));
                if (freeLayout)
                    entries.Add((T("Restablecer diseño", "Reset layout"), T("Orden alfabético y sin huecos.", "Alphabetical order and no gaps."), () => ResetLayout(opener)));
                entries.Add((T("Terminar edición", "Finish editing"), null, () =>
                {
                    _gridEditing = false;
                    ShowGrid(profile!, -1, SelectedGame());
                }));
                return entries;
            }
            if (openFolder is not null)
                entries.Add((T("Volver a la cuadrícula", "Back to the grid"), null, () => ShowGrid(profile!, -1, 0, selectedFolder: openFolder.Id)));
            entries.Add((T("Personalizar Cuadrícula", "Customise Grid"), T("Distribución, fondo, iconos, selección, botones, texto y temas.", "Layout, background, icons, selection, buttons, text and themes."),
                () => EditInterface(opener)));
            if ((freeLayout || collectionLayout) && hasItems)
                entries.Add((T("Editar diseño", "Edit layout"), T("Mueve juegos, carpetas y widgets.", "Move games, folders and widgets."), StartEditing));
            return entries;
        }

        void GridMenu(Control? opener)
        {
            var entries = GridMenuEntries();
            // The heading says what is selected.
            int? slot = surface.SelectedSlot ?? (lastSlot >= 0 ? lastSlot : null);
            string? selection = slot is not int at ? null
                : surface.FolderAt(at) is { } folderId && byFolder.GetValueOrDefault(folderId) is { } folderShown ? T($"Carpeta «{folderShown.Name}»", $"Folder \"{folderShown.Name}\"")
                : surface.WidgetAt(at) is { } widgetId && byWidget.GetValueOrDefault(widgetId) is { } widgetShown ? T("Widget: ", "Widget: ") + WidgetName(widgetShown.Kind)
                : surface.GameAt(at) is { } gameId && byId.GetValueOrDefault(gameId) is { } gameShown ? gameShown.Title
                : T("Casilla vacía", "Empty cell");
            if (entries.Count > 0)
                ShowGridMenu("GridContextMenu", editing ? T("Modo edición", "Edit mode") : T("Cuadrícula", "Grid"), entries, opener ?? surface,
                    subtitle: selection is null ? null : T("Seleccionado: ", "Selected: ") + selection);
        }

        void StartEditing()
        {
            if (!(freeLayout || collectionLayout) || editing)
                return;
            _gridEditing = true;
            sounds.Play(GridSounds.Cue.Open);
            long game = SelectedGame();
            int at = surface.SelectedSlot ?? lastSlot;
            long currentFolder = surface.FolderAt(at) ?? 0;
            ShowGrid(profile!, -1, game, selectedFolder: game == 0 ? currentFolder : 0, slot: surface.WidgetAt(at) is not null ? at : -1);
        }

        void ResetLayout(Control opener) => ConfirmDataChange(T("¿Restablecer el diseño?", "Reset the layout?"),
            T("Los juegos volverán al orden alfabético y se quitarán los huecos.", "Games return to alphabetical order and gaps are removed."),
            T("Restablecer", "Reset"), () => EditLayout(_ => _database.GridLayouts.Reset(profile!.Id), 0));

        // The new widget goes to the selected cell, or the first free one, and is lifted to be placed (2026-12-15).
        void AddWidget(Control opener)
        {
            var placedNow = PlacedArrangement();
            int? at = editing ? surface.SelectedCell : null;
            ShowGridWidgetEditor(profile!, null, opener, placedNow, at, id =>
            {
                _gridEditing = true;
                _gridLiftWidget = id;
                ShowGrid(profile!);
            });
        }

        void EditInterface(Control? opener)
        {
            // Back in the Grid after the panel: the same selection.
            long keep = SelectedGame();
            int keepAt = surface.SelectedSlot ?? lastSlot;
            int keepWidget = surface.WidgetAt(keepAt) is not null ? keepAt : -1;
            long keepFolder = surface.FolderAt(keepAt) ?? 0;
            ShowGridEditPanel(profile!, opener ?? surface, new GridEditHooks(
                Reopen: () => ShowGrid(profile!, -1, keep, folder: openFolder?.Id ?? 0, selectedFolder: keepFolder, slot: keepWidget),
                NewFolder: from => ShowGridFolderEditor(profile!, null, from, freeLayout ? PlacedArrangement() : null, null,
                    id => ShowGrid(profile!, -1, 0, selectedFolder: id)),
                Collection: from => ShowGridCollection(profile!, from, () => ShowGrid(profile!)),
                EditLayout: () =>
                {
                    _gridEditing = true;
                    sounds.Play(GridSounds.Cue.Open);
                    ShowGrid(profile!, -1, keep, selectedFolder: keepFolder, slot: keepWidget);
                },
                AddWidget: () =>
                {
                    _gridEditing = true;
                    ShowGrid(profile!, -1, keep);
                    if (_gridOpenWidgetEditor is { } open)
                        open();
                },
                ResetLayout: from => ConfirmDataChange(T("¿Restablecer el diseño?", "Reset the layout?"),
                    T("Los juegos volverán al orden alfabético y se quitarán los huecos.", "Games return to alphabetical order and gaps are removed."),
                    T("Restablecer", "Reset"), () =>
                    {
                        _database.GridLayouts.Reset(profile!.Id);
                        ShowGrid(profile!, -1, keep);
                    }),
                CollectionName: () => _database.Collections.GetGridPreferences(profile!.Id).CollectionId is long chosen
                    && _database.UserCollections.Get(profile!.Id, chosen) is { } named ? named.Name : T("Todos los juegos", "All games")));
        }

        // The layout exactly as seen, saved before an edit, so slots and on-screen cells are the same.
        IReadOnlyList<GridItem?> PlacedArrangement()
        {
            if (!freeLayout || profile is null)
                return arrangement;
            var placed = surface.PlacedCells();
            if (placed.All(cell => cell.Slot == cell.Cell))
                return arrangement;
            _database.GridLayouts.SavePlaced(profile.Id, arrangement, placed);
            return _database.GridLayouts.Arrange(profile.Id, games);
        }

        void Reopen(long game) => ShowGrid(profile!, -1, game, folder: openFolder?.Id ?? 0);

        void EditLayout(Action<IReadOnlyList<GridItem?>> change, int cell)
        {
            change(PlacedArrangement());
            ShowGrid(profile!, slot: cell);
        }

        void OpenDetails()
        {
            if (byId.TryGetValue(SelectedGame(), out var game))
                ShowMetadata(profile!, game, () => Reopen(game.Id));
        }

        void Inspect()
        {
            if (!byId.TryGetValue(SelectedGame(), out var game))
                return;
            // The previous and next games are those of the open folder, or of the grid in its order.
            IReadOnlyList<GameEntry> around = surface.FolderExpanded ? expandedGames
                : [.. Enumerable.Range(0, surface.TileCount).Select(slot => surface.GameAt(slot)).OfType<long>()
                    .Select(id => byId.GetValueOrDefault(id)).OfType<GameEntry>()];
            ShowInspection(profile!, game, surface, siblings: around);
        }
    }

    /// <summary>A rounded pill for the Grid's small labels (clock, name, status).</summary>
    private static string Shorten(string text, int limit) => text.Length <= limit ? text : text[..(limit - 1)].TrimEnd() + "…";

    private static PanelContainer Pill(string name, bool dark, bool accent = false)
    {
        var pill = new PanelContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        var box = new StyleBoxFlat
        {
            BgColor = accent ? new Color("5b6cf0") : dark ? new Color(1, 1, 1, 0.12f) : new Color(1, 1, 1, 0.88f),
            ShadowColor = new Color(0.1f, 0.15f, 0.3f, 0.12f), ShadowSize = 8, ShadowOffset = new Vector2(0, 2), AntiAliasing = true
        };
        box.SetCornerRadiusAll(60);
        box.ContentMarginLeft = box.ContentMarginRight = 26;
        box.ContentMarginTop = box.ContentMarginBottom = 8;
        pill.AddThemeStyleboxOverride("panel", box);
        return pill;
    }

    /// <summary>
    /// The launch curtain: the game's artwork and logo fade in over the Grid for a moment. It is shown at once and never
    /// holds the launch; when the game does not start (a store, an error) it leaves immediately.
    /// </summary>
    private Action<bool>? LaunchCurtain(Control root, GameEntry game, LauncherProfile profile, GridAppearance appearance, bool reduce, bool dark)
    {
        var curtain = new GridHero { Name = "GridLaunchCurtain", Fade = new Color(appearance.Color), Dark = dark, Full = true, ReduceMotion = true,
            MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        root.AddChild(curtain);
        // Anchored to the whole Grid, so it follows a window that changes size while the game starts.
        curtain.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var logo = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        curtain.AddChild(logo);
        logo.Position = root.Size * new Vector2(0.25f, 0.3f);
        logo.Size = root.Size * new Vector2(0.5f, 0.4f);
        var name = new Label { Text = game.Title, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, Position = logo.Position, Size = logo.Size };
        name.AddThemeFontOverride("font", GridFont());
        name.AddThemeFontSizeOverride("font_size", (int)Mathf.Max(40, root.Size.Y * 0.06f));
        name.AddThemeColorOverride("font_color", dark ? Colors.White : new Color("26304a"));
        curtain.AddChild(name);
        RequestGameArt(profile, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card], 1920, (texture, _) =>
        {
            if (IsInstanceValid(curtain))
                curtain.Show(texture);
        });
        RequestGameArt(profile, game.Id, [ResourceKind.Logo], 1024, (texture, _) =>
        {
            if (!IsInstanceValid(curtain) || texture is null)
                return;
            logo.Texture = texture;
            name.Visible = false;
        });
        var show = curtain.CreateTween();
        show.TweenProperty(curtain, "modulate:a", 1f, reduce ? 0.01 : 0.18);
        if (!reduce)
            show.Parallel().TweenProperty(logo, "scale", Vector2.One, 0.45).From(new Vector2(0.92f, 0.92f)).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        logo.PivotOffset = logo.Size / 2;
        return started =>
        {
            if (!IsInstanceValid(curtain))
                return;
            var hide = curtain.CreateTween();
            hide.TweenInterval(started ? 1.6 : 0.05);
            hide.TweenProperty(curtain, "modulate:a", 0f, reduce ? 0.01 : 0.35);
            hide.TweenCallback(Callable.From(curtain.QueueFree));
        };
    }
}

/// <summary>
/// The presentation of the selected game (R3, distribution A): its artwork bleeds to the edges and fades into the Grid
/// background at the foot and behind the text, so it never looks like a picture inside a box. Pictures cross-fade.
/// </summary>
public partial class GridHero : Control
{
    private Texture2D? _current;
    private Texture2D? _previous;
    private float _blend = 1;
    private Tween? _fade;

    /// <summary>The background colour the picture fades into.</summary>
    public Color Fade { get; set; } = new("eef2f8");
    public bool BlendIntoImageBackground { get; set; }
    public bool Dark { get; set; }
    /// <summary>Covers the whole area without the side wash (the launch curtain).</summary>
    public bool Full { get; set; }
    /// <summary>A card of its own (C) or a band (D): the picture fills it, darkened at the left for white text (2026-12-20).</summary>
    public bool Card { get; set; }
    public bool ReduceMotion { get; set; }
    public Texture2D? Picture => _current;

    public GridHero() => MouseFilter = MouseFilterEnum.Ignore;

    public void Show(Texture2D? picture)
    {
        if (picture == _current)
            return;
        _previous = _current;
        _current = picture;
        _fade?.Kill();
        if (ReduceMotion)
        {
            _blend = 1;
            QueueRedraw();
            return;
        }
        _blend = 0;
        _fade = CreateTween();
        _fade.TweenMethod(Callable.From<float>(value =>
        {
            _blend = value;
            QueueRedraw();
        }), 0f, 1f, 0.28);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        var area = new Rect2(Vector2.Zero, Size);
        if (Card)
        {
            DrawRect(area, new Color("1d1830"));
            if (_previous is not null && _blend < 1)
                DrawTextureRectRegion(_previous, area, GridTile.Cover(_previous, area.Size), new Color(1, 1, 1, 1 - _blend));
            if (_current is not null)
                DrawTextureRectRegion(_current, area, GridTile.Cover(_current, area.Size), new Color(1, 1, 1, _blend));
            var shade = new Color(0.05f, 0.04f, 0.1f, 0.82f);
            var none = new Color(shade, 0);
            float reach = Size.X * 0.7f;
            DrawPolygon([Vector2.Zero, new Vector2(reach, 0), new Vector2(reach, Size.Y), new Vector2(0, Size.Y)], [shade, none, none, shade]);
            DrawPolygon([new Vector2(0, Size.Y * 0.55f), new Vector2(Size.X, Size.Y * 0.55f), Size, new Vector2(0, Size.Y)],
                [none, none, new Color(shade, 0.55f), new Color(shade, 0.55f)]);
            return;
        }
        if (BlendIntoImageBackground && !Full)
        {
            DrawOverBackgroundImage(area);
            return;
        }
        if (Full)
            DrawRect(area, Fade);
        if (_previous is not null && _blend < 1)
            DrawTextureRectRegion(_previous, area, GridTile.Cover(_previous, area.Size), new Color(1, 1, 1, 1 - _blend));
        if (_current is not null)
            DrawTextureRectRegion(_current, area, GridTile.Cover(_current, area.Size), new Color(1, 1, 1, _blend));
        var clear = new Color(Fade, 0);
        if (Full)
        {
            DrawRect(area, new Color(Fade, 0.35f));
            return;
        }
        // A wash behind the text on the left, light or dark like the background, so the name always reads.
        float wash = Size.X * 0.62f;
        DrawPolygon([Vector2.Zero, new Vector2(wash, 0), new Vector2(wash, Size.Y), new Vector2(0, Size.Y)],
            [new Color(Fade, 0.86f), clear, clear, new Color(Fade, 0.86f)]);
        // The foot fades completely into the background, where the grid begins.
        float start = Size.Y * 0.5f;
        DrawPolygon([new Vector2(0, start), new Vector2(Size.X, start), Size, new Vector2(0, Size.Y)], [clear, clear, Fade, Fade]);
        // A light veil at the top keeps the clock and the pills readable.
        DrawPolygon([Vector2.Zero, new Vector2(Size.X, 0), new Vector2(Size.X, Size.Y * 0.18f), new Vector2(0, Size.Y * 0.18f)],
            [new Color(Fade, 0.45f), new Color(Fade, 0.45f), clear, clear]);
    }

    private void DrawOverBackgroundImage(Rect2 area)
    {
        if (area.Size.X <= 0 || area.Size.Y <= 0)
            return;

        float fadeStart = area.Size.Y * 0.5f;
        if (_previous is not null && _blend < 1)
            DrawFadingPicture(_previous, area, fadeStart, 1 - _blend);
        if (_current is not null)
            DrawFadingPicture(_current, area, fadeStart, _blend);

        // Give the text a soft tint that disappears completely by the end of the presentation.
        var tint = new Color(Fade, 0.72f);
        var clear = new Color(Fade, 0);
        float wash = area.Size.X * 0.62f;
        DrawPolygon([Vector2.Zero, new Vector2(wash, 0), new Vector2(wash, fadeStart), new Vector2(0, fadeStart)],
            [tint, clear, clear, tint]);
        DrawPolygon([new Vector2(0, fadeStart), new Vector2(wash, fadeStart), new Vector2(0, area.Size.Y)],
            [tint, clear, clear]);
    }

    private void DrawFadingPicture(Texture2D texture, Rect2 area, float fadeStart, float opacity)
    {
        var source = GridTile.Cover(texture, area.Size);
        float sourceSplit = source.Position.Y + source.Size.Y * (fadeStart / area.Size.Y);
        var tint = new Color(1, 1, 1, opacity);
        DrawTextureRectRegion(texture, new Rect2(0, 0, area.Size.X, fadeStart),
            new Rect2(source.Position, new Vector2(source.Size.X, sourceSplit - source.Position.Y)), tint);

        var textureSize = texture.GetSize();
        Vector2 start = new Vector2(source.Position.X, sourceSplit) / textureSize;
        Vector2 end = source.End / textureSize;
        var transparent = new Color(tint, 0);
        DrawPolygon([new Vector2(0, fadeStart), new Vector2(area.Size.X, fadeStart), area.End, new Vector2(0, area.Size.Y)],
            [tint, tint, transparent, transparent], [start, new Vector2(end.X, start.Y), end, new Vector2(start.X, end.Y)], texture);
    }
}
