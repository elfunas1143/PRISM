using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Pdf.Windows;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>Shows a tab of the game details; the regression uses it to reach a control on a hidden tab («More» opens «Más»).</summary>
    private Action<string>? _detailsSelectTab;

    /// <summary>
    /// The game details (look «Portada» of the canvas approved 2026-12-24): the 3D box on the violet panel at the left,
    /// turning slowly (the same model as the inspection, R4), with «Inspeccionar en 3D» and what opens the game; at the
    /// right the title, its figures, Play, the favourite, «Mis datos» and «Más», and five tabs: General, Data, Resources,
    /// Emulator, and Videos, music and manual. The resources are managed on their own tab since then (before, a page).
    /// </summary>
    private void ShowMetadata(LauncherProfile active, GameEntry game, Action returnTo, string tab = "General", ResourceKind? select = null)
    {
        active = FreshProfile(active);
        game = _library.ListAll(active.Id).FirstOrDefault(item => item.Id == game.Id) ?? game;
        var (ui, board) = BeginPrism("GameDetailsScreen", returnTo, active: active, hintBottom: 48);
        long profileId = active.Id;
        var details = _database.Metadata.GetDetails(game.Id);
        Action Reopen(string at) => () => ShowMetadata(active, game, returnTo, at);

        // ---- The violet panel: the 3D box, the inspection and what opens the game ----
        ui.At(board, new PrismFacets(ui, 524, 891).Face(ui.PanelMid, 0, 0, 524, 0, 524, 740, 262, 891, 0, 740).Face(ui.PanelTop, 0, 0, 524, 0, 262, 151)
            .Edge(ui.Edge, 3, 0, 740, 262, 891, 524, 740), 0, 0, 524, 891);
        var stage = new MarginContainer { Name = "DetailsStage", MouseFilter = MouseFilterEnum.Ignore };
        ui.At(board, stage, 0, 20, 524, 606);
        BuildDetailsModel(stage, active, game, details, 2.45f, 1.85f);
        var inspectPlace = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        ui.At(board, inspectPlace, 0, 633, 524, 58);
        var inspect = ui.Button("InspectGame", T("Inspeccionar en 3D", "Inspect in 3D"), "inspect", height: 56);
        inspect.Pressed += () => ShowInspection(active, game, inspect);
        inspectPlace.AddChild(inspect);
        _inspect = () => ShowInspection(active, game, inspect);
        var opensWith = ui.Label("", 18, 400, ui.Soft, 26, cut: true, align: HorizontalAlignment.Center, name: "GameEmulatorSummary");
        ui.At(board, opensWith, 60, 716, 404, 28);
        void ShowOpensWith() => opensWith.Text = game.Source != GameSource.Rom ? LibraryAvailability(game)
            : _database.Emulators.Resolve(game) is { } launch ? T($"Se abre con {launch.Emulator.Name}", $"Opens with {launch.Emulator.Name}")
            : T("Sin emulador para esta plataforma", "No emulator for this platform");
        ShowOpensWith();
        var back = ui.Back_("DetailsBack", T("Volver", "Back"));
        back.Pressed += returnTo;
        ui.Pin(board, back, 72, null, null, 32);

        // ---- The title, its figures and its actions ----
        var main = ui.Column(22, "DetailsMain");
        board.AddChild(main);
        main.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        (main.OffsetLeft, main.OffsetTop, main.OffsetRight, main.OffsetBottom) = (ui.Px(572), ui.Px(44), -ui.Px(72), -ui.Px(116));
        var names = ui.Column();
        main.AddChild(names);
        names.AddChild(ui.Label(game.Title, 50, 700, line: 64, cut: true, name: "DetailsTitle"));
        names.GetChild<Label>(0).TooltipText = game.Title;
        string platform = game.Platform.Length > 0 ? game.Platform : SourceName(game.Source);
        string Year(GameDetails of) => of.ReleaseYear.Length > 0 ? of.ReleaseYear : of.ReleaseDate.Length >= 4 ? of.ReleaseDate[..4] : "";
        var caption = ui.Label("", 21, 400, ui.Soft, 30, cut: true, name: "DetailsCaption");
        names.AddChild(caption);
        void ShowCaption() => caption.Text = string.Join(" · ", new[] { platform, details.Genre.Split(',')[0].Trim(), details.Developer, Year(details), game.Edition }.Where(part => part.Length > 0));
        ShowCaption();

        var (figures, showFigures) = GameFigures(ui, profileId, game.Id, "Details");
        main.AddChild(figures);

        var actions = ui.Row(12, "DetailsActions");
        main.AddChild(actions);
        var launchStatus = ui.Label("", 18, 500, ui.Soft, 25, wrap: true, name: "LaunchStatus");
        launchStatus.MaxLinesVisible = 2;
        var playStats = new Label { Name = "PlayStats", Visible = false };
        var play = AddPlayButton(active, game, launchStatus, playStats, actions);
        play.Icon = UniversalIcons.Get("play", ui.Pi(24));
        play.CustomMinimumSize = new Vector2(ui.Px(158), ui.Ph(60));
        play.AddThemeConstantOverride("h_separation", ui.Pi(12));
        play.MouseDefaultCursorShape = CursorShape.PointingHand;
        ui.Dress(play, PrismButton.Main);
        play.Pressed += () => showFigures();
        var personal = _library.GetPersonalDetails(profileId, game.Id);
        var favorite = new PrismCard("DetailsFavorite", ui.Ph(60)) { CustomMinimumSize = new Vector2(ui.Px(60), ui.Ph(60)), ToggleMode = true };
        favorite.Pad(ui, 0, 0, 0, 0);
        var heart = ui.Icon("heart-line", 26);
        heart.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        favorite.Content.AddChild(heart);
        void ShowFavorite(bool on)
        {
            favorite.SetPressedNoSignal(on);
            favorite.AccessibilityName = favorite.TooltipText = on ? T("Quitar de favoritos", "Remove from favourites") : T("Añadir a favoritos", "Add to favourites");
            ui.Paint(favorite, on ? ui.Badge : ui.Card, on ? ui.Main : ui.Edge, ui.Text, 14, 2, 0, 0);
        }
        ShowFavorite(personal.Favorite);
        actions.AddChild(favorite);
        var mine = ui.Button("PersonalDetails", T("Mis datos", "My details"), "star");
        actions.AddChild(mine);
        var more = ui.Button("DetailsMore", T("Más", "More"), "options");
        actions.AddChild(more);
        actions.AddChild(launchStatus);
        main.AddChild(playStats);

        // ---- Tabs ----
        var tabBox = ui.Column(14);
        main.AddChild(tabBox);
        var tabRow = ui.Row(8, "DetailsTabs");
        tabBox.AddChild(tabRow);
        tabBox.AddChild(new ColorRect { Color = ui.EdgeLow, CustomMinimumSize = ui.V(0, 2), MouseFilter = MouseFilterEnum.Ignore });
        var scroll = ui.Scroll("DetailsScroll");
        main.AddChild(ScrollRoom(ui, scroll));
        var pages = ui.Column(0, "DetailsPages");
        var pagesInset = ui.Inset(pages, 6, 4, 14, 6);
        SetWide(pagesInset);
        scroll.AddChild(pagesInset);
        var keys = new List<string>();
        var pageByKey = new Dictionary<string, VBoxContainer>();
        var tabByKey = new Dictionary<string, Button>();
        var rowsByKey = new Dictionary<string, Func<IEnumerable<IEnumerable<Control?>>>>();
        string shown = "";
        Action requestLookup = () => { }, showDecide = () => { };
        VBoxContainer Page(string key, string title)
        {
            var page = ui.Column(18, "DetailsPage" + key);
            page.Visible = false;
            pages.AddChild(page);
            var button = ui.Button("DetailsTab" + key, title, null, PrismButton.Plain, 52, 19, padLeft: 18);
            button.ToggleMode = true;
            button.Pressed += () => ShowTab(key);
            // As in the settings, reaching a tab shows its page at once.
            button.FocusEntered += () => ShowTab(key);
            tabRow.AddChild(button);
            keys.Add(key);
            (pageByKey[key], tabByKey[key]) = (page, button);
            return page;
        }
        void ShowTab(string key)
        {
            if (key == "More")
            {
                OpenMore();
                return;
            }
            key = key is "Videos" or "Soundtracks" ? "Extras" : key;
            if (!pageByKey.ContainsKey(key))
                return;
            bool changed = shown != key;
            shown = key;
            foreach (string each in keys)
            {
                pageByKey[each].Visible = each == key;
                tabByKey[each].SetPressedNoSignal(each == key);
                ui.Style(tabByKey[each], 19, each == key ? 700 : 500);
                ui.Paint(tabByKey[each], each == key ? ui.Main : Colors.Transparent, null, each == key ? ui.Ink : ui.Text, 12, 0, 18, 18);
            }
            if (changed)
                scroll.ScrollVertical = 0;
            showDecide();
            Link();
        }
        void Link()
        {
            if (!IsInstanceValid(play) || !play.IsInsideTree() || shown.Length == 0)
                return;
            var page = rowsByKey.TryGetValue(shown, out var rows) ? rows().ToArray() : [];
            Control?[] top = [play, favorite, mine, more], tabs = [.. keys.Select(each => tabByKey[each])];
            SetFocusRows(null, [top, tabs, .. page, [back]]);
            play.FocusNeighborLeft = play.GetPathTo(inspect);
            tabByKey[keys[0]].FocusNeighborLeft = tabByKey[keys[0]].GetPathTo(inspect);
            // From the tabs down to the page, and back to the tab on show.
            var first = page.SelectMany(row => row).OfType<Control>().FirstOrDefault(control => control.Visible) ?? back;
            foreach (var each in tabByKey.Values)
                each.FocusNeighborBottom = each.GetPathTo(first);
            if (page.FirstOrDefault(row => row.OfType<Control>().Any(control => control.Visible)) is { } firstRow)
                foreach (var control in firstRow.OfType<Control>())
                    control.FocusNeighborTop = control.GetPathTo(tabByKey[shown]);
            else
                back.FocusNeighborTop = back.GetPathTo(tabByKey[shown]);
            foreach (var action in top)
                action!.FocusNeighborBottom = action.GetPathTo(tabByKey[shown]);
            inspect.FocusNeighborRight = inspect.GetPathTo(play);
            inspect.FocusNeighborLeft = inspect.FocusNeighborTop = inspect.GetPathTo(inspect);
            inspect.FocusNeighborBottom = inspect.GetPathTo(back);
            back.FocusNeighborRight = back.GetPathTo(inspect);
        }
        _detailsSelectTab = ShowTab;
        PanelContainer Card(string? name, float padX = 22, float padY = 18)
        {
            var card = ui.Panel(ui.Card, 16, 2, ui.EdgeLow, padX, padY);
            if (name is not null)
                card.Name = name;
            SetWide(card);
            return card;
        }

        // ---- General: the description, the facts, my rating and the last sessions ----
        var general = ui.Row(36);
        Page("General", T("General", "General")).AddChild(general);
        var about = ui.Column(20);
        SetWide(about);
        general.AddChild(about);
        var findData = ui.Button("DetailsFindData", T("Buscar sus datos", "Find its details"), "search", PrismButton.Main, 56);
        findData.Pressed += () =>
        {
            ShowTab("Metadata");
            requestLookup();
        };
        void FillAbout()
        {
            about.RemoveChild(findData);
            Empty(about);
            bool bare = details.Values().All(value => value.Length == 0);
            var text = ui.Label(bare ? T("Este juego aún no tiene descripción ni datos.", "This game has no description or details yet.")
                : details.Description.Length > 0 ? details.Description : T("Sin descripción todavía.", "No description yet."), 21, 400, details.Description.Length > 0 ? ui.Text : ui.Soft, 33, wrap: true, name: "DetailsDescription");
            about.AddChild(text);
            var facts = ui.Column(10, "DetailsFacts");
            about.AddChild(facts);
            foreach (var (label, value) in new[]
            {
                (T("Desarrollo", "Developer"), details.Developer), (T("Distribución", "Publisher"), details.Publisher),
                (T("Año", "Year"), details.ReleaseDate.Length > 0 ? details.ReleaseDate : details.ReleaseYear), (T("Género", "Genre"), details.Genre),
                (T("Jugadores", "Players"), details.Players), (T("Franquicia", "Franchise"), details.Franchise), (T("Región", "Region"), details.Region),
                (T("Valoraciones", "Ratings"), details.ExternalRatings)
            }.Where(pair => pair.Item2.Length > 0))
                facts.AddChild(Fact(ui, label, value, 130));
            facts.Visible = facts.GetChildCount() > 0;
            about.AddChild(findData);
            findData.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            findData.Visible = bare;
        }
        about.AddChild(findData);
        FillAbout();
        var side = ui.Column(18);
        side.CustomMinimumSize = ui.V(408, 0);
        general.AddChild(side);
        var ratingCard = Card("DetailsMine");
        side.AddChild(ratingCard);
        var ratingLines = ui.Column(10);
        ratingCard.AddChild(ratingLines);
        ratingLines.AddChild(ui.Caption(T("Mi valoración", "My rating")));
        var stars = ui.Row(6, "DetailsStars");
        ratingLines.AddChild(stars);
        var ratingText = ui.Label("", 18, 400, ui.Soft, 26, name: "PersonalSummary");
        ratingLines.AddChild(ratingText);
        void ShowMine(PersonalGameDetails of)
        {
            Empty(stars);
            for (int star = 1; star <= 5; star++)
                stars.AddChild(ui.Icon(star <= (of.Rating ?? 0) ? "star-filled" : "star", 28, star <= (of.Rating ?? 0) ? ui.Main : ui.EdgeStrong));
            ratingText.Text = string.Join(" · ", new[] { of.Rating is { } rating ? T($"{rating} de 5", $"{rating} of 5") : T("Sin valorar", "Unrated"),
                GameStatusLabel(of.Status), of.Favorite ? T("Favorito", "Favourite") : "" }.Where(part => part.Length > 0));
            ShowFavorite(of.Favorite);
            showFigures();
        }
        ShowMine(personal);
        favorite.Pressed += () =>
        {
            var current = _library.GetPersonalDetails(profileId, game.Id);
            _library.SavePersonalDetails(profileId, game.Id, current with { Favorite = !current.Favorite });
            ShowMine(current with { Favorite = !current.Favorite });
        };
        mine.Pressed += () => ShowPersonalGameDetails(active, game, mine, ShowMine);
        var sessionCard = Card("DetailsRecentSessions");
        side.AddChild(sessionCard);
        var sessionLines = ui.Column(8);
        sessionCard.AddChild(sessionLines);
        sessionLines.AddChild(ui.Caption(T("Últimas partidas", "Last sessions")));
        var recent = _database.Sessions.History(profileId, game.Id, 3);
        if (recent.Count == 0)
            sessionLines.AddChild(ui.Label(T("Todavía no hay partidas.", "No sessions yet."), 18, 400, ui.Soft, 26, name: "DetailsNoSessions"));
        foreach (var session in recent)
        {
            var line = ui.Row(12, "DetailsSession");
            line.AddChild(ui.Label(FormatDay(session.LaunchedAt), 18, 500, line: 26, cut: true));
            line.AddChild(ui.Label(session.Duration is { } length ? FormatPlayTime(length) : T("sin medir", "not measured"), 18, 400, ui.Soft, 26));
            sessionLines.AddChild(line);
        }
        var history = WideButton(ui, "SessionHistory", T("Ver todas", "See all"), "clock", height: 48);
        history.Visible = recent.Count > 0;
        history.Pressed += () => ShowSessionHistory(active, game, history);
        sessionLines.AddChild(history);
        rowsByKey["General"] = () => [[findData], [history]];

        // ---- Data: what is saved, and the search on the internet ----
        var data = ui.Row(32);
        Page("Metadata", T("Datos", "Data")).AddChild(data);
        var savedColumn = ui.Column(14);
        SetWide(savedColumn);
        data.AddChild(savedColumn);
        savedColumn.AddChild(ui.Caption(T("Datos guardados", "Saved details")));
        var savedCard = Card("MetadataSaved");
        savedColumn.AddChild(savedCard);
        var saved = ui.Column(10, "MetadataSummary");
        savedCard.AddChild(saved);
        void FillSaved()
        {
            Empty(saved);
            var labels = MetadataLabels();
            var values = details.Values();
            for (int index = 0; index < values.Length; index++)
                // The description has its place in General.
                if (values[index].Length > 0 && (MetadataField)index != MetadataField.Description)
                    saved.AddChild(Fact(ui, labels[index], values[index], 166));
            int empty = values.Count(value => value.Length == 0);
            if (empty > 0)
                saved.AddChild(ui.Label(empty == values.Length ? T("Todavía no hay ninguno.", "None yet.") : empty == 1 ? T("Hay 1 campo sin rellenar.", "1 field is empty.")
                    : T($"Hay {empty} campos sin rellenar.", $"{empty} fields are empty."), 17, 400, ui.Faint, 24));
        }
        FillSaved();
        var edit = ui.Button("MetadataEdit", T("Editar campos", "Edit fields"), "edit", height: 56);
        edit.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        savedColumn.AddChild(edit);
        void DetailsChanged()
        {
            details = _database.Metadata.GetDetails(game.Id);
            ShowCaption();
            FillAbout();
            FillSaved();
            Link();
        }
        edit.Pressed += () => ShowMetadataEditor(game, edit, DetailsChanged);
        var searchColumn = ui.Column(14);
        SetWide(searchColumn);
        searchColumn.SizeFlagsStretchRatio = 1.1f;
        data.AddChild(searchColumn);
        searchColumn.AddChild(ui.Caption(T("Buscar en internet", "Search the internet")));
        var searchRow = ui.Row(12);
        searchColumn.AddChild(searchRow);
        var title = ui.Input("MetadataTitle", game.Title);
        title.MaxLength = 160;
        title.AccessibilityName = T("Título de búsqueda", "Search title");
        searchRow.AddChild(title);
        var lookup = ui.Button("MetadataLookup", T("Buscar", "Search"), "search", height: 56);
        searchRow.AddChild(lookup);
        var status = ui.Label("", 18, 400, ui.Soft, 26, wrap: true, name: "MetadataStatus");
        searchColumn.AddChild(status);
        var matches = ui.Column(10, "MetadataMatches");
        searchColumn.AddChild(matches);
        var candidates = new List<PrismLine>();
        int candidate = 0;
        // At the foot of the page, always in sight however long the list is.
        var decide = ui.Row(12, "MetadataDecide");
        decide.Alignment = BoxContainer.AlignmentMode.End;
        decide.Visible = false;
        main.AddChild(decide);
        var apply = ui.Button("MetadataApply", T("Usar esta ficha", "Use these details"), "check", PrismButton.Main, 56);
        decide.AddChild(apply);
        var dismiss = ui.Button("MetadataDismiss", T("Descartar todas", "Dismiss all"), "trash", height: 56);
        decide.AddChild(dismiss);
        var brings = ui.Label("", 17, 400, ui.Dim, 25, wrap: true, name: "MetadataCandidate");
        searchColumn.AddChild(brings);
        rowsByKey["Metadata"] = () => [[title, lookup], .. candidates.Select(line => new Control?[] { line }), decide.Visible ? [apply, dismiss] : [], [edit]];

        // ---- Resources ----
        rowsByKey["Resources"] = BuildDetailsResources(ui, Page("Resources", T("Recursos", "Resources")), active, game, returnTo, select, () => Link());

        // ---- Emulator ----
        var emulatorPage = Page("Emulation", T("Emulador", "Emulator"));
        if (game.Source == GameSource.Rom)
        {
            var (rows, _) = BuildGameEmulator(ui, emulatorPage, game, "GameEmulatorSave", null, () =>
            {
                ShowOpensWith();
                Link();
            });
            rowsByKey["Emulation"] = rows;
        }
        else
        {
            emulatorPage.AddChild(ui.Label(T("Este juego no se abre con un emulador.", "This game does not open with an emulator."), 21, 400, ui.Soft, 33, wrap: true));
            if (game.Location.Length > 0 && game.Source is GameSource.Windows or GameSource.Cloud)
                emulatorPage.AddChild(FileCard(ui, game));
        }

        // ---- Videos, music and manual ----
        var extras = ui.Row(18, "DetailsExtras");
        Page("Extras", T("Vídeos, música y manual", "Videos, music and manual")).AddChild(extras);
        (Button Button, PrismPicture Picture) Extra(string name, string icon, string heading, string line, string action, string actionIcon)
        {
            var card = Card(null, 18, 18);
            extras.AddChild(card);
            var column = ui.Column(14);
            card.AddChild(column);
            var picture = new PrismPicture(ui, null, 0, 190, 12, ui.PanelMid) { Fit = true };
            var place = IconPlace(ui, picture, icon, true, 72);
            SetWide(place);
            column.AddChild(place);
            column.AddChild(ui.Two(heading, line, 22));
            var button = WideButton(ui, name, action, actionIcon, height: 52);
            column.AddChild(button);
            return (button, picture);
        }
        var saves = _database.Videos.List(game.Id);
        var (videos, videoPicture) = Extra("GameVideos", "video", T("Vídeos", "Videos"), saves.Count == 1 ? T("1 vídeo guardado", "1 saved video") : saves.Count == 0
            ? T("Ninguno todavía", "None yet") : T($"{saves.Count} vídeos guardados", $"{saves.Count} saved videos"), saves.Count == 0 ? T("Añadir vídeos", "Add videos") : T("Ver vídeos", "Watch videos"), "play");
        videos.Pressed += () => ShowGameVideos(active, game, Reopen("Extras"));
        if (saves.Select(video => VideoThumbnail(video.Thumbnail, 480)).FirstOrDefault(texture => texture is not null) is { } still)
        {
            videoPicture.Fit = false;
            ShowPicture(videoPicture, still);
        }
        var albums = _database.Music.GameAlbums(game.Id);
        int songs = albums.Sum(album => album.TrackCount);
        var (soundtracks, albumPicture) = Extra("GameSoundtracks", "music", T("Banda sonora", "Soundtrack"), albums.Count == 0 ? T("Ninguna todavía", "None yet")
            : songs == 1 ? T("1 canción", "1 song") : T($"{songs} canciones", $"{songs} songs"), albums.Count == 0 ? T("Buscar", "Find") : T("Abrir", "Open"), "music");
        soundtracks.Pressed += () => ShowGameSoundtracks(active, game, Reopen("Extras"));
        if (albums.Select(album => LoadAlbumArt(album.Cover)).FirstOrDefault(texture => texture is not null) is { } cover)
            ShowPicture(albumPicture, cover);
        bool hasManual = _database.Resources.List(game.Id).Any(resource => resource is { Kind: ResourceKind.Manual, Present: true });
        var (manual, manualPicture) = Extra("DetailsManual", "document", "Manual", hasManual ? T("Guardado", "Saved") : T("Ninguno todavía", "None yet"),
            hasManual ? T("Leer manual", "Read manual") : T("Añadir manual", "Add manual"), "document");
        manual.Pressed += () =>
        {
            if (hasManual)
                ShowManual(profileId, game, manual);
            else
                ShowResourceImport(active, game, manual, () => ShowMetadata(active, game, returnTo, "Resources", ResourceKind.Manual), ResourceKind.Manual);
        };
        if (hasManual)
        {
            RequestGameArt(null, game.Id, [ResourceKind.FrontCover], 360, (texture, _) =>
            {
                if (IsInstanceValid(manualPicture) && texture is not null)
                    ShowPicture(manualPicture, texture);
            });
            var pagesLabel = manualPicture.GetParent().GetParent().GetChild(1).GetChild<Label>(1);
            _ = CountPages(pagesLabel);
        }
        rowsByKey["Extras"] = () => [[videos, soundtracks, manual]];

        // ---- «Más» ----
        void OpenMore()
        {
            var items = new List<(string Name, string Icon, string Text, Action<Control> Run, bool Danger)>
            {
                ("EditTitle", "edit", T("Editar título", "Edit title"), _ => ShowTitleEditor(game, Reopen(shown)), false),
                ("DetailsCollection", "layers", T("Añadir a una colección", "Add to a collection"), _ => ShowAddToCollection(profileId, more, game, [], () => { }), false)
            };
            string? folder = game.InstallPath is { Length: > 0 } install ? install
                : game.Source is GameSource.Windows or GameSource.Rom && game.Location.Length > 0 ? Path.GetDirectoryName(game.Location) : null;
            if (folder is not null && Directory.Exists(folder))
                items.Add(("DetailsOpenFolder", "folder", T("Abrir la carpeta del juego", "Open the game's folder"), _ => OS.ShellOpen(folder), false));
            bool hidden = _library.IsHidden(profileId, game.Id);
            items.Add(("DetailsHide", "eye", hidden ? T("Volver a mostrar en este perfil", "Show again in this profile") : T("Ocultar en este perfil", "Hide in this profile"), _ =>
            {
                _library.SetHidden(profileId, game.Id, !hidden);
                Reopen(shown)();
            }, false));
            items.Add(("DetailsRemove", "trash", T("Quitar de la biblioteca", "Remove from the library"), _ => ConfirmRemoveGame(game, more, returnTo), true));
            OpenPrismMenu("DetailsPageMore", T("Más", "More"), more, items);
        }
        more.Pressed += OpenMore;
        _viewOptions = _ => OpenMore();

        // ---- The search for details ----
        MetadataReview? review = null;
        requestLookup = RequestLookup;
        showDecide = () => decide.Visible = shown == "Metadata" && review is { State: MetadataState.Ready };
        // Choosing one goes straight to «Usar esta ficha»; Back returns to the list to choose another.
        var leaveDetails = _back;
        _back = () =>
        {
            if ((apply.HasFocus() || dismiss.HasFocus()) && candidate < candidates.Count)
                candidates[candidate].GrabFocus();
            else
                leaveDetails?.Invoke();
        };
        lookup.Pressed += RequestLookup;
        title.TextSubmitted += _ => RequestLookup();
        apply.Pressed += () =>
        {
            if (review is not { State: MetadataState.Ready } || candidate >= review.Candidates.Count)
                return;
            try
            {
                if (_database.Metadata.Accept(game.Id, review.Revision, review.Candidates[candidate].SourceId))
                    DetailsChanged();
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
            if (review is not { State: MetadataState.Ready })
                return;
            try
            {
                _database.Metadata.Dismiss(game.Id, review.Revision);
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
        timer.Timeout += () => showFigures();
        Render(_database.Metadata.Review(game.Id));

        ShowTab(tab);
        play.GrabFocus();
        if (tab != "General")
            Callable.From(() =>
            {
                if (IsInstanceValid(play) && play.IsInsideTree() && pageByKey.TryGetValue(shown, out var page))
                    (FindChildrenIn<Control>(page).FirstOrDefault(control => control.HasMeta("details_first")) ?? tabByKey[shown]).GrabFocus();
            }).CallDeferred();
        // The rows are linked once the page has its place in the tree.
        Callable.From(Link).CallDeferred();

        async Task CountPages(Label label)
        {
            try
            {
                int count = await Task.Run(() =>
                {
                    using var opened = _database.Resources.OpenManual(game.Id, new WindowsPdfRenderer());
                    return opened?.PageCount ?? 0;
                });
                if (count > 0 && IsInstanceValid(label))
                    label.Text = count == 1 ? T("1 página", "1 page") : T($"{count} páginas", $"{count} pages");
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { }
        }

        void RequestLookup()
        {
            try
            {
                _database.Metadata.Request(game.Id, title.Text, active.Settings.Language);
                Refresh();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata search unavailable ({error.GetType().Name}).");
                status.Text = _database.Metadata.Mode == MetadataMode.Disabled
                    ? T("La búsqueda está desactivada en Fuentes de metadatos.", "Lookup is disabled in Metadata sources.")
                    : T("No se pudo iniciar la búsqueda. Revisa el título.", "Could not start the search. Check the title.");
                status.Visible = true;
            }
        }

        void Refresh()
        {
            try
            {
                var newest = _database.Metadata.Review(game.Id);
                if (newest?.Revision != review?.Revision || newest?.State != review?.State)
                    Render(newest);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Metadata review unavailable ({error.GetType().Name}).");
                status.Text = T("No se pudieron leer los metadatos.", "Could not read metadata.");
            }
        }

        void Render(MetadataReview? newest)
        {
            review = newest;
            bool ready = review is { State: MetadataState.Ready };
            bool moveFocus = apply.HasFocus() || dismiss.HasFocus() || candidates.Any(line => line.HasFocus());
            if (moveFocus)
                lookup.GrabFocus();
            Empty(matches);
            candidates.Clear();
            brings.Visible = matches.Visible = ready;
            showDecide();
            if (ready)
            {
                foreach (var found in review!.Candidates)
                {
                    int own = candidates.Count;
                    string source = found.SourceId.StartsWith("wikidata", StringComparison.OrdinalIgnoreCase) ? "Wikidata" : T("Tu biblioteca", "Your library");
                    var line = new PrismLine(ui, "MetadataMatch" + own, null, found.Label,
                        string.Join(" · ", new[] { Year(found.Details), found.Details.Developer, source }.Where(part => part.Length > 0)), 78);
                    line.Pressed += () =>
                    {
                        Pick(own);
                        apply.GrabFocus();
                    };
                    matches.AddChild(line);
                    candidates.Add(line);
                }
                Pick(0);
            }
            status.Text = review?.State switch
            {
                MetadataState.Waiting => T("Búsqueda en cola. Las fuentes en línea requieren conexión.", "Lookup queued. Online sources need a connection."),
                MetadataState.Empty => T("Sin coincidencias de videojuegos para este título.", "No video game matches for this title."),
                MetadataState.Unavailable => T("El proveedor no aceptó la búsqueda.", "The provider did not accept the lookup."),
                MetadataState.Approved => T("Coincidencia confirmada.", "Match approved."),
                MetadataState.Dismissed => T("Sugerencias descartadas.", "Suggestions dismissed."),
                _ => ""
            };
            status.Visible = status.Text.Length > 0;
            Link();
        }

        void Pick(int index)
        {
            candidate = index;
            for (int at = 0; at < candidates.Count; at++)
                candidates[at].Mark(at == index);
            // What it would write is read before accepting it.
            brings.Text = review is { } ready && index < ready.Candidates.Count ? Summary(ready.Candidates[index].Details) : "";
        }
    }

    /// <summary>A fact of a game: its name in soft violet and its value.</summary>
    private static HBoxContainer Fact(PrismUi ui, string name, string value, float width)
    {
        var row = ui.Row(16);
        var label = ui.Label(name, 19, 400, ui.Faint, 27, wrap: true);
        label.CustomMinimumSize = ui.V(width, 0);
        label.SizeFlagsHorizontal = SizeFlags.Fill;
        label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        row.AddChild(label);
        row.AddChild(ui.Label(value, 19, 500, line: 27, wrap: true));
        return row;
    }

    /// <summary>The four figures of a game in one line: played, last time, sessions and status.</summary>
    private (HBoxContainer Row, Action Refresh) GameFigures(PrismUi ui, long profileId, long gameId, string prefix)
    {
        var row = ui.Row(40, prefix + "Figures");
        Label Figure(string name, string caption)
        {
            var pair = ui.Row(7);
            row.AddChild(pair);
            pair.AddChild(ui.Label(caption, 20, 400, ui.Soft, 28));
            var value = ui.Label("", 20, 700, line: 28, name: prefix + name);
            pair.AddChild(value);
            return value;
        }
        var played = Figure("Played", T("Jugado", "Played"));
        var last = Figure("LastSession", T("Última vez", "Last time"));
        var sessions = Figure("Sessions", T("Partidas", "Sessions"));
        var status = Figure("Status", T("Estado", "Status"));
        void Refresh()
        {
            if (!IsInstanceValid(played))
                return;
            var stats = _database.Sessions.Get(profileId, gameId);
            played.Text = stats.Launches == 0 ? T("Sin jugar", "Not played") : FormatPlayTime(stats.Observed);
            last.Text = stats.LastLaunched is { } when ? FormatDay(when) : T("Nunca", "Never");
            sessions.Text = stats.Launches.ToString(PlayCulture());
            status.Text = GameStatusLabel(_library.GetPersonalDetails(profileId, gameId).Status);
        }
        Refresh();
        return (row, Refresh);
    }

    private string FormatDay(DateTimeOffset value) => value.ToLocalTime().ToString("d MMM yyyy", PlayCulture());

    /// <summary>A short menu beside the button that opens it, over the darkened screen: up and down, and Back closes it.</summary>
    private void OpenPrismMenu(string name, string title, Control opener, IReadOnlyList<(string Name, string Icon, string Text, Action<Control> Run, bool Danger)> items)
    {
        var (window, ui, board) = CreatePrismWindow(name, title, opener, back: _display.HighContrast ? new Color(0, 0, 0, 0.7f) : new Color(9 / 255f, 7 / 255f, 18 / 255f, 0.55f));
        RetireActions(window);
        var shade = new Control { MouseFilter = MouseFilterEnum.Stop };
        shade.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true })
                window.Dialog.Hide();
        };
        board.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = ui.Panel(ui.Window, 20, 2, ui.Stroke, 12, 12);
        box.CustomMinimumSize = ui.V(400, 0);
        box.MouseFilter = MouseFilterEnum.Stop;
        board.AddChild(box);
        var column = ui.Column(4);
        box.AddChild(column);
        var buttons = new List<Button>();
        foreach (var (key, icon, text, run, danger) in items)
        {
            var button = ui.Button(key, text, icon, PrismButton.Plain, 58, 19, padLeft: 18);
            button.Alignment = HorizontalAlignment.Left;
            SetWide(button);
            void Look(bool on) => ui.Paint(button, on ? ui.Main : Colors.Transparent, null, on ? ui.Ink : danger ? ui.DangerInk : ui.Text, 12, 0, 18, 18);
            Look(false);
            button.FocusEntered += () => Look(true);
            button.FocusExited += () => Look(false);
            button.Pressed += () =>
            {
                window.Dialog.PopupHide += () => Callable.From(() =>
                {
                    if (IsInstanceValid(opener) && opener.IsInsideTree())
                        run(opener);
                }).CallDeferred();
                window.Dialog.Hide();
            };
            column.AddChild(button);
            buttons.Add(button);
        }
        LinkFocus(buttons, vertical: true, around: true);
        foreach (var button in buttons)
            button.FocusNeighborLeft = button.FocusNeighborRight = new NodePath(".");
        var at = opener.GetGlobalRect();
        Callable.From(() =>
        {
            if (!IsInstanceValid(box) || !box.IsInsideTree())
                return;
            var size = box.GetCombinedMinimumSize();
            var room = board.Size;
            float top = at.End.Y + ui.Px(8);
            if (top + size.Y > room.Y - ui.Px(40))
                top = Math.Max(ui.Px(20), at.Position.Y - size.Y - ui.Px(8));
            box.Position = new Vector2(Math.Min(at.Position.X - ui.Px(100), room.X - size.X - ui.Px(40)), top);
            box.Size = size;
        }).CallDeferred();
        OpenFullScreenWindow(window.Dialog, buttons[0]);
    }
}
