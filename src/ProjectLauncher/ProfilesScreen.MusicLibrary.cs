using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The music library («Escenario», 2026-12-24): the selected entry on a violet stage with its record coming out of the
/// sleeve and its first songs, the sections with their counts, search, order and filters, and the covers in a grid or a
/// list; and an entry page with the sleeve on its pennant, its actions («Más» for the rest) and its tabs (Songs, Details,
/// Art, Versions). A simple player at the foot; the interfaces have the full players. Automatic playlists: favourite songs
/// and downloaded songs. Every song and album says whether it plays without a connection.
/// </summary>
public partial class ProfilesScreen
{
    private enum MusicEntryKind { Album, Playlist, FavoriteSongs, Downloaded, Songs }

    /// <summary>
    /// A card of the library. The soundtracks of one game's versions (another console, another release) share one card:
    /// <see cref="Versions"/> lists them and <see cref="Album"/> is the one shown.
    /// </summary>
    private sealed record MusicEntry(MusicEntryKind Kind, string Key, string Title, string Subtitle, MusicAlbum? Album = null, MusicPlaylist? Playlist = null,
        IReadOnlyList<MusicAlbum>? Versions = null);

    private readonly Dictionary<string, Texture2D> _musicArt = new(StringComparer.Ordinal);

    private const string RoundCornersShader = """
        shader_type canvas_item;
        uniform float radius = 0.06;
        void fragment() {
            vec2 d = abs(UV - 0.5) - (0.5 - radius);
            float dist = length(max(d, 0.0)) - radius;
            COLOR.a *= 1.0 - smoothstep(-0.006, 0.006, dist);
        }
        """;

    private static Shader? _roundCorners;

    private static ShaderMaterial RoundedCorners(float radius)
    {
        _roundCorners ??= new Shader { Code = RoundCornersShader };
        var material = new ShaderMaterial { Shader = _roundCorners };
        material.SetShaderParameter("radius", radius);
        return material;
    }

    /// <summary>The way back from the music to the games, with its cross-fade (kept so it is not wrapped twice).</summary>
    private Action? _musicReturn;

