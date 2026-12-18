using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>Shows a tab of the game details; the regression uses it to reach a control on a hidden tab («More» opens «Más…»).</summary>
    private Action<string>? _detailsSelectTab;

    /// <summary>
    /// The game details (R13-05, redesigned 2026-12-18 with the maqueta https://claude.ai/artifact/UbyLYTs3PToGMtjF89LU6y):
    /// the game's art behind the page, its 3D box turning slowly on the left (the same model as the inspection, R4) with
    /// «Inspeccionar en 3D», and on the right the platform, the title, four figures (time played, last session, sessions,
    /// status), Play with the favourite, «Mis datos» and «Más…» (edit title, history, collections, images, folder, hide,
    /// remove), then the tabs General, Metadata, Resources, Emulation, Videos and Soundtracks. Every function of the former
    /// details screen is kept, with the same names.
    /// </summary>
    private void ShowMetadata(LauncherProfile active, GameEntry game, Action returnTo)
    {
        active = FreshProfile(active);
        game = _library.ListAll(active.Id).FirstOrDefault(item => item.Id == game.Id) ?? game;
        var browser = BeginInterface(active, "GameDetailsScreen", null, StyleScope.Universal);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        _back = returnTo;
        var style = LauncherStyles.For(StyleScope.Universal);
        int Px(float value) => LibraryPx(value);
        var text = style.Text;
        var dim = new Color(style.TextDim, 1);
        var accent = _display.HighContrast ? Colors.Yellow : LibraryAccent;
        Action reopen = () => ShowMetadata(active, game, returnTo);
        var gameDetails = _database.Metadata.GetDetails(game.Id);
        var profileId = active.Id;
        var shownGame = game;

        // ---- The game's art behind the page ----
        var stage = new Control { Name = "DetailsBackdrop", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        browser.AddChild(stage);
        var backdrop = new TextureRect
        {
            Name = "DetailsBackground", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.6f), Visible = !_display.HighContrast
        };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.AddChild(backdrop);
        RequestGameArt(active, game.Id, [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover], 1600, (texture, _) =>
        {
            if (IsInstanceValid(backdrop))
                backdrop.Texture = texture;
        });
        // Two veils keep the text readable: darker on the left (the box and the text) and towards the bottom (the tabs).
        var night = new Color(0.04f, 0.05f, 0.08f);
        foreach (var (from, to, alphas) in new[]
        {
            (new Vector2(0, 0), new Vector2(1, 0), new[] { 0.92f, 0.62f, 0.25f }),
            (new Vector2(0, 0), new Vector2(0, 1), new[] { 0.1f, 0.55f, 0.97f })
        })
        {
            var veil = new TextureRect
            {
                MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                Texture = new GradientTexture2D
                {
                    Gradient = new Gradient { Colors = [new Color(night, alphas[0]), new Color(night, alphas[1]), new Color(night, alphas[2])], Offsets = [0, 0.5f, 1] },
                    FillFrom = from, FillTo = to, Width = 64, Height = 64
                }
            };
            veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            stage.AddChild(veil);
        }

        var layout = new HBoxContainer { Name = "DetailsLayout" };
        layout.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layout.OffsetBottom = -Px(44);
        layout.AddThemeConstantOverride("separation", 0);
        stage.AddChild(layout);

        // ---- The 3D box ----
        var left = new VBoxContainer { Name = "DetailsLeft", CustomMinimumSize = new Vector2(Px(440), 0) };
        left.AddThemeConstantOverride("separation", Px(10));
        layout.AddChild(left);
        var modelStage = new PanelContainer { Name = "DetailsStage", SizeFlagsVertical = SizeFlags.ExpandFill };
        modelStage.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        left.AddChild(modelStage);
        BuildDetailsModel(modelStage, active, game, gameDetails);
        var inspectRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        left.AddChild(inspectRow);
        var inspect = LibraryPill("InspectGame", T("Inspeccionar en 3D", "Inspect in 3D"), "inspect");
        inspect.Pressed += () => ShowInspection(active, shownGame, inspect);
        inspectRow.AddChild(inspect);
        left.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(24)) });
        _inspect = () => ShowInspection(active, shownGame, inspect);

        // ---- Information ----
        var main = new MarginContainer { Name = "DetailsMain", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 24), ("right", 56), ("top", 30), ("bottom", 16) })
            main.AddThemeConstantOverride($"margin_{edge}", Px(value));
        layout.AddChild(main);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(12));
        main.AddChild(column);

        var crumbs = new HBoxContainer { Name = "DetailsCrumbs" };
        crumbs.AddThemeConstantOverride("separation", Px(12));
        column.AddChild(crumbs);
        var back = LibraryPill("DetailsBack", T("Volver", "Back"), "back");
        back.Pressed += returnTo;
        crumbs.AddChild(back);
        string platform = game.Platform.Length > 0 ? game.Platform : SourceName(game.Source);
        var kicker = new Label
        {
            Name = "DetailsKicker", Text = T($"Biblioteca de juegos  ›  {platform}", $"Game library  ›  {platform}"),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        kicker.AddThemeFontSizeOverride("font_size", Px(14));
        kicker.AddThemeColorOverride("font_color", dim);
        crumbs.AddChild(kicker);

        var tagRow = new HBoxContainer();
        tagRow.AddThemeConstantOverride("separation", Px(12));
        column.AddChild(tagRow);
        var chip = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        chip.AddThemeStyleboxOverride("panel", MusicBox(new Color(accent, 0.2f), Px(8), accent, 1, Px(3), Px(10)));
        var chipText = new Label { Text = platform.ToUpperInvariant() };
        chipText.AddThemeFontSizeOverride("font_size", Px(12));
        chipText.AddThemeColorOverride("font_color", text);
        chip.AddChild(chipText);
        tagRow.AddChild(chip);
        string year = gameDetails.ReleaseYear.Length > 0 ? gameDetails.ReleaseYear : gameDetails.ReleaseDate.Length >= 4 ? gameDetails.ReleaseDate[..4] : "";
        var caption = new Label
        {
            Name = "DetailsCaption", SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Text = string.Join(" · ", new[] { gameDetails.Genre.Split(',')[0].Trim(), gameDetails.Developer, year, game.Edition }.Where(part => part.Length > 0))
        };
        caption.AddThemeFontSizeOverride("font_size", Px(15));
        caption.AddThemeColorOverride("font_color", dim);
        tagRow.AddChild(caption);
        var heading = new Label { Name = "DetailsTitle", Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2 };
        heading.AddThemeFontSizeOverride("font_size", Px(46));
        heading.AddThemeColorOverride("font_color", text);
        column.AddChild(heading);

        // Four figures of the game.
        var figures = new HBoxContainer { Name = "DetailsFigures" };
        figures.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(figures);
        Label Figure(string name, string label)
        {
            var card = new PanelContainer { CustomMinimumSize = new Vector2(Px(150), 0) };
            card.AddThemeStyleboxOverride("panel", MusicBox(new Color(1, 1, 1, 0.06f), Px(14), new Color(1, 1, 1, 0.07f), 1, Px(12), Px(16)));
            var lines = new VBoxContainer();
            lines.AddThemeConstantOverride("separation", 0);
            card.AddChild(lines);
            var top = new Label { Text = label.ToUpperInvariant() };
            top.AddThemeFontSizeOverride("font_size", Px(11));
            top.AddThemeColorOverride("font_color", dim);
            lines.AddChild(top);
            var value = new Label { Name = name };
            value.AddThemeFontSizeOverride("font_size", Px(20));
            value.AddThemeColorOverride("font_color", text);
            lines.AddChild(value);
            figures.AddChild(card);
            return value;
        }
        var figurePlayed = Figure("DetailsPlayed", T("Tiempo jugado", "Time played"));
        var figureLast = Figure("DetailsLastSession", T("Última partida", "Last session"));
        var figureSessions = Figure("DetailsSessions", T("Partidas", "Sessions"));
        var figureStatus = Figure("DetailsStatus", T("Estado", "Status"));
        void ShowFigures()
        {
            var stats = _database.Sessions.Get(profileId, shownGame.Id);
            figurePlayed.Text = stats.Launches == 0 ? "—" : FormatPlayTime(stats.Observed);
            figureLast.Text = stats.LastLaunched is { } last ? FormatDate(last) : T("Nunca", "Never");
            figureSessions.Text = stats.Launches.ToString(PlayCulture());
            figureStatus.Text = GameStatusLabel(_library.GetPersonalDetails(profileId, shownGame.Id).Status);
        }
        ShowFigures();

        // Play, the favourite, my details and «Más…».
        var actions = new HBoxContainer { Name = "DetailsActions" };
        actions.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(actions);
        var launchStatus = new Label { Name = "LaunchStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        launchStatus.AddThemeColorOverride("font_color", dim);
        var playStats = new Label { Name = "PlayStats", Visible = false };
        var play = AddPlayButton(active, game, launchStatus, playStats, actions);
        play.Icon = UniversalIcons.Get("play", Px(22));
        play.ExpandIcon = false;
        play.CustomMinimumSize = new Vector2(Px(200), Px(54));
        StyleLibraryPill(play, primary: true);
        play.AddThemeFontSizeOverride("font_size", Px(19));
        play.Pressed += ShowFigures;
        var personal = _library.GetPersonalDetails(profileId, game.Id);
        var favorite = LibraryPill("DetailsFavorite", "", "heart");
        favorite.CustomMinimumSize = new Vector2(Px(54), Px(54));
        void ShowFavorite(bool on)
        {
            favorite.TooltipText = on ? T("Quitar de favoritos", "Remove from favourites") : T("Añadir a favoritos", "Add to favourites");
            favorite.AccessibilityName = favorite.TooltipText;
            var heart = on ? new Color("#ff7a90") : text;
            foreach (string state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color" })
                favorite.AddThemeColorOverride(state, heart);
        }
        ShowFavorite(personal.Favorite);
        favorite.Pressed += () =>
        {
            var current = _library.GetPersonalDetails(profileId, shownGame.Id);
            _library.SavePersonalDetails(profileId, shownGame.Id, current with { Favorite = !current.Favorite });
            ShowFavorite(!current.Favorite);
        };
        actions.AddChild(favorite);
        var personalEdit = LibraryPill("PersonalDetails", T("Mis datos del juego", "My game details"), "star");
        personalEdit.CustomMinimumSize = new Vector2(0, Px(54));
        actions.AddChild(personalEdit);
        var more = LibraryPill("DetailsMore", T("Más…", "More…"), "options");
        more.CustomMinimumSize = new Vector2(0, Px(54));
        actions.AddChild(more);
        var how = new Label
        {
            Name = "DetailsHow", SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Text = game.Source == GameSource.Rom ? GameEmulatorSummary(game) : LibraryAvailability(game)
        };
        how.AddThemeFontSizeOverride("font_size", Px(13));
        how.AddThemeColorOverride("font_color", dim);
        actions.AddChild(how);
        column.AddChild(launchStatus);
        column.AddChild(playStats);

        // ---- Tabs ----
        var tabs = new HBoxContainer { Name = "DetailsTabs" };
        tabs.AddThemeConstantOverride("separation", Px(4));
        column.AddChild(tabs);
        var tabLine = new ColorRect { Color = new Color(1, 1, 1, 0.08f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(tabLine);
        var scroll = new ScrollContainer
        {
            Name = "DetailsScroll", SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true
        };
        column.AddChild(scroll);
        var pages = new VBoxContainer { Name = "DetailsPages", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(pages);
        var group = new ButtonGroup { AllowUnpress = false };
        var pageByKey = new Dictionary<string, VBoxContainer>();
        var tabByKey = new Dictionary<string, Button>();
        StyleBoxFlat Underline(Color line, int width) => new()
        {
            BgColor = Colors.Transparent, BorderColor = line, BorderWidthBottom = width,
            ContentMarginLeft = Px(14), ContentMarginRight = Px(14), ContentMarginTop = Px(8), ContentMarginBottom = Px(10)
        };
        VBoxContainer Page(string key, string title)
        {
            var page = new VBoxContainer { Name = "DetailsPage" + key, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = pageByKey.Count == 0 };
            page.AddThemeConstantOverride("separation", Px(12));
            pages.AddChild(page);
            var tab = new Button { Name = "DetailsTab" + key, Text = title, ToggleMode = true, ButtonGroup = group, ButtonPressed = pageByKey.Count == 0 };
            tab.AddThemeStyleboxOverride("normal", Underline(Colors.Transparent, 3));
            tab.AddThemeStyleboxOverride("hover", Underline(new Color(1, 1, 1, 0.25f), 3));
            tab.AddThemeStyleboxOverride("pressed", Underline(accent, 3));
            tab.AddThemeStyleboxOverride("hover_pressed", Underline(accent, 3));
            var focus = MusicFocus(Px(10));
            tab.AddThemeStyleboxOverride("focus", focus);
            tab.AddThemeFontSizeOverride("font_size", Px(16));
            foreach (string state in new[] { "font_color", "font_hover_color" })
                tab.AddThemeColorOverride(state, dim);
            foreach (string state in new[] { "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
                tab.AddThemeColorOverride(state, text);
            tab.Pressed += () => ShowTab(key);
            // As in the settings, reaching a tab shows its page at once.
            tab.FocusEntered += () => ShowTab(key);
            tabs.AddChild(tab);
            pageByKey[key] = page;
            tabByKey[key] = tab;
            return page;
        }
        // «Más…» is built after the tabs; ShowTab("More") opens it.
        PanelContainer morePanelBox = null!;
        List<Button> moreItems = null!;
        void ShowTab(string key)
        {
            if (key == "More")
            {
                ShowMore(true);
                return;
            }
            foreach (var (name, page) in pageByKey)
            {
                page.Visible = name == key;
                tabByKey[name].SetPressedNoSignal(name == key);
            }
            scroll.ScrollVertical = 0;
            // Down from the tabs reaches the first control of the page shown, or stays on the tabs.
            Callable.From(() =>
            {
                if (!pageByKey.TryGetValue(key, out var shown) || !IsInstanceValid(shown) || !shown.IsInsideTree())
                    return;
                var first = FindChildrenIn<Control>(shown).FirstOrDefault(control => control.IsVisibleInTree() && control.FocusMode == FocusModeEnum.All
                    && control is not BaseButton { Disabled: true });
                foreach (var tab in tabByKey.Values)
                    tab.FocusNeighborBottom = tab.GetPathTo(first ?? tab);
            }).CallDeferred();
        }
        _detailsSelectTab = ShowTab;

        Label Note(VBoxContainer parent, string name, string value = "", bool faint = true)
        {
            var label = new Label { Name = name, Text = value, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            label.AddThemeFontSizeOverride("font_size", Px(15));
            label.AddThemeColorOverride("font_color", faint ? dim : text);
            parent.AddChild(label);
            return label;
        }
        Label Section(VBoxContainer parent, string value)
        {
            var label = new Label { Text = value.ToUpperInvariant() };
            label.AddThemeFontSizeOverride("font_size", Px(12));
            label.AddThemeColorOverride("font_color", dim);
            parent.AddChild(label);
            return label;
        }
        Button PageButton(VBoxContainer parent, string name, string icon, string value, bool primary = false)
        {
            var row = new HBoxContainer();
            parent.AddChild(row);
            var button = LibraryPill(name, value, icon, primary);
            row.AddChild(button);
            return button;
        }
        PanelContainer Card(VBoxContainer parent, string? name = null)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            if (name is not null)
                card.Name = name;
            card.AddThemeStyleboxOverride("panel", MusicBox(new Color(1, 1, 1, 0.045f), Px(16), new Color(1, 1, 1, 0.07f), 1, Px(16), Px(18)));
            parent.AddChild(card);
            return card;
        }

        // General: the description, the details, my rating and the last sessions.
        var general = Page("General", T("General", "General"));
        var generalColumns = new HBoxContainer();
        generalColumns.AddThemeConstantOverride("separation", Px(18));
        general.AddChild(generalColumns);
        var aboutColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.5f };
        aboutColumn.AddThemeConstantOverride("separation", Px(12));
        generalColumns.AddChild(aboutColumn);
        Note(aboutColumn, "DetailsDescription", gameDetails.Description.Length > 0 ? gameDetails.Description
            : T("Sin descripción todavía. Búscala en la pestaña Metadatos.", "No description yet. Look for it on the Metadata tab."), faint: gameDetails.Description.Length == 0);
        var facts = new GridContainer { Name = "DetailsFacts", Columns = 2 };
        facts.AddThemeConstantOverride("h_separation", Px(24));
        facts.AddThemeConstantOverride("v_separation", Px(6));
        aboutColumn.AddChild(facts);
        foreach (var (label, value) in new[]
        {
            (T("Desarrollador", "Developer"), gameDetails.Developer), (T("Editor", "Publisher"), gameDetails.Publisher),
            (T("Lanzamiento", "Release"), gameDetails.ReleaseDate.Length > 0 ? gameDetails.ReleaseDate : year), (T("Género", "Genre"), gameDetails.Genre),
            (T("Jugadores", "Players"), gameDetails.Players), (T("Región", "Region"), gameDetails.Region),
            (T("Franquicia", "Franchise"), gameDetails.Franchise), (T("Valoraciones", "Ratings"), gameDetails.ExternalRatings)
        }.Where(pair => pair.Item2.Length > 0))
        {
            var name = new Label { Text = label };
            name.AddThemeColorOverride("font_color", dim);
            name.AddThemeFontSizeOverride("font_size", Px(14));
            facts.AddChild(name);
            var value2 = new Label { Text = value, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            value2.AddThemeFontSizeOverride("font_size", Px(14));
            value2.AddThemeColorOverride("font_color", text);
            facts.AddChild(value2);
        }
        var sideColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sideColumn.AddThemeConstantOverride("separation", Px(12));
        generalColumns.AddChild(sideColumn);
        var mine = Card(sideColumn, "DetailsMine");
        var mineLines = new VBoxContainer();
        mineLines.AddThemeConstantOverride("separation", Px(4));
        mine.AddChild(mineLines);
        Section(mineLines, T("Mi valoración", "My rating"));
        var personalSummary = Note(mineLines, "PersonalSummary", "", faint: false);
        string Stars(PersonalGameDetails details) => details.Rating is int rating
            ? new string('★', Math.Clamp(rating, 0, 5)) + new string('☆', 5 - Math.Clamp(rating, 0, 5)) + "   " + PersonalGameSummary(details)
            : PersonalGameSummary(details);
        personalSummary.Text = Stars(personal);
        personalEdit.Pressed += () => ShowPersonalGameDetails(active, shownGame, personalEdit, details =>
        {
            personalSummary.Text = Stars(details);
            ShowFavorite(details.Favorite);
            ShowFigures();
        });
        var sessions = Card(sideColumn, "DetailsRecentSessions");
        var sessionLines = new VBoxContainer();
        sessionLines.AddThemeConstantOverride("separation", Px(4));
        sessions.AddChild(sessionLines);
        Section(sessionLines, T("Últimas partidas", "Last sessions"));
        var recent = _database.Sessions.History(profileId, game.Id, 4);
        if (recent.Count == 0)
            Note(sessionLines, "DetailsNoSessions", T("Todavía no hay partidas.", "No sessions yet."));
        foreach (var session in recent)
            Note(sessionLines, "DetailsSession", FormatDate(session.LaunchedAt) + "  ·  "
                + (session.Duration is { } length ? FormatPlayTime(length) : T("sin duración medida", "no measured duration")), faint: false);

        // Metadata
        var metadataPage = Page("Metadata", T("Metadatos", "Metadata"));
        var saved = Note(metadataPage, "MetadataSummary", Summary(gameDetails), faint: false);
        var title = AddTextField(T("Título de búsqueda", "Search title"), game.Title, 160, metadataPage);
        var status = Note(metadataPage, "MetadataStatus");
        var matches = new OptionButton { Name = "MetadataMatches", Visible = false };
        metadataPage.AddChild(matches);
        var description = Note(metadataPage, "MetadataCandidate");
        var metadataRow = new HBoxContainer();
        metadataRow.AddThemeConstantOverride("separation", Px(10));
        metadataPage.AddChild(metadataRow);
        var apply = LibraryPill("MetadataApply", T("Confirmar coincidencia", "Confirm match"), "check", primary: true);
        apply.Visible = false;
        var dismiss = LibraryPill("MetadataDismiss", T("Descartar sugerencias", "Dismiss suggestions"), "trash");
        dismiss.Visible = false;
        var lookup = LibraryPill("MetadataLookup", T("Buscar coincidencias", "Find matches"), "search");
        var edit = LibraryPill("MetadataEdit", T("Editar campos", "Edit fields"), "edit");
        foreach (var button in new[] { apply, dismiss, lookup, edit })
            metadataRow.AddChild(button);

        // Resources (R7): the saved pictures and the resources screen.
        var resourcesPage = Page("Resources", T("Recursos", "Resources"));
        int resourceCount = _database.Resources.List(game.Id).Count(resource => resource.Present);
        Note(resourcesPage, "ResourcesSummary", T($"{resourceCount} recursos guardados: carátulas, logotipos, fondos, discos, manuales y modelo 3D.",
            $"{resourceCount} saved resources: covers, logos, backgrounds, discs, manuals and the 3D model."));
        var artRow = new HBoxContainer { Name = "DetailsArt" };
        artRow.AddThemeConstantOverride("separation", Px(12));
        resourcesPage.AddChild(artRow);
        foreach (var (kind, label, width, height) in new[]
        {
            (ResourceKind.FrontCover, T("Portada", "Front cover"), 120, 170), (ResourceKind.BackCover, T("Contraportada", "Back cover"), 120, 170),
            (ResourceKind.Disc, T("Disco", "Disc"), 170, 170), (ResourceKind.Background, T("Fondo", "Background"), 300, 170), (ResourceKind.Logo, T("Logotipo", "Logo"), 220, 170)
        })
        {
            var tile = new VBoxContainer();
            tile.AddThemeConstantOverride("separation", Px(6));
            artRow.AddChild(tile);
            var frame = new PanelContainer { CustomMinimumSize = new Vector2(Px(width), Px(height)), ClipContents = true };
            frame.AddThemeStyleboxOverride("panel", MusicBox(new Color(1, 1, 1, 0.05f), Px(12), new Color(1, 1, 1, 0.08f), 1));
            tile.AddChild(frame);
            var picture = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = UniversalIcons.Get("image", Px(28)), Modulate = new Color(1, 1, 1, 0.35f)
            };
            frame.AddChild(picture);
            var caption2 = new Label { Text = label };
            caption2.AddThemeFontSizeOverride("font_size", Px(13));
            caption2.AddThemeColorOverride("font_color", dim);
            tile.AddChild(caption2);
            RequestGameArt(active, game.Id, [kind], 360, (texture, _) =>
            {
                if (IsInstanceValid(picture) && texture is not null)
                {
                    picture.Texture = texture;
                    picture.Modulate = Colors.White;
                }
            });
        }
        var resources = PageButton(resourcesPage, "GameResources", "image", T("Recursos del juego", "Game resources"));
        resources.Pressed += () => ShowResources(active, shownGame, reopen);

        // Emulation
        var emulationPage = Page("Emulation", T("Emulación", "Emulation"));
        if (game.Source == GameSource.Rom)
        {
            var emulatorSummary = Note(emulationPage, "GameEmulatorSummary", GameEmulatorSummary(game), faint: false);
            var emulatorButton = PageButton(emulationPage, "GameEmulator", "chip", T("Emulador del juego", "Game emulator"));
            emulatorButton.Pressed += () => ShowGameEmulator(shownGame, emulatorButton, emulatorSummary);
        }
        else
            Note(emulationPage, "GameEmulatorSummary", T("Este juego no se abre con un emulador.", "This game does not open with an emulator."));

        // Videos
        var videosPage = Page("Videos", T("Vídeos", "Videos"));
        int videoCount = _database.Videos.List(game.Id).Count;
        Note(videosPage, "VideosSummary", T($"{videoCount} vídeos guardados.", $"{videoCount} saved videos."));
        var videos = PageButton(videosPage, "GameVideos", "video", T("Vídeos…", "Videos…"));
        videos.Pressed += () => ShowGameVideos(active, shownGame, reopen);

        // Soundtracks: each album, which opens in the music library.
        var soundtrackPage = Page("Soundtracks", T("Bandas sonoras", "Soundtracks"));
        var albums = _database.Music.GameAlbums(game.Id);
        Note(soundtrackPage, "SoundtracksSummary", T($"{albums.Count} bandas sonoras vinculadas.", $"{albums.Count} linked soundtracks."));
        foreach (var album in albums)
        {
            var card = Card(soundtrackPage, "DetailsSoundtrack");
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", Px(16));
            card.AddChild(line);
            line.AddChild(new TextureRect
            {
                Texture = LoadAlbumArt(album.Cover) ?? UniversalIcons.Get("disc", Px(40)), CustomMinimumSize = new Vector2(Px(72), Px(72)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.08f)
            });
            var albumText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            albumText.AddThemeConstantOverride("separation", 0);
            line.AddChild(albumText);
            var albumTitle = new Label { Text = album.Title, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            albumTitle.AddThemeFontSizeOverride("font_size", Px(17));
            albumTitle.AddThemeColorOverride("font_color", text);
            albumText.AddChild(albumTitle);
            var albumFacts = new Label { Text = string.Join(" · ", new[] { album.Artist, album.Year, T($"{album.TrackCount} canciones", $"{album.TrackCount} songs") }.Where(part => part.Length > 0)) };
            albumFacts.AddThemeFontSizeOverride("font_size", Px(13));
            albumFacts.AddThemeColorOverride("font_color", dim);
            albumText.AddChild(albumFacts);
            var open = LibraryPill("DetailsOpenSoundtrack", T("Abrir en la biblioteca de música", "Open in the music library"), "music");
            open.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            long albumId = album.Id;
            open.Pressed += () => ShowMusic(active, reopen, MusicTab.Soundtracks, albumId);
            line.AddChild(open);
        }
        var soundtracks = PageButton(soundtrackPage, "GameSoundtracks", "music", T("Buscar otra banda sonora…", "Find another soundtrack…"));
        soundtracks.Pressed += () => ShowGameSoundtracks(active, shownGame, reopen);

        // ---- «Más…»: the game's less frequent actions, over the page ----
        morePanelBox = new PanelContainer { Name = "DetailsPageMore", Visible = false, TopLevel = true, ZIndex = 5 };
        morePanelBox.AddThemeStyleboxOverride("panel", MusicBox(new Color(0.08f, 0.1f, 0.14f, 0.99f), Px(16), new Color(1, 1, 1, 0.12f), 1, Px(8)));
        browser.AddChild(morePanelBox);
        var moreList = new VBoxContainer { CustomMinimumSize = new Vector2(Px(320), 0) };
        moreList.AddThemeConstantOverride("separation", Px(2));
        morePanelBox.AddChild(moreList);
        moreItems = new List<Button>();
        Button MoreItem(string name, string icon, string label, Action run, bool danger = false)
        {
            var button = new Button { Name = name, Text = label, Icon = UniversalIcons.Get(icon, Px(18)), ExpandIcon = false, Alignment = HorizontalAlignment.Left };
            button.AddThemeStyleboxOverride("normal", MusicBox(Colors.Transparent, Px(10), null, 0, Px(9), Px(12)));
            button.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.08f), Px(10), null, 0, Px(9), Px(12)));
            button.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.12f), Px(10), null, 0, Px(9), Px(12)));
            button.AddThemeStyleboxOverride("focus", MusicBox(new Color(1, 1, 1, 0.1f), Px(10), new Color(1, 1, 1, 0.9f), 2, Px(9), Px(12)));
            var color = danger ? new Color("#ff8a8a") : text;
            foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color" })
                button.AddThemeColorOverride(state, color);
            button.AddThemeFontSizeOverride("font_size", Px(15));
            button.Pressed += () =>
            {
                ShowMore(false);
                run();
            };
            moreList.AddChild(button);
            moreItems.Add(button);
            return button;
        }
        MoreItem("EditTitle", "edit", T("Editar título", "Edit title"), () => ShowTitleEditor(shownGame, reopen));
        Button history = null!;
        history = MoreItem("SessionHistory", "clock", T("Historial de partidas", "Session history"), () => ShowSessionHistory(active, shownGame, history));
        Button collection = null!;
        collection = MoreItem("DetailsCollection", "collection", T("Añadir a una colección…", "Add to a collection…"), () =>
        {
            var all = _database.UserCollections.List(profileId).ToArray();
            if (all.Length > 0)
                ShowAddToCollection(profileId, collection, shownGame, all, reopen);
            else
                ShowCollectionEditor(profileId, collection, null, id =>
                {
                    _database.UserCollections.Add(profileId, id, shownGame.Id);
                    reopen();
                });
        });
        MoreItem("DetailsImages", "image", T("Imágenes y modelo 3D…", "Images and 3D model…"), () => ShowResources(active, shownGame, reopen));
        string? folder = game.InstallPath is { Length: > 0 } install ? install
            : game.Source is GameSource.Windows or GameSource.Rom && game.Location.Length > 0 ? Path.GetDirectoryName(game.Location) : null;
        if (folder is not null && Directory.Exists(folder))
            MoreItem("DetailsOpenFolder", "folder", T("Abrir la carpeta del juego", "Open the game's folder"), () => OS.ShellOpen(folder));
        bool hidden = _library.IsHidden(profileId, game.Id);
        MoreItem("DetailsHide", "eye", hidden ? T("Volver a mostrar en este perfil", "Show again in this profile") : T("Ocultar en este perfil", "Hide in this profile"), () =>
        {
            _library.SetHidden(profileId, shownGame.Id, !hidden);
            reopen();
        });
        Button remove = null!;
        remove = MoreItem("DetailsRemove", "trash", T("Quitar de la biblioteca…", "Remove from the library…"), () => ConfirmRemoveGame(shownGame, more, returnTo), danger: true);
        void ShowMore(bool show)
        {
            if (!IsInstanceValid(morePanelBox))
                return;
            morePanelBox.Visible = show;
            if (!show)
                return;
            morePanelBox.ResetSize();
            var at = more.GetGlobalRect();
            float top = at.Position.Y + at.Size.Y + Px(8);
            var viewport = GetViewport().GetVisibleRect().Size;
            if (top + morePanelBox.Size.Y > viewport.Y - Px(50))
                top = at.Position.Y - morePanelBox.Size.Y - Px(8);
            morePanelBox.GlobalPosition = new Vector2(Math.Min(at.Position.X, viewport.X - morePanelBox.Size.X - Px(24)), top);
            moreItems[0].GrabFocus();
        }
        more.Pressed += () => ShowMore(!morePanelBox.Visible);
        // Leaving the list closes it; Back closes it before leaving the page.
        foreach (var item in moreItems)
            item.FocusExited += () => Callable.From(() =>
            {
                if (IsInstanceValid(morePanelBox) && morePanelBox.Visible && !moreItems.Any(button => button.HasFocus()) && _windowLayer.Count == 0)
                    morePanelBox.Visible = false;
            }).CallDeferred();
        _back = () =>
        {
            if (IsInstanceValid(morePanelBox) && morePanelBox.Visible)
            {
                morePanelBox.Visible = false;
                more.GrabFocus();
                return;
            }
            returnTo();
        };
        _viewOptions = _ => ShowMore(!morePanelBox.Visible);
        for (int index = 0; index < moreItems.Count; index++)
        {
            moreItems[index].FocusNeighborTop = moreItems[index].GetPathTo(moreItems[Math.Max(0, index - 1)]);
            moreItems[index].FocusNeighborBottom = moreItems[index].GetPathTo(moreItems[Math.Min(moreItems.Count - 1, index + 1)]);
            moreItems[index].FocusNeighborLeft = moreItems[index].FocusNeighborRight = new NodePath(".");
        }

        // ---- Metadata lookup ----
        MetadataReview? current = null;
        lookup.Pressed += () =>
        {
            try
            {
                _database.Metadata.Request(shownGame.Id, title.Text, active.Settings.Language);
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata search unavailable ({error.GetType().Name}).");
                status.Text = _database.Metadata.Mode == MetadataMode.Disabled
                    ? T("La búsqueda está desactivada en Fuentes de metadatos.", "Lookup is disabled in Metadata sources.")
                    : T("No se pudo iniciar la búsqueda. Revisa el título.", "Could not start the search. Check the title.");
            }
        };
        edit.Pressed += () => ShowMetadataEditor(shownGame, edit, () => saved.Text = Summary(_database.Metadata.GetDetails(shownGame.Id)));
        matches.ItemSelected += _ => ShowCandidate();
        apply.Pressed += () =>
        {
            if (current is not { State: MetadataState.Ready } || matches.Selected < 0)
                return;
            try
            {
                var candidate = current.Candidates[matches.Selected];
                if (_database.Metadata.Accept(shownGame.Id, current.Revision, candidate.SourceId))
                    saved.Text = Summary(_database.Metadata.GetDetails(shownGame.Id));
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata approval unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar la coincidencia.", "Could not save the match.");
            }
        };
        dismiss.Pressed += () =>
        {
            if (current is not { State: MetadataState.Ready })
                return;
            try
            {
                _database.Metadata.Dismiss(shownGame.Id, current.Revision);
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata dismissal unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudieron descartar las sugerencias.", "Could not dismiss the suggestions.");
            }
        };

        var timer = new Godot.Timer { WaitTime = 1.5, Autostart = true };
        status.AddChild(timer);
        timer.Timeout += Refresh;
        timer.Timeout += ShowFigures;
        Render(_database.Metadata.Review(game.Id));

        // ---- Focus: the back button, the actions, the tabs and the page ----
        Callable.From(() =>
        {
            if (!IsInstanceValid(play) || !play.IsInsideTree())
                return;
            var row = actions.GetChildren().OfType<Button>().ToList();
            for (int index = 0; index < row.Count; index++)
            {
                row[index].FocusNeighborLeft = row[index].GetPathTo(index == 0 ? inspect : row[index - 1]);
                row[index].FocusNeighborRight = row[index].GetPathTo(row[Math.Min(row.Count - 1, index + 1)]);
                row[index].FocusNeighborTop = row[index].GetPathTo(back);
                row[index].FocusNeighborBottom = row[index].GetPathTo(tabByKey["General"]);
            }
            back.FocusNeighborBottom = back.GetPathTo(play);
            back.FocusNeighborLeft = back.FocusNeighborRight = back.GetPathTo(back);
            back.FocusNeighborTop = back.GetPathTo(back);
            inspect.FocusNeighborRight = inspect.GetPathTo(play);
            inspect.FocusNeighborTop = inspect.GetPathTo(back);
            inspect.FocusNeighborLeft = inspect.FocusNeighborBottom = inspect.GetPathTo(inspect);
            foreach (var tab in tabByKey.Values)
                tab.FocusNeighborTop = tab.GetPathTo(play);
            var tabList = tabByKey.Values.ToList();
            tabList[0].FocusNeighborLeft = tabList[0].GetPathTo(inspect);
        }).CallDeferred();
        ShowTab("General");
        play.GrabFocus();

        void Refresh()
        {
            try
            {
                MetadataReview? newest = _database.Metadata.Review(shownGame.Id);
                if (newest?.Revision != current?.Revision || newest?.State != current?.State)
                    Render(newest);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata review unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudieron leer los metadatos.", "Could not read metadata.");
            }
        }

        void Render(MetadataReview? review)
        {
            current = review;
            bool show = review is { State: MetadataState.Ready };
            bool changingFocus = matches.HasFocus() || apply.HasFocus() || dismiss.HasFocus();
            matches.Visible = apply.Visible = dismiss.Visible = description.Visible = show;
            matches.Clear();
            if (show)
            {
                foreach (var candidate in review!.Candidates)
                    matches.AddItem(candidate.Details.ReleaseYear.Length == 0
                        ? candidate.Label : $"{candidate.Label} · {candidate.Details.ReleaseYear}");
                matches.Select(0);
                ShowCandidate();
            }
            else if (changingFocus)
                lookup.GrabFocus();

            status.Text = review?.State switch
            {
                MetadataState.Waiting => T("Búsqueda en cola. Las fuentes en línea requieren conexión.",
                    "Lookup queued. Online sources need a connection."),
                MetadataState.Ready => T("Revisa la coincidencia antes de aplicarla.", "Review the match before applying it."),
                MetadataState.Empty => T("Sin coincidencias de videojuegos para este título.", "No video game matches for this title."),
                MetadataState.Unavailable => T("El proveedor no aceptó la búsqueda.", "The provider did not accept the lookup."),
                MetadataState.Approved => T("Coincidencia confirmada.", "Match approved."),
                MetadataState.Dismissed => T("Sugerencias descartadas.", "Suggestions dismissed."),
                _ => ""
            };
        }

        void ShowCandidate()
        {
            if (current is { State: MetadataState.Ready } && matches.Selected >= 0)
                description.Text = Summary(current.Candidates[matches.Selected].Details);
        }
    }
}
