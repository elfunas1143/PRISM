using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The game library (look «Cartel» of the canvas approved 2026-12-23): the selected game at the top with its cover, its
/// figures and Play; under it the quick views with their count, the platforms, the order and filters, and the games as a
/// grid of covers or as a list. No pages: the games are added as the list scrolls, and LT / RT (Page Up / Page Down) jump
/// to the next or previous letter. Confirming a game opens its details.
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

    private string[] LibrarySorts() => [T("Título", "Title"), T("Último jugado", "Last played"), T("Tiempo jugado", "Time played"), T("Añadidos recientemente", "Recently added")];

    private void ShowLibraryScreen(LauncherProfile active, LibraryState state, string? focus = null, long focusGame = 0)
    {
        active = FreshProfile(active);
        Action close = state.ReturnTo ?? (() => ReturnToLauncher(active));
        var (ui, board) = BeginPrism("LibraryScreen", close, active: active);
        var browser = _interfaceBrowser!;
        void Reopen(LibraryState next, string? focusName = null, long game = 0) => ShowLibraryScreen(active, next, focusName, game);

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

        int selected = -1;
        long SelectedGame() => selected >= 0 ? games[selected].Id : 0;

        // ---- The band of the selected game ----
        ui.Pin(board, new PrismFacets(ui, 1680, 400) { Name = "LibraryBand" }
            .Face(ui.PanelLight, 160, 240, 576, 0, 1680, 0, 1680, 400, 160, 400)
            .Face(ui.PanelMid, 160, 240, 160, 400, 0, 400, 0, 148)
            .Face(ui.Badge, 160, 240, 0, 148, 0, 0, 576, 0), 0, 0, 0, null).CustomMinimumSize = ui.V(0, 400);

        // ---- Header ----
        var header = ui.Row(14, "LibraryHeader");
        ui.Pin(board, header, 72, 28, 72, null);
        var heading = ui.Label(T("Biblioteca de juegos", "Game library"), 36, 700, line: 46, cut: true, name: "LibraryHeading");
        SetWide(heading);
        header.AddChild(heading);
        var search = ui.Input("LibrarySearch", state.Search, T("Buscar juego", "Search games"), strong: false, padLeft: 60);
        search.MaxLength = 160;
        search.ClearButtonEnabled = true;
        search.CustomMinimumSize = new Vector2(ui.Px(340), search.CustomMinimumSize.Y);
        search.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        search.SizeFlagsHorizontal = SizeFlags.Fill;
        search.AccessibilityName = T("Buscar juego", "Search games");
        var glass = ui.Icon("search", 26, ui.Faint);
        search.AddChild(glass);
        glass.SetAnchorsAndOffsetsPreset(LayoutPreset.LeftWide);
        (glass.OffsetLeft, glass.OffsetRight) = (ui.Px(20), ui.Px(46));
        header.AddChild(search);
        TextEntry.SetSuggestions(search, () => all.Select(game => game.Title));
        TextEntry.OpenOnFocus(search);
        var debounce = new Godot.Timer { OneShot = true, WaitTime = 0.35 };
        search.AddChild(debounce);
        search.TextChanged += _ => debounce.Start();
        debounce.Timeout += () => Reopen(state with { Search = search.Text }, "LibrarySearch");
        search.TextSubmitted += value => Reopen(state with { Search = value }, "LibrarySearch");
        var batch = ui.Button("LibraryBatch", T("Metadatos en lote", "Batch metadata"), "document", height: 56);
        batch.Pressed += () => ShowBatch(false, () => Reopen(state, "LibraryBatch"), onlyIfChanged: true);
        header.AddChild(batch);
        var add = ui.Button("LibraryAdd", T("Añadir juego", "Add game"), "plus", PrismButton.Main, 56);
        add.Pressed += () => ShowAddGame(AddGameKind.Windows, () => Reopen(state, "LibraryAdd"), onlyIfChanged: true);
        header.AddChild(add);

        // ---- The selected game ----
        var hero = new Control { Name = "LibraryPreview", MouseFilter = MouseFilterEnum.Ignore, Visible = games.Count > 0 };
        board.AddChild(hero);
        hero.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var heroCover = ui.At(hero, new PrismPicture(ui, null, 172, 257, 14, ui.PanelMid) { Name = "LibraryPreviewCover" }, 72, 112, 172, 257);
        var heroPlatform = PlatformTag(heroCover, "");
        var info = ui.Column(0, "LibraryPreviewInfo");
        ui.Pin(hero, info, 280, 130, 72, null);
        var heroTitle = ui.Label("", 46, 700, line: 58, cut: true, name: "LibraryPreviewTitle");
        info.AddChild(heroTitle);
        info.AddChild(ui.Gap(4));
        var heroFacts = ui.Label("", 20, 400, ui.Soft, 30, cut: true, name: "LibraryPreviewFacts");
        info.AddChild(heroFacts);
        info.AddChild(ui.Gap(12));
        var figures = ui.Row(36, "LibraryPreviewStats");
        info.AddChild(figures);
        Label Figure(string caption)
        {
            var pair = ui.Row(6);
            pair.AddChild(ui.Label(caption, 19, 400, ui.Dim, 28));
            var value = ui.Label("", 19, 700, line: 28);
            pair.AddChild(value);
            figures.AddChild(pair);
            return value;
        }
        var figurePlayed = Figure(T("Jugado", "Played"));
        var figureLast = Figure(T("Última vez", "Last time"));
        var figureStatus = Figure(T("Estado", "Status"));
        info.AddChild(ui.Gap(22));
        var heroRow = ui.Row(12);
        info.AddChild(heroRow);
        var heroActions = ui.Row(12, "LibraryPreviewActions");
        heroRow.AddChild(heroActions);
        heroRow.AddChild(ui.Gap(0, 6));
        var launchStatus = ui.Label("", 17, 500, ui.Soft, 24, wrap: true, name: "LibraryLaunchStatus");
        SetWide(launchStatus);
        launchStatus.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        launchStatus.MaxLinesVisible = 2;
        heroRow.AddChild(launchStatus);
        var launchStats = new Label { Visible = false };
        heroRow.AddChild(launchStats);

        // ---- Quick views, platforms, order and filters ----
        var bar = ui.Row(10, "LibraryViews");
        ui.Pin(board, bar, 72, 420, 72, null);
        var viewButtons = new List<Button>();
        string[] viewNames = ["LibraryViewAll", "LibraryViewRecent", "LibraryViewFavorites", "LibraryViewInstalled"];
        string[] viewLabels = [T("Todos", "All"), T("Recientes", "Recent"), T("Favoritos", "Favourites"), T("Instalados", "Installed")];
        for (int view = 0; view < viewNames.Length; view++)
        {
            int at = view;
            var button = ui.Chip(viewNames[view], $"{viewLabels[view]} {filtered.Count(game => InView(game, at))}", state.View == view);
            button.Pressed += () => Reopen(state with { View = at }, viewNames[at]);
            bar.AddChild(button);
            viewButtons.Add(button);
        }
        var line = ui.Inset(new ColorRect { Color = ui.Edge, CustomMinimumSize = ui.V(2, 32), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore }, 8, 0, 8, 0);
        bar.AddChild(line);
        var platformScroll = ui.Scroll("LibraryPlatforms", horizontal: true, bar: false);
        SetWide(platformScroll);
        bar.AddChild(platformScroll);
        var platformRow = ui.Row(10);
        // Room for the ring of the focus inside the scroll area.
        platformScroll.AddChild(ui.Inset(platformRow, 5, 5, 5, 5));
        var platformButtons = new List<Button>();
        var inViewForPlatforms = LibraryBrowsing.Apply(all, query with { Platform = null }).Where(game => InView(game, state.View)).ToList();
        string?[] platformNames = [null, .. LibraryBrowsing.Platforms(all)];
        for (int index = 0; index < platformNames.Length; index++)
        {
            string? platform = platformNames[index];
            int total = platform is null ? inViewForPlatforms.Count
                : inViewForPlatforms.Count(game => string.Equals(game.Platform.Trim(), platform, StringComparison.OrdinalIgnoreCase));
            var chip = ui.Chip(platform is null ? "LibraryPlatformAll" : $"LibraryPlatform{index}", $"{platform ?? T("Todas", "All")} {total}",
                string.Equals(state.Platform, platform, StringComparison.OrdinalIgnoreCase));
            chip.Pressed += () => Reopen(state with { Platform = platform }, chip.Name);
            platformRow.AddChild(chip);
            platformButtons.Add(chip);
        }
        int activeFilters = (state.Source is null ? 0 : 1) + (state.Collection == 0 ? 0 : 1) + (state.Personal == 0 ? 0 : 1) + (state.Install == LibraryInstallFilter.All ? 0 : 1);
        var filtersButton = ui.Button("LibraryFilters", LibrarySorts()[sort] + (activeFilters == 0 ? "" : activeFilters == 1 ? T(" · 1 filtro", " · 1 filter")
            : T($" · {activeFilters} filtros", $" · {activeFilters} filters")), "options", height: 56, padLeft: 22, padRight: 22);
        filtersButton.TooltipText = T("Orden y filtros", "Order and filters");
        void Filters() => ShowLibraryFilters(state, collections, filtersButton, next => Reopen(next, "LibraryFilters"));
        filtersButton.Pressed += Filters;
        bar.AddChild(filtersButton);
        var viewPicker = ui.Panel(ui.Card, 14, 2, ui.Edge, 5, 5);
        viewPicker.Name = "LibraryViewSwitch";
        viewPicker.CustomMinimumSize = new Vector2(0, ui.Ph(56));
        viewPicker.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        bar.AddChild(viewPicker);
        var viewPair = ui.Row(4);
        viewPicker.AddChild(viewPair);
        var viewModes = new List<Button>();
        foreach (var (name, icon, caption, grid) in new[]
            { ("LibraryViewGrid", "prism-grid", T("Cuadrícula", "Grid"), true), ("LibraryViewList", "queue", T("Lista", "List"), false) })
        {
            bool on = _libraryGrid == grid;
            var mode = ui.Button(name, "", icon, height: 42, iconSize: 24);
            mode.CustomMinimumSize = new Vector2(ui.Px(52), 0);
            mode.SizeFlagsVertical = SizeFlags.ExpandFill;
            ui.Paint(mode, on ? ui.Main : Colors.Transparent, null, on ? ui.Ink : ui.Text, 9, 0, 0, 0);
            mode.TooltipText = mode.AccessibilityName = caption;
            mode.Pressed += () =>
            {
                _libraryGrid = grid;
                Reopen(state, name, SelectedGame());
            };
            viewPair.AddChild(mode);
            viewModes.Add(mode);
        }

        // ---- The games ----
        var area = ui.Row(6, "LibraryBody");
        ui.Pin(board, area, 66, 492, 60, 100);
        var gamesColumn = ui.Column(8);
        SetWide(gamesColumn);
        area.AddChild(gamesColumn);
        (string Text, float Width)[] listColumns = [(T("Juego", "Game"), 0), (T("Plataforma", "Platform"), 220), (T("Último jugado", "Last played"), 200), (T("Tiempo", "Time"), 200), (T("Estado", "Status"), 180)];
        if (!_libraryGrid && games.Count > 0)
        {
            var captions = ui.Row(14, "LibraryListHeader");
            gamesColumn.AddChild(ui.Inset(captions, 90, 6, 26, 0));
            foreach (var (caption, width) in listColumns)
            {
                var label = ui.Label(caption, 16, 700, ui.Faint, 24, cut: true);
                Cell(label, width);
                captions.AddChild(label);
            }
        }
        void Cell(Label label, float width)
        {
            if (width == 0)
                SetWide(label);
            else
            {
                label.SizeFlagsHorizontal = SizeFlags.Fill;
                label.CustomMinimumSize = new Vector2(ui.Ph(width), label.CustomMinimumSize.Y);
            }
        }
        var scroll = ui.Scroll("LibraryScroll", bar: false);
        gamesColumn.AddChild(scroll);
        var items = new GridContainer { Name = "LibraryGames", Columns = 1, MouseFilter = MouseFilterEnum.Ignore };
        SetWide(items);
        items.AddThemeConstantOverride("h_separation", ui.Pi(18));
        items.AddThemeConstantOverride("v_separation", ui.Pi(_libraryGrid ? 20 : 8));
        var inside = ui.Inset(items, 6, _libraryGrid ? 6 : 0, 6, 6);
        SetWide(inside);
        scroll.AddChild(inside);
        var empty = ui.Label(all.Count == 0 ? T("Todavía no hay juegos. Usa «Añadir juego».", "There are no games yet. Use Add game.")
            : T("Sin juegos en esta vista.", "No games in this view."), 22, 400, ui.Dim, 32, wrap: true, align: HorizontalAlignment.Center, name: "LibraryEmpty");
        empty.Visible = games.Count == 0;
        ui.Pin(board, empty, 72, 538, 72, null);

        // The letter rail: where each letter starts, in the title order.
        var letters = new SortedDictionary<char, int>();
        if (byTitle)
            for (int index = 0; index < games.Count; index++)
                letters.TryAdd(LetterOf(games[index]), index);
        var rail = ui.Column(2, "LibraryLetters");
        rail.CustomMinimumSize = new Vector2(ui.Px(32), 0);
        rail.Alignment = BoxContainer.AlignmentMode.Center;
        // The room is kept, so the covers do not change size with the order.
        rail.Visible = _libraryGrid;
        area.AddChild(rail);
        var railLetters = new Dictionary<char, Button>();

        // ---- Foot ----
        var back = ui.Button("LibraryBack", T("Volver", "Back"), "prism-back", height: 56);
        back.Pressed += close;
        ui.Pin(board, back, 72, null, null, 24);
        _viewOptions = _ => Filters();
        _screenHints = () =>
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            return
            [
                new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter", T("Confirmar", "Confirm"), null),
                new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc", T("Volver", "Back"), close),
                new(HintKey(ShortcutAction.ViewOptions), T("Filtros", "Filters"), Filters),
                new(HintKey(ShortcutAction.Universal), T("Menú", "Menu"), () => ShowUniversalMenu(active, GetViewport().GuiGetFocusOwner()))
            ];
        };
        RefreshInputHints();

        // ---- The cards ----
        var cards = new List<Button>();
        var covers = new List<Control>();
        var marks = new List<Action<bool>>();
        int marked = -1;
        float RowWidth() => scroll.Size.X > 0 ? scroll.Size.X - ui.Px(12) : ui.Px(1504);
        int GridColumns() => Math.Max(1, (int)((RowWidth() + ui.Px(18)) / ui.Px(216)));
        float CoverHeight() => (RowWidth() - ui.Px(18) * (items.Columns - 1)) / items.Columns * 312 / 209;

        // The platform on the corner of a cover.
        Label PlatformTag(Control cover, string text)
        {
            var tag = ui.Panel(ui.Back, 7, 0, null, 10);
            tag.Name = "Platform";
            tag.CustomMinimumSize = new Vector2(0, ui.Ph(22));
            cover.AddChild(tag);
            (tag.AnchorLeft, tag.AnchorTop, tag.AnchorRight, tag.AnchorBottom) = (0.03f, 0.024f, 0.03f, 0.024f);
            var label = ui.Label(text, 14, 700, name: "PlatformName");
            tag.AddChild(label);
            return label;
        }

        Button MakeCard(GameEntry game, int index)
        {
            played.TryGetValue(game.Id, out var stats);
            string availability = LibraryAvailability(game);
            string favorite = game.Personal.Favorite ? " · ★" : "";
            string status = game.Personal.Status == GameStatus.Pending ? "" : " · " + GameStatusLabel(game.Personal.Status);
            string edition = game.Edition.Length == 0 ? "" : " · " + game.Edition;
            var card = new PrismCard($"LibraryGame{game.Id}", _libraryGrid ? 0 : ui.Ph(80))
            {
                TooltipText = game.Title, AccessibilityName = $"{game.Title}. {game.Platform}{edition}. {availability}{status}{favorite}"
            };
            card.SetMeta("index", index);
            SetWide(card);
            PrismPicture picture;
            if (_libraryGrid)
            {
                ui.Paint(card, Colors.Transparent, null, ui.Text, 12, 0, 0, 0);
                foreach (string look in new[] { "hover", "pressed", "hover_pressed", "focus" })
                    card.AddThemeStyleboxOverride(look, new StyleBoxEmpty());
                var stack = ui.Column(0);
                card.Content.AddChild(stack);
                picture = new PrismPicture(ui, null, 0, 0, 12, ui.PanelMid) { Name = "LibraryCardCover", CustomMinimumSize = new Vector2(0, CoverHeight()) };
                stack.AddChild(picture);
                PlatformTag(picture, game.Platform.Length > 0 ? game.Platform : SourceName(game.Source));
                var ring = new Panel { Name = "LibraryCardRing", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
                var outline = ui.Box(Colors.Transparent, 17, 5, ui.Main);
                outline.DrawCenter = false;
                outline.ExpandMarginLeft = outline.ExpandMarginRight = outline.ExpandMarginTop = outline.ExpandMarginBottom = ui.Px(5);
                ring.AddThemeStyleboxOverride("panel", outline);
                picture.AddChild(ring);
                ring.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                stack.AddChild(ui.Gap(10));
                stack.AddChild(ui.Label(game.Title, 18, 700, line: 25, cut: true, name: "LibraryCardTitle"));
                stack.AddChild(ui.Label(stats is null ? T("Sin jugar", "Not played") : FormatPlayTime(stats.Observed), 15, 400, ui.Dim, 21, cut: true, name: "LibraryCardCaption"));
                covers.Add(picture);
                marks.Add(on => ring.Visible = on);
            }
            else
            {
                card.Pad(ui, 12, 0, 20, 0);
                var row = ui.Row(14);
                card.Content.AddChild(row);
                picture = new PrismPicture(ui, null, 44, 64, 7, ui.PanelMid) { Name = "Picture", SizeFlagsVertical = SizeFlags.ShrinkCenter };
                row.AddChild(picture);
                string[] cells =
                [
                    game.Title, game.Platform, stats is null ? T("Nunca", "Never") : FormatDate(stats.LastLaunched),
                    stats is null ? T("Sin jugar", "Not played") : FormatPlayTime(stats.Observed),
                    game.Availability == GameAvailability.MissingFile ? availability : GameStatusLabel(game.Personal.Status)
                ];
                for (int cell = 0; cell < cells.Length; cell++)
                {
                    var value = ui.Label(cells[cell], cell == 0 ? 19 : 17, cell == 0 ? 700 : 400, cell == 0 ? ui.Text : ui.Soft, cut: true);
                    Cell(value, listColumns[cell].Width);
                    row.AddChild(value);
                }
                marks.Add(on => ui.Paint(card, on ? ui.CardOn : ui.Card, on ? ui.Main : ui.EdgeLow, ui.Text, 14, 2, 0, 0));
                marks[^1](false);
            }
            RequestGameArt(null, game.Id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], _libraryGrid ? 420 : 128, (texture, _) => ShowCover(picture, texture));
            card.Pressed += () => ShowMetadata(active, game, () => ShowLibraryScreen(active, state, null, game.Id));
            card.FocusEntered += () => Select(index);
            return card;
        }

        void ShowCover(PrismPicture picture, Texture2D? texture)
        {
            if (!IsInstanceValid(picture))
                return;
            picture.Fit = texture is null;
            picture.Show(texture ?? UniversalIcons.Get("controller", 96));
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
            Mark();
        }

        void Mark()
        {
            if (marked >= 0 && marked < marks.Count && marked != selected)
                marks[marked](false);
            marked = selected;
            if (selected >= 0 && selected < marks.Count)
                marks[selected](true);
        }

        long previewGame = 0;
        Button? play = null;
        void Select(int index)
        {
            if (index < 0 || index >= games.Count)
                return;
            selected = index;
            Mark();
            var game = games[index];
            foreach (var (letter, button) in railLetters)
            {
                bool on = LetterOf(game) == letter;
                ui.Paint(button, on ? ui.Main : Colors.Transparent, null, on ? ui.Ink : ui.Faint, 8, 0, 0, 0);
            }
            if (previewGame == game.Id)
                return;
            previewGame = game.Id;
            long id = game.Id;
            var details = _database.Metadata.GetDetails(id);
            played.TryGetValue(id, out var stats);
            heroPlatform.Text = game.Platform.Length > 0 ? game.Platform : SourceName(game.Source);
            heroTitle.Text = game.Title;
            string year = details.ReleaseYear.Length > 0 ? details.ReleaseYear : details.ReleaseDate.Length >= 4 ? details.ReleaseDate[..4] : "";
            string facts = string.Join(" · ", new[] { details.Developer, year }.Where(part => part.Length > 0));
            heroFacts.Text = facts.Length > 0 ? facts : LibraryAvailability(game);
            figurePlayed.Text = stats is null ? T("Sin jugar", "Not played") : FormatPlayTime(stats.Observed);
            figureLast.Text = stats is null ? T("Nunca", "Never") : FormatDate(stats.LastLaunched);
            figureStatus.Text = game.Availability == GameAvailability.MissingFile ? $"{GameStatusLabel(game.Personal.Status)} · {LibraryAvailability(game)}" : GameStatusLabel(game.Personal.Status);
            launchStatus.Text = "";
            heroCover.Show(null);
            RequestGameArt(null, id, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 420, (texture, _) =>
            {
                if (previewGame == id)
                    ShowCover(heroCover, texture);
            });
            // Play, the favourite and the details of this game.
            foreach (var child in heroActions.GetChildren())
            {
                heroActions.RemoveChild(child);
                child.QueueFree();
            }
            play = AddPlayButton(active, game, launchStatus, launchStats, heroActions);
            play.Name = "LibraryPlay";
            play.CustomMinimumSize = new Vector2(0, ui.Ph(60));
            play.Icon = UniversalIcons.Get("prism-run", ui.Pi(24));
            play.AddThemeConstantOverride("h_separation", ui.Pi(12));
            play.MouseDefaultCursorShape = CursorShape.PointingHand;
            ui.Dress(play, PrismButton.Main);
            bool loved = game.Personal.Favorite;
            var favorite = ui.Button("LibraryFavorite", "", loved ? "heart" : "prism-heart", height: 60, iconSize: 26);
            favorite.CustomMinimumSize = new Vector2(ui.Ph(60), ui.Ph(60));
            if (loved)
                ui.Paint(favorite, ui.Main, ui.Main, ui.Ink, 14, 2, 0, 0);
            favorite.TooltipText = favorite.AccessibilityName = loved ? T("Quitar de favoritos", "Remove from favourites") : T("Añadir a favoritos", "Add to favourites");
            favorite.Pressed += () =>
            {
                var current = _library.GetPersonalDetails(active.Id, id);
                _library.SavePersonalDetails(active.Id, id, current with { Favorite = !current.Favorite });
                Reopen(state, "LibraryFavorite", id);
            };
            heroActions.AddChild(favorite);
            var open = ui.Button("LibraryOpen", T("Abrir ficha", "Open details"), "info");
            open.Pressed += () => ShowMetadata(active, game, () => ShowLibraryScreen(active, state, null, id));
            heroActions.AddChild(open);
            WireFocus();
        }

        static char LetterOf(GameEntry game)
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
            BringIntoView(cards[index]);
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

        if (_libraryGrid && letters.Count > 1)
        {
            foreach (var (letter, start) in letters)
            {
                var button = new Button { Name = $"LibraryLetter{(letter == '#' ? "Other" : letter)}", Text = letter.ToString(), FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
                ui.Paint(button, Colors.Transparent, null, ui.Faint, 8, 0, 0, 0);
                button.Pressed += () => FocusGame(start);
                rail.AddChild(button);
                railLetters[letter] = button;
            }
            // A whole alphabet is taller than the covers: its letters shrink to fit.
            rail.Resized += FitLetters;
            FitLetters();
        }
        void FitLetters()
        {
            float room = area.Size.Y > 1 ? area.Size.Y : ui.Px(458);
            float height = Math.Min(ui.Px(30), room / railLetters.Count - ui.Px(2));
            foreach (var button in railLetters.Values)
            {
                button.CustomMinimumSize = new Vector2(ui.Px(32), height);
                ui.Style(button, Math.Min(16 / ui.TextScale * Math.Min(ui.TextScale, 1.2f), height / ui.K * 0.62f / ui.TextScale), 700);
            }
        }

        // ---- Focus: the header, the selected game, the views and platforms, the games and Back ----
        void WireFocus() => Callable.From(() =>
        {
            if (!IsInstanceValid(browser) || !browser.IsInsideTree())
                return;
            static List<Control> Usable(IEnumerable<Node> nodes) => nodes.OfType<Control>()
                .Where(control => control.Visible && control.FocusMode != FocusModeEnum.None && control is not BaseButton { Disabled: true }).ToList();
            static void Up(Control from, Control to) => from.FocusNeighborTop = from.GetPathTo(to);
            static void Down(Control from, Control to) => from.FocusNeighborBottom = from.GetPathTo(to);
            Control[] heads = [search, batch, add];
            var heroButtons = games.Count > 0 ? Usable(heroActions.GetChildren()) : [];
            List<Control> filters = [.. viewButtons, .. platformButtons, filtersButton, .. viewModes];
            LinkFocus(heads, vertical: false);
            LinkFocus(heroButtons, vertical: false);
            LinkFocus(filters, vertical: false);
            Control middle = heroButtons.FirstOrDefault() ?? viewButtons[state.View];
            foreach (var control in heads)
            {
                Up(control, control);
                Down(control, middle);
            }
            foreach (var control in heroButtons)
            {
                Up(control, search);
                Down(control, viewButtons[state.View]);
            }
            Control current = selected >= 0 && selected < cards.Count ? cards[selected] : cards.FirstOrDefault() ?? back;
            foreach (var control in filters)
            {
                Up(control, heroButtons.FirstOrDefault() ?? search);
                Down(control, current);
            }
            int columns = _libraryGrid ? Math.Max(1, items.Columns) : 1;
            for (int index = 0; index < cards.Count; index++)
            {
                Up(cards[index], index < columns ? viewButtons[state.View] : cards[index - columns]);
                Down(cards[index], index + columns < cards.Count ? cards[index + columns] : cards.Count >= games.Count ? back : cards[index]);
                cards[index].FocusNeighborLeft = cards[index].GetPathTo(cards[index % columns == 0 ? index : index - 1]);
                cards[index].FocusNeighborRight = cards[index].GetPathTo(cards[index % columns == columns - 1 || index == cards.Count - 1 ? index : index + 1]);
            }
            Up(back, current);
            Down(back, back);
            back.FocusNeighborLeft = back.FocusNeighborRight = back.GetPathTo(back);
        }).CallDeferred();

        // More games as the list nears its end.
        scroll.GetVScrollBar().ValueChanged += value =>
        {
            var position = scroll.GetVScrollBar();
            if (value + position.Page >= position.MaxValue - ui.Px(600))
                AddCards(cards.Count + LibraryChunk);
        };
        void FitGrid()
        {
            if (!_libraryGrid)
                return;
            int before = items.Columns;
            items.Columns = GridColumns();
            float height = CoverHeight();
            foreach (var cover in covers)
                cover.CustomMinimumSize = new Vector2(0, height);
            if (before != items.Columns)
                WireFocus();
        }
        scroll.Resized += FitGrid;
        FitGrid();

        // LT / RT and Page Up / Page Down jump between letters; X (or V) inspects the selected game.
        bool leftTrigger = false, rightTrigger = false;
        var relay = new ScreenInput { Name = "LibraryInput" };
        relay.Handler = input =>
        {
            if (_inspection is not null || _windowLayer.Count > 0 || !IsInstanceValid(browser) || !browser.IsVisibleInTree() || GetViewport().GuiGetFocusOwner() is LineEdit)
                return;
            if (input is InputEventJoypadMotion { Axis: JoyAxis.TriggerLeft or JoyAxis.TriggerRight } trigger)
            {
                if (SpentTrigger(trigger))
                    return;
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
        _inspect = () =>
        {
            if (selected >= 0 && selected < games.Count && selected < cards.Count)
                ShowInspection(active, games[selected], cards[selected], siblings: games);
        };

        // ---- First view ----
        int wanted = focusGame == 0 ? -1 : games.FindIndex(game => game.Id == focusGame);
        // The selected game first: its art is asked for before the covers of the grid.
        if (games.Count > 0)
            Select(Math.Max(0, wanted));
        AddCards(Math.Max(LibraryChunk, wanted + LibraryChunk));
        WireFocus();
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
        {
            (named ?? (cards.Count > 0 ? cards[0] : add)).GrabFocus();
            if (wanted >= 0 && wanted < cards.Count)
                BringIntoView(cards[wanted]);
        }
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

    /// <summary>The order and the filters of the library, all in view; closing the window shows the result.</summary>
    private void ShowLibraryFilters(LibraryState state, IReadOnlyList<UserCollection> collections, Control opener, Action<LibraryState> apply)
    {
        var (window, ui, column) = CreatePrismBox("LibraryFiltersDialog", T("Orden y filtros", "Order and filters"), opener, 1000, 0);
        var draft = state;
        var groups = ui.Column(22, "LibraryFilterGroups");
        var rows = new List<IEnumerable<Control?>>();
        var marks = new List<Action>();

        void Group(string name, string caption, (string Text, Func<LibraryState, bool> On, Func<LibraryState, LibraryState> Set)[] options)
        {
            var (group, flow) = ChipGroup(ui, caption, name);
            groups.AddChild(group);
            var chips = new List<Control?>();
            for (int index = 0; index < options.Length; index++)
            {
                var (text, on, set) = options[index];
                var chip = ui.Chip($"{name}{index}", text, on(draft));
                chip.Pressed += () =>
                {
                    draft = set(draft);
                    foreach (var mark in marks)
                        mark();
                };
                marks.Add(() => ui.MarkChip(chip, on(draft)));
                flow.AddChild(chip);
                chips.Add(chip);
            }
            rows.Add(chips);
        }

        Group("LibrarySort", T("Ordenar por", "Sort by"), [.. LibrarySorts().Select((text, index) =>
            (text, (Func<LibraryState, bool>)(item => item.Sort == index), (Func<LibraryState, LibraryState>)(item => item with { Sort = index })))]);
        Group("LibrarySource", T("Origen", "Source"), [.. new (string, GameSource?)[]
        {
            (T("Todos", "All"), null), (T("Ejecutables", "Executables"), GameSource.Windows), ("ROM / ISO", GameSource.Rom), ("Cloud", GameSource.Cloud),
            ("Steam", GameSource.Steam), ("Epic Games", GameSource.Epic)
        }.Select(item => (item.Item1, (Func<LibraryState, bool>)(each => each.Source == item.Item2), (Func<LibraryState, LibraryState>)(each => each with { Source = item.Item2 })))]);
        Group("LibraryPersonalFilter", T("Favoritos y estado", "Favourites and status"), [.. new[] { T("Todos", "All"), T("Favoritos", "Favourites") }
            .Concat(Enum.GetValues<GameStatus>().Select(GameStatusLabel))
            .Select((text, index) => (text, (Func<LibraryState, bool>)(item => item.Personal == index), (Func<LibraryState, LibraryState>)(item => item with { Personal = index })))]);
        Group("LibraryInstall", T("Instalación", "Installation"), [.. new[] { T("Todos", "All"), T("Instalados", "Installed"), T("Sin instalar", "Not installed") }
            .Select((text, index) => (text, (Func<LibraryState, bool>)(item => item.Install == (LibraryInstallFilter)index),
                (Func<LibraryState, LibraryState>)(item => item with { Install = (LibraryInstallFilter)index })))]);
        Group("LibraryCollection", T("Colección", "Collection"), [.. new[] { (Name: T("Todas las colecciones", "All collections"), Id: 0L) }.Concat(collections.Select(item => (item.Name, item.Id)))
            .Select(item => (item.Name, (Func<LibraryState, bool>)(each => each.Collection == item.Id), (Func<LibraryState, LibraryState>)(each => each with { Collection = item.Id })))]);
        column.AddChild(FitScroll(ui, ui.Scroll("LibraryFiltersScroll", bar: false), groups, 760));

        var footer = ui.Row(14);
        column.AddChild(footer);
        var clear = ui.Button("LibraryFiltersClear", T("Quitar filtros", "Clear filters"), "trash");
        clear.Pressed += () =>
        {
            draft = draft with { Source = null, Collection = 0, Personal = 0, Install = LibraryInstallFilter.All };
            foreach (var mark in marks)
                mark();
        };
        footer.AddChild(clear);
        footer.AddChild(PrismUi.Spring());
        var show = ui.Button("LibraryFiltersShow", T("Ver juegos", "Show games"), "check", PrismButton.Main);
        show.Pressed += window.Dialog.Hide;
        footer.AddChild(show);
        rows.Add([clear, show]);
        var first = rows[0].OfType<Control>().ElementAt(state.Sort);
        SetFocusRows(first, [.. rows]);
        OpenPrismPage(window, first, () =>
        {
            if (draft != state)
                apply(draft);
        });
    }
}