    private void ShowMusic(LauncherProfile profile, Action returnTo, MusicTab tab = MusicTab.All, long selectedAlbum = 0, GameEntry? fromGame = null)
    {
        // R16: from the games to the music, and back, with a cross-fade (not between the music's own sections).
        if (_interfaceBrowser?.Name != "MusicBrowser" && returnTo != _musicReturn)
        {
            CrossFade();
            var leaveMusic = returnTo;
            returnTo = _musicReturn = () =>
            {
                CrossFade();
                leaveMusic();
            };
        }
        var (ui, board) = BeginPrism("MusicBrowser", null, active: profile, hintBottom: 50);
        var browser = _interfaceBrowser!;
        long profileId = profile.Id;
        // With large text the secondary buttons keep only their icon, and their name in the tooltip.
        bool tight = ui.TextScale > 1.15f;

        // ---- Header: the title, what there is, and the library's own actions ----
        var page = ui.Column(18, "MusicMain");
        ui.Pin(board, page, 72, 28, 72, 120);
        var header = ui.Row(12, "MusicHeader");
        page.AddChild(header);
        header.AddChild(ui.Label(T("Música", "Music"), 36, 700, line: 46, name: "MusicHeading"));
        header.AddChild(ui.Gap(0, 8));
        var summary = ui.Label("", 18, 400, ui.Soft, 26, cut: true, name: "MusicSummary");
        summary.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(summary);
        var import = ui.Button("MusicImport", T("Importar", "Import"), "import", height: 54);
        var newPlaylist = ui.Button("MusicNewPlaylist", T("Nueva playlist", "New playlist"), "plus", height: 54);
        var settings = ui.Button("MusicPreferencesButton", tight ? "" : T("Preferencias", "Preferences"), "settings", height: 54);
        settings.TooltipText = settings.AccessibilityName = T("Preferencias", "Preferences");
        foreach (var button in new[] { import, newPlaylist, settings })
            header.AddChild(button);

        // ---- The stage: the selected entry, with its record coming out of the sleeve and its first songs ----
        var preview = new Control { Name = "MusicPreview", CustomMinimumSize = ui.V(0, 396), MouseFilter = MouseFilterEnum.Ignore };
        page.AddChild(preview);
        var stage = ui.Panel(ui.PanelMid, 24, ui.Contrast ? 2 : 0, ui.Edge);
        stage.ClipChildren = CanvasItem.ClipChildrenMode.AndDraw;
        ui.Pin(preview, stage, 0, 0, 0, 0);
        var scenery = new Control { MouseFilter = MouseFilterEnum.Ignore };
        stage.AddChild(scenery);
        ui.At(scenery, new PrismFacets(ui, 560, 170).Face(ui.PanelTop, 0, 0, 560, 0, 280, 170), 0, 0, 560, 170);
        var songsBack = ui.Pin(scenery, new ColorRect { Color = ui.PanelDark, MouseFilter = MouseFilterEnum.Ignore }, null, 0, 0, 0);
        songsBack.OffsetLeft = -ui.Px(510);
        var previewArt = MusicSleeve("MusicPreviewCover", ui.Pi(320), ui.Pi(290), ui.Pi(114), ui.Pi(15));
        ui.At(preview, previewArt.Root, 38, 38);
        var previewColumn = ui.Column(0);
        previewColumn.Alignment = BoxContainer.AlignmentMode.Center;
        ui.Pin(preview, previewColumn, 478, 28, 518, 28);
        var previewKind = ui.Label("", 20, 700, ui.Soft, 28, cut: true, name: "MusicPreviewKind");
        previewColumn.AddChild(previewKind);
        previewColumn.AddChild(ui.Gap(6));
        var previewTitle = ui.Label("", 38, 700, line: 50, wrap: true, name: "MusicPreviewTitle");
        previewTitle.MaxLinesVisible = 2;
        previewTitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        previewColumn.AddChild(previewTitle);
        previewColumn.AddChild(ui.Gap(6));
        var previewFacts = ui.Label("", 19, 400, ui.Soft, 26, cut: true, name: "MusicPreviewFacts");
        previewColumn.AddChild(previewFacts);
        previewColumn.AddChild(ui.Gap(26));
        var previewActions = ui.Row(10);
        previewColumn.AddChild(previewActions);
        var previewPlay = ui.Button("MusicPreviewPlay", T("Reproducir", "Play"), "prism-run", PrismButton.Main, 58);
        var previewShuffle = ui.Button("MusicPreviewShuffle", "", "shuffle", height: 58);
        previewShuffle.TooltipText = previewShuffle.AccessibilityName = T("Aleatorio", "Shuffle");
        var previewFavorite = ui.Button("MusicPreviewFavorite", "", "heart-line", height: 58);
        var previewOpen = ui.Button("MusicPreviewOpen", tight ? "" : T("Abrir ficha", "Open"), "inspect", height: 58);
        previewOpen.TooltipText = previewOpen.AccessibilityName = T("Abrir ficha", "Open");
        foreach (var button in new[] { previewPlay, previewShuffle, previewFavorite, previewOpen })
            previewActions.AddChild(button);
        var previewSongs = ui.Column(2, "MusicPreviewSongs");
        previewSongs.CustomMinimumSize = ui.V(474, 0);
        ui.Pin(preview, previewSongs, null, 38, 28, null);

        // ---- Filters: the sections with their counts, the search, the order, two filters and the view ----
        var filters = ui.Row(8, "MusicFilters");
        page.AddChild(filters);
        var tabs = new Dictionary<MusicTab, Button>();
        foreach (var (key, name) in new[]
        {
            (MusicTab.All, "MusicAll"), (MusicTab.Albums, "MusicAlbums"), (MusicTab.Soundtracks, "MusicSoundtracks"), (MusicTab.Playlists, "MusicPlaylists")
        })
        {
            var button = ui.Chip(name, "", key == tab, 54, 18, 17);
            button.ToggleMode = true;
            filters.AddChild(button);
            tabs[key] = button;
        }
        filters.AddChild(ui.Gap(0, 0));
        var search = ui.Input("MusicSearch", _musicSearch, T("Buscar álbum, artista o canción", "Search album, artist or song"), 54, strong: false);
        search.AccessibilityName = T("Buscar álbum, artista o canción", "Search album, artist or song");
        search.CustomMinimumSize = new Vector2(ui.Px(150), search.CustomMinimumSize.Y);
        search.ClearButtonEnabled = true;
        filters.AddChild(search);
        filters.AddChild(ui.Gap(0, 0));
        Button FilterChip(string name, string text, string icon, bool on, bool small = false)
        {
            var chip = ui.Chip(name, small ? "" : text, on, 54, 18, small ? 0 : 17);
            chip.Icon = UniversalIcons.Get(icon, ui.Pi(24));
            chip.AddThemeConstantOverride("h_separation", ui.Pi(10));
            chip.TooltipText = chip.AccessibilityName = text;
            if (small)
            {
                chip.CustomMinimumSize = new Vector2(ui.Px(56), chip.CustomMinimumSize.Y);
                chip.IconAlignment = HorizontalAlignment.Center;
            }
            filters.AddChild(chip);
            return chip;
        }
        var sort = FilterChip("MusicSort", T("Recientes", "Recent"), "layers", false);
        var onlyFavorites = FilterChip("MusicFilterFavorites", T("Favoritos", "Favourites"), "heart", _musicOnlyFavorites, tight);
        onlyFavorites.ToggleMode = true;
        onlyFavorites.SetPressedNoSignal(_musicOnlyFavorites);
        var onlyOffline = FilterChip("MusicFilterOffline", T("Sin conexión", "Offline"), "offline", _musicOnlyOffline, tight);
        onlyOffline.ToggleMode = true;
        onlyOffline.SetPressedNoSignal(_musicOnlyOffline);
        var gridView = FilterChip("MusicViewGrid", T("Cuadrícula", "Grid"), "grid", !_musicListView, small: true);
        var listView = FilterChip("MusicViewList", T("Lista", "List"), "queue", _musicListView, small: true);

        // ---- The entries, as covers or as a list ----
        var gridPage = ui.Column(8, "MusicGridPage");
        gridPage.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.AddChild(gridPage);
        var listHeader = ui.Row(14, "MusicListHeader");
        var listHeaderInset = ui.Inset(listHeader, 16, 0, 16, 0);
        gridPage.AddChild(listHeaderInset);
        foreach (var (caption, width) in new[] { ("", 54), (T("Título", "Title"), 0), (T("Tipo", "Type"), 394), (T("Año", "Year"), 74), (T("Canciones", "Songs"), 104), (T("Duración", "Length"), 96), ("", 56) })
        {
            var label = ui.Label(caption, 16, 700, ui.Soft, 24, cut: true);
            label.CustomMinimumSize = new Vector2(ui.Px(width), label.CustomMinimumSize.Y);
            label.SizeFlagsHorizontal = width == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill;
            listHeader.AddChild(label);
        }
        var emptySection = ui.Label("", 20, 400, ui.Soft, 28, wrap: true, name: "MusicEmptySection");
        gridPage.AddChild(emptySection);
        var gridScroll = ui.Scroll("MusicGridScroll", bar: false);
        gridPage.AddChild(ScrollRoom(ui, gridScroll));
        var grid = PrismGrid(ui, "MusicGrid", 7, 16);
        var gridInset = ui.Inset(grid, 6, 6, 6, 6);
        SetWide(gridInset);
        gridScroll.AddChild(gridInset);
        // Handlers made before the local functions they reach call them through these.
        Action rewire = () => { }, reopenAll = () => { }, rebuild = () => { };
        // The covers fill the width: as many columns as fit at the least size, then each grows to share what is left.
        float coverSide = 200, shownSide = coverSide;
        int GridColumns() => Math.Max(1, (int)((gridScroll.Size.X / ui.K - 12 + 16) / (coverSide + 16)));
        float CardSide()
        {
            float width = gridScroll.Size.X / ui.K - 12;
            int columns = GridColumns();
            return width <= 0 ? coverSide : Math.Max(coverSide, (width - 16 * (columns - 1)) / columns);
        }
        gridScroll.Resized += () =>
        {
            if (!_musicListView && (GridColumns() != grid.Columns || Math.Abs(CardSide() - shownSide) > 1))
                rebuild();
        };

        // ---- Nothing yet: the two ways to bring music ----
        var emptyPage = ui.Column(0, "MusicEmptyPage");
        emptyPage.SizeFlagsVertical = SizeFlags.ExpandFill;
        emptyPage.Alignment = BoxContainer.AlignmentMode.Center;
        page.AddChild(emptyPage);
        var emptyMark = ui.Badged("music", 150);
        emptyMark.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        emptyPage.AddChild(emptyMark);
        emptyPage.AddChild(ui.Gap(26));
        emptyPage.AddChild(ui.Label(T("Aún no tienes música", "You have no music yet"), 34, 700, line: 46, align: HorizontalAlignment.Center));
        emptyPage.AddChild(ui.Gap(10));
        emptyPage.AddChild(ui.Label(T("Añade una carpeta de tu equipo o busca en YouTube.", "Add a folder from your computer or search YouTube."), 20, 400, ui.Soft, 28,
            align: HorizontalAlignment.Center, name: "MusicEmpty"));
        emptyPage.AddChild(ui.Gap(28));
        var emptyActions = ui.Row(16);
        emptyActions.Alignment = BoxContainer.AlignmentMode.Center;
        emptyPage.AddChild(emptyActions);
        var emptyFolder = ui.Button("MusicEmptyFolder", T("Elegir una carpeta", "Choose a folder"), "folder", PrismButton.Main);
        var emptyYouTube = ui.Button("MusicEmptyYouTube", T("Buscar en YouTube", "Search YouTube"), "globe");
        emptyActions.AddChild(emptyFolder);
        emptyActions.AddChild(emptyYouTube);

        // ---- The open entry: the sleeve on its pennant, its data, actions and tabs on the right ----
        var detail = ui.Pin(board, new Control { Name = "MusicDetail", Visible = false, MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 0, 0);
        ui.At(detail, new PrismFacets(ui, 560, 884).Face(ui.PanelMid, 0, 0, 560, 0, 560, 720, 280, 880, 0, 720).Face(ui.PanelTop, 0, 0, 560, 0, 280, 156)
            .Edge(ui.EdgeLow, 3, 0, 720, 280, 880, 560, 720), 0, 0, 560, 884);
        var sleeve = MusicSleeve("MusicCover", ui.Pi(370), ui.Pi(330), ui.Pi(118), ui.Pi(20));
        ui.At(detail, sleeve.Root, 56, 132);
        var sleeveActions = ui.Column(12);
        ui.At(detail, sleeveActions, 56, 528, 370);
        var inspect = WideButton(ui, "MusicInspect", T("Inspeccionar vinilo", "Inspect record"), "inspect");
        var goToGame = WideButton(ui, "MusicGoToGame", T("Ir al juego", "Go to the game"), "controller");
        sleeveActions.AddChild(inspect);
        sleeveActions.AddChild(goToGame);
        var info = ui.Column(0);
        ui.Pin(detail, info, 616, 44, 72, 124);
        var kindLabel = ui.Label("", 20, 700, ui.Soft, 28, cut: true, name: "MusicKind");
        info.AddChild(kindLabel);
        var title = ui.Label("", 42, 700, line: 56, cut: true, name: "MusicTitle");
        info.AddChild(title);
        var factLine = ui.Row(6);
        info.AddChild(factLine);
        var facts = ui.Label("", 19, 400, ui.Soft, 27, name: "MusicFacts");
        var offline = ui.Label("", 19, 400, ui.Soft, 27, cut: true, name: "MusicOffline");
        factLine.AddChild(facts);
        factLine.AddChild(offline);
        info.AddChild(ui.Gap(20));
        var actions = ui.Row(12, "MusicActions");
        info.AddChild(actions);
        info.AddChild(ui.Gap(20));
        var detailTabs = ui.Row(10, "MusicDetailTabs");
        info.AddChild(detailTabs);
        info.AddChild(ui.Gap(20));
        Button DetailTab(string name, string text)
        {
            var chip = ui.Chip(name, text, false, 50, 18, 18);
            chip.ToggleMode = true;
            detailTabs.AddChild(chip);
            return chip;
        }
        var songsTab = DetailTab("MusicTabSongs", T("Canciones", "Songs"));
        var infoTab = DetailTab("MusicTabInfo", T("Información", "Details"));
        var artTab = DetailTab("MusicTabArt", T("Arte", "Art"));
        var versionsTab = DetailTab("MusicTabVersions", T("Versiones", "Versions"));

        // Number, title, artist (when the songs do not share one), favourite, where it plays from and length.
        var tracks = new Tree
        {
            Name = "MusicTracks", Columns = 6, HideRoot = true, ColumnTitlesVisible = false, SelectMode = Tree.SelectModeEnum.Row, HideFolding = true,
            SizeFlagsVertical = SizeFlags.ExpandFill, ScrollHorizontalEnabled = false, AllowSearch = false, AccessibilityName = T("Canciones", "Songs")
        };
        foreach (var (column, width, ratio) in new[] { (0, 52, 0), (1, 0, 3), (2, 0, 2), (3, 40, 0), (4, 40, 0), (5, 96, 0) })
        {
            tracks.SetColumnExpand(column, ratio > 0);
            if (ratio > 0)
                tracks.SetColumnExpandRatio(column, ratio);
            else
                tracks.SetColumnCustomMinimumWidth(column, (int)(ui.Px(width) * ui.TextScale));
            tracks.SetColumnClipContent(column, true);
        }
        foreach (string box in new[] { "panel", "focus", "cursor", "cursor_unfocused", "button_pressed", "button_hover", "hovered", "hovered_dimmed", "hovered_selected", "hovered_selected_focus" })
            tracks.AddThemeStyleboxOverride(box, new StyleBoxEmpty());
        tracks.AddThemeStyleboxOverride("hovered", ui.Box(new Color(1, 1, 1, 0.04f), 12));
        tracks.AddThemeStyleboxOverride("selected", ui.Box(ui.Picked, 12));
        tracks.AddThemeStyleboxOverride("selected_focus", ui.Box(ui.Picked, 12, 3, ui.FocusRing));
        tracks.AddThemeStyleboxOverride("hovered_selected", ui.Box(ui.Picked, 12));
        tracks.AddThemeStyleboxOverride("hovered_selected_focus", ui.Box(ui.Picked, 12, 3, ui.FocusRing));
        foreach (string color in new[] { "font_color", "font_selected_color", "font_hovered_color", "font_hovered_selected_color" })
            tracks.AddThemeColorOverride(color, ui.Text);
        tracks.AddThemeColorOverride("guide_color", Colors.Transparent);
        foreach (var (constant, value) in new[] { ("draw_guides", 0), ("draw_relationship_lines", 0), ("v_separation", ui.Pi(25)), ("h_separation", ui.Pi(8)), ("item_margin", 0),
            ("inner_item_margin_left", ui.Pi(8)), ("inner_item_margin_right", ui.Pi(8)), ("button_margin", 0) })
            tracks.AddThemeConstantOverride(constant, value);
        ui.Style(tracks, 19);
        ui.StyleBar(tracks.FindChildren("*", "VScrollBar", owned: false).OfType<ScrollBar>().FirstOrDefault() ?? new VScrollBar());
        info.AddChild(tracks);

        var infoPage = ui.Scroll("MusicInfo", bar: false);
        infoPage.Visible = false;
        var infoRoom = ScrollRoom(ui, infoPage);
        info.AddChild(infoRoom);
        var infoColumn = ui.Column(20);
        var infoInset = ui.Inset(infoColumn, 6, 0, 6, 8);
        SetWide(infoInset);
        infoPage.AddChild(infoInset);
        var infoGrid = PrismGrid(ui, "MusicInfoFields", 2, 18);
        infoColumn.AddChild(infoGrid);
        LineEdit InfoField(string name, string caption)
        {
            var field = ui.Input(name, "", T("Sin rellenar", "Empty"));
            var box = ui.Field(caption, field);
            SetWide(box);
            infoGrid.AddChild(box);
            return field;
        }
        var infoTitle = InfoField("MusicInfoTitle", T("Título", "Title"));
        var infoArtist = InfoField("MusicInfoArtist", T("Artista", "Artist"));
        var infoYear = InfoField("MusicInfoYear", T("Año", "Year"));
        var infoGenre = InfoField("MusicInfoGenre", T("Género", "Genre"));
        var infoGame = InfoField("MusicInfoGame", T("Juego", "Game"));
        var infoPlatform = InfoField("MusicInfoPlatform", T("Consola", "Console"));
        var infoKind = new PrismChoice(ui, "MusicInfoKind", T("Clasificación", "Classification"));
        foreach (var kind in Enum.GetValues<MusicKind>())
            infoKind.AddItem(MusicKindName(kind));
        infoColumn.AddChild(infoKind);
        var infoRow = ui.Row(18);
        infoColumn.AddChild(infoRow);
        var infoSave = ui.Button("MusicInfoSave", T("Guardar cambios", "Save changes"), "check", PrismButton.Main, 58);
        infoRow.AddChild(infoSave);
        var infoStatus = ui.Label("", 18, 400, ui.Soft, 26, wrap: true, name: "MusicInfoStatus");
        infoRow.AddChild(infoStatus);

        var artPage = ui.Row(20, "MusicArtPage");
        artPage.Visible = false;
        info.AddChild(artPage);
        var versions = ui.Column(12, "MusicVersions");
        versions.Visible = false;
        info.AddChild(versions);

        // ---- The foot: back, and what plays ----
        var back = ui.Back_("MusicBack", T("Volver", "Back"));
        ui.Pin(board, back, 72, null, null, 34);
        var bar = BuildLibraryBar(ui, tight ? 600 : 708);
        ui.Pin(board, bar, 334, null, null, 26);
        // What a download or a song that cannot play has to say, over the foot.
        var statusBox = ui.Panel(ui.CardOn, 14, 2, ui.Edge, 20, 10);
        statusBox.CustomMinimumSize = ui.V(760, 0);
        statusBox.Visible = false;
        ui.Pin(board, statusBox, 334, null, null, 112);
        var status = ui.Label("", 18, 400, ui.Text, 26, wrap: true, name: "MusicStatus");
        statusBox.AddChild(status);
        var statusClock = new Godot.Timer { WaitTime = 0.2, Autostart = true };
        // The message leaves by itself once there has been time to read it; one still in progress («…») stays.
        string statusShown = "";
        double statusLeft = 0;
        statusClock.Timeout += () =>
        {
            if (status.Text != statusShown)
            {
                statusShown = status.Text;
                statusLeft = 4 + statusShown.Length * 0.03;
            }
            else if (statusShown.Length > 0 && !statusShown.EndsWith('…') && (statusLeft -= statusClock.WaitTime) <= 0)
                status.Text = statusShown = "";
            statusBox.Visible = status.Text.Length > 0;
        };
        board.AddChild(statusClock);

        // «Más»: the rest of the actions, over the page under its button.
        var moreShade = ui.Pin(board, new ColorRect { Name = "MusicMoreShade", Color = new Color(13 / 255f, 9 / 255f, 26 / 255f, 0.55f), Visible = false }, 0, 0, 0, 0);
        var more = ui.Panel(ui.Window, 22, 2, ui.Stroke, 12, 12);
        more.Name = "MusicMorePanel";
        more.Visible = false;
        more.MouseFilter = MouseFilterEnum.Stop;
        more.CustomMinimumSize = ui.V(430, 0);
        board.AddChild(more);
        var moreColumn = ui.Column(2);
        more.AddChild(moreColumn);

        // ---- State ----
        var entries = new List<MusicEntry>();
        var cards = new List<PrismCard>();
        MusicEntry? open = null, previewed = null;
        int previewedIndex = -1;
        bool nothing = false;
        IReadOnlyList<MusicTrack> shown = [];
        var favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
        var favoriteTracks = _database.Music.FavoriteTracks(profileId);
        IReadOnlyDictionary<long, int> streaming = new Dictionary<long, int>();
        var musicContext = new InterfaceContext(profile, LauncherInterface.Grid, browser, () => null, () => false, null, () => () => reopenAll());

        Button play = null!, shuffle = null!, favorite = null!, moreButton = null!;
        Button enqueue = null!, toPlaylist = null!, vinylColor = null!, download = null!,
            favoriteSong = null!, editTrack = null!, downloadTrack = null!, removeDownload = null!, moveUp = null!, moveDown = null!, removeSong = null!, remove = null!;
        Button enqueueSong = null!, songToPlaylist = null!, stripText = null!, gameSoundtracks = null!;
        Label songHeading = null!;
        Control removeLine = null!;
        // The same panel serves the album («Más») and one song (Options over it, or the right button of the mouse).
        bool ofSong = false;
        Button Action(string name, string icon, string text, Action pressed, bool primary = false)
        {
            var button = ui.Button(name, text, icon, primary ? PrismButton.Main : PrismButton.Plain);
            button.Pressed += pressed;
            actions.AddChild(button);
            return button;
        }
        Button MoreItem(string name, string icon, string text, Action pressed, bool danger = false)
        {
            var button = ui.Button(name, text, icon, PrismButton.Ghost, 52, 19, 24, padLeft: 18, padRight: 18, radius: 12);
            button.Alignment = HorizontalAlignment.Left;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AddThemeConstantOverride("h_separation", ui.Pi(16));
            var ink = danger ? ui.DangerInk : ui.Text;
            foreach (string state in new[] { "font_color", "font_hover_color", "icon_normal_color", "icon_hover_color" })
                button.AddThemeColorOverride(state, ink);
            // The line under the selection fills with lavender, instead of a ring.
            button.AddThemeStyleboxOverride("focus", ui.Box(ui.Main, 12, 0, null, 18, 0));
            foreach (string state in new[] { "font_focus_color", "icon_focus_color" })
                button.AddThemeColorOverride(state, ui.Ink);
            button.ShowBehindParent = false;
            button.Pressed += () =>
            {
                CloseMore(focusButton: ofSong);
                pressed();
            };
            button.FocusExited += () => Callable.From(() =>
            {
                if (!IsInstanceValid(more) || !more.Visible)
                    return;
                var owner = GetViewport().GuiGetFocusOwner();
                if (owner is null || !more.IsAncestorOf(owner) && owner != moreButton && owner != tracks)
                    CloseMore(focusButton: false);
            }).CallDeferred();
            moreColumn.AddChild(button);
            return button;
        }
        Control MoreLine()
        {
            var line = ui.Inset(new ColorRect { Color = ui.EdgeLow, CustomMinimumSize = new Vector2(0, Math.Max(1, ui.Px(2))) }, 18, 8, 18, 8);
            moreColumn.AddChild(line);
            return line;
        }

        play = Action("MusicPlay", "prism-run", T("Reproducir", "Play"), () => PlayShown(Math.Max(0, SelectedTrack()), shuffle: false), primary: true);
        shuffle = Action("MusicPlayShuffled", "shuffle", T("Aleatorio", "Shuffle"), () => PlayShown(0, shuffle: true));
        favorite = Action("MusicFavorite", "heart-line", "", ToggleFavorite);
        moreButton = Action("MusicMore", "options", T("Más", "More"), () =>
        {
            if (more.Visible)
                CloseMore();
            else
                OpenMore();
        });
        goToGame.Pressed += GoToGame;

        enqueue = MoreItem("MusicEnqueue", "queue", T("Añadir a la cola", "Add to queue"), () =>
        {
            _music.Enqueue(shown.Select(item => item.Id).ToList());
            status.Text = shown.Count == 1 ? T("1 canción añadida a la cola.", "1 song added to the queue.")
                : T($"{shown.Count} canciones añadidas a la cola.", $"{shown.Count} songs added to the queue.");
        });
        toPlaylist = MoreItem("MusicAddToPlaylist", "plus", T("Añadir a una playlist", "Add to a playlist"), () =>
            ShowAddToPlaylist(profileId, moreButton, shown.Select(item => item.Id).ToList(), () => Reopen()));
        vinylColor = MoreItem("MusicVinylColor", "palette", T("Color del vinilo", "Record colour"), () =>
        {
            if (open?.Album is { } album)
                ShowVinylColor(album, moreButton, () => Reopen());
        });
        download = MoreItem("MusicDownload", "download", T("Descargar para oír sin conexión", "Download to listen offline"), () =>
        {
            if (open?.Album is { } album)
                DownloadYouTube(album, null, status, () => Reopen());
        });
        stripText = MoreItem("MusicStripText", "text", T("Quitar un texto de los títulos", "Remove a text from the titles"), () =>
        {
            if (open?.Album is { } album)
                ShowMusicStripText(moreButton, album, removed =>
                {
                    Reopen(Math.Max(0, SelectedTrack()));
                    status.Text = removed == 1 ? T("1 título cambiado.", "1 title changed.") : T($"{removed} títulos cambiados.", $"{removed} titles changed.");
                });
        });
        gameSoundtracks = MoreItem("MusicGameSoundtracks", "disc", T("Bandas sonoras del juego", "The game's soundtracks"), () =>
        {
            if (open?.Album is { } album && GameOf(album) is { } game)
            {
                var leave = tab;
                ShowGameSoundtracks(profile, game, () => ShowMusic(profile, returnTo, leave, album.Id, fromGame), album.Id);
            }
        });
        songHeading = ui.Label("", 16, 700, ui.Soft, 22, wrap: true, name: "MusicMoreSong");
        songHeading.MaxLinesVisible = 2;
        songHeading.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        moreColumn.AddChild(ui.Inset(songHeading, 18, 0, 18, 6));
        enqueueSong = MoreItem("MusicEnqueueSong", "queue", T("Añadir a la cola", "Add to queue"), () =>
        {
            if (SelectedSong() is { } song)
            {
                _music.Enqueue([song.Id]);
                status.Text = T($"«{song.Title}» añadida a la cola.", $"\"{song.Title}\" added to the queue.");
            }
        });
        songToPlaylist = MoreItem("MusicSongToPlaylist", "plus", T("Añadir a una playlist", "Add to a playlist"), () =>
        {
            if (SelectedSong() is { } song)
            {
                int index = SelectedTrack();
                ShowAddToPlaylist(profileId, tracks, [song.Id], () => Reopen(index));
            }
        });
        favoriteSong = MoreItem("MusicFavoriteSong", "heart", T("Canción favorita", "Favourite song"), () =>
        {
            if (SelectedSong() is { } song)
            {
                int index = SelectedTrack();
                _database.Music.SetFavoriteTrack(profileId, song.Id, !favoriteTracks.Contains(song.Id));
                Reopen(index);
            }
        });
        editTrack = MoreItem("MusicEditTrack", "edit", T("Editar canción", "Edit song"), () =>
        {
            if (SelectedSong() is { } song)
            {
                int index = SelectedTrack();
                ShowMusicTrackEditor(tracks, song, () => Reopen(index));
            }
        });
        downloadTrack = MoreItem("MusicDownloadTrack", "download", T("Descargar canción", "Download song"), () =>
        {
            if (SelectedSong() is { } song && _database.Music.Album(song.AlbumId) is { } album)
            {
                int index = SelectedTrack();
                DownloadYouTube(album, song, status, () => Reopen(index));
            }
        });
        removeDownload = MoreItem("MusicRemoveDownload", "trash", T("Quitar descarga", "Remove download"), () =>
        {
            if (SelectedSong() is not { } track)
                return;
            int index = SelectedTrack();
            ConfirmMusic(tracks, "MusicRemoveDownloadConfirm",
                T($"¿Quitar la descarga de «{track.Title}»? Volverá a sonar en línea desde YouTube.", $"Remove the download of \"{track.Title}\"? It will stream from YouTube again."), () =>
                {
                    if (_music.Track?.Id == track.Id)
                        _music.Stop();
                    try
                    {
                        status.Text = YouTube.RemoveDownload(track.Id) ? T("Descarga quitada.", "Download removed.") : T("Esta canción no se puede volver a poner en línea.", "This song cannot go back online.");
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    {
                        GD.Print($"Music download not removed: {error.GetType().Name}");
                        status.Text = T("No se pudo borrar el archivo descargado.", "The downloaded file could not be deleted.");
                    }
                    Reopen(index);
                });
        });
        moveUp = MoreItem("MusicMoveUp", "up", T("Subir en la playlist", "Move up"), () => MoveSong(-1));
        moveDown = MoreItem("MusicMoveDown", "down", T("Bajar en la playlist", "Move down"), () => MoveSong(1));
        removeSong = MoreItem("MusicRemoveSong", "prism-close", T("Quitar de la playlist", "Remove from the playlist"), () =>
        {
            if (open?.Playlist is { } playlist && SelectedTrack() is int index and >= 0)
            {
                _database.Music.RemoveFromPlaylist(playlist.Id, index);
                Reopen(Math.Max(0, index - 1));
            }
        });
        removeLine = MoreLine();
        remove = MoreItem("MusicDelete", "trash", T("Quitar", "Remove"), () =>
        {
            if (open?.Playlist is { } playlist)
                ConfirmMusic(moreButton, "MusicDeleteConfirm", T($"¿Eliminar la playlist «{playlist.Name}»?", $"Delete the playlist \"{playlist.Name}\"?"), () =>
                {
                    _database.Music.DeletePlaylist(profileId, playlist.Id);
                    CloseEntry();
                });
            else if (open?.Album is { } album)
                ConfirmMusic(moreButton, "MusicDeleteConfirm", T($"¿Quitar «{album.Title}» de la biblioteca? Los archivos no se borran.",
                    $"Remove \"{album.Title}\" from the library? The files are not deleted."), () =>
                {
                    _database.Music.DeleteAlbum(album.Id);
                    CloseEntry();
                });
        }, danger: true);

        // ---- Wiring ----
        rewire = WireMusicFocus;
        reopenAll = () => Reopen();
        rebuild = () =>
        {
            bool focused = cards.Any(card => card.HasFocus());
            RefreshGrid();
            if (focused && cards.Count > 0)
                cards[Math.Clamp(previewedIndex, 0, cards.Count - 1)].GrabFocus();
        };
        foreach (var (key, button) in tabs)
        {
            var section = key;
            button.Pressed += () => ShowSection(section);
        }
        gridView.Pressed += () => SetView(list: false);
        listView.Pressed += () => SetView(list: true);
        sort.Pressed += () =>
        {
            _musicSort = (_musicSort + 1) % 4;
            RefreshGrid();
            sort.GrabFocus();
        };
        onlyFavorites.Toggled += on =>
        {
            _musicOnlyFavorites = on;
            ui.MarkChip(onlyFavorites, on);
            RefreshGrid();
        };
        onlyOffline.Toggled += on =>
        {
            _musicOnlyOffline = on;
            ui.MarkChip(onlyOffline, on);
            RefreshGrid();
        };
        settings.Pressed += () => ShowMusicPreferences(profileId, settings);
        // «Volver» does what Back does: out of the open entry first, then out of the library.
        back.Pressed += () => _back?.Invoke();
        void Import(Control opener, MusicImportFrom from) => ShowMusicImport(profile, opener, () => ShowMusic(profile, returnTo, tab),
            (section, album) => ShowMusic(profile, returnTo, section, album), from);
        import.Pressed += () => Import(import, MusicImportFrom.Folder);
        emptyFolder.Pressed += () => Import(emptyFolder, MusicImportFrom.Folder);
        emptyYouTube.Pressed += () => Import(emptyYouTube, MusicImportFrom.Music);
        moreShade.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true })
                CloseMore();
        };
        newPlaylist.Pressed += () => ShowPlaylistName(profileId, newPlaylist, null, id =>
        {
            if (tab != MusicTab.Playlists && tab != MusicTab.All)
                ShowSection(MusicTab.Playlists, focus: false);
            RefreshGrid();
            OpenKey($"playlist:{id}");
        });
        search.TextChanged += text =>
        {
            _musicSearch = text;
            RefreshGrid();
        };
        search.TextSubmitted += _ =>
        {
            if (cards.Count > 0)
                cards[0].GrabFocus();
        };
        previewPlay.Pressed += () => PlayEntry(previewed, shuffle: false);
        previewShuffle.Pressed += () => PlayEntry(previewed, shuffle: true);
        previewFavorite.Pressed += () =>
        {
            if (previewed?.Album is { } album)
            {
                _database.Music.SetFavoriteAlbum(profileId, album.Id, !favoriteAlbums.Contains(album.Id));
                favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
                ShowPreview(previewed, previewedIndex);
            }
        };
        previewOpen.Pressed += () =>
        {
            if (previewed is { } entry)
                OpenEntry(entry);
        };
        inspect.Pressed += () =>
        {
            if (open?.Album is { } album)
                ShowVinylInspection(profile, album, inspect, [.. entries.Select(entry => entry.Album).OfType<MusicAlbum>()]);
        };
        foreach (var (button, pageIndex) in new[] { (songsTab, 0), (infoTab, 1), (artTab, 2), (versionsTab, 3) })
        {
            int shownPage = pageIndex;
            button.Pressed += () => ShowDetailPage(shownPage);
        }
        infoSave.Pressed += SaveInfo;
        tracks.ItemActivated += () => PlayShown(Math.Max(0, SelectedTrack()), shuffle: false);
        tracks.ItemSelected += UpdateActions;
        tracks.AllowRmbSelect = true;
        // Godot's list keeps Y (its own «select») for itself: over a song it opens the options of that song.
        tracks.GuiInput += input =>
        {
            if (!input.IsActionPressed("launcher_view_options"))
                return;
            tracks.AcceptEvent();
            _viewOptions?.Invoke(tracks);
        };
        tracks.ItemMouseSelected += (at, button) =>
        {
            if (button == (long)MouseButton.Right)
                Callable.From(() => OpenMore(song: true)).CallDeferred();
        };
        // The bars that move beside the song that sounds; they follow the list as it scrolls.
        var bars = new GridEqualizer { Name = "MusicPlayingBars", Unit = ui.Px(1), Tint = ui.Main, Still = profile.Settings.Display.ReduceMotion, Visible = false };
        tracks.AddChild(bars);
        long marked = -1;
        var barsClock = new MusicFrame();
        tracks.AddChild(barsClock);
        barsClock.Frame = () =>
        {
            long now = _music.Track?.Id ?? 0;
            if (now != marked)
            {
                marked = now;
                MarkPlaying();
            }
            var item = tracks.Visible && now != 0 ? tracks.GetRoot()?.GetChildren().FirstOrDefault(row => row.GetMetadata(0).AsInt32() is int at && at < shown.Count && shown[at].Id == now) : null;
            var area = item is null ? default : tracks.GetItemAreaRect(item, 0);
            // Only while its row is in sight.
            if (item is not null && tracks.GetItemAtPosition(area.GetCenter()) != item)
            {
                area.Position -= tracks.GetScroll();
                if (tracks.GetItemAtPosition(area.GetCenter()) != item)
                    item = null;
            }
            bars.Visible = item is not null;
            bars.Playing = _music.Playing;
            if (item is not null)
                bars.Position = area.Position + new Vector2(area.Size.X - bars.Size.X - ui.Px(6), (area.Size.Y - bars.Size.Y) / 2);
        };
        tracks.ButtonClicked += (item, column, id, mouse) =>
        {
            int index = item.GetMetadata(0).AsInt32();
            if (index >= 0 && index < shown.Count)
            {
                _database.Music.SetFavoriteTrack(profileId, shown[index].Id, !favoriteTracks.Contains(shown[index].Id));
                Reopen(index);
            }
        };

