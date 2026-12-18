using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The game library (instrucción del usuario, 2026-12-18; maqueta https://claude.ai/artifact/UbyLYTs3PToGMtjF89LU6y):
/// quick views with their count (all, recently played, favourites, installed), the platforms as chips, a «Filtros (n)»
/// window for source, collection, status and installation, the order, and the games as a grid of covers that fills the
/// width or as a list with columns. No pages: the games are added as the list scrolls, and LT / RT (Page Up / Page Down)
/// jump to the next or previous letter. The selected game is shown on the right with its art, play time and Play.
/// Confirming a game opens its details, as before.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>How many games are added at a time while the library scrolls.</summary>
    private const int LibraryChunk = 60;

    /// <summary>A node that hands the screen's input to a handler before the controls take it (the library's letter jump).</summary>
    private sealed partial class ScreenInput : Node
    {
        public Action<InputEvent>? Handler;
        public override void _Input(InputEvent input) => Handler?.Invoke(input);
    }

    private static readonly Color LibraryAccent = new("#4f8cff");

    private void ShowLibraryScreen(LauncherProfile active, LibraryState state, string? focus = null, long focusGame = 0)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "LibraryScreen", null, StyleScope.Universal);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        var style = LauncherStyles.For(StyleScope.Universal);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var dim = new Color(style.TextDim, 1);
        var text = style.Text;
        var accent = _display.HighContrast ? Colors.Yellow : LibraryAccent;
        var ink = new Color(0.03f, 0.06f, 0.12f);
        Action close = state.ReturnTo ?? (() => ReturnToLauncher(active));
        void Reopen(LibraryState next, string? focusName = null, long game = 0) => ShowLibraryScreen(active, next, focusName, game);
        Action reopenHere = () => ShowLibraryScreen(active, state);
        _back = close;

        // ---- The games of this view ----
        var all = _library.ListAll(active.Id);
        var collections = _database.UserCollections.List(active.Id);
        IReadOnlySet<long>? members = null;
        if (state.Collection != 0 && collections.FirstOrDefault(item => item.Id == state.Collection) is { } chosen)
            members = _database.UserCollections.Games(active.Id, chosen, all).Select(game => game.Id).ToHashSet();
        var played = _database.Sessions.MostPlayed(active.Id, 100_000).ToDictionary(item => item.GameId);
        var query = new LibraryQuery
        {
            Text = state.Search, Source = state.Source, Platform = state.Platform, Collection = members, Install = state.Install,
            FavoritesOnly = state.Personal == 1, Status = state.Personal >= 2 ? (GameStatus)(state.Personal - 2) : null
        };
        bool InView(GameEntry game, int view) => view switch
        {
            1 => played.ContainsKey(game.Id),
            2 => game.Personal.Favorite,
            3 => LibraryBrowsing.IsInstalled(game),
            _ => true
        };
        var filtered = LibraryBrowsing.Apply(all, query);
        IEnumerable<GameEntry> inView = filtered.Where(game => InView(game, state.View));
        // A search keeps its own ranking; otherwise the chosen order (the recent view always by last played).
        int sort = state.View == 1 ? 1 : state.Sort;
        if (state.Search.Trim().Length == 0)
            inView = sort switch
            {
                1 => inView.OrderByDescending(game => played.TryGetValue(game.Id, out var stats) ? stats.LastLaunched.ToUnixTimeSeconds() : long.MinValue)
                    .ThenBy(game => SearchText.Fold(game.Title), StringComparer.Ordinal),
                2 => inView.OrderByDescending(game => played.TryGetValue(game.Id, out var stats) ? stats.Observed.Ticks : -1)
                    .ThenBy(game => SearchText.Fold(game.Title), StringComparer.Ordinal),
                3 => inView.OrderByDescending(game => game.Id),
                _ => inView.OrderBy(game => SearchText.Fold(game.Title), StringComparer.Ordinal).ThenBy(game => game.Platform, StringComparer.OrdinalIgnoreCase)
            };
        var games = inView.ToList();
        bool byTitle = sort == 0 && state.Search.Trim().Length == 0;

        // ---- Stage: the glow of the selected game behind the page ----
        var stage = new Control { Name = "LibraryStage", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        browser.AddChild(stage);
        var glowGradient = new Gradient { Colors = [new Color(accent, 0.16f), new Color(accent, 0)], Offsets = [0, 1] };
        var glow = new TextureRect
        {
            Name = "LibraryGlow", MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = new GradientTexture2D { Gradient = glowGradient, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f), Width = 256, Height = 256 },
            Visible = !_display.HighContrast
        };
        glow.SetAnchorsPreset(LayoutPreset.TopRight);
        glow.OffsetLeft = -Px(760);
        glow.OffsetTop = -Px(380);
        glow.OffsetRight = Px(200);
        glow.OffsetBottom = Px(580);
        stage.AddChild(glow);

        var page = new VBoxContainer { Name = "LibraryPage" };
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        page.AddThemeConstantOverride("separation", 0);
        stage.AddChild(page);
        var main = new MarginContainer { Name = "LibraryMain", SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 40), ("right", 40), ("top", 26), ("bottom", 0) })
            main.AddThemeConstantOverride($"margin_{edge}", Px(value));
        page.AddChild(main);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(16));
        main.AddChild(column);

        Button Pill(string name, string label, string? icon = null, bool primary = false) => LibraryPill(name, label, icon, primary);

        // ---- Header ----
        var header = new HBoxContainer { Name = "LibraryHeader" };
        header.AddThemeConstantOverride("separation", Px(16));
        column.AddChild(header);
        var badge = new PanelContainer { CustomMinimumSize = new Vector2(Px(48), Px(48)), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        badge.AddThemeStyleboxOverride("panel", MusicBox(accent, Px(14)));
        badge.AddChild(new TextureRect { Texture = UniversalIcons.Get("controller", Px(26)), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = ink });
        header.AddChild(badge);
        var headText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        headText.AddThemeConstantOverride("separation", 0);
        header.AddChild(headText);
        var heading = new Label { Name = "LibraryHeading", Text = T("Biblioteca de juegos", "Game library") };
        heading.AddThemeFontSizeOverride("font_size", Px(28));
        heading.AddThemeColorOverride("font_color", text);
        headText.AddChild(heading);
        int installed = all.Count(LibraryBrowsing.IsInstalled);
        int platformCount = LibraryBrowsing.Platforms(all).Count;
        var playedTotal = TimeSpan.FromTicks(played.Values.Sum(item => item.Observed.Ticks));
        bool narrowed = !query.IsEmpty || state.View != 0;
        var count = new Label
        {
            Name = "LibraryCount",
            Text = narrowed
                ? T($"{games.Count} de {all.Count} juegos", $"{games.Count} of {all.Count} games")
                : string.Join(" · ", new[]
                {
                    T($"{all.Count} juegos", $"{all.Count} games"), T($"{installed} instalados", $"{installed} installed"),
                    T($"{platformCount} plataformas", $"{platformCount} platforms"),
                    playedTotal > TimeSpan.Zero ? T($"{FormatPlayTime(playedTotal)} jugadas", $"{FormatPlayTime(playedTotal)} played") : ""
                }.Where(part => part.Length > 0))
        };
        count.AddThemeColorOverride("font_color", dim);
        count.AddThemeFontSizeOverride("font_size", Px(14));
        headText.AddChild(count);
        var search = new LineEdit
        {
            Name = "LibrarySearch", Text = state.Search, MaxLength = 160, PlaceholderText = T("Buscar juego", "Search games"),
            CustomMinimumSize = new Vector2(Px(320), Px(42)), ClearButtonEnabled = true, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            RightIcon = UniversalIcons.Get("search", Px(18))
        };
        search.AddThemeStyleboxOverride("normal", MusicBox(new Color(1, 1, 1, 0.05f), Px(999), new Color(1, 1, 1, 0.1f), 1, Px(8), Px(16)));
        search.AddThemeStyleboxOverride("focus", MusicFocus(Px(999)));
        header.AddChild(search);
        TextEntry.SetSuggestions(search, () => all.Select(game => game.Title));
        TextEntry.OpenOnFocus(search);
        var debounce = new Godot.Timer { OneShot = true, WaitTime = 0.35 };
        search.AddChild(debounce);
        search.TextChanged += _ => debounce.Start();
        debounce.Timeout += () => Reopen(state with { Search = search.Text }, "LibrarySearch");
        search.TextSubmitted += value => Reopen(state with { Search = value }, "LibrarySearch");
        var viewRow = new HBoxContainer { Name = "LibraryViewSwitch", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        viewRow.AddThemeConstantOverride("separation", Px(6));
        header.AddChild(viewRow);
        var gridView = Pill("LibraryViewGrid", T("Cuadrícula", "Grid"), "grid");
        var listView = Pill("LibraryViewList", T("Lista", "List"), "queue");
        foreach (var (button, grid) in new[] { (gridView, true), (listView, false) })
        {
            button.ToggleMode = true;
            button.ButtonPressed = _libraryGrid == grid;
            bool wantGrid = grid;
            button.Pressed += () =>
            {
                _libraryGrid = wantGrid;
                Reopen(state, button.Name);
            };
            viewRow.AddChild(button);
        }

        // ---- Quick views, order and filters ----
        var views = new HBoxContainer { Name = "LibraryViews" };
        views.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(views);
        var viewButtons = new List<Button>();
        string[] viewNames = ["LibraryViewAll", "LibraryViewRecent", "LibraryViewFavorites", "LibraryViewInstalled"];
        string[] viewLabels = [T("Todos", "All"), T("Jugados recientemente", "Recently played"), T("Favoritos", "Favourites"), T("Instalados", "Installed")];
        for (int view = 0; view < viewNames.Length; view++)
        {
            int at = view;
            int total = filtered.Count(game => InView(game, at));
            var button = Pill(viewNames[view], $"{viewLabels[view]}  {total}");
            button.ToggleMode = true;
            button.ButtonPressed = state.View == view;
            button.Pressed += () => Reopen(state with { View = at }, viewNames[at]);
            views.AddChild(button);
            viewButtons.Add(button);
        }
        views.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        string[] sorts = [T("Título", "Title"), T("Último jugado", "Last played"), T("Tiempo jugado", "Time played"), T("Añadidos recientemente", "Recently added")];
        var sortButton = Pill("LibrarySort", sorts[sort], "layers");
        sortButton.TooltipText = T("Cambiar el orden", "Change the order");
        sortButton.Disabled = state.View == 1;
        sortButton.Pressed += () => Reopen(state with { Sort = (state.Sort + 1) % sorts.Length }, "LibrarySort");
        views.AddChild(sortButton);
        int activeFilters = (state.Source is null ? 0 : 1) + (state.Collection == 0 ? 0 : 1) + (state.Personal == 0 ? 0 : 1) + (state.Install == LibraryInstallFilter.All ? 0 : 1);
        var filtersButton = Pill("LibraryFilters", activeFilters == 0 ? T("Filtros", "Filters") : T($"Filtros ({activeFilters})", $"Filters ({activeFilters})"), "options");
        filtersButton.Pressed += () => ShowLibraryFilters(state, collections, filtersButton, next => Reopen(next, "LibraryFilters"));
        views.AddChild(filtersButton);

        // ---- Platforms ----
        var platformScroll = new ScrollContainer
        {
            Name = "LibraryPlatforms", HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true, CustomMinimumSize = new Vector2(0, Px(40))
        };
        column.AddChild(platformScroll);
        var platformRow = new HBoxContainer();
        platformRow.AddThemeConstantOverride("separation", Px(8));
        platformScroll.AddChild(platformRow);
        var platformButtons = new List<Button>();
        var inViewForPlatforms = LibraryBrowsing.Apply(all, query with { Platform = null }).Where(game => InView(game, state.View)).ToList();
        var platformNames = new List<string?> { null };
        platformNames.AddRange(LibraryBrowsing.Platforms(all));
        for (int index = 0; index < platformNames.Count; index++)
        {
            string? platform = platformNames[index];
            int total = platform is null ? inViewForPlatforms.Count
                : inViewForPlatforms.Count(game => string.Equals(game.Platform.Trim(), platform, StringComparison.OrdinalIgnoreCase));
            bool on = string.Equals(state.Platform, platform, StringComparison.OrdinalIgnoreCase) || platform is null && state.Platform is null;
            var chip = new Button
            {
                Name = platform is null ? "LibraryPlatformAll" : $"LibraryPlatform{index}", Text = $"{platform ?? T("Todas", "All")}  {total}",
                ToggleMode = true, ButtonPressed = on, FocusMode = FocusModeEnum.All
            };
            chip.AddThemeStyleboxOverride("normal", MusicBox(Colors.Transparent, Px(10), new Color(1, 1, 1, 0.09f), 1, Px(6), Px(12)));
            chip.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.06f), Px(10), new Color(1, 1, 1, 0.14f), 1, Px(6), Px(12)));
            var chosenBox = MusicBox(new Color(accent, 0.18f), Px(10), accent, 1, Px(6), Px(12));
            chip.AddThemeStyleboxOverride("pressed", chosenBox);
            chip.AddThemeStyleboxOverride("hover_pressed", chosenBox);
            chip.AddThemeStyleboxOverride("focus", MusicFocus(Px(10)));
            chip.AddThemeFontSizeOverride("font_size", Px(14));
            foreach (string state2 in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
                chip.AddThemeColorOverride(state2, on ? text : new Color(text, 0.82f));
            string? chosenPlatform = platform;
            chip.Pressed += () => Reopen(state with { Platform = chosenPlatform }, chip.Name);
            platformRow.AddChild(chip);
            platformButtons.Add(chip);
        }

        // ---- Body: the games and the selected game ----
        var body = new HBoxContainer { Name = "LibraryBody", SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", Px(24));
        column.AddChild(body);
        var gamesColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gamesColumn.AddThemeConstantOverride("separation", Px(6));
        body.AddChild(gamesColumn);
        // The header sits where the rows put their cells: the scroll margin, the row padding and the scroll bar.
        var listHeaderMargin = new MarginContainer { Visible = !_libraryGrid };
        listHeaderMargin.AddThemeConstantOverride("margin_left", Px(22));
                gamesColumn.AddChild(listHeaderMargin);
        var listHeader = new HBoxContainer { Name = "LibraryListHeader" };
        listHeader.AddThemeConstantOverride("separation", Px(14));
        listHeaderMargin.AddChild(listHeader);
        (string Text, int Width)[] listColumns = [("", 44), (T("Juego", "Game"), 0), (T("Plataforma", "Platform"), 170), (T("Último jugado", "Last played"), 140), (T("Tiempo", "Time"), 100), (T("Estado", "Status"), 110), ("", 20)];
        foreach (var (caption, width) in listColumns)
        {
            var label = new Label { Text = caption.ToUpperInvariant(), CustomMinimumSize = new Vector2(Px(width), 0), SizeFlagsHorizontal = width == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill };
            label.AddThemeFontSizeOverride("font_size", Px(12));
            label.AddThemeColorOverride("font_color", dim);
            listHeader.AddChild(label);
        }
        var gamesRow = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        gamesRow.AddThemeConstantOverride("separation", Px(8));
        gamesColumn.AddChild(gamesRow);
        var scroll = new ScrollContainer
        {
            Name = "LibraryScroll", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true
        };
        gamesRow.AddChild(scroll);
        var scrollMargin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            scrollMargin.AddThemeConstantOverride($"margin_{edge}", Px(8));
        scroll.AddChild(scrollMargin);
        var items = new GridContainer { Name = "LibraryGames", SizeFlagsHorizontal = SizeFlags.ExpandFill, Columns = 1 };
        items.AddThemeConstantOverride("h_separation", Px(18));
        items.AddThemeConstantOverride("v_separation", Px(_libraryGrid ? 22 : 4));
        scrollMargin.AddChild(items);
        var empty = new Label
        {
            Name = "LibraryEmpty", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = games.Count == 0,
            Text = all.Count == 0 ? T("Todavía no hay juegos. Usa «Añadir juego».", "There are no games yet. Use Add game.")
                : T("Sin juegos en esta vista.", "No games in this view.")
        };
        empty.AddThemeColorOverride("font_color", dim);
        empty.AddThemeFontSizeOverride("font_size", Px(18));
        scrollMargin.AddChild(empty);

        // The letter rail: where each letter starts, in the title order.
        var letters = new SortedDictionary<char, int>();
        if (byTitle)
            for (int index = 0; index < games.Count; index++)
            {
                string folded = SearchText.Fold(games[index].Title);
                char first = folded.Length > 0 && char.IsLetter(folded[0]) ? char.ToUpperInvariant(folded[0]) : '#';
                letters.TryAdd(first, index);
            }
        var rail = new VBoxContainer { Name = "LibraryLetters", Visible = byTitle && letters.Count > 1, CustomMinimumSize = new Vector2(Px(24), 0), Alignment = BoxContainer.AlignmentMode.Center };
        rail.AddThemeConstantOverride("separation", Px(2));
        gamesRow.AddChild(rail);
        listHeaderMargin.AddThemeConstantOverride("margin_right", Px(22) + Px(8) + (rail.Visible ? Px(24) + Px(8) : 0));
        var railLabels = new Dictionary<char, Label>();

        // ---- The selected game ----
        var preview = new PanelContainer { Name = "LibraryPreview", CustomMinimumSize = new Vector2(Px(400), 0), Visible = games.Count > 0 };
        preview.AddThemeStyleboxOverride("panel", MusicBox(new Color(0.07f, 0.09f, 0.13f, 0.96f), Px(20), new Color(1, 1, 1, 0.08f), 1));
        body.AddChild(preview);
        var previewColumn = new VBoxContainer();
        previewColumn.AddThemeConstantOverride("separation", 0);
        preview.AddChild(previewColumn);
        var banner = new Control { Name = "LibraryPreviewBanner", CustomMinimumSize = new Vector2(0, Px(190)), ClipContents = true };
        previewColumn.AddChild(banner);
        var bannerArt = new TextureRect
        {
            Name = "LibraryPreviewBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Material = RoundedCorners(0.04f)
        };
        bannerArt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        banner.AddChild(bannerArt);
        var shade = new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = new GradientTexture2D
            {
                Gradient = new Gradient { Colors = [new Color(0.07f, 0.09f, 0.13f, 0.1f), new Color(0.07f, 0.09f, 0.13f, 1)], Offsets = [0, 1] },
                FillFrom = new Vector2(0, 0), FillTo = new Vector2(0, 1), Width = 4, Height = 64
            }
        };
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        banner.AddChild(shade);
        var bannerCover = new TextureRect
        {
            Name = "LibraryPreviewCover", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Material = RoundedCorners(0.06f), Size = new Vector2(Px(96), Px(144)), Position = new Vector2(Px(22), Px(30))
        };
        banner.AddChild(bannerCover);
        var previewMargin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 22), ("right", 22), ("top", 14), ("bottom", 20) })
            previewMargin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        previewColumn.AddChild(previewMargin);
        var info = new VBoxContainer();
        info.AddThemeConstantOverride("separation", Px(12));
        previewMargin.AddChild(info);
        var previewText = new VBoxContainer();
        previewText.AddThemeConstantOverride("separation", Px(2));
        info.AddChild(previewText);
        var previewPlatform = new Label { Name = "LibraryPreviewPlatform", ClipText = true };
        previewPlatform.AddThemeFontSizeOverride("font_size", Px(12));
        previewPlatform.AddThemeColorOverride("font_color", accent.Lightened(0.25f));
        previewText.AddChild(previewPlatform);
        var previewTitle = new Label { Name = "LibraryPreviewTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2 };
        previewTitle.AddThemeFontSizeOverride("font_size", Px(24));
        previewTitle.AddThemeColorOverride("font_color", text);
        previewText.AddChild(previewTitle);
        var previewFacts = new Label { Name = "LibraryPreviewFacts", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        previewFacts.AddThemeFontSizeOverride("font_size", Px(14));
        previewFacts.AddThemeColorOverride("font_color", dim);
        previewText.AddChild(previewFacts);
        var statsRow = new GridContainer { Name = "LibraryPreviewStats", Columns = 3 };
        statsRow.AddThemeConstantOverride("h_separation", Px(8));
        info.AddChild(statsRow);
        Label StatCard(string caption)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", MusicBox(new Color(1, 1, 1, 0.05f), Px(12), null, 0, Px(10)));
            var lines = new VBoxContainer();
            lines.AddThemeConstantOverride("separation", 0);
            card.AddChild(lines);
            var top = new Label { Text = caption.ToUpperInvariant(), ClipText = true };
            top.AddThemeFontSizeOverride("font_size", Px(11));
            top.AddThemeColorOverride("font_color", dim);
            lines.AddChild(top);
            // Two lines at most, so «menos de 1 min» or a long date is read whole.
            var value = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2 };
            value.AddThemeFontSizeOverride("font_size", Px(15));
            value.AddThemeColorOverride("font_color", text);
            lines.AddChild(value);
            statsRow.AddChild(card);
            return value;
        }
        var statPlayed = StatCard(T("Jugado", "Played"));
        var statLast = StatCard(T("Última vez", "Last time"));
        var statStatus = StatCard(T("Estado", "Status"));
        var previewActions = new HBoxContainer { Name = "LibraryPreviewActions" };
        previewActions.AddThemeConstantOverride("separation", Px(8));
        info.AddChild(previewActions);
        var previewStatus = new Label { Name = "LibraryLaunchStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        previewStatus.AddThemeFontSizeOverride("font_size", Px(13));
        previewStatus.AddThemeColorOverride("font_color", dim);
        var previewStats = new Label { Visible = false };
        var previewBlurb = new Label { Name = "LibraryPreviewDescription", AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 4, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        previewBlurb.AddThemeFontSizeOverride("font_size", Px(13));
        previewBlurb.AddThemeColorOverride("font_color", dim);
        info.AddChild(previewStatus);
        info.AddChild(previewBlurb);
        info.AddChild(previewStats);

        // ---- Bottom bar ----
        var bar = new PanelContainer { Name = "LibraryBar" };
        bar.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.06f, 0.09f, 0.96f), BorderColor = new Color(1, 1, 1, 0.07f), BorderWidthTop = 1,
            ContentMarginLeft = Px(40), ContentMarginRight = Px(40), ContentMarginTop = Px(14), ContentMarginBottom = Px(14)
        });
        page.AddChild(bar);
        var actions = new HBoxContainer { Name = "LibraryActions" };
        actions.AddThemeConstantOverride("separation", Px(12));
        bar.AddChild(actions);
        var add = Pill("LibraryAdd", T("Añadir juego", "Add game"), "plus", primary: true);
        add.Pressed += () => ShowImportMenu(reopenHere);
        actions.AddChild(add);
        var scan = Pill("LibraryScan", T("Buscar juegos instalados", "Find installed games"), "search");
        scan.Pressed += () => ShowLibraryScan(scan, reopenHere);
        actions.AddChild(scan);
        var batch = Pill("LibraryBatch", T("Metadatos en lote…", "Batch metadata…"), "document");
        batch.Pressed += () => ShowLibraryBatch(batch, reopenHere);
        actions.AddChild(batch);
        var back = Pill("LibraryBack", T("Volver", "Back"), "back");
        back.Pressed += close;
        actions.AddChild(back);
        // Room for the hints of the window's footer.
        page.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(44)) });

        // ---- The cards ----
        var cards = new List<Button>();
        int selected = -1;
        int CardSide()
        {
            float width = scroll.Size.X - Px(16);
            int columns = Math.Max(1, (int)((width + Px(18)) / (Px(184) + Px(18))));
            return width <= 0 ? Px(184) : Math.Max(Px(184), (int)((width - Px(18) * (columns - 1)) / columns));
        }
        int GridColumns()
        {
            float width = scroll.Size.X - Px(16);
            return Math.Max(1, (int)((width + Px(18)) / (Px(184) + Px(18))));
        }
        int shownWidth = Px(184);

        Button MakeCard(GameEntry game, int index)
        {
            played.TryGetValue(game.Id, out var stats);
            string availability = LibraryAvailability(game);
            string favorite = game.Personal.Favorite ? " · ★" : "";
            string status = game.Personal.Status == GameStatus.Pending ? "" : " · " + GameStatusLabel(game.Personal.Status);
            string edition = game.Edition.Length == 0 ? "" : " · " + game.Edition;
            var card = new Button
            {
                Name = $"LibraryGame{game.Id}", FocusMode = FocusModeEnum.All, TooltipText = game.Title,
                AccessibilityName = $"{game.Title}. {game.Platform}{edition}. {availability}{status}{favorite}"
            };
            card.SetMeta("index", index);
            TextureRect picture;
            if (_libraryGrid)
            {
                int width = shownWidth, height = (int)(shownWidth * 1.5f);
                card.CustomMinimumSize = new Vector2(width, height + Px(50));
                foreach (string state2 in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
                    card.AddThemeStyleboxOverride(state2, new StyleBoxEmpty());
                var cover = new Panel { Name = "LibraryCardCover", MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(width, height), ClipContents = true };
                cover.AddThemeStyleboxOverride("panel", MusicBox(new Color(1, 1, 1, 0.06f), Px(10)));
                card.AddChild(cover);
                picture = new TextureRect
                {
                    Name = "Picture", MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Size = new Vector2(width, height), Material = RoundedCorners(0.045f)
                };
                cover.AddChild(picture);
                var tag = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(Px(8), Px(8)) };
                tag.AddThemeStyleboxOverride("panel", MusicBox(new Color(0, 0, 0, 0.6f), Px(6), null, 0, Px(2), Px(7)));
                var tagText = new Label { Text = game.Platform.Length > 0 ? game.Platform : SourceName(game.Source), MouseFilter = MouseFilterEnum.Ignore };
                tagText.AddThemeFontSizeOverride("font_size", Px(11));
                tagText.AddThemeColorOverride("font_color", Colors.White);
                tag.AddChild(tagText);
                cover.AddChild(tag);
                var ring = new Panel { Name = "LibraryCardRing", MouseFilter = MouseFilterEnum.Ignore, Visible = false, Size = new Vector2(width, height) };
                var ringBox = MusicBox(Colors.Transparent, Px(10), new Color(1, 1, 1, 0.95f), 3);
                ringBox.DrawCenter = false;
                ringBox.ExpandMarginLeft = ringBox.ExpandMarginRight = ringBox.ExpandMarginTop = ringBox.ExpandMarginBottom = 4;
                ring.AddThemeStyleboxOverride("panel", ringBox);
                card.AddChild(ring);
                // The title and its caption in a box as wide as the cover: a container keeps a long title inside
                // the card (cut with an ellipsis) instead of running over the next one.
                var under = new VBoxContainer { Name = "LibraryCardText", MouseFilter = MouseFilterEnum.Ignore };
                under.AddThemeConstantOverride("separation", 0);
                under.SetAnchorsPreset(LayoutPreset.FullRect);
                under.OffsetTop = height + Px(8);
                card.AddChild(under);
                var titleLine = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                titleLine.AddThemeConstantOverride("separation", Px(6));
                under.AddChild(titleLine);
                var name = new Label
                {
                    Name = "LibraryCardTitle", Text = game.Title, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                    MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill
                };
                name.AddThemeFontSizeOverride("font_size", Px(14));
                name.AddThemeColorOverride("font_color", text);
                titleLine.AddChild(name);
                if (game.Personal.Favorite)
                    titleLine.AddChild(new TextureRect
                    {
                        Name = "LibraryCardFavorite", Texture = UniversalIcons.Get("heart", Px(15)), MouseFilter = MouseFilterEnum.Ignore,
                        StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = new Color("#ff7a90")
                    });
                var caption = new Label
                {
                    Name = "LibraryCardCaption", ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore,
                    Text = stats is null ? T("Sin jugar", "Not played") : T($"{FormatPlayTime(stats.Observed)} jugadas", $"{FormatPlayTime(stats.Observed)} played")
                };
                caption.AddThemeFontSizeOverride("font_size", Px(12));
                caption.AddThemeColorOverride("font_color", dim);
                under.AddChild(caption);
                Tween? lift = null;
                void Lift(bool on)
                {
                    ring.Visible = on;
                    lift?.Kill();
                    float target = on ? -Px(6) : 0;
                    if (_display.ReduceMotion || !card.IsInsideTree())
                    {
                        cover.Position = new Vector2(0, target);
                        ring.Position = new Vector2(0, target);
                        return;
                    }
                    lift = card.CreateTween().SetParallel();
                    lift.TweenProperty(cover, "position:y", target, 0.18).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                    lift.TweenProperty(ring, "position:y", target, 0.18).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
                }
                card.FocusEntered += () => Lift(true);
                card.FocusExited += () => Lift(false);
            }
            else
            {
                card.CustomMinimumSize = new Vector2(0, Px(72));
                card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                foreach (string state2 in new[] { "normal", "disabled" })
                    card.AddThemeStyleboxOverride(state2, new StyleBoxEmpty());
                card.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.05f), Px(12)));
                card.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.1f), Px(12)));
                card.AddThemeStyleboxOverride("hover_pressed", MusicBox(new Color(1, 1, 1, 0.1f), Px(12)));
                card.AddThemeStyleboxOverride("focus", MusicBox(new Color(1, 1, 1, 0.08f), Px(12), new Color(1, 1, 1, 0.92f), 2));
                var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
                margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                foreach (var (edge, value) in new[] { ("left", 14), ("right", 14), ("top", 7), ("bottom", 7) })
                    margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
                card.AddChild(margin);
                var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                line.AddThemeConstantOverride("separation", Px(14));
                margin.AddChild(line);
                picture = new TextureRect
                {
                    Name = "Picture", CustomMinimumSize = new Vector2(Px(44), Px(58)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                    Material = RoundedCorners(0.08f)
                };
                line.AddChild(picture);
                var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
                titles.AddThemeConstantOverride("separation", 0);
                line.AddChild(titles);
                var title = new Label { Name = "Title", Text = game.Title, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
                title.AddThemeFontSizeOverride("font_size", Px(16));
                title.AddThemeColorOverride("font_color", text);
                titles.AddChild(title);
                var caption = new Label { Name = "Caption", Text = availability + (game.Edition.Length > 0 ? " · " + game.Edition : ""), ClipText = true, MouseFilter = MouseFilterEnum.Ignore };
                caption.AddThemeFontSizeOverride("font_size", Px(13));
                caption.AddThemeColorOverride("font_color", dim);
                titles.AddChild(caption);
                string[] cells =
                [
                    game.Platform,
                    stats is null ? T("Nunca", "Never") : FormatDate(stats.LastLaunched),
                    stats is null ? "—" : FormatPlayTime(stats.Observed),
                    GameStatusLabel(game.Personal.Status)
                ];
                int[] widths = [170, 140, 100, 110];
                for (int cell = 0; cell < cells.Length; cell++)
                {
                    var value = new Label { Text = cells[cell], CustomMinimumSize = new Vector2(Px(widths[cell]), 0), ClipText = true, MouseFilter = MouseFilterEnum.Ignore,
                        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, VerticalAlignment = VerticalAlignment.Center };
                    value.AddThemeFontSizeOverride("font_size", Px(14));
                    value.AddThemeColorOverride("font_color", new Color(text, 0.85f));
                    line.AddChild(value);
                }
                line.AddChild(new TextureRect
                {
                    Name = "LibraryCardFavorite", Texture = game.Personal.Favorite ? UniversalIcons.Get("heart", Px(15)) : null, CustomMinimumSize = new Vector2(Px(20), 0),
                    StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color("#ff7a90")
                });
            }
            var shownPicture = picture;
            RequestGameArt(null, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], _libraryGrid ? 360 : 128, (texture, _) =>
            {
                if (IsInstanceValid(shownPicture))
                    shownPicture.Texture = texture ?? UniversalIcons.Get("controller", Px(48));
            });
            var target = game;
            card.Pressed += () => ShowMetadata(active, target, () => ShowLibraryScreen(active, state, null, target.Id));
            card.FocusEntered += () => Select(index);
            return card;
        }

        void AddCards(int upTo)
        {
            upTo = Math.Min(upTo, games.Count);
            if (cards.Count >= upTo)
                return;
            for (int index = cards.Count; index < upTo; index++)
            {
                var card = MakeCard(games[index], index);
                items.AddChild(card);
                cards.Add(card);
            }
            WireFocus();
        }

        void Rebuild()
        {
            int keep = Math.Max(cards.Count, LibraryChunk);
            bool focused = cards.Any(card => card.HasFocus());
            foreach (var card in cards)
            {
                items.RemoveChild(card);
                card.QueueFree();
            }
            cards.Clear();
            if (_libraryGrid)
            {
                items.Columns = GridColumns();
                shownWidth = CardSide();
            }
            AddCards(keep);
            if (focused && selected >= 0 && selected < cards.Count)
            {
                cards[selected].GrabFocus();
                BringIntoView(cards[selected]);
            }
        }

        long previewGame = 0;
        Button? previewPlay = null;
        void Select(int index)
        {
            if (index < 0 || index >= games.Count)
                return;
            selected = index;
            var game = games[index];
            foreach (var (letter, label) in railLabels)
                label.AddThemeColorOverride("font_color", LetterOf(game) == letter ? text : dim);
            if (previewGame == game.Id)
                return;
            previewGame = game.Id;
            var details = _database.Metadata.GetDetails(game.Id);
            played.TryGetValue(game.Id, out var stats);
            previewPlatform.Text = (game.Platform.Length > 0 ? game.Platform : SourceName(game.Source)).ToUpperInvariant();
            previewTitle.Text = game.Title;
            string year = details.ReleaseYear.Length > 0 ? details.ReleaseYear : details.ReleaseDate.Length >= 4 ? details.ReleaseDate[..4] : "";
            previewFacts.Text = string.Join(" · ", new[] { details.Developer, year, details.Genre.Split(',')[0].Trim() }.Where(part => part.Length > 0));
            previewFacts.Visible = previewFacts.Text.Length > 0;
            statPlayed.Text = stats is null ? "—" : FormatPlayTime(stats.Observed);
            statLast.Text = stats is null ? T("Nunca", "Never") : FormatDate(stats.LastLaunched);
            statStatus.Text = GameStatusLabel(game.Personal.Status);
            previewBlurb.Text = details.Description;
            previewBlurb.Visible = details.Description.Length > 0;
            previewStatus.Text = "";
            previewStatus.Visible = false;
            bannerArt.Texture = null;
            bannerCover.Texture = null;
            long id = game.Id;
            RequestGameArt(null, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover], 640, (texture, _) =>
            {
                if (IsInstanceValid(bannerArt) && previewGame == id)
                    bannerArt.Texture = texture;
            });
            RequestGameArt(null, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 240, (texture, _) =>
            {
                if (IsInstanceValid(bannerCover) && previewGame == id)
                {
                    bannerCover.Texture = texture;
                    // Without a background of its own, the cover fills the banner too.
                    if (bannerArt.Texture is null)
                        bannerArt.Texture = texture;
                    if (texture?.GetImage() is { } image && !_display.HighContrast)
                    {
                        image.Resize(8, 8, Image.Interpolation.Bilinear);
                        var tint = image.GetPixel(4, 3).Lightened(0.15f);
                        glowGradient.Colors = [new Color(tint, 0.2f), new Color(tint, 0)];
                    }
                }
            });
            // Play, the favourite and the details of this game.
            foreach (var child in previewActions.GetChildren())
            {
                previewActions.RemoveChild(child);
                child.QueueFree();
            }
            var play = AddPlayButton(active, game, previewStatus, previewStats, previewActions);
            play.Name = "LibraryPlay";
            play.Icon = UniversalIcons.Get("play", Px(18));
            play.ExpandIcon = false;
            play.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            StyleLibraryPill(play, primary: true);
            play.AddThemeFontSizeOverride("font_size", Px(16));
            play.Pressed += () => previewStatus.Visible = true;
            previewPlay = play;
            var favorite = Pill("LibraryFavorite", "", "heart");
            favorite.CustomMinimumSize = new Vector2(Px(44), 0);
            favorite.TooltipText = game.Personal.Favorite ? T("Quitar de favoritos", "Remove from favourites") : T("Añadir a favoritos", "Add to favourites");
            favorite.AccessibilityName = favorite.TooltipText;
            if (game.Personal.Favorite)
                favorite.AddThemeColorOverride("icon_normal_color", new Color("#ff7a90"));
            favorite.Pressed += () =>
            {
                var current = _library.GetPersonalDetails(active.Id, id);
                _library.SavePersonalDetails(active.Id, id, current with { Favorite = !current.Favorite });
                Reopen(state, "LibraryFavorite", id);
            };
            previewActions.AddChild(favorite);
            var open = Pill("LibraryOpen", T("Abrir ficha", "Open details"));
            open.Pressed += () => ShowMetadata(active, game, () => ShowLibraryScreen(active, state, null, id));
            previewActions.AddChild(open);
            WireFocus();
        }

        char LetterOf(GameEntry game)
        {
            string folded = SearchText.Fold(game.Title);
            return folded.Length > 0 && char.IsLetter(folded[0]) ? char.ToUpperInvariant(folded[0]) : '#';
        }

        void FocusGame(int index)
        {
            if (games.Count == 0)
                return;
            index = Math.Clamp(index, 0, games.Count - 1);
            AddCards(index + LibraryChunk);
            cards[index].GrabFocus();
            var card = cards[index];
            BringIntoView(card);
        }

        // After the new cards are laid out (a moment later), the list brings the game into view.
        void BringIntoView(Button card) => GetTree().CreateTimer(0.05).Timeout += () =>
        {
            if (IsInstanceValid(card) && card.IsInsideTree())
                scroll.EnsureControlVisible(card);
        };

        void JumpLetter(int direction)
        {
            if (!byTitle || letters.Count < 2 || games.Count == 0)
                return;
            int at = Math.Max(0, selected);
            char current = LetterOf(games[at]);
            var keys = letters.Keys.ToList();
            int position = keys.IndexOf(current);
            if (direction < 0 && letters[current] < at)
                FocusGame(letters[current]);
            else
                FocusGame(letters[keys[Math.Clamp(position + direction, 0, keys.Count - 1)]]);
        }

        foreach (var (letter, start) in letters)
        {
            var label = new Label { Name = $"LibraryLetter{letter}", Text = letter.ToString(), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Stop };
            label.AddThemeFontSizeOverride("font_size", Px(11));
            label.AddThemeColorOverride("font_color", dim);
            int first = start;
            label.GuiInput += input =>
            {
                if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                    FocusGame(first);
            };
            rail.AddChild(label);
            railLabels[letter] = label;
        }

        // ---- Focus: rows of the header, the views, the platforms, the games (with the selected game beside them) and the bar ----
        void WireFocus() => Callable.From(() =>
        {
            if (!IsInstanceValid(browser) || !browser.IsInsideTree())
                return;
            static void Link(Control from, Godot.Side side, Control to)
            {
                NodePath path = from.GetPathTo(to);
                switch (side)
                {
                    case Godot.Side.Left: from.FocusNeighborLeft = path; break;
                    case Godot.Side.Right: from.FocusNeighborRight = path; break;
                    case Godot.Side.Top: from.FocusNeighborTop = path; break;
                    default: from.FocusNeighborBottom = path; break;
                }
            }
            static void Row(IReadOnlyList<Control> row)
            {
                for (int index = 0; index < row.Count; index++)
                {
                    Link(row[index], Godot.Side.Left, row[Math.Max(0, index - 1)]);
                    Link(row[index], Godot.Side.Right, row[Math.Min(row.Count - 1, index + 1)]);
                }
            }
            static List<Control> Usable(IEnumerable<Node> nodes) => nodes.OfType<Control>()
                .Where(control => control.Visible && control.FocusMode != FocusModeEnum.None && control is not BaseButton { Disabled: true }).ToList();
            var heads = Usable(new Node[] { search }.Concat(viewRow.GetChildren()));
            Row(heads);
            var viewRowControls = Usable(views.GetChildren());
            Row(viewRowControls);
            var chips = Usable(platformRow.GetChildren());
            Row(chips);
            var bottom = Usable(actions.GetChildren());
            Row(bottom);
            var previewRow = Usable(previewActions.GetChildren());
            Row(previewRow);
            foreach (var control in bottom)
                Link(control, Godot.Side.Bottom, control);
            foreach (var control in heads)
            {
                Link(control, Godot.Side.Top, control);
                if (viewRowControls.Count > 0)
                    Link(control, Godot.Side.Bottom, viewRowControls[0]);
            }
            Control below = chips.FirstOrDefault(chip => chip is Button { ButtonPressed: true }) ?? (Control?)chips.FirstOrDefault() ?? bottom[0];
            foreach (var control in viewRowControls)
            {
                Link(control, Godot.Side.Top, heads[0]);
                Link(control, Godot.Side.Bottom, below);
            }
            Control firstGame = cards.Count > 0 ? cards[0] : bottom[0];
            Control current = selected >= 0 && selected < cards.Count ? cards[selected] : firstGame;
            foreach (var chip in chips)
            {
                Link(chip, Godot.Side.Top, viewRowControls.FirstOrDefault() ?? heads[0]);
                Link(chip, Godot.Side.Bottom, current);
            }
            int columns = _libraryGrid ? Math.Max(1, items.Columns) : 1;
            for (int index = 0; index < cards.Count; index++)
            {
                if (index < columns)
                    Link(cards[index], Godot.Side.Top, below);
                if (index + columns >= cards.Count && cards.Count >= games.Count)
                    Link(cards[index], Godot.Side.Bottom, bottom[0]);
                if (index % columns == 0)
                    Link(cards[index], Godot.Side.Left, cards[index]);
                if (index % columns == columns - 1 || index == cards.Count - 1)
                    Link(cards[index], Godot.Side.Right, previewRow.FirstOrDefault() ?? cards[index]);
            }
            foreach (var control in previewRow)
            {
                Link(control, Godot.Side.Top, previewRow.Count > 0 ? control : current);
                Link(control, Godot.Side.Bottom, bottom[^1]);
            }
            if (previewRow.Count > 0)
                Link(previewRow[0], Godot.Side.Left, current);
            foreach (var control in bottom)
                Link(control, Godot.Side.Top, current);
        }).CallDeferred();

        // More games as the list nears its end.
        scroll.GetVScrollBar().ValueChanged += value =>
        {
            var bar2 = scroll.GetVScrollBar();
            if (value + bar2.Page >= bar2.MaxValue - Px(600))
                AddCards(cards.Count + LibraryChunk);
        };
        scroll.Resized += () =>
        {
            if (_libraryGrid && (GridColumns() != items.Columns || Math.Abs(CardSide() - shownWidth) > 3))
                Rebuild();
        };
        if (_libraryGrid)
        {
            items.Columns = GridColumns();
            shownWidth = CardSide();
        }

        // LT / RT and Page Up / Page Down jump between letters; X (or V) inspects the selected game.
        bool leftTrigger = false, rightTrigger = false;
        var relay = new ScreenInput { Name = "LibraryInput" };
        relay.Handler = input =>
        {
            if (_windowLayer.Count > 0 || !IsInstanceValid(browser) || !browser.IsVisibleInTree() || GetViewport().GuiGetFocusOwner() is LineEdit)
                return;
            if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } trigger)
            {
                bool left = trigger.Axis == JoyAxis.TriggerLeft;
                if (trigger.AxisValue > 0.6f && !(left ? leftTrigger : rightTrigger))
                {
                    if (left)
                        leftTrigger = true;
                    else
                        rightTrigger = true;
                    GetViewport().SetInputAsHandled();
                    JumpLetter(left ? -1 : 1);
                }
                else if (trigger.AxisValue < 0.3f)
                {
                    if (left)
                        leftTrigger = false;
                    else
                        rightTrigger = false;
                }
            }
            else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Pageup or Key.Pagedown } key)
            {
                GetViewport().SetInputAsHandled();
                JumpLetter(key.Keycode == Key.Pageup ? -1 : 1);
            }
        };
        browser.AddChild(relay);
        _viewOptions = _ => ShowLibraryFilters(state, collections, filtersButton, next => Reopen(next, "LibraryFilters"));
        _inspect = () =>
        {
            if (selected >= 0 && selected < games.Count && selected < cards.Count)
                ShowInspection(active, games[selected], cards[selected]);
        };

        // ---- First view ----
        int wanted = focusGame == 0 ? -1 : games.FindIndex(game => game.Id == focusGame);
        // The selected game first: its art is asked for before the covers of the grid.
        if (games.Count > 0)
            Select(Math.Max(0, wanted));
        AddCards(Math.Max(LibraryChunk, wanted + LibraryChunk));
        Control? named = focus is null ? null : browser.FindChild(focus, true, false) as Control;
        if (named is LineEdit typing)
        {
            // Rebuilding after a search keeps typing where it was; it does not open the keyboard again.
            typing.CaretColumn = typing.Text.Length;
            if (state.Search.Length > 0)
                TextEntry.SkipNextFocus(typing);
        }
        if (wanted >= 0 && named is null)
            FocusGame(wanted);
        else
            (named ?? (cards.Count > 0 ? cards[0] : add)).GrabFocus();
    }

    /// <summary>The size of the library and the game details at the text size of the profile.</summary>
    private int LibraryPx(float value) => (int)Math.Round(value * Math.Max(16, Theme?.DefaultFontSize ?? 16) / 16f);

    /// <summary>A rounded button of the library and the game details (2026-12-18): white on glass, or filled with the blue accent.</summary>
    private Button LibraryPill(string name, string label, string? icon = null, bool primary = false)
    {
        var button = new Button { Name = name, Text = label, FocusMode = FocusModeEnum.All };
        if (icon is not null)
        {
            button.Icon = UniversalIcons.Get(icon, LibraryPx(18));
            button.ExpandIcon = false;
        }
        StyleLibraryPill(button, primary);
        return button;
    }

    private void StyleLibraryPill(Button button, bool primary)
    {
        int Px(float value) => LibraryPx(value);
        var text = LauncherStyles.For(StyleScope.Universal).Text;
        var accent = _display.HighContrast ? Colors.Yellow : LibraryAccent;
        var ink = new Color(0.03f, 0.06f, 0.12f);
        var fill = primary ? accent : new Color(1, 1, 1, 0.07f);
        var border = primary ? accent : new Color(1, 1, 1, 0.1f);
        button.AddThemeStyleboxOverride("normal", MusicBox(fill, Px(999), border, 1, Px(9), Px(16)));
        button.AddThemeStyleboxOverride("hover", MusicBox(primary ? accent.Lightened(0.1f) : new Color(1, 1, 1, 0.13f), Px(999), border, 1, Px(9), Px(16)));
        button.AddThemeStyleboxOverride("pressed", MusicBox(primary ? accent.Darkened(0.1f) : text, Px(999), primary ? border : text, 1, Px(9), Px(16)));
        button.AddThemeStyleboxOverride("hover_pressed", MusicBox(primary ? accent.Darkened(0.1f) : text, Px(999), primary ? border : text, 1, Px(9), Px(16)));
        button.AddThemeStyleboxOverride("disabled", MusicBox(new Color(1, 1, 1, 0.03f), Px(999), new Color(1, 1, 1, 0.05f), 1, Px(9), Px(16)));
        button.AddThemeStyleboxOverride("focus", MusicFocus(Px(999)));
        foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "icon_normal_color", "icon_hover_color", "icon_focus_color" })
            button.AddThemeColorOverride(state, primary ? ink : text);
        foreach (string state in new[] { "font_pressed_color", "font_hover_pressed_color", "icon_pressed_color", "icon_hover_pressed_color" })
            button.AddThemeColorOverride(state, primary ? ink : new Color(0.05f, 0.06f, 0.08f));
        button.AddThemeFontSizeOverride("font_size", Px(15));
    }

    /// <summary>The library's filters (2026-12-18): source, collection, favourites and status, installation; Apply shows them.</summary>
    private void ShowLibraryFilters(LibraryState state, IReadOnlyList<UserCollection> collections, Control opener, Action<LibraryState> apply)
    {
        var (dialog, body, applyButton, cancel) = CreateGameDialog("LibraryFiltersDialog", T("Filtros", "Filters"), opener);
        applyButton.Text = T("Aplicar", "Apply");
        OptionButton Picker(string name, string caption)
        {
            body.AddChild(new Label { Text = caption, ThemeTypeVariation = "UniversalCaption" });
            var picker = new OptionButton { Name = name, AccessibilityName = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            body.AddChild(picker);
            return picker;
        }
        var source = Picker("LibrarySource", T("Origen", "Source"));
        source.AddItem(T("Todos los orígenes", "All sources"), 0);
        source.AddItem(T("Ejecutables y accesos directos", "Executables and shortcuts"), (int)GameSource.Windows);
        source.AddItem("ROM / ISO", (int)GameSource.Rom);
        source.AddItem(T("Enlaces cloud", "Cloud links"), (int)GameSource.Cloud);
        source.AddItem("Steam", (int)GameSource.Steam);
        source.AddItem("Epic Games", (int)GameSource.Epic);
        source.Select(state.Source is null ? 0 : source.GetItemIndex((int)state.Source.Value));
        var collection = Picker("LibraryCollection", T("Colección", "Collection"));
        collection.AddItem(T("Todas las colecciones", "All collections"), 0);
        foreach (var item in collections)
            collection.AddItem(item.Name, (int)item.Id);
        collection.Select(state.Collection == 0 ? 0 : Math.Max(0, collection.GetItemIndex((int)state.Collection)));
        collection.Disabled = collections.Count == 0;
        var personal = Picker("LibraryPersonalFilter", T("Favoritos y estado", "Favourites and status"));
        personal.AddItem(T("Todos los juegos", "All games"));
        personal.AddItem(T("Favoritos", "Favorites"));
        foreach (GameStatus status in Enum.GetValues<GameStatus>())
            personal.AddItem(GameStatusLabel(status));
        personal.Select(state.Personal);
        var install = Picker("LibraryInstall", T("Instalación", "Installation"));
        install.AddItem(T("Instalados y sin instalar", "Installed and not installed"));
        install.AddItem(T("Instalados", "Installed"));
        install.AddItem(T("Sin instalar", "Not installed"));
        install.Select((int)state.Install);
        var clear = new Button { Name = "LibraryFiltersClear", Text = T("Quitar filtros", "Clear filters") };
        body.AddChild(clear);
        clear.Pressed += () =>
        {
            dialog.Hide();
            apply(state with { Source = null, Collection = 0, Personal = 0, Install = LibraryInstallFilter.All });
        };
        applyButton.Pressed += () =>
        {
            int id = source.GetSelectedId();
            dialog.Hide();
            apply(state with
            {
                Source = id == 0 ? null : (GameSource)id, Collection = collection.GetSelectedId(), Personal = personal.Selected,
                Install = (LibraryInstallFilter)install.Selected
            });
        };
        SetPreferencesFocus(applyButton, cancel, source, collection, personal, install, clear);
        OpenPreferencesDialog(dialog, new Vector2I(520, 640), source);
    }

    /// <summary>The stores whose installed games the library can find (Steam, Epic Games).</summary>
    private void ShowLibraryScan(Control opener, Action reopen)
    {
        var (dialog, body, apply, cancel) = CreateGameDialog("LibraryScanDialog", T("Buscar juegos instalados", "Find installed games"), opener);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        var choices = new List<Control>();
        foreach (var (name, icon, source, title) in new[]
        {
            ("LibraryScanSteam", "controller", GameSource.Steam, T("Steam instalado", "Installed Steam games")),
            ("LibraryScanEpic", "apps", GameSource.Epic, T("Epic Games instalado", "Installed Epic Games"))
        })
        {
            var button = new Button { Name = name, Text = title, Icon = UniversalIcons.Get(icon, 22), Alignment = HorizontalAlignment.Left };
            var store = source;
            button.Pressed += () =>
            {
                dialog.Hide();
                ShowStoreImport(store, reopen);
            };
            body.AddChild(button);
            choices.Add(button);
        }
        SetPreferencesFocus(cancel, cancel, choices.ToArray());
        OpenPreferencesDialog(dialog, new Vector2I(520, 360), choices[0]);
    }

    /// <summary>The batch metadata actions of the library: review the found matches or edit fields of many games.</summary>
    private void ShowLibraryBatch(Control opener, Action reopen)
    {
        var (dialog, body, apply, cancel) = CreateGameDialog("LibraryBatchDialog", T("Metadatos en lote", "Batch metadata"), opener);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        Button Choice(string name, string icon, string title, string detail, Action run)
        {
            var button = new Button { Name = name, Text = title, Icon = UniversalIcons.Get(icon, 22), Alignment = HorizontalAlignment.Left, TooltipText = detail };
            button.Pressed += () =>
            {
                dialog.Hide();
                run();
            };
            body.AddChild(button);
            body.AddChild(new Label { Text = detail, ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart });
            return button;
        }
        var review = Choice("LibraryBatchReview", "document", T("Revisar metadatos en lote", "Review metadata in batch"),
            T("Confirma o descarta las coincidencias encontradas para varios juegos.", "Confirm or dismiss the matches found for several games."), () => ShowMetadataBatch(reopen));
        var edit = Choice("LibraryBatchEdit", "text", T("Editar metadatos en lote", "Edit metadata in batch"),
            T("Cambia el mismo campo en varios juegos a la vez.", "Change the same field in several games at once."), () => ShowBulkMetadataEdit(reopen));
        SetPreferencesFocus(cancel, cancel, review, edit);
        OpenPreferencesDialog(dialog, new Vector2I(560, 420), review);
    }
}