        // Back closes «Más…», then the open entry, then the library.
        _back = () =>
        {
            if (more.Visible)
                CloseMore();
            // Opened from a game, its album goes back to the game.
            else if (open is not null && fromGame is not null && open.Album?.Id == selectedAlbum)
                returnTo();
            else if (open is not null)
                CloseEntry();
            else
                returnTo();
        };
        // Options opens «Más…» on an entry, and goes between the sections and the cards in the library.
        _viewOptions = _ =>
        {
            if (open is not null)
            {
                if (more.Visible)
                    CloseMore();
                else
                    OpenMore(song: tracks.HasFocus() && SelectedSong() is not null);
            }
            else if (filters.GetChildren().OfType<Control>().Any(control => control.HasFocus()) || header.GetChildren().OfType<Control>().Any(control => control.HasFocus()) || nothing)
                FocusMain();
            else
                tabs[tab].GrabFocus();
        };
        _interfaceShortcut = false;

        SetView(_musicListView, refresh: false);
        PrismChoice.MoreText = T("Más…", "More…");
        ShowSection(tab, focus: false);
        if (selectedAlbum != 0 && entries.FirstOrDefault(entry => entry.Album?.Id == selectedAlbum
            || entry.Versions?.Any(version => version.Id == selectedAlbum) == true) is { } wanted)
            OpenEntry(wanted.Versions?.FirstOrDefault(version => version.Id == selectedAlbum) is { } version ? wanted with { Album = version, Title = version.Title } : wanted);
        else if (selectedAlbum != 0 && _database.Music.Album(selectedAlbum) is { } other)
            OpenEntry(new MusicEntry(MusicEntryKind.Album, $"album:{other.Id}", other.Title, other.Artist, other));
        else
            FocusMain();
        return;

        // What is on show: the library (or its two ways to begin) or the open entry.
        void Arrange()
        {
            page.Visible = open is null;
            detail.Visible = open is not null;
            emptyPage.Visible = nothing;
            filters.Visible = gridPage.Visible = !nothing;
            preview.Visible = !nothing && !_musicListView && previewed is not null;
            listHeaderInset.Visible = _musicListView && entries.Count > 0;
            bar.Visible = !nothing || _music.Active;
        }

        // The library is gone through by rows: the header, the stage, the filters, the entries and the foot. An open
        // entry has its actions, its tabs and their page, with the sleeve's buttons on the left.
        void WireMusicFocus() => Callable.From(() =>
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
            static List<Control> Usable(Node parent) => parent.GetChildren().OfType<Control>()
                .Where(control => control.Visible && control.FocusMode != FocusModeEnum.None && control is not BaseButton { Disabled: true }).ToList();
            var bottom = Usable(back.GetParent()).Where(control => control == back)
                .Concat(bar.Visible ? bar.FindChildren("*", "Button", owned: false).OfType<Control>() : []).ToList();
            Row(bottom);
            // The foot is the last row: down stays put instead of jumping sideways.
            foreach (var control in bottom)
                Link(control, Godot.Side.Bottom, control);
            if (open is null)
            {
                var heads = Usable(header);
                Row(heads);
                var filterRow = Usable(filters);
                Row(filterRow);
                var previewRow = preview.Visible ? Usable(previewActions) : [];
                Row(previewRow);
                var begin = Usable(emptyActions);
                Row(begin);
                foreach (var control in heads)
                    Link(control, Godot.Side.Top, control);
                if (nothing)
                {
                    foreach (var control in heads)
                        Link(control, Godot.Side.Bottom, begin[0]);
                    foreach (var control in begin)
                    {
                        Link(control, Godot.Side.Top, heads[0]);
                        Link(control, Godot.Side.Bottom, back);
                    }
                    foreach (var control in bottom)
                        Link(control, Godot.Side.Top, begin[0]);
                    return;
                }
                var sectionTab = tabs[tab];
                Control current = previewedIndex >= 0 && previewedIndex < cards.Count ? cards[previewedIndex] : cards.FirstOrDefault() ?? (Control)sectionTab;
                foreach (var control in heads)
                    Link(control, Godot.Side.Bottom, previewRow.FirstOrDefault() ?? sectionTab);
                foreach (var control in previewRow)
                {
                    Link(control, Godot.Side.Top, heads[0]);
                    Link(control, Godot.Side.Bottom, sectionTab);
                }
                foreach (var control in filterRow)
                {
                    Link(control, Godot.Side.Top, previewRow.FirstOrDefault() ?? heads[0]);
                    Link(control, Godot.Side.Bottom, cards.Count > 0 ? current : back);
                }
                int columns = Math.Max(1, grid.Columns);
                for (int index = 0; index < cards.Count; index++)
                {
                    var card = cards[index];
                    Link(card, Godot.Side.Left, index % columns == 0 ? card : cards[index - 1]);
                    Link(card, Godot.Side.Right, index % columns == columns - 1 || index == cards.Count - 1 ? card : cards[index + 1]);
                    Link(card, Godot.Side.Top, index < columns ? sectionTab : cards[index - columns]);
                    // A shorter last row is reached at its end.
                    bool last = index / columns == (cards.Count - 1) / columns;
                    Link(card, Godot.Side.Bottom, last ? back : cards[Math.Min(index + columns, cards.Count - 1)]);
                }
                foreach (var control in bottom)
                    Link(control, Godot.Side.Top, current);
                return;
            }
            var actionRow = Usable(actions);
            Row(actionRow);
            var tabRow = Usable(detailTabs);
            Row(tabRow);
            var side = Usable(sleeveActions);
            var currentTab = tabRow.FirstOrDefault(control => control is Button { ButtonPressed: true }) ?? tabRow.FirstOrDefault() ?? (Control)play;
            Control pageFirst = currentTab;
            if (tracks.Visible)
                pageFirst = tracks;
            else if (infoPage.Visible)
                pageFirst = infoTitle;
            else if (artPage.Visible && artPage.FindChildren("*", "Button", owned: false).OfType<Button>().FirstOrDefault() is { } firstArt)
                pageFirst = firstArt;
            else if (versions.Visible && versions.GetChildren().OfType<Button>().FirstOrDefault() is { } firstVersion)
                pageFirst = firstVersion;
            foreach (var control in actionRow)
            {
                Link(control, Godot.Side.Top, control);
                Link(control, Godot.Side.Bottom, currentTab);
            }
            if (actionRow.Count > 0)
                Link(actionRow[0], Godot.Side.Left, side.FirstOrDefault() ?? actionRow[0]);
            for (int index = 0; index < side.Count; index++)
            {
                Link(side[index], Godot.Side.Left, side[index]);
                Link(side[index], Godot.Side.Right, actionRow.FirstOrDefault() ?? currentTab);
                Link(side[index], Godot.Side.Top, side[Math.Max(0, index - 1)]);
                Link(side[index], Godot.Side.Bottom, index + 1 < side.Count ? side[index + 1] : back);
            }
            foreach (var control in tabRow)
            {
                Link(control, Godot.Side.Top, actionRow.FirstOrDefault() ?? control);
                Link(control, Godot.Side.Bottom, pageFirst);
            }
            Link(tracks, Godot.Side.Top, currentTab);
            Link(tracks, Godot.Side.Left, side.FirstOrDefault() ?? tracks);
            Link(tracks, Godot.Side.Right, tracks);
            Link(tracks, Godot.Side.Bottom, bottom[0]);
            Control pageLast = infoPage.Visible ? infoSave : pageFirst;
            foreach (var control in bottom)
                Link(control, Godot.Side.Top, pageLast);
            Link(infoSave, Godot.Side.Bottom, back);
            var versionButtons = versions.GetChildren().OfType<Button>().ToList();
            for (int index = 0; index < versionButtons.Count; index++)
            {
                Link(versionButtons[index], Godot.Side.Top, index == 0 ? currentTab : versionButtons[index - 1]);
                Link(versionButtons[index], Godot.Side.Bottom, index == versionButtons.Count - 1 ? back : versionButtons[index + 1]);
            }
            var artButtons = artPage.FindChildren("*", "Button", owned: false).OfType<Button>().ToList();
            Row([.. artButtons]);
            foreach (var button in artButtons)
            {
                Link(button, Godot.Side.Top, currentTab);
                Link(button, Godot.Side.Bottom, back);
            }
            var moreRows = moreColumn.GetChildren().OfType<Button>().Where(button => button.Visible).ToList();
            for (int index = 0; index < moreRows.Count; index++)
            {
                Link(moreRows[index], Godot.Side.Top, moreRows[(index + moreRows.Count - 1) % moreRows.Count]);
                Link(moreRows[index], Godot.Side.Bottom, moreRows[(index + 1) % moreRows.Count]);
                Link(moreRows[index], Godot.Side.Left, moreRows[index]);
                Link(moreRows[index], Godot.Side.Right, moreRows[index]);
            }
        }).CallDeferred();

        void FocusMain()
        {
            if (open is not null)
                play.GrabFocus();
            else if (nothing)
                emptyFolder.GrabFocus();
            else if (cards.Count > 0)
                cards[Math.Clamp(previewedIndex, 0, cards.Count - 1)].GrabFocus();
            else
                tabs[tab].GrabFocus();
        }

        void SetView(bool list, bool refresh = true)
        {
            _musicListView = list;
            ui.MarkChip(gridView, !list);
            ui.MarkChip(listView, list);
            grid.Columns = list ? 1 : GridColumns();
            grid.AddThemeConstantOverride("v_separation", ui.Pi(list ? 10 : 16));
            if (!refresh)
                return;
            RefreshGrid();
            (list ? listView : gridView).GrabFocus();
        }

        void ShowSection(MusicTab section, bool focus = true)
        {
            tab = section;
            foreach (var (key, button) in tabs)
            {
                button.SetPressedNoSignal(key == section);
                ui.MarkChip(button, key == section);
            }
            open = null;
            CloseMore(focusButton: false);
            status.Text = "";
            previewedIndex = 0;
            RefreshGrid();
            if (focus)
                FocusMain();
        }

        void RefreshGrid()
        {
            favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
            favoriteTracks = _database.Music.FavoriteTracks(profileId);
            streaming = _database.Music.StreamingTracksByAlbum();
            entries.Clear();
            string text = search.Text.Trim();
            MusicEntry AlbumEntry(MusicAlbum album) => new(MusicEntryKind.Album, $"album:{album.Id}", album.Title,
                album.Artist.Length > 0 ? album.Artist : MusicKindName(album.Kind), album);
            MusicEntry PlaylistEntry(MusicPlaylist playlist) => new(MusicEntryKind.Playlist, $"playlist:{playlist.Id}", playlist.Name,
                SongCount(playlist.TrackCount), Playlist: playlist);
            // The soundtracks of one game share a card where the first of them stands.
            IEnumerable<MusicEntry> SoundtrackEntries(IEnumerable<MusicAlbum> albums)
            {
                var list = albums.ToList();
                var groups = list.Where(album => album.GameKey is not null).GroupBy(album => album.GameKey!)
                    .Where(group => group.Count() > 1).ToDictionary(group => group.Key, group => group.OrderBy(album => album.Id).ToArray());
                var done = new HashSet<string>(StringComparer.Ordinal);
                foreach (var album in list)
                {
                    if (album.GameKey is not { } key || !groups.TryGetValue(key, out var group))
                    {
                        yield return AlbumEntry(album);
                        continue;
                    }
                    if (!done.Add(key))
                        continue;
                    string platforms = string.Join(", ", group.Select(version => version.GamePlatform).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase));
                    yield return new MusicEntry(MusicEntryKind.Album, $"game:{key}", group[0].GameTitle!,
                        T($"{group.Length} versiones", $"{group.Length} versions") + (platforms.Length > 0 ? " · " + platforms : ""), group[0], Versions: group);
                }
            }
            IEnumerable<MusicAlbum> Sorted(IEnumerable<MusicAlbum> albums) => _musicSort switch
            {
                0 => albums.OrderByDescending(album => album.Id),
                1 => albums.OrderBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase),
                2 => albums.OrderBy(album => album.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase),
                _ => albums.OrderByDescending(album => album.Year, StringComparer.Ordinal).ThenBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
            };
            var all = _database.Music.Albums(null, text);
            var kept = all.Where(album => (!_musicOnlyFavorites || favoriteAlbums.Contains(album.Id)) && (!_musicOnlyOffline || streaming.GetValueOrDefault(album.Id) == 0)).ToList();
            var albumEntries = Sorted(kept.Where(album => album.Section == MusicSection.Albums)).Select(AlbumEntry).ToList();
            var soundtrackEntries = SoundtrackEntries(Sorted(kept.Where(album => album.Section == MusicSection.Soundtracks))).ToList();
            var playlistEntries = new List<MusicEntry>();
            if (!_musicOnlyOffline && !_musicOnlyFavorites && text.Length == 0)
            {
                // The automatic playlists come first and are always there, like the user's own.
                playlistEntries.Add(new MusicEntry(MusicEntryKind.FavoriteSongs, "favorites", T("Canciones favoritas", "Favourite songs"),
                    T("Automática", "Automatic") + " · " + SongCount(favoriteTracks.Count)));
                int downloaded = _database.Music.DownloadedTracks().Count;
                playlistEntries.Add(new MusicEntry(MusicEntryKind.Downloaded, "downloaded", T("Descargadas", "Downloaded"),
                    T("Automática", "Automatic") + " · " + SongCount(downloaded)));
            }
            else if (_musicOnlyFavorites && !_musicOnlyOffline && text.Length == 0 && favoriteTracks.Count > 0)
                playlistEntries.Add(new MusicEntry(MusicEntryKind.FavoriteSongs, "favorites", T("Canciones favoritas", "Favourite songs"),
                    T("Automática", "Automatic") + " · " + SongCount(favoriteTracks.Count)));
            if (!_musicOnlyOffline && !_musicOnlyFavorites)
                playlistEntries.AddRange(_database.Music.Playlists(profileId)
                    .Where(playlist => text.Length == 0 || playlist.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)).Select(PlaylistEntry));
            MusicEntry? songs = null;
            if (text.Length > 0 && _database.Music.SearchTracks(text).Count is int count and > 0)
                songs = new MusicEntry(MusicEntryKind.Songs, "songs", T("Canciones", "Songs"), T($"{count} coincidencia(s) con «{text}»", $"{count} match(es) for \"{text}\""));
            switch (tab)
            {
                case MusicTab.Albums:
                    entries.AddRange(albumEntries);
                    break;
                case MusicTab.Soundtracks:
                    entries.AddRange(soundtrackEntries);
                    break;
                case MusicTab.Playlists:
                    entries.AddRange(playlistEntries);
                    break;
                default:
                    if (songs is not null)
                        entries.Add(songs);
                    var mixed = albumEntries.Concat(soundtrackEntries).ToList();
                    entries.AddRange(_musicSort switch
                    {
                        0 => mixed.OrderByDescending(entry => entry.Album!.Id),
                        1 => mixed.OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase),
                        2 => mixed.OrderBy(entry => entry.Album!.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase),
                        _ => mixed.OrderByDescending(entry => entry.Album!.Year, StringComparer.Ordinal).ThenBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
                    });
                    entries.AddRange(playlistEntries.Where(entry => entry.Kind == MusicEntryKind.Playlist));
                    break;
            }
            tabs[MusicTab.All].Text = $"{T("Todo", "All")} · {albumEntries.Count + soundtrackEntries.Count + playlistEntries.Count(entry => entry.Kind == MusicEntryKind.Playlist)}";
            tabs[MusicTab.Albums].Text = $"{T("Álbumes", "Albums")} · {albumEntries.Count}";
            tabs[MusicTab.Soundtracks].Text = $"{T("Bandas sonoras", "Soundtracks")} · {soundtrackEntries.Count}";
            tabs[MusicTab.Playlists].Text = $"{T("Playlists", "Playlists")} · {playlistEntries.Count}";
            sort.Text = _musicSort switch
            {
                0 => T("Recientes", "Recent"),
                1 => T("Título", "Title"),
                2 => T("Artista", "Artist"),
                _ => T("Año", "Year")
            };
            sort.TooltipText = T("Cambiar el orden", "Change the order");
            var everything = text.Length == 0 && !_musicOnlyFavorites && !_musicOnlyOffline ? all : _database.Music.Albums();
            long totalTracks = everything.Sum(album => (long)album.TrackCount), totalTime = everything.Sum(album => album.DurationMs);
            int playlistCount = _database.Music.Playlists(profileId).Count;
            nothing = everything.Count == 0 && playlistCount == 0;
            summary.Text = totalTracks == 0 ? T("Sin canciones", "No songs")
                : string.Join(" · ", new[] { SongCount((int)totalTracks), totalTime > 0 ? LongMusicTime(totalTime) : "" }.Where(part => part.Length > 0));

            Empty(grid);
            cards.Clear();
            if (!_musicListView)
            {
                grid.Columns = GridColumns();
                shownSide = CardSide();
            }
            for (int index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                int at = index;
                var card = _musicListView ? MusicEntryRow(ui, entry, index, streaming, favoriteAlbums) : MusicEntryCard(ui, entry, index, shownSide, streaming, favoriteAlbums);
                card.Pressed += () => OpenEntry(entry);
                card.FocusEntered += () => ShowPreview(entry, at);
                card.MouseEntered += () => ShowPreview(entry, at);
                grid.AddChild(card);
                cards.Add(card);
            }
            emptySection.Text = entries.Count > 0 ? "" : text.Length > 0 || _musicOnlyFavorites || _musicOnlyOffline
                ? T("Nada coincide con la búsqueda o los filtros.", "Nothing matches the search or the filters.")
                : T("Aún no hay música aquí. Añádela con «Importar».", "No music here yet. Add it with \"Import\".");
            emptySection.Visible = emptySection.Text.Length > 0;
            if (entries.Count > 0)
                ShowPreview(entries[Math.Clamp(previewedIndex, 0, entries.Count - 1)], Math.Clamp(previewedIndex, 0, entries.Count - 1));
            else
                ShowPreview(null, -1);
            Arrange();
            WireMusicFocus();
        }

        // The stage shows the entry under the selection: its sleeve, data, first songs and a way to play it without opening it.
        void ShowPreview(MusicEntry? entry, int index)
        {
            previewed = entry;
            previewedIndex = index;
            for (int at = 0; at < cards.Count; at++)
                MarkMusicEntry(ui, cards[at], at == index, _musicListView);
            preview.Visible = !nothing && !_musicListView && entry is not null;
            if (entry is null || _musicListView)
                return;
            var art = MusicEntryArt(entry);
            previewArt.Cover.Texture = art;
            previewArt.SetLabel(ToColor(MusicPalette(entry.Key, art).Accent, 1));
            previewArt.SetRecord(MusicRecordArt(entry));
            var songs = EntryTracks(entry);
            previewKind.Text = EntryKind(entry);
            previewTitle.Text = previewTitle.TooltipText = entry.Title;
            previewFacts.Text = previewFacts.TooltipText = entry.Album is { } album
                ? string.Join(" · ", new[] { album.Artist, album.Year, SongCount(album.TrackCount), MusicTime(album.DurationMs) }.Where(value => value.Length > 0))
                : string.Join(" · ", new[] { SongCount(songs.Count), songs.Count > 0 ? MusicTime(songs.Sum(song => song.DurationMs)) : "" }.Where(value => value.Length > 0));
            previewPlay.Disabled = previewShuffle.Disabled = songs.Count == 0;
            previewFavorite.Visible = entry.Album is not null;
            if (entry.Album is { } liked)
                ShowHeart(previewFavorite, favoriteAlbums.Contains(liked.Id));
            Empty(previewSongs);
            int playing = songs.ToList().FindIndex(song => song.Id == _music.Track?.Id);
            for (int at = 0; at < Math.Min(6, songs.Count); at++)
            {
                bool on = at == (playing is >= 0 and < 6 ? playing : 0);
                var place = ui.Panel(on ? ui.Picked : Colors.Transparent, 12, 0, null, 14, 0);
                place.CustomMinimumSize = ui.V(0, 50);
                previewSongs.AddChild(place);
                var line = ui.Row(16);
                place.AddChild(line);
                var number = ui.Label((at + 1).ToString(), 18, 700, ui.Bar, 25, align: HorizontalAlignment.Right);
                number.CustomMinimumSize = ui.V(22, 0);
                line.AddChild(number);
                line.AddChild(ui.Label(songs[at].Title, 18, on ? 700 : 400, null, 25, cut: true));
                line.AddChild(ui.Label(MusicTime(songs[at].DurationMs), 18, on ? 700 : 400, ui.Soft, 25));
            }
        }

        void ShowHeart(Button button, bool on)
        {
            button.Icon = UniversalIcons.Get(on ? "heart" : "heart-line", ui.Pi(24));
            button.TooltipText = button.AccessibilityName = on ? T("Quitar de favoritos", "Unfavourite") : T("Favorito", "Favourite");
        }

        string EntryKind(MusicEntry entry) => entry.Kind switch
        {
            MusicEntryKind.Album when entry.Album is { } album => MusicKindName(album.Kind) + (album.GamePlatform is { Length: > 0 } platform ? " · " + platform : ""),
            MusicEntryKind.Playlist => T("Playlist", "Playlist"),
            MusicEntryKind.FavoriteSongs or MusicEntryKind.Downloaded => T("Playlist automática", "Automatic playlist"),
            _ => T("Búsqueda", "Search")
        };

        IReadOnlyList<MusicTrack> EntryTracks(MusicEntry entry) => entry.Kind switch
        {
            MusicEntryKind.Album when entry.Album is { } album => _database.Music.Tracks(album.Id),
            MusicEntryKind.Playlist when entry.Playlist is { } playlist => _database.Music.PlaylistTracks(playlist.Id),
            MusicEntryKind.FavoriteSongs => _database.Music.TracksById(favoriteTracks).Values.OrderBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToArray(),
            MusicEntryKind.Downloaded => _database.Music.DownloadedTracks(),
            _ => _database.Music.SearchTracks(search.Text.Trim())
        };

        void PlayEntry(MusicEntry? entry, bool shuffle)
        {
            if (entry is null || EntryTracks(entry) is not { Count: > 0 } songs)
                return;
            if (shuffle && !_music.Queue.Shuffle)
                _music.SetShuffle(true);
            _music.Play(songs.Select(item => item.Id).ToArray(), shuffle ? Random.Shared.Next(songs.Count) : 0);
            status.Text = _music.Error is null ? "" : T("No se pudo reproducir el archivo; se pasa al siguiente.", "The file could not be played; moving to the next one.");
        }

        void OpenKey(string key, int page = 0)
        {
            if (entries.FirstOrDefault(entry => entry.Key == key) is { } entry)
                OpenEntry(entry, page: page);
        }

        void OpenEntry(MusicEntry entry, int track = 0, int page = 0)
        {
            favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
            favoriteTracks = _database.Music.FavoriteTracks(profileId);
            // An album or playlist may have changed (renamed, new image, songs): read it again.
            if (entry.Album is { } stale && _database.Music.Album(stale.Id) is { } fresh)
                entry = entry with { Album = fresh, Title = fresh.Title };
            if (entry.Playlist is { } old && _database.Music.Playlists(profileId).FirstOrDefault(item => item.Id == old.Id) is { } current)
                entry = entry with { Playlist = current, Title = current.Name };
            CloseMore(focusButton: false);
            open = entry;
            Arrange();
            status.Text = "";
            title.Text = title.TooltipText = entry.Title;
            var art = MusicEntryArt(entry);
            sleeve.Cover.Texture = art;
            sleeve.SetLabel(ToColor(MusicPalette(entry.Key, art).Accent, 1));
            sleeve.SetRecord(MusicRecordArt(entry));
            kindLabel.Text = EntryKind(entry);
            shown = EntryTracks(entry);
            facts.Text = entry.Album is { } album
                ? string.Join(" · ", new[] { album.Artist, album.Year, album.Genre, SongCount(album.TrackCount), MusicTime(album.DurationMs) }.Where(value => value.Length > 0))
                : string.Join(" · ", new[] { SongCount(shown.Count), shown.Count > 0 ? MusicTime(shown.Sum(item => item.DurationMs)) : "",
                    entry.Kind switch
                    {
                        MusicEntryKind.Playlist => T("Cada canción cuenta en su sección original.", "Each song counts in its original section."),
                        MusicEntryKind.FavoriteSongs => T("Se actualiza sola con tus canciones favoritas.", "Updates by itself with your favourite songs."),
                        MusicEntryKind.Downloaded => T("Se actualiza sola con las canciones descargadas.", "Updates by itself with the downloaded songs."),
                        _ => ""
                    } }.Where(value => value.Length > 0));
            int online = shown.Count(item => !MusicStore.IsOffline(item));
            offline.Text = shown.Count == 0 ? "" : online == 0
                ? T("· Disponible sin conexión", "· Available offline")
                : online == shown.Count ? T("· Se reproduce en línea", "· Plays online")
                : T($"· {shown.Count - online} de {shown.Count} canciones disponibles sin conexión", $"· {shown.Count - online} of {shown.Count} songs available offline");
            inspect.Visible = entry.Album is not null;
            goToGame.Visible = entry.Album is { } soundtrack && GameOf(soundtrack) is not null;
            infoTab.Visible = entry.Kind is MusicEntryKind.Album or MusicEntryKind.Playlist;
            artTab.Visible = entry.Kind is MusicEntryKind.Album or MusicEntryKind.Playlist;
            versionsTab.Visible = entry.Versions is { Count: > 1 };
            FillInfo(entry);
            FillArt(entry);
            FillVersions(entry);
            FillTracks(track);
            int wanted = page switch { 1 when infoTab.Visible => 1, 2 when artTab.Visible => 2, 3 when versionsTab.Visible => 3, _ => 0 };
            ShowDetailPage(wanted, focus: false);
            UpdateActions();
            play.GrabFocus();
        }

        void ShowDetailPage(int index, bool focus = true)
        {
            var buttons = new[] { songsTab, infoTab, artTab, versionsTab };
            for (int at = 0; at < buttons.Length; at++)
            {
                buttons[at].SetPressedNoSignal(at == index);
                ui.MarkChip(buttons[at], at == index);
            }
            tracks.Visible = index == 0;
            infoPage.Visible = infoRoom.Visible = index == 1;
            artPage.Visible = index == 2;
            versions.Visible = index == 3;
            infoStatus.Text = "";
            WireMusicFocus();
            if (focus)
                buttons[index].GrabFocus();
        }

        void FillInfo(MusicEntry entry)
        {
            bool album = entry.Album is not null;
            foreach (var field in new[] { infoArtist, infoYear, infoGenre, infoGame, infoPlatform })
                field.GetParent<Control>().Visible = album;
            infoKind.Visible = album;
            infoTitle.GetParent().GetChild<Label>(0).Text = album ? T("Título", "Title") : T("Nombre", "Name");
            if (entry.Album is { } item)
            {
                infoTitle.Text = item.Title;
                infoArtist.Text = item.Artist;
                infoYear.Text = item.Year;
                infoGenre.Text = item.Genre;
                infoGame.Text = item.GameTitle ?? "";
                infoPlatform.Text = item.GamePlatform ?? "";
                infoKind.Select((int)item.Kind);
            }
            else if (entry.Playlist is { } playlist)
                infoTitle.Text = playlist.Name;
        }

        void SaveInfo()
        {
            try
            {
                if (open?.Album is { } album)
                {
                    _database.Music.UpdateAlbum(album.Id, infoTitle.Text, infoArtist.Text, infoYear.Text, infoGenre.Text, (MusicKind)infoKind.Selected);
                    _database.Music.SetGame(album.Id, infoGame.Text, infoPlatform.Text);
                    PlayingAlbumChanged(album.Id);
                }
                else if (open?.Playlist is { } playlist)
                    _database.Music.RenamePlaylist(profileId, playlist.Id, infoTitle.Text);
                else
                    return;
            }
            catch (InvalidPlaylistNameException error)
            {
                infoStatus.Text = PlaylistNameError(error.Message);
                return;
            }
            catch (ArgumentException)
            {
                infoStatus.Text = T("Escribe un título.", "Enter a title.");
                return;
            }
            Reopen(Math.Max(0, SelectedTrack()), page: 1);
            infoStatus.Text = T("Guardado.", "Saved.");
            infoSave.GrabFocus();
        }

        void FillArt(MusicEntry entry)
        {
            Empty(artPage);
            void Tile(string name, string caption, Texture2D? texture, string note, bool round, Action change)
            {
                var tile = ui.Panel(ui.Card, 18, 2, ui.EdgeLow, 18, 18);
                tile.Name = name;
                SetWide(tile);
                artPage.AddChild(tile);
                var column = ui.Column(4);
                tile.AddChild(column);
                var place = ui.Panel(ui.PanelMid, 14);
                place.CustomMinimumSize = ui.V(0, 270);
                column.AddChild(place);
                var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
                place.AddChild(center);
                if (round)
                {
                    var disc = MusicSleeve(name + "Disc", ui.Pi(246), ui.Pi(246), 0, 0, discOnly: true);
                    disc.SetLabel(texture is null ? ToColor(MusicPalette(entry.Key, MusicEntryArt(entry)).Accent, 1) : Colors.Transparent);
                    if (texture is not null)
                        disc.Cover.Texture = texture;
                    center.AddChild(disc.Root);
                }
                else if (texture is not null)
                    center.AddChild(new PrismPicture(ui, texture, 246, 246, 10));
                else
                    center.AddChild(ui.Icon("image", 72, ui.Bar));
                column.AddChild(ui.Gap(8));
                column.AddChild(ui.Label(caption, 20, 700, line: 28));
                column.AddChild(ui.Label(note, 17, 400, ui.Dim, 24, cut: true));
                column.AddChild(ui.Gap(8));
                var button = ui.Button(name + "Change", T("Cambiar", "Change"), "image", height: 50, size: 19);
                button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
                button.Pressed += change;
                column.AddChild(button);
            }
            Texture2D? Load(string? path) => path is null ? null : LoadGridMedia(path, reduceMotion: true)?.Frames[0];
            string chosen = T("Elegida por ti", "Chosen by you"), none = T("Sin imagen", "No image");
            if (entry.Album is { } album)
            {
                void Images() => ShowAlbumResources(musicContext, album, GetViewport().GuiGetFocusOwner() as Button ?? moreButton);
                Tile("MusicArtCover", T("Portada", "Front cover"), Load(album.Cover), album.Cover is null ? none : chosen, false, Images);
                Tile("MusicArtBack", T("Contraportada", "Back cover"), Load(album.Back), album.Back is null ? none : chosen, false, Images);
                Tile("MusicArtVinyl", T("Vinilo", "Record"), Load(album.Vinyl), album.Vinyl is null ? T("Etiqueta creada con la portada", "Label made from the cover") : chosen, true, Images);
            }
            else if (entry.Playlist is { } playlist)
            {
                Tile("MusicArtPlaylist", T("Imagen", "Image"), MusicEntryArt(entry), playlist.Image is null ? T("Creada con sus portadas", "Made from its covers") : chosen, false,
                    () => ShowPlaylistImage(profileId, moreButton, playlist, () => { RefreshGrid(); OpenKey($"playlist:{playlist.Id}", 2); }));
                artPage.AddChild(PrismUi.Spring());
                artPage.AddChild(PrismUi.Spring());
            }
        }

        void FillVersions(MusicEntry entry)
        {
            Empty(versions);
            if (entry.Versions is not { Count: > 1 } list)
                return;
            versions.AddChild(ui.Label(T("La misma banda sonora en otras consolas o ediciones.", "The same soundtrack on other consoles or releases."), 19, 400, ui.Soft, 27));
            for (int index = 0; index < list.Count; index++)
            {
                var version = list[index];
                bool current = version.Id == entry.Album?.Id;
                string name = version.GamePlatform is { Length: > 0 } platform ? platform : version.Title;
                string about = string.Join(" · ", new[] { version.Year, SongCount(version.TrackCount) }.Where(part => part.Length > 0));
                var row = new PrismCard($"MusicVersion{index}", ui.Ph(102)) { AccessibilityName = $"{name} · {about}", TooltipText = version.Title };
                row.Pad(ui, 18, 12, 18, 12);
                ui.Paint(row, current ? ui.Picked : ui.Card, current ? ui.Main : ui.EdgeLow, ui.Text, 16);
                var line = ui.Row(16);
                row.Content.AddChild(line);
                line.AddChild(new PrismPicture(ui, MusicEntryArt(entry with { Album = version }), 74, 74, 10) { SizeFlagsVertical = SizeFlags.ShrinkCenter });
                line.AddChild(ui.Two(name, about));
                if (current)
                    line.AddChild(ui.Label(T("La que ves", "The one on show"), 17, 700, ui.Soft, 24));
                row.Pressed += () =>
                {
                    string own = row.Name;
                    OpenEntry(entry with { Album = version, Title = version.Title }, page: 3);
                    versions.GetChildren().OfType<Button>().FirstOrDefault(other => other.Name == own)?.GrabFocus();
                };
                versions.AddChild(row);
            }
        }

        void FillTracks(int track)
        {
            tracks.Clear();
            var root = tracks.CreateItem();
            bool showDisc = shown.Select(item => item.Disc).Distinct().Count() > 1;
            bool mixed = open?.Kind != MusicEntryKind.Album;
            var albums = mixed ? shown.Select(item => item.AlbumId).Distinct().ToDictionary(id => id, id => _database.Music.Album(id)) : [];
            string albumArtist = open?.Album?.Artist ?? "";
            // The artist has a column when the songs do not all share the one said above.
            bool artists = mixed || shown.Any(item => item.Artist.Length > 0 && item.Artist != albumArtist);
            tracks.SetColumnExpand(2, artists);
            tracks.SetColumnCustomMinimumWidth(2, artists ? ui.Pi(160) : 1);
            var check = UniversalIcons.Get("offline", ui.Pi(20));
            var cloud = UniversalIcons.Get("cloud", ui.Pi(20));
            var bold = PrismUi.Face(700);
            for (int index = 0; index < shown.Count; index++)
            {
                var item = shown[index];
                var row = tracks.CreateItem(root);
                row.SetMetadata(0, index);
                bool playing = _music.Track?.Id == item.Id;
                row.SetMetadata(1, !mixed && item.Number > 0 ? (showDisc ? $"{item.Disc}-{item.Number:00}" : item.Number.ToString()) : (index + 1).ToString());
                row.SetText(0, playing ? "" : row.GetMetadata(1).AsString());
                row.SetTextAlignment(0, HorizontalAlignment.Right);
                row.SetCustomFont(0, bold);
                row.SetCustomColor(0, playing ? ui.Main : ui.Bar);
                string from = mixed && albums.GetValueOrDefault(item.AlbumId) is { } album ? album.Title : "";
                row.SetText(1, item.Title);
                row.SetTooltipText(1, item.Title);
                if (playing)
                {
                    row.SetCustomFont(1, bold);
                    row.SetCustomColor(1, ui.Main);
                }
                string artist = item.Artist.Length > 0 ? item.Artist : albumArtist;
                if (artists)
                {
                    row.SetText(2, mixed && from.Length > 0 ? (artist.Length > 0 ? $"{artist} · {from}" : from) : artist);
                    row.SetCustomColor(2, ui.Dim);
                }
                bool liked = favoriteTracks.Contains(item.Id);
                row.AddButton(3, UniversalIcons.Get(liked ? "heart" : "heart-line", ui.Pi(20)), 0, false, liked ? T("Quitar de favoritos", "Unfavourite") : T("Canción favorita", "Favourite song"));
                row.SetButtonColor(3, 0, liked ? ui.Text : ui.Text with { A = 0.25f });
                bool local = MusicStore.IsOffline(item);
                row.SetIcon(4, local ? check : cloud);
                row.SetIconModulate(4, ui.Bar);
                row.SetTooltipText(4, local ? T("Disponible sin conexión", "Available offline") : T("En línea (YouTube)", "Online (YouTube)"));
                row.SetText(5, MusicTime(item.DurationMs));
                row.SetTextAlignment(5, HorizontalAlignment.Right);
                row.SetCustomColor(5, ui.Soft);
            }
            if (root.GetChildCount() > 0)
            {
                var chosen = root.GetChild(Math.Clamp(track, 0, root.GetChildCount() - 1));
                chosen.Select(0);
                tracks.ScrollToItem(chosen);
            }
        }

        // Another song sounds: only its marks change, not the list nor what is selected.
        void MarkPlaying()
        {
            foreach (var row in tracks.GetRoot()?.GetChildren() ?? [])
            {
                int index = row.GetMetadata(0).AsInt32();
                bool playing = index < shown.Count && shown[index].Id == _music.Track?.Id;
                row.SetText(0, playing ? "" : row.GetMetadata(1).AsString());
                if (playing)
                {
                    row.SetCustomFont(1, PrismUi.Face(700));
                    row.SetCustomColor(1, ui.Main);
                }
                else
                {
                    row.SetCustomFont(1, null);
                    row.ClearCustomColor(1);
                }
            }
        }

        int SelectedTrack() => tracks.GetSelected() is { } item ? item.GetMetadata(0).AsInt32() : -1;

        MusicTrack? SelectedSong() => SelectedTrack() is int index and >= 0 && index < shown.Count ? shown[index] : null;

        void Reopen(int track = 0, int page = -1)
        {
            if (open is { } entry)
            {
                bool listFocused = tracks.HasFocus();
                int currentPage = page >= 0 ? page : infoPage.Visible ? 1 : artPage.Visible ? 2 : versions.Visible ? 3 : 0;
                RefreshGrid();
                var again = entries.FirstOrDefault(item => item.Key == entry.Key) ?? entry;
                // A game's card keeps showing the version that was open.
                if (again.Versions?.FirstOrDefault(version => version.Id == entry.Album?.Id) is { } version)
                    again = again with { Album = version, Title = version.Title };
                // Refreshing after a change keeps the message that reports it (a download, a removal).
                string message = status.Text;
                OpenEntry(again, track, currentPage);
                status.Text = message;
                if (listFocused)
                    tracks.GrabFocus();
            }
            else
                RefreshGrid();
        }

        void CloseEntry()
        {
            string? key = open?.Key;
            open = null;
            CloseMore(focusButton: false);
            status.Text = "";
            RefreshGrid();
            int index = entries.FindIndex(entry => entry.Key == key);
            if (index >= 0)
            {
                ShowPreview(entries[index], index);
                cards[index].GrabFocus();
            }
            else
                FocusMain();
        }

        void OpenMore(bool song = false)
        {
            if (open is null || song && SelectedSong() is null)
                return;
            ofSong = song;
            UpdateActions();
            more.Visible = moreShade.Visible = true;
            more.ResetSize();
            // Positions are of the board, whatever the stage's scale is.
            var under = board.GetGlobalTransform().AffineInverse() * moreButton.GetGlobalTransform().Origin + new Vector2(0, moreButton.Size.Y + ui.Px(26));
            var size = more.GetCombinedMinimumSize();
            // Those of a song, beside it, over the end of its line.
            if (song && tracks.GetSelected() is { } row)
            {
                var area = tracks.GetItemAreaRect(row);
                if (tracks.GetItemAtPosition(area.GetCenter()) != row)
                    area.Position -= tracks.GetScroll();
                under = board.GetGlobalTransform().AffineInverse() * (tracks.GetGlobalTransform() * new Vector2(tracks.Size.X, area.End.Y)) - new Vector2(size.X + ui.Px(120), 0);
            }
            more.Position = new Vector2(Math.Min(under.X, Math.Max(0, board.Size.X - size.X - ui.Px(20))), Math.Min(under.Y, Math.Max(0, board.Size.Y - size.Y - ui.Px(20))));
            WireMusicFocus();
            moreColumn.GetChildren().OfType<Button>().FirstOrDefault(button => button.Visible)?.GrabFocus();
        }

        void CloseMore(bool focusButton = true)
        {
            if (!IsInstanceValid(more) || !more.Visible)
                return;
            more.Visible = moreShade.Visible = false;
            if (focusButton)
                (ofSong ? tracks : (Control)moreButton).GrabFocus();
        }

        void UpdateActions()
        {
            if (!IsInstanceValid(actions))
                return;
            bool album = open?.Album is not null, playlist = open?.Playlist is not null, songs = shown.Count > 0;
            var song = SelectedSong();
            play.Disabled = shuffle.Disabled = !songs;
            favorite.Visible = album;
            if (open?.Album is { } liked)
                ShowHeart(favorite, favoriteAlbums.Contains(liked.Id));
            bool whole = !ofSong, one = ofSong && song is not null;
            enqueue.Visible = toPlaylist.Visible = whole && songs;
            vinylColor.Visible = whole && album;
            download.Visible = whole && album && shown.Any(item => YouTubeLinks.IsStream(item.Path));
            stripText.Visible = whole && album && songs;
            gameSoundtracks.Visible = whole && open?.Album is { } own && GameOf(own) is not null;
            songHeading.GetParent<Control>()!.Visible = one;
            songHeading.Text = song is null ? "" : song.Title;
            enqueueSong.Visible = songToPlaylist.Visible = favoriteSong.Visible = editTrack.Visible = one;
            favoriteSong.Text = song is not null && favoriteTracks.Contains(song.Id) ? T("Quitar canción de favoritos", "Unfavourite song") : T("Canción favorita", "Favourite song");
            downloadTrack.Visible = one && YouTubeLinks.IsStream(song!.Path);
            removeDownload.Visible = one && !YouTubeLinks.IsStream(song!.Path) && _database.Music.TrackSource(song.Id) is not null;
            moveUp.Visible = moveDown.Visible = removeSong.Visible = playlist && one;
            removeLine.Visible = remove.Visible = whole && (album || playlist);
            remove.Text = playlist ? T("Eliminar playlist", "Delete playlist") : T("Quitar de la biblioteca", "Remove from library");
            moreButton.Disabled = !(songs || album || playlist);
            WireMusicFocus();
        }

        void ToggleFavorite()
        {
            if (open?.Album is not { } album)
                return;
            _database.Music.SetFavoriteAlbum(profileId, album.Id, !favoriteAlbums.Contains(album.Id));
            Reopen(Math.Max(0, SelectedTrack()));
            favorite.GrabFocus();
        }

        void MoveSong(int step)
        {
            int index = SelectedTrack();
            if (open?.Playlist is not { } playlist || index < 0)
                return;
            int target = index + step;
            if (target < 0 || target >= shown.Count)
                return;
            _database.Music.MoveInPlaylist(playlist.Id, index, target);
            Reopen(target);
            tracks.GrabFocus();
        }

        void PlayShown(int start, bool shuffle)
        {
            if (shown.Count == 0)
                return;
            if (shuffle && !_music.Queue.Shuffle)
                _music.SetShuffle(true);
            _music.Play(shown.Select(item => item.Id).ToArray(), shuffle ? Random.Shared.Next(shown.Count) : start);
            status.Text = _music.Error is null ? "" : T("No se pudo reproducir el archivo; se pasa al siguiente.", "The file could not be played; moving to the next one.");
            if (open is not null)
                FillTracks(start);
        }

        GameEntry? GameOf(MusicAlbum album)
        {
            var ids = _database.Music.AlbumGames(album.Id);
            return ids.Count == 0 ? null : _database.Library.ListAll(profileId).FirstOrDefault(game => ids.Contains(game.Id));
        }

        void GoToGame()
        {
            if (open?.Album is { } album && GameOf(album) is { } game)
            {
                long albumId = album.Id;
                var leave = tab;
                ShowMetadata(profile, game, () => ShowMusic(profile, returnTo, leave, albumId));
            }
        }
    }

    /// <summary>The music library's view, order, filters and search, kept while the program runs.</summary>
    private bool _musicListView, _musicOnlyFavorites, _musicOnlyOffline;
    private int _musicSort;
    private string _musicSearch = "";
    private readonly Dictionary<string, CoverPalette> _musicPalettes = new(StringComparer.Ordinal);

    private CoverPalette MusicPalette(string key, Texture2D art)
    {
        string cacheKey = key + "|" + art.GetRid();
        if (!_musicPalettes.TryGetValue(cacheKey, out var palette))
            _musicPalettes[cacheKey] = palette = PaletteOf(art);
        return palette;
    }

    private static string LongMusicTime(long milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return time.TotalHours >= 1
            ? (time.Minutes > 0 && time.TotalHours < 10 ? $"{(int)time.TotalHours} h {time.Minutes} min" : $"{(int)Math.Round(time.TotalHours)} h")
            : $"{Math.Max(1, (int)Math.Round(time.TotalMinutes))} min";
    }

    /// <summary>A sleeve with its record peeking out on the right: the record is drawn (grooves and a label of the given colour).</summary>
    private sealed record MusicSleeveParts(Control Root, TextureRect Cover, Control Disc)
    {
        private Color _label = new(0.98f, 0.36f, 0.42f);
        public void SetLabel(Color color)
        {
            _label = color;
            Disc.QueueRedraw();
        }
        public Color LabelColor => _label;
        /// <summary>The colour of the record itself: black unless the album has its own.</summary>
        public Color Record { get; set; } = new("#0d0d0f");

        /// <summary>The picture of the album's own record on the one that peeks out; nothing leaves the drawn one.</summary>
        public void SetRecord(Texture2D? texture)
        {
            var picture = Disc.GetNodeOrNull<TextureRect>("Picture");
            if (picture is null && texture is not null)
            {
                picture = new TextureRect { Name = "Picture", MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.5f) };
                Disc.AddChild(picture);
                picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            }
            if (picture is not null)
            {
                picture.Texture = texture;
                picture.Visible = texture is not null;
            }
        }
    }

    private MusicSleeveParts MusicSleeve(string name, int cover, int disc, int discX, int discY, bool discOnly = false)
    {
        var root = new Control { Name = name + "Sleeve", MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = discOnly ? new Vector2(disc, disc) : new Vector2(Math.Max(cover, discX + disc), Math.Max(cover, discY + disc)) };
        var discControl = new Control { Name = name + "Record", MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(discX, discY), Size = new Vector2(disc, disc) };
        root.AddChild(discControl);
        var picture = new TextureRect { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Size = discOnly ? new Vector2(disc, disc) : new Vector2(cover, cover),
            Material = discOnly ? null : RoundedCorners(0.035f) };
        MusicSleeveParts parts = null!;
        if (discOnly)
        {
            // The record's own picture (a photo of a real disc) is shown round, over the drawn grooves.
            picture.Material = RoundedCorners(0.5f);
            discControl.AddChild(picture);
        }
        else
            root.AddChild(picture);
        parts = new MusicSleeveParts(root, picture, discControl);
        discControl.Draw += () =>
        {
            float radius = Math.Min(discControl.Size.X, discControl.Size.Y) / 2;
            var centre = discControl.Size / 2;
            discControl.DrawCircle(centre, radius, parts.Record);
            // A faint rim, so the black record still stands out from the dark page.
            discControl.DrawArc(centre, radius - 1, 0, Mathf.Tau, 96, new Color(1, 1, 1, 0.16f), 1.5f, true);
            for (float groove = radius * 0.4f; groove < radius * 0.97f; groove += Math.Max(2f, radius / 38f))
                discControl.DrawArc(centre, groove, 0, Mathf.Tau, 72, new Color(1, 1, 1, 0.05f), 1, true);
            discControl.DrawArc(centre, radius * 0.86f, -2.4f, -1.5f, 24, new Color(1, 1, 1, 0.1f), Math.Max(2, radius * 0.08f), true);
            if (parts.LabelColor.A > 0)
                discControl.DrawCircle(centre, radius * 0.34f, parts.LabelColor);
            discControl.DrawCircle(centre, Math.Max(2, radius * 0.035f), new Color("#0c0c0f"));
        };
        return parts;
    }

    /// <summary>A visible track for the music sliders on dark backgrounds: a faint groove, filled in white up to the grabber.</summary>
    private static void MusicSlider(HSlider slider, int thickness)
    {
        var groove = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.16f), ContentMarginTop = thickness / 2f, ContentMarginBottom = thickness / 2f };
        groove.SetCornerRadiusAll(thickness);
        var filled = (StyleBoxFlat)groove.Duplicate();
        filled.BgColor = new Color(1, 1, 1, 0.82f);
        slider.AddThemeStyleboxOverride("slider", groove);
        slider.AddThemeStyleboxOverride("grabber_area", filled);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", filled);
    }

    /// <summary>
    /// A slider of the music bar for the keyboard and the controller (instrucción del usuario, 2026-12-12): left and right
    /// pass over it to the next control of the row, so the queue and the full player are reachable; Confirm starts
    /// adjusting it (the track turns the accent colour) and left and right then move it; Confirm or Back stop. The mouse
    /// drags it as always.
    /// </summary>
    private static void SteppedSlider(HSlider slider, Container row, Color accent)
    {
        bool adjusting = false;
        var idle = slider.GetThemeStylebox("grabber_area");
        var active = (StyleBoxFlat)idle.Duplicate();
        active.BgColor = accent;
        void Adjust(bool on)
        {
            adjusting = on;
            slider.AddThemeStyleboxOverride("grabber_area", on ? active : idle);
            slider.AddThemeStyleboxOverride("grabber_area_highlight", on ? active : idle);
        }
        slider.FocusExited += () => Adjust(false);
        slider.GuiInput += input =>
        {
            if (!slider.HasFocus() || input is InputEventMouse)
                return;
            if (input.IsActionPressed("ui_accept") && !LauncherInput.IsRepeat(input))
            {
                slider.AcceptEvent();
                Adjust(!adjusting);
            }
            else if (adjusting && input.IsActionPressed("ui_cancel"))
            {
                slider.AcceptEvent();
                Adjust(false);
            }
            else if (!adjusting && (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right")))
            {
                slider.AcceptEvent();
                var order = row.GetChildren().OfType<Control>()
                    .Where(control => control.Visible && control.FocusMode == FocusModeEnum.All).ToList();
                int index = order.IndexOf(slider) + (input.IsActionPressed("ui_left") ? -1 : 1);
                if (index >= 0 && index < order.Count)
                    order[index].GrabFocus();
            }
        };
    }

    private static StyleBoxFlat MusicBox(Color fill, int radius, Color? border = null, int width = 0, int padding = 0, int left = -1)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill, BorderColor = border ?? Colors.Transparent,
            BorderWidthLeft = width, BorderWidthTop = width, BorderWidthRight = width, BorderWidthBottom = width,
            ContentMarginTop = padding, ContentMarginBottom = padding, ContentMarginLeft = left < 0 ? padding : left, ContentMarginRight = left < 0 ? padding : left
        };
        box.SetCornerRadiusAll(radius);
        return box;
    }

    private static StyleBoxFlat MusicFocus(int radius)
    {
        var box = MusicBox(Colors.Transparent, radius, new Color(1, 1, 1, 0.92f), 2);
        box.DrawCenter = false;
        box.ExpandMarginLeft = box.ExpandMarginRight = box.ExpandMarginTop = box.ExpandMarginBottom = 3;
        return box;
    }

    /// <summary>The picture of an album's own record, shown on the one that comes out of the sleeve.</summary>
    private Texture2D? MusicRecordArt(MusicEntry entry) =>
        entry.Album?.Vinyl is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;

    /// <summary>The entry on the stage keeps its lavender frame; the others only have the ring of the selection.</summary>
    private static void MarkMusicEntry(PrismUi ui, PrismCard card, bool on, bool row)
    {
        if (card.HasMeta("music_on") && card.GetMeta("music_on").AsBool() == on)
            return;
        card.SetMeta("music_on", on);
        ui.Paint(card, on ? ui.Picked : row ? ui.Card : Colors.Transparent, on ? ui.Main : row ? ui.EdgeLow : Colors.Transparent, ui.Text, row ? 14 : 18);
    }

    /// <summary>A card of the library: the square cover, the name, the artist and its offline and favourite marks.</summary>
    private PrismCard MusicEntryCard(PrismUi ui, MusicEntry entry, int index, float side, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites)
    {
        var card = new PrismCard($"MusicCard{index}") { AccessibilityName = $"{entry.Title} · {entry.Subtitle}", TooltipText = entry.Title };
        card.Pad(ui, 10, 10, 10, 10);
        var column = ui.Column(0);
        card.Content.AddChild(column);
        column.AddChild(new PrismPicture(ui, MusicEntryArt(entry), side - 20, side - 20, 12) { Name = "MusicCardCover" });
        column.AddChild(ui.Gap(8));
        var texts = ui.Column(0);
        column.AddChild(ui.Inset(texts, 4, 0, 4, 0));
        texts.AddChild(ui.Label(entry.Title, 18, 700, line: 25, cut: true, name: "MusicCardTitle"));
        var line = ui.Row(8);
        texts.AddChild(line);
        line.AddChild(ui.Label(entry.Subtitle, 16, 400, ui.Dim, 23, cut: true, name: "MusicCardArtist"));
        AddMusicMarks(ui, line, entry, streaming, favorites);
        MarkMusicEntry(ui, card, false, row: false);
        return card;
    }

    /// <summary>A row of the list view: a small cover, title and artist, type, year, songs, length and the marks.</summary>
    private PrismCard MusicEntryRow(PrismUi ui, MusicEntry entry, int index, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites)
    {
        var row = new PrismCard($"MusicCard{index}", ui.Ph(74)) { AccessibilityName = $"{entry.Title} · {entry.Subtitle}", TooltipText = entry.Title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.Pad(ui, 16, 8, 16, 8);
        var line = ui.Row(14);
        row.Content.AddChild(line);
        line.AddChild(new PrismPicture(ui, MusicEntryArt(entry), 54, 54, 8) { Name = "MusicCardCover", SizeFlagsVertical = SizeFlags.ShrinkCenter });
        line.AddChild(ui.Two(entry.Title, entry.Album?.Artist is { Length: > 0 } who ? who : entry.Subtitle, 19, "MusicCardTitle", "MusicCardArtist"));
        string kind = entry.Album is { } album ? MusicKindName(album.Kind) + (album.GamePlatform is { Length: > 0 } platform ? " · " + platform : "")
            : entry.Kind == MusicEntryKind.Playlist ? T("Playlist", "Playlist") : entry.Kind == MusicEntryKind.Songs ? T("Búsqueda", "Search") : T("Playlist automática", "Automatic playlist");
        int songs = entry.Album?.TrackCount ?? entry.Playlist?.TrackCount ?? -1;
        foreach (var (text, width) in new[]
        {
            (kind, 394), (entry.Album?.Year ?? "", 74), (songs >= 0 ? songs.ToString() : "", 104), (entry.Album is { } timed ? MusicTime(timed.DurationMs) : "", 96)
        })
        {
            var label = ui.Label(text, 17, 400, ui.Soft, 24, cut: true);
            label.CustomMinimumSize = new Vector2(ui.Px(width), label.CustomMinimumSize.Y);
            label.SizeFlagsHorizontal = SizeFlags.Fill;
            line.AddChild(label);
        }
        var marks = ui.Row(8);
        marks.CustomMinimumSize = ui.V(56, 0);
        marks.Alignment = BoxContainer.AlignmentMode.End;
        line.AddChild(marks);
        AddMusicMarks(ui, marks, entry, streaming, favorites);
        MarkMusicEntry(ui, row, false, row: true);
        return row;
    }

    // The marks of an album: a heart for a favourite, and an arrow when every song is on the computer or a cloud when some still stream.
    private void AddMusicMarks(PrismUi ui, HBoxContainer line, MusicEntry entry, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites)
    {
        if (entry.Album is not { } album)
            return;
        if (favorites.Contains(album.Id))
            line.AddChild(ui.Icon("heart", 20));
        int online = streaming.GetValueOrDefault(album.Id);
        var mark = ui.Icon(online == 0 ? "offline" : "cloud", 20, ui.Bar);
        mark.Name = online == 0 ? "MusicCardOffline" : "MusicCardOnline";
        mark.MouseFilter = MouseFilterEnum.Pass;
        mark.TooltipText = online == 0 ? T("Disponible sin conexión", "Available offline")
            : online >= album.TrackCount ? T("Se reproduce en línea", "Plays online") : T($"{online} canción(es) en línea", $"{online} song(s) online");
        line.AddChild(mark);
    }

    /// <summary>
    /// The player at the foot of the library: the cover, the song, its progress and Previous, Play and Next. Shuffle,
    /// repeat, the volume and the queue are in the quick menu and the players of the interfaces.
    /// </summary>
    private Control BuildLibraryBar(PrismUi ui, float width)
    {
        var bar = ui.Panel(ui.Contrast ? ui.Card : new Color("#221C3A"), 18, ui.Contrast ? 2 : 0, ui.Edge, 10, 10);
        bar.Name = "MusicBar";
        bar.CustomMinimumSize = ui.V(width, 76);
        var row = ui.Row(14, "MusicBarRow");
        bar.AddChild(row);
        var art = new PrismPicture(ui, null, 56, 56, 10) { Name = "MusicBarCover", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(art);
        var texts = ui.Column(6);
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(texts);
        row.AddChild(texts);
        var caption = ui.Row(12);
        texts.AddChild(caption);
        var now = ui.Label("", 18, 700, line: 24, cut: true, name: "MusicNowPlaying");
        caption.AddChild(now);
        var time = ui.Label("", 17, 400, ui.Soft, 24, name: "MusicTime");
        caption.AddChild(time);
        var progress = new PrismSlider(ui, "MusicProgress", T("Posición", "Position"), 0, 6) { FocusMode = FocusModeEnum.None };
        (progress.MaxValue, progress.Step) = (1, 0.001);
        progress.CustomMinimumSize = ui.V(120, 8);
        texts.AddChild(progress);
        Button Transport(string name, string icon, string tooltip, Action pressed, bool main = false)
        {
            var button = ui.Button(name, "", icon, main ? PrismButton.Main : PrismButton.Ghost, main ? 50 : 48, iconSize: 26, radius: main ? 25 : 12);
            button.CustomMinimumSize = ui.V(main ? 50 : 48, main ? 50 : 48);
            button.TooltipText = button.AccessibilityName = tooltip;
            button.Pressed += pressed;
            row.AddChild(button);
            return button;
        }
        Transport("MusicPrevious", "previous", T("Anterior", "Previous"), _music.Previous);
        var toggle = Transport("MusicToggle", "play", T("Reproducir", "Play"), _music.Toggle, main: true);
        Transport("MusicNext", "next", T("Siguiente", "Next"), _music.Next);
        row.AddChild(ui.Gap(0, 2));
        bool updating = false;
        long shownAlbum = -1;
        progress.ValueChanged += value =>
        {
            if (!updating && _music.LengthMs > 0)
                _music.Seek((long)(value * _music.LengthMs));
        };
        void Update()
        {
            if (!IsInstanceValid(bar))
                return;
            updating = true;
            now.Text = _music.Track is { } track ? (_music.Loading ? T("Cargando… ", "Loading… ") : "") + track.Title : T("Sin reproducción", "Nothing playing");
            now.TooltipText = _music.Track is { } song ? string.Join(" · ", new[] { song.Title, song.Artist, _music.Album?.Title ?? "" }.Where(value => value.Length > 0)) : "";
            long album = _music.Album?.Id ?? 0;
            if (album != shownAlbum)
            {
                shownAlbum = album;
                art.Show(_music.Album is { } playing && (playing.Cover ?? playing.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null);
            }
            toggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", ui.Pi(26));
            toggle.TooltipText = toggle.AccessibilityName = _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play");
            long length = _music.LengthMs;
            if (!Input.IsMouseButtonPressed(MouseButton.Left))
                progress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            time.Text = _music.Active ? T($"{MusicTime(_music.PositionMs)} de {MusicTime(length)}", $"{MusicTime(_music.PositionMs)} of {MusicTime(length)}") : "";
            updating = false;
        }
        _music.Changed += Update;
        bar.TreeExiting += () => _music.Changed -= Update;
        var clock = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        clock.Timeout += Update;
        bar.AddChild(clock);
        Update();
        return bar;
    }

    /// <summary>The square art of an entry: an album's cover, a playlist's own image, or a generated mosaic or tile.</summary>
    private Texture2D MusicEntryArt(MusicEntry entry)
    {
        if (entry.Album is { } album && (album.Cover ?? album.Cd) is { } media && LoadGridMedia(media, reduceMotion: true)?.Frames[0] is { } art)
            return art;
        if (entry.Playlist is { Image: { } image } && LoadGridMedia(image, reduceMotion: true)?.Frames[0] is { } own)
            return own;
        IReadOnlyList<MusicTrack> tracks = entry.Kind switch
        {
            MusicEntryKind.Playlist when entry.Playlist is { } playlist => _database.Music.PlaylistTracks(playlist.Id),
            MusicEntryKind.FavoriteSongs when _store.GetActiveProfile() is { } profile => _database.Music.TracksById(_database.Music.FavoriteTracks(profile.Id)).Values.ToArray(),
            MusicEntryKind.Downloaded => _database.Music.DownloadedTracks(),
            _ => []
        };
        var covers = entry.Kind == MusicEntryKind.Album ? [] : _database.Music.MosaicCovers(tracks);
        string icon = entry.Kind switch
        {
            MusicEntryKind.FavoriteSongs => "heart", MusicEntryKind.Downloaded => "offline", MusicEntryKind.Songs => "search",
            MusicEntryKind.Album => "music", _ => "queue"
        };
        return GeneratedMusicArt(entry.Key + "|" + entry.Title, covers, icon, automatic: entry.Kind is MusicEntryKind.FavoriteSongs or MusicEntryKind.Downloaded);
    }

    /// <summary>
    /// A generated playlist image (R8): up to four covers in a mosaic; without covers, a gradient tile with the playlist's
    /// icon. Automatic playlists always show their icon over the mosaic so they read apart from the user's own.
    /// </summary>
    private Texture2D GeneratedMusicArt(string key, IReadOnlyList<string> covers, string icon, bool automatic)
    {
        const int size = 384;
        string cacheKey = key + "|" + string.Join(",", covers) + "|" + icon;
        if (_musicArt.TryGetValue(cacheKey, out var cached) && IsInstanceValid(cached))
            return cached;
        var canvas = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        // Gradient seeded by the name, so every playlist keeps its own colours.
        uint hash = 2166136261;
        foreach (char letter in key)
            hash = (hash ^ letter) * 16777619;
        var from = Color.FromHsv((hash % 360) / 360f, 0.55f, 0.62f);
        var to = Color.FromHsv(((hash / 360) % 360) / 360f, 0.65f, 0.28f);
        for (int y = 0; y < size; y++)
            canvas.FillRect(new Rect2I(0, y, size, 1), from.Lerp(to, y / (float)size));
        var images = covers.Select(cover => LoadGridMediaImage(cover, size)).Where(image => image is not null).Select(image => image!).ToList();
        if (images.Count > 0)
        {
            int cells = images.Count >= 4 ? 2 : 1;
            int side = size / cells;
            for (int index = 0; index < cells * cells; index++)
            {
                var source = images[index % images.Count];
                if (source.IsCompressed())
                    source.Decompress();
                source.Convert(Image.Format.Rgba8);
                // Centre-crop to a square, then scale to the cell.
                int crop = Math.Min(source.GetWidth(), source.GetHeight());
                var square = source.GetRegion(new Rect2I((source.GetWidth() - crop) / 2, (source.GetHeight() - crop) / 2, crop, crop));
                square.Resize(side, side, Image.Interpolation.Bilinear);
                canvas.BlitRect(square, new Rect2I(0, 0, side, side), new Vector2I(index % cells * side, index / cells * side));
                square.Dispose();
            }
            foreach (var image in images)
                image.Dispose();
        }
        if (images.Count == 0 || automatic)
        {
            // The icon, in white, centred; over a mosaic it sits on a soft dark disc.
            int mark = images.Count == 0 ? size / 3 : size / 4;
            var glyph = UniversalIcons.Get(icon, mark).GetImage();
            glyph.Convert(Image.Format.Rgba8);
            var at = new Vector2I((size - glyph.GetWidth()) / 2, (size - glyph.GetHeight()) / 2);
            if (images.Count > 0)
            {
                int radius = mark * 3 / 4;
                var centre = new Vector2I(size / 2, size / 2);
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                        if (x * x + y * y <= radius * radius)
                            canvas.SetPixel(centre.X + x, centre.Y + y, canvas.GetPixel(centre.X + x, centre.Y + y).Lerp(new Color(0, 0, 0), 0.55f));
            }
            canvas.BlendRect(glyph, new Rect2I(0, 0, glyph.GetWidth(), glyph.GetHeight()), at);
        }
        var texture = ImageTexture.CreateFromImage(canvas);
        canvas.Dispose();
        _musicArt[cacheKey] = texture;
        return texture;
    }

    /// <summary>A playlist's own image, or back to the generated one.</summary>
    private void ShowPlaylistImage(long profileId, Control opener, MusicPlaylist playlist, Action saved)
    {
        var (window, ui, column, close) = CreateMusicBox("MusicPlaylistImageDialog", T("Imagen de la playlist", "Playlist image"), opener, 860);
        var line = ui.Row(12);
        var path = ui.Input("MusicPlaylistImagePath", placeholder: "PNG, JPEG, WebP…");
        line.AddChild(path);
        var browse = ui.Button("MusicPlaylistImageBrowse", T("Explorar", "Browse"), "folder", height: 56);
        browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        line.AddChild(browse);
        column.AddChild(ui.Field(T("Imagen", "Image"), line));
        var generated = new PrismToggle(ui, "MusicPlaylistImageGenerated", T("Usar la imagen generada", "Use the generated image"), T("Se crea con las portadas de sus canciones.", "It is made from its songs' covers."), playlist.Image is null);
        column.AddChild(generated);
        var (status, apply) = MusicFoot(ui, column, "MusicPlaylistImageStatus", T("Guardar", "Save"), "check");
        apply.Pressed += () =>
        {
            try
            {
                if (path.Text.Trim().Length > 0)
                    _database.Music.SetPlaylistImage(profileId, playlist.Id, path.Text.Trim());
                else if (generated.ButtonPressed)
                    _database.Music.SetPlaylistImage(profileId, playlist.Id, null);
                window.Dialog.Hide();
                saved();
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.Print($"Playlist image rejected: {error.GetType().Name}");
                status.Text = T("Revisa la imagen: PNG, JPEG, WebP, BMP o GIF de hasta 20 MB.", "Check the image: PNG, JPEG, WebP, BMP or GIF up to 20 MB.");
            }
        };
        SetFocusRows(null, [close], [path, browse], [generated], [apply]);
        OpenFullScreenWindow(window.Dialog, path);
    }

    /// <summary>
    /// The mini player (R8): cover, song and artist, the transport controls, progress, volume, the queue and, in the
    /// library, the button of the full-screen player. Shared by the library and the quick menu (two rows there).
    /// </summary>
    /// <summary>
    /// The height the controller hints take at the bottom of the window (they float over every interface): the
    /// library's bar leaves this strip free under its controls, so the hints never cover the volume or the time.
    /// </summary>

    /// <summary>The player of the quick menu: the song with its progress, every control, the volume and the queue.</summary>
    private Control BuildMusicBar(PrismUi ui, Container parent)
    {
        var bar = ui.Column(18, "MusicBar");
        parent.AddChild(bar);
        var song = ui.Row(22);
        bar.AddChild(song);
        var art = new PrismPicture(ui, null, 112, 112, 14, ui.PanelMid) { Name = "MusicBarCover" };
        song.AddChild(art);
        var texts = ui.Column(4);
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(texts);
        song.AddChild(texts);
        var now = ui.Label("", 26, 700, line: 36, cut: true, name: "MusicNowPlaying");
        texts.AddChild(now);
        var artist = ui.Label("", 19, 400, ui.Soft, 27, cut: true, name: "MusicNowArtist");
        texts.AddChild(artist);
        var timeline = ui.Row(16);
        bar.AddChild(timeline);
        var position = ui.Label("", 17, 400, ui.Soft, 24, name: "MusicPosition");
        timeline.AddChild(position);
        var progress = new PrismSlider(ui, "MusicProgress", T("Posición", "Position"), 0, 8);
        (progress.MaxValue, progress.Step) = (1, 0.001);
        timeline.AddChild(progress);
        var time = ui.Label("", 17, 400, ui.Soft, 24, name: "MusicTime");
        timeline.AddChild(time);
        var row = ui.Row(12, "MusicBarRow");
        bar.AddChild(row);
        Button Transport(string name, string icon, string tooltip, Action pressed, bool main = false)
        {
            var button = ui.Button(name, "", icon, main ? PrismButton.Main : PrismButton.Plain, 60, iconSize: 28);
            button.TooltipText = button.AccessibilityName = tooltip;
            button.Pressed += pressed;
            row.AddChild(button);
            return button;
        }
        void Lit(Button button, bool on) => ui.Paint(button, on ? ui.Picked : ui.Card, on ? ui.Stroke : ui.Edge, on ? ui.Text : ui.Soft, 14, 2, 0, 0);
        Transport("MusicPrevious", "previous", T("Anterior", "Previous"), _music.Previous);
        var toggle = Transport("MusicToggle", "play", T("Reproducir", "Play"), _music.Toggle, main: true);
        Transport("MusicNext", "next", T("Siguiente", "Next"), _music.Next);
        row.AddChild(ui.Gap(0, 8));
        var shuffle = Transport("MusicShuffle", "shuffle", T("Aleatorio", "Shuffle"), () => _music.SetShuffle(!_music.Queue.Shuffle));
        var repeat = Transport("MusicRepeat", "repeat", T("Repetir", "Repeat"), () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)));
        row.AddChild(PrismUi.Spring());
        row.AddChild(ui.Icon("audio", 26, ui.Soft));
        var volume = new PrismSlider(ui, "MusicVolume", T("Volumen", "Volume"), _music.Volume, 8) { SizeFlagsHorizontal = SizeFlags.Fill };
        volume.Step = 5;
        row.AddChild(volume);
        row.AddChild(ui.Gap(0, 8));
        Transport("MusicQueueButton", "queue", T("Cola", "Queue"), () => ShowMusicQueue(row));
        SteppedSlider(progress, row, ui.Main);
        SteppedSlider(volume, row, ui.Main);
        bool updating = false;
        long shownAlbum = -1;
        (bool Shuffle, MusicRepeat Repeat)? lit = null;
        progress.ValueChanged += value =>
        {
            if (!updating && _music.LengthMs > 0)
                _music.Seek((long)(value * _music.LengthMs));
        };
        volume.ValueChanged += value =>
        {
            if (!updating)
                _music.SetVolume((int)value);
        };
        void Update()
        {
            if (!IsInstanceValid(bar))
                return;
            updating = true;
            now.Text = _music.Track is { } track ? (_music.Loading ? T("Cargando… ", "Loading… ") : "") + track.Title : T("Sin reproducción", "Nothing playing");
            artist.Text = _music.Track is { } playingSong
                ? string.Join(" · ", new[] { playingSong.Artist, _music.Album?.Title ?? "" }.Where(value => value.Length > 0))
                : T("Elige un álbum o una playlist.", "Choose an album or a playlist.");
            long album = _music.Album?.Id ?? 0;
            if (album != shownAlbum)
            {
                shownAlbum = album;
                art.Show(_music.Album is { } playing && (playing.Cover ?? playing.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null);
            }
            toggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", ui.Pi(28));
            toggle.TooltipText = toggle.AccessibilityName = _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play");
            var state = (_music.Queue.Shuffle, _music.Queue.Repeat);
            if (state != lit)
            {
                lit = state;
                Lit(shuffle, state.Shuffle);
                shuffle.TooltipText = shuffle.AccessibilityName = state.Shuffle ? T("Aleatorio: sí", "Shuffle: on") : T("Aleatorio: no", "Shuffle: off");
                Lit(repeat, state.Repeat != MusicRepeat.Off);
                repeat.Icon = UniversalIcons.Get(state.Repeat == MusicRepeat.One ? "repeat-one" : "repeat", ui.Pi(28));
                repeat.TooltipText = repeat.AccessibilityName = state.Repeat switch
                {
                    MusicRepeat.Off => T("Repetir: no", "Repeat: off"),
                    MusicRepeat.All => T("Repetir: todo", "Repeat: all"),
                    _ => T("Repetir: una", "Repeat: one")
                };
            }
            long length = _music.LengthMs;
            if (!progress.HasFocus() || !Input.IsMouseButtonPressed(MouseButton.Left))
                progress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            position.Text = _music.Active ? MusicTime(_music.PositionMs) : "";
            time.Text = _music.Active ? MusicTime(length) : "";
            volume.Value = _music.Volume;
            updating = false;
        }
        _music.Changed += Update;
        bar.TreeExiting += () => _music.Changed -= Update;
        var clock = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        clock.Timeout += Update;
        bar.AddChild(clock);
        Update();
        return bar;
    }

    /// <summary>
    /// The full-screen player (R8): the cover large, the song, artist and album, progress with time and duration, the
    /// controls and volume, over a background made from the cover's colours and a blurred copy of it.
    /// </summary>
    private void ShowMusicPlayer(Control opener)
    {
        var window = CreateUniversalWindow("MusicFullPlayer", T("Reproduciendo", "Now playing"), opener);
        var dialog = window.Dialog;
        window.Header.Hide();
        window.Actions.Hide();
        window.Scroll.VerticalScrollMode = ScrollContainer.ScrollMode.Disabled;
        window.Scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        window.Body.SizeFlagsVertical = SizeFlags.ExpandFill;
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var gradient = new Gradient { Colors = [new Color("#26262b"), new Color("#0c0c0e")], Offsets = [0, 1] };
        var blur = new TextureRect { Name = "MusicFullBackdrop", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.35f) };
        var shade = new TextureRect { Name = "MusicFullGradient", MouseFilter = Control.MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.Scale,
            Texture = new GradientTexture2D { Gradient = gradient, FillFrom = new Vector2(0, 0), FillTo = new Vector2(0.6f, 1) }, Modulate = new Color(1, 1, 1, 0.88f) };
        if (window.Frame.GetParent()?.GetParent() is PanelContainer panel)
        {
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("#0c0c0e") });
            panel.AddChild(blur);
            panel.MoveChild(blur, 0);
            panel.AddChild(shade);
            panel.MoveChild(shade, 1);
        }
        var center = new CenterContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        window.Body.AddChild(center);
        var stage = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        stage.AddThemeConstantOverride("separation", Px(64));
        center.AddChild(stage);
        int side = Math.Min(Px(460), (int)(GetWindow().Size.Y * 0.58f));
        var cover = new TextureRect { Name = "MusicFullCover", CustomMinimumSize = new Vector2(side, side), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.035f) };
        stage.AddChild(cover);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(Px(520), 0), Alignment = BoxContainer.AlignmentMode.Center };
        column.AddThemeConstantOverride("separation", Px(10));
        stage.AddChild(column);
        var heading = new Label { Name = "MusicFullCaption", Text = T("Reproduciendo", "Now playing"), Uppercase = true, Modulate = new Color(1, 1, 1, 0.6f) };
        heading.AddThemeFontSizeOverride("font_size", Px(14));
        column.AddChild(heading);
        var title = new Label { Name = "MusicFullTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        title.AddThemeFontSizeOverride("font_size", Px(40));
        column.AddChild(title);
        var artist = new Label { Name = "MusicFullArtist", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        artist.AddThemeFontSizeOverride("font_size", Px(21));
        column.AddChild(artist);
        var album = new Label { Name = "MusicFullAlbum", AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color(1, 1, 1, 0.65f) };
        album.AddThemeFontSizeOverride("font_size", Px(17));
        column.AddChild(album);
        column.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(16)) });
        var progress = new HSlider { Name = "MusicFullProgress", MinValue = 0, MaxValue = 1, Step = 0.001, AccessibilityName = T("Posición", "Position") };
        column.AddChild(progress);
        var times = new HBoxContainer();
        var position = new Label { Name = "MusicFullPosition", SizeFlagsHorizontal = SizeFlags.ExpandFill, Modulate = new Color(1, 1, 1, 0.7f) };
        var remaining = new Label { Name = "MusicFullRemaining", Modulate = new Color(1, 1, 1, 0.7f) };
        times.AddChild(position);
        times.AddChild(remaining);
        column.AddChild(times);
        var controls = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        controls.AddThemeConstantOverride("separation", Px(18));
        column.AddChild(controls);
        Button Transport(string name, string icon, int size, string tooltip, Action pressed)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, Px(size)), TooltipText = tooltip, AccessibilityName = tooltip, ExpandIcon = false,
                Flat = true };
            var focus = MusicFocus(Px(999));
            button.AddThemeStyleboxOverride("focus", focus);
            button.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.1f), Px(999), padding: Px(8)));
            button.AddThemeStyleboxOverride("normal", MusicBox(Colors.Transparent, Px(999), padding: Px(8)));
            button.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.16f), Px(999), padding: Px(8)));
            button.Pressed += pressed;
            controls.AddChild(button);
            return button;
        }
        var shuffle = Transport("MusicFullShuffle", "shuffle", 24, T("Aleatorio", "Shuffle"), () => _music.SetShuffle(!_music.Queue.Shuffle));
        Transport("MusicFullPrevious", "previous", 34, T("Anterior", "Previous"), _music.Previous);
        var toggle = Transport("MusicFullToggle", "play", 48, T("Reproducir", "Play"), _music.Toggle);
        Transport("MusicFullNext", "next", 34, T("Siguiente", "Next"), _music.Next);
        var repeat = Transport("MusicFullRepeat", "repeat", 24, T("Repetir", "Repeat"), () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)));
        var volumeRow = new HBoxContainer();
        volumeRow.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(volumeRow);
        volumeRow.AddChild(new TextureRect { Texture = UniversalIcons.Get("audio", Px(20)), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = new Color(1, 1, 1, 0.7f) });
        var volume = new HSlider { Name = "MusicFullVolume", MinValue = 0, MaxValue = 100, Step = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Volumen", "Volume") };
        volumeRow.AddChild(volume);
        var queue = Transport("MusicFullQueue", "queue", 24, T("Cola", "Queue"), () => ShowMusicQueue(controls));
        controls.MoveChild(queue, controls.GetChildCount() - 1);
        // Controller navigation (instrucción del usuario, 2026-12-12): the buttons are one row that wraps; up reaches the
        // timeline, down the volume, and either slider goes back to play/pause. Left and right on a slider move it.
        var row = controls.GetChildren().OfType<Button>().ToList();
        for (int index = 0; index < row.Count; index++)
        {
            var button = row[index];
            button.FocusNeighborLeft = button.GetPathTo(row[(index + row.Count - 1) % row.Count]);
            button.FocusNeighborRight = button.GetPathTo(row[(index + 1) % row.Count]);
            button.FocusNeighborTop = button.GetPathTo(progress);
            button.FocusNeighborBottom = button.GetPathTo(volume);
            button.FocusPrevious = button.FocusNeighborLeft;
            button.FocusNext = button.FocusNeighborRight;
        }
        progress.FocusNeighborTop = progress.GetPathTo(progress);
        progress.FocusNeighborBottom = progress.GetPathTo(toggle);
        volume.FocusNeighborTop = volume.GetPathTo(toggle);
        volume.FocusNeighborBottom = volume.GetPathTo(volume);
        foreach (var slider in new[] { progress, volume })
            slider.AddThemeStyleboxOverride("focus", MusicFocus(Px(8)));

        bool updating = false;
        long shownTrack = -1;
        var palette = CoverPalette.Neutral;
        progress.ValueChanged += value =>
        {
            if (!updating && _music.LengthMs > 0)
                _music.Seek((long)(value * _music.LengthMs));
        };
        volume.ValueChanged += value =>
        {
            if (!updating)
                _music.SetVolume((int)value);
        };
        void Update()
        {
            if (!IsInstanceValid(dialog))
                return;
            updating = true;
            var track = _music.Track;
            if ((track?.Id ?? 0) != shownTrack)
            {
                shownTrack = track?.Id ?? 0;
                title.Text = track?.Title ?? T("Sin reproducción", "Nothing playing");
                artist.Text = track?.Artist is { Length: > 0 } name ? name : _music.Album?.Artist ?? "";
                album.Text = _music.Album?.Title ?? "";
                Texture2D? art = _music.Album is { } playing && (playing.Cover ?? playing.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
                art ??= GeneratedMusicArt("now:" + (track?.Title ?? ""), [], "music", automatic: false);
                cover.Texture = art;
                palette = PaletteOf(art);
                // The blurred copy: shrink and scale up again (a cheap, smooth blur).
                using (var image = art.GetImage())
                {
                    if (image is not null && !image.IsEmpty())
                    {
                        if (image.IsCompressed())
                            image.Decompress();
                        image.Resize(12, 12, Image.Interpolation.Bilinear);
                        image.Resize(192, 192, Image.Interpolation.Cubic);
                        blur.Texture = ImageTexture.CreateFromImage(image);
                    }
                }
                gradient.Colors = [ToColor(palette.Background, 0.9f), ToColor(palette.Deep, 1)];
                progress.Modulate = ToColor(palette.Accent, 1);
            }
            toggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", Px(48));
            toggle.TooltipText = toggle.AccessibilityName = _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play");
            shuffle.Modulate = _music.Queue.Shuffle ? ToColor(palette.Accent, 1) : new Color(1, 1, 1, 0.7f);
            repeat.Icon = UniversalIcons.Get(_music.Queue.Repeat == MusicRepeat.One ? "repeat-one" : "repeat", Px(24));
            repeat.Modulate = _music.Queue.Repeat == MusicRepeat.Off ? new Color(1, 1, 1, 0.7f) : ToColor(palette.Accent, 1);
            long length = _music.LengthMs;
            if (!progress.HasFocus() || !Input.IsMouseButtonPressed(MouseButton.Left))
                progress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            position.Text = _music.Active ? MusicTime(_music.PositionMs) : "";
            remaining.Text = _music.Active && length > 0 ? "-" + MusicTime(Math.Max(0, length - _music.PositionMs)) : "";
            volume.Value = _music.Volume;
            updating = false;
        }
        _music.Changed += Update;
        dialog.TreeExiting += () => _music.Changed -= Update;
        var clock = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        clock.Timeout += Update;
        window.Body.AddChild(clock);
        Update();
        OpenFullScreenWindow(dialog, toggle);
    }

    private static Color ToColor(PaletteColor color, float alpha) => new(color.R, color.G, color.B, alpha);

    private static CoverPalette PaletteOf(Texture2D texture)
    {
        using var image = texture.GetImage();
        if (image is null || image.IsEmpty())
            return CoverPalette.Neutral;
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() > 96)
            image.Resize(96, Math.Max(1, image.GetHeight() * 96 / image.GetWidth()), Image.Interpolation.Bilinear);
        return CoverPalette.From(image.GetData(), image.GetWidth(), image.GetHeight());
    }
}
