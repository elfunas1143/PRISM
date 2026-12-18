using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The music library (R8; redesigned 2026-12-18 as the music's twin of the game library): a header with the totals, the
/// sections with their counts (All, Albums, Soundtracks, Playlists), search, order and filters, the covers in a grid or a
/// list with the selected entry beside them, and an entry page with the sleeve and its record, its actions («Más…» for the
/// rest) and its tabs (Songs, Details, Art, Versions). A simple bar plays; the interfaces have the full players. Automatic
/// playlists: favourite songs and downloaded songs. Every song and album says whether it plays without a connection.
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
            COLOR = texture(TEXTURE, UV) * COLOR;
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

    private void ShowMusic(LauncherProfile profile, Action returnTo, MusicTab tab = MusicTab.All, long selectedAlbum = 0)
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
        var browser = BeginInterface(profile, "MusicBrowser", null, StyleScope.Music);
        var style = _style;
        long profileId = profile.Id;
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var dim = new Color(style.TextDim, 1);

        // ---- Stage: the glow of the selected cover behind the page ----
        var stage = new Control { Name = "MusicStage", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        browser.AddChild(stage);
        var glowGradient = new Gradient { Colors = [new Color(style.Accent, 0.2f), new Color(style.Accent, 0)], Offsets = [0, 1] };
        var glow = new TextureRect
        {
            Name = "MusicGlow", MouseFilter = Control.MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.Scale,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Texture = new GradientTexture2D { Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f), Gradient = glowGradient }
        };
        glow.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        glow.OffsetLeft = -Px(820);
        glow.OffsetTop = -Px(380);
        glow.OffsetRight = Px(260);
        glow.OffsetBottom = Px(700);
        stage.AddChild(glow);
        var pageMargin = new MarginContainer { Name = "MusicMain" };
        pageMargin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var (edge, value) in new[] { ("left", 40), ("right", 40), ("top", 26), ("bottom", 14) })
            pageMargin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        stage.AddChild(pageMargin);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", Px(18));
        pageMargin.AddChild(page);

        // ---- Header: badge, title, summary, preferences and the view ----
        var header = new HBoxContainer { Name = "MusicHeader" };
        header.AddThemeConstantOverride("separation", Px(16));
        page.AddChild(header);
        var badge = new PanelContainer { CustomMinimumSize = new Vector2(Px(48), Px(48)), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        badge.AddThemeStyleboxOverride("panel", MusicBox(style.Accent, Px(14)));
        badge.AddChild(new TextureRect { Texture = UniversalIcons.Get("music", Px(24)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            Modulate = new Color(0.08f, 0.02f, 0.04f) });
        header.AddChild(badge);
        var headText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        headText.AddThemeConstantOverride("separation", 0);
        header.AddChild(headText);
        var heading = new Label { Name = "MusicHeading", Text = T("Biblioteca de música", "Music library") };
        heading.AddThemeFontSizeOverride("font_size", Px(28));
        heading.AddThemeColorOverride("font_color", style.Text);
        headText.AddChild(heading);
        var summary = new Label { Name = "MusicSummary" };
        summary.AddThemeFontSizeOverride("font_size", Px(14));
        summary.AddThemeColorOverride("font_color", dim);
        headText.AddChild(summary);
        var settings = PillButton("MusicPreferencesButton", "settings", T("Preferencias…", "Preferences…"));
        settings.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        header.AddChild(settings);
        var viewSwitch = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        viewSwitch.AddThemeStyleboxOverride("panel", MusicBox(new Color(1, 1, 1, 0.06f), Px(999), new Color(1, 1, 1, 0.08f), 1, Px(4)));
        header.AddChild(viewSwitch);
        var viewRow = new HBoxContainer();
        viewRow.AddThemeConstantOverride("separation", Px(2));
        viewSwitch.AddChild(viewRow);
        var viewGroup = new ButtonGroup();
        var gridView = Segment("MusicViewGrid", "grid", T("Cuadrícula", "Grid"), viewGroup);
        var listView = Segment("MusicViewList", "queue", T("Lista", "List"), viewGroup);
        viewRow.AddChild(gridView);
        viewRow.AddChild(listView);

        // ---- Filters: the sections with their counts, the search, the order and two filters ----
        var filters = new HBoxContainer { Name = "MusicFilters" };
        filters.AddThemeConstantOverride("separation", Px(10));
        page.AddChild(filters);
        var tabGroup = new ButtonGroup();
        var tabs = new Dictionary<MusicTab, Button>();
        foreach (var (key, name) in new[]
        {
            (MusicTab.All, "MusicAll"), (MusicTab.Albums, "MusicAlbums"), (MusicTab.Soundtracks, "MusicSoundtracks"), (MusicTab.Playlists, "MusicPlaylists")
        })
        {
            var button = Segment(name, "", "", tabGroup, pill: true);
            filters.AddChild(button);
            tabs[key] = button;
        }
        filters.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.12f), CustomMinimumSize = new Vector2(1, Px(26)), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        var search = new LineEdit { Name = "MusicSearch", CustomMinimumSize = new Vector2(Px(300), 0), Text = _musicSearch,
            PlaceholderText = T("Buscar álbum, artista o canción", "Search album, artist or song"), RightIcon = UniversalIcons.Get("search", Px(18)) };
        search.AddThemeStyleboxOverride("normal", MusicBox(new Color(1, 1, 1, 0.06f), Px(999), new Color(1, 1, 1, 0.1f), 1, Px(8), Px(16)));
        search.AddThemeStyleboxOverride("focus", MusicFocus(Px(999)));
        search.AddThemeColorOverride("font_placeholder_color", dim);
        filters.AddChild(search);
        filters.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var sort = PillButton("MusicSort", "layers", "");
        filters.AddChild(sort);
        var onlyFavorites = Segment("MusicFilterFavorites", "heart", T("Favoritos", "Favourites"), null, pill: true);
        onlyFavorites.SetPressedNoSignal(_musicOnlyFavorites);
        filters.AddChild(onlyFavorites);
        var onlyOffline = Segment("MusicFilterOffline", "offline", T("Sin conexión", "Offline"), null, pill: true);
        onlyOffline.SetPressedNoSignal(_musicOnlyOffline);
        filters.AddChild(onlyOffline);

        // ---- Body: the cards (grid or list) and the selected entry beside them ----
        var body = new HBoxContainer { Name = "MusicBody", SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", Px(28));
        page.AddChild(body);
        var gridPage = new VBoxContainer { Name = "MusicGridPage", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gridPage.AddThemeConstantOverride("separation", Px(8));
        body.AddChild(gridPage);
        var listHeader = new HBoxContainer { Name = "MusicListHeader" };
        listHeader.AddThemeConstantOverride("separation", Px(14));
        gridPage.AddChild(listHeader);
        foreach (var (caption, width) in new[] { ("", 56), (T("Título", "Title"), 0), (T("Tipo", "Type"), 200), (T("Año", "Year"), 64), (T("Canciones", "Songs"), 96), (T("Duración", "Length"), 90), ("", 28) })
        {
            var label = new Label { Text = caption.ToUpperInvariant(), CustomMinimumSize = new Vector2(Px(width), 0), SizeFlagsHorizontal = width == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill };
            label.AddThemeFontSizeOverride("font_size", Px(12));
            label.AddThemeColorOverride("font_color", dim);
            listHeader.AddChild(label);
        }
        var empty = new Label { Name = "MusicEmpty", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        empty.AddThemeColorOverride("font_color", dim);
        empty.AddThemeFontSizeOverride("font_size", Px(18));
        gridPage.AddChild(empty);
        var gridScroll = new ScrollContainer { Name = "MusicGridScroll", SizeFlagsVertical = SizeFlags.ExpandFill, FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        gridPage.AddChild(gridScroll);
        var gridMargin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string edge in new[] { "left", "top", "right", "bottom" })
            gridMargin.AddThemeConstantOverride($"margin_{edge}", Px(8));
        gridScroll.AddChild(gridMargin);
        var grid = new GridContainer { Name = "MusicGrid", Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", Px(24));
        grid.AddThemeConstantOverride("v_separation", Px(24));
        gridMargin.AddChild(grid);
        int coverSide = Px(180);
        // Handlers made before the local functions they reach call them through these.
        Action rewire = () => { }, reopenAll = () => { }, rebuild = () => { };
        // The covers fill the width: as many columns as fit at the least size, then each grows to share what is left.
        int shownSide = coverSide;
        int GridColumns() => Math.Max(1, (int)((gridScroll.Size.X - Px(16) + Px(24)) / (coverSide + Px(24))));
        int CardSide()
        {
            float width = gridScroll.Size.X - Px(16);
            int columns = GridColumns();
            return width <= 0 ? coverSide : Math.Max(coverSide, (int)((width - Px(24) * (columns - 1)) / columns));
        }
        gridScroll.Resized += () =>
        {
            if (!_musicListView && (GridColumns() != grid.Columns || Math.Abs(CardSide() - shownSide) > 3))
                rebuild();
        };

        var preview = new PanelContainer { Name = "MusicPreview", CustomMinimumSize = new Vector2(Px(380), 0) };
        preview.AddThemeStyleboxOverride("panel", MusicBox(new Color(0.094f, 0.094f, 0.106f, 0.86f), Px(20), new Color(1, 1, 1, 0.08f), 1, Px(22)));
        body.AddChild(preview);
        var previewColumn = new VBoxContainer();
        previewColumn.AddThemeConstantOverride("separation", Px(14));
        preview.AddChild(previewColumn);
        var previewArt = MusicSleeve("MusicPreviewCover", Px(250), Px(230), Px(76), Px(10));
        previewColumn.AddChild(previewArt.Root);
        var previewKind = new Label { Name = "MusicPreviewKind", Uppercase = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        previewKind.AddThemeFontSizeOverride("font_size", Px(12));
        previewKind.AddThemeColorOverride("font_color", style.Accent.Lightened(0.15f));
        previewColumn.AddChild(previewKind);
        var previewTitle = new Label { Name = "MusicPreviewTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        previewTitle.AddThemeFontSizeOverride("font_size", Px(24));
        previewTitle.AddThemeColorOverride("font_color", style.Text);
        previewColumn.AddChild(previewTitle);
        var previewFacts = new Label { Name = "MusicPreviewFacts", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        previewFacts.AddThemeFontSizeOverride("font_size", Px(14));
        previewFacts.AddThemeColorOverride("font_color", dim);
        previewColumn.AddChild(previewFacts);
        var previewActions = new HBoxContainer();
        previewActions.AddThemeConstantOverride("separation", Px(8));
        previewColumn.AddChild(previewActions);
        var previewPlay = PillButton("MusicPreviewPlay", "play", T("Reproducir", "Play"), primary: true);
        var previewShuffle = PillButton("MusicPreviewShuffle", "shuffle", "");
        previewShuffle.TooltipText = previewShuffle.AccessibilityName = T("Aleatorio", "Shuffle");
        var previewFavorite = PillButton("MusicPreviewFavorite", "heart", "");
        var previewOpen = PillButton("MusicPreviewOpen", "", T("Abrir ficha", "Open"));
        foreach (var button in new[] { previewPlay, previewShuffle, previewFavorite, previewOpen })
            previewActions.AddChild(button);
        var previewSongsTitle = new Label { Text = T("CANCIONES", "SONGS") };
        previewSongsTitle.AddThemeFontSizeOverride("font_size", Px(12));
        previewSongsTitle.AddThemeColorOverride("font_color", dim);
        previewColumn.AddChild(previewSongsTitle);
        var previewSongs = new VBoxContainer { Name = "MusicPreviewSongs" };
        previewSongs.AddThemeConstantOverride("separation", Px(2));
        previewColumn.AddChild(previewSongs);

        // ---- The open entry: the sleeve on the left, its data, actions and tabs on the right ----
        var detail = new Control { Name = "MusicDetail", SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        page.AddChild(detail);
        var detailRow = new HBoxContainer();
        detailRow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        detailRow.AddThemeConstantOverride("separation", Px(24));
        detail.AddChild(detailRow);
        var artColumn = new VBoxContainer { CustomMinimumSize = new Vector2(Px(500), 0), Alignment = BoxContainer.AlignmentMode.Center };
        artColumn.AddThemeConstantOverride("separation", Px(22));
        detailRow.AddChild(artColumn);
        var sleeve = MusicSleeve("MusicCover", Px(360), Px(320), Px(150), Px(20));
        var sleeveCentre = new CenterContainer();
        sleeveCentre.AddChild(sleeve.Root);
        artColumn.AddChild(sleeveCentre);
        var inspect = PillButton("MusicInspect", "disc", T("Inspeccionar vinilo", "Inspect record"));
        inspect.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        artColumn.AddChild(inspect);
        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddThemeConstantOverride("separation", Px(6));
        detailRow.AddChild(info);
        var breadcrumb = new Label { Name = "MusicBreadcrumb" };
        breadcrumb.AddThemeFontSizeOverride("font_size", Px(14));
        breadcrumb.AddThemeColorOverride("font_color", dim);
        info.AddChild(breadcrumb);
        info.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(8)) });
        var kindLabel = new Label { Name = "MusicKind", Uppercase = true };
        kindLabel.AddThemeColorOverride("font_color", style.Accent.Lightened(0.15f));
        kindLabel.AddThemeFontSizeOverride("font_size", Px(13));
        info.AddChild(kindLabel);
        var title = new Label { Name = "MusicTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        title.AddThemeFontSizeOverride("font_size", Px(44));
        title.AddThemeColorOverride("font_color", style.Text);
        info.AddChild(title);
        var facts = new Label { Name = "MusicFacts", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        facts.AddThemeColorOverride("font_color", style.Text.Darkened(0.2f));
        facts.AddThemeFontSizeOverride("font_size", Px(16));
        info.AddChild(facts);
        var offline = new Label { Name = "MusicOffline", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        offline.AddThemeColorOverride("font_color", dim);
        offline.AddThemeFontSizeOverride("font_size", Px(14));
        info.AddChild(offline);
        info.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(14)) });
        var actions = new HBoxContainer { Name = "MusicActions" };
        actions.AddThemeConstantOverride("separation", Px(10));
        info.AddChild(actions);
        info.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(18)) });
        var detailTabs = new HBoxContainer { Name = "MusicDetailTabs" };
        detailTabs.AddThemeConstantOverride("separation", Px(28));
        info.AddChild(detailTabs);
        info.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.1f), CustomMinimumSize = new Vector2(0, 1) });
        var detailGroup = new ButtonGroup();
        var songsTab = UnderlineTab("MusicTabSongs", T("Canciones", "Songs"));
        var infoTab = UnderlineTab("MusicTabInfo", T("Información", "Details"));
        var artTab = UnderlineTab("MusicTabArt", T("Arte", "Art"));
        var versionsTab = UnderlineTab("MusicTabVersions", T("Versiones", "Versions"));

        var tracks = new Tree
        {
            Name = "MusicTracks", Columns = 6, HideRoot = true, ColumnTitlesVisible = true, SelectMode = Tree.SelectModeEnum.Row, HideFolding = true,
            SizeFlagsVertical = SizeFlags.ExpandFill, ScrollHorizontalEnabled = false, AccessibilityName = T("Canciones", "Songs")
        };
        foreach (var (column, caption, width, ratio) in new[]
        {
            (0, "#", 52, 0), (1, T("Título", "Title"), 0, 3), (2, T("Artista", "Artist"), 0, 2), (3, T("Duración", "Length"), 96, 0), (4, "", 44, 0), (5, "", 44, 0)
        })
        {
            tracks.SetColumnTitle(column, caption.ToUpperInvariant());
            tracks.SetColumnTitleAlignment(column, HorizontalAlignment.Left);
            tracks.SetColumnExpand(column, ratio > 0);
            if (ratio > 0)
                tracks.SetColumnExpandRatio(column, ratio);
            else
                tracks.SetColumnCustomMinimumWidth(column, Px(width));
            tracks.SetColumnClipContent(column, true);
        }
        foreach (string box in new[] { "panel", "focus", "cursor", "cursor_unfocused", "title_button_normal", "title_button_pressed", "title_button_hover", "button_pressed", "custom_button", "custom_button_hover", "custom_button_pressed" })
            tracks.AddThemeStyleboxOverride(box, new StyleBoxEmpty { ContentMarginLeft = Px(4), ContentMarginTop = Px(6), ContentMarginBottom = Px(6) });
        tracks.AddThemeStyleboxOverride("selected", MusicBox(new Color(1, 1, 1, 0.08f), Px(10)));
        tracks.AddThemeStyleboxOverride("selected_focus", MusicBox(new Color(1, 1, 1, 0.12f), Px(10), new Color(1, 1, 1, 0.9f), 2));
        tracks.AddThemeColorOverride("font_color", style.Text);
        tracks.AddThemeColorOverride("font_selected_color", style.Text);
        tracks.AddThemeColorOverride("title_button_color", dim);
        tracks.AddThemeColorOverride("guide_color", Colors.Transparent);
        tracks.AddThemeConstantOverride("draw_guides", 0);
        tracks.AddThemeConstantOverride("draw_relationship_lines", 0);
        tracks.AddThemeConstantOverride("v_separation", Px(14));
        tracks.AddThemeConstantOverride("h_separation", Px(12));
        tracks.AddThemeConstantOverride("item_margin", 0);
        tracks.AddThemeConstantOverride("inner_item_margin_left", Px(12));
        tracks.AddThemeConstantOverride("button_margin", 0);
        tracks.AddThemeFontSizeOverride("font_size", Px(16));
        tracks.AddThemeFontSizeOverride("title_button_font_size", Px(12));
        info.AddChild(tracks);

        var infoPage = new ScrollContainer { Name = "MusicInfo", SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false, FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        info.AddChild(infoPage);
        var infoColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        infoColumn.AddThemeConstantOverride("separation", Px(16));
        infoPage.AddChild(infoColumn);
        infoColumn.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(4)) });
        var infoGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        infoGrid.AddThemeConstantOverride("h_separation", Px(28));
        infoGrid.AddThemeConstantOverride("v_separation", Px(14));
        infoColumn.AddChild(infoGrid);
        var infoTitle = InfoField("MusicInfoTitle", T("Título", "Title"));
        var infoArtist = InfoField("MusicInfoArtist", T("Artista", "Artist"));
        var infoYear = InfoField("MusicInfoYear", T("Año", "Year"));
        var infoGenre = InfoField("MusicInfoGenre", T("Género", "Genre"));
        var infoGame = InfoField("MusicInfoGame", T("Juego (bandas sonoras)", "Game (soundtracks)"));
        var infoPlatform = InfoField("MusicInfoPlatform", T("Consola", "Console"));
        var kindBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        kindBox.AddThemeConstantOverride("separation", Px(6));
        kindBox.AddChild(FieldCaption(T("Clasificación", "Classification")));
        var infoKind = new OptionButton { Name = "MusicInfoKind", FitToLongestItem = false };
        foreach (var kind in Enum.GetValues<MusicKind>())
            infoKind.AddItem(MusicKindName(kind), (int)kind);
        infoKind.AddThemeStyleboxOverride("normal", MusicBox(new Color(1, 1, 1, 0.06f), Px(12), new Color(1, 1, 1, 0.12f), 1, Px(10), Px(14)));
        infoKind.AddThemeStyleboxOverride("focus", MusicFocus(Px(12)));
        kindBox.AddChild(infoKind);
        infoGrid.AddChild(kindBox);
        var infoRow = new HBoxContainer();
        infoRow.AddThemeConstantOverride("separation", Px(14));
        infoColumn.AddChild(infoRow);
        var infoSave = PillButton("MusicInfoSave", "check", T("Guardar cambios", "Save changes"), primary: true);
        infoRow.AddChild(infoSave);
        var infoStatus = new Label { Name = "MusicInfoStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center };
        infoStatus.AddThemeColorOverride("font_color", dim);
        infoRow.AddChild(infoStatus);

        var artPage = new HBoxContainer { Name = "MusicArtPage", Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
        artPage.AddThemeConstantOverride("separation", Px(24));
        info.AddChild(artPage);
        var versions = new VBoxContainer { Name = "MusicVersions", Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
        versions.AddThemeConstantOverride("separation", Px(10));
        info.AddChild(versions);

        // «Más…»: the rest of the actions, in a floating list under its button.
        var more = new PanelContainer { Name = "MusicMorePanel", Visible = false, ZIndex = 5 };
        more.AddThemeStyleboxOverride("panel", MusicBox(new Color("#1f1f25"), Px(16), new Color(1, 1, 1, 0.12f), 1, Px(8)));
        detail.AddChild(more);
        var moreColumn = new VBoxContainer();
        moreColumn.AddThemeConstantOverride("separation", Px(2));
        more.AddChild(moreColumn);

        var status = new Label { Name = "MusicStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        status.AddThemeColorOverride("font_color", dim);
        page.AddChild(status);

        // ---- The bar: what plays, and the library's own actions ----
        var bar = BuildMusicBar(browser, profile, library: true);
        var barRow = (HBoxContainer)bar.FindChild("MusicBarRow", owned: false)!;
        barRow.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.1f), CustomMinimumSize = new Vector2(1, Px(36)), SizeFlagsVertical = SizeFlags.ShrinkCenter });
        var import = PillButton("MusicImport", "import", T("Importar música", "Import music"));
        var newPlaylist = PillButton("MusicNewPlaylist", "plus", T("Nueva playlist", "New playlist"));
        var back = PillButton("MusicBack", "back", T("Volver", "Back"));
        foreach (var button in new[] { import, newPlaylist, back })
        {
            button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            barRow.AddChild(button);
        }

        // ---- State ----
        var entries = new List<MusicEntry>();
        var cards = new List<Button>();
        MusicEntry? open = null, previewed = null;
        int previewedIndex = -1;
        IReadOnlyList<MusicTrack> shown = [];
        var favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
        var favoriteTracks = _database.Music.FavoriteTracks(profileId);
        IReadOnlyDictionary<long, int> streaming = new Dictionary<long, int>();
        var musicContext = new InterfaceContext(profile, LauncherInterface.Grid, browser, () => null, () => false, null, () => () => reopenAll());

        Button play = null!, shuffle = null!, favorite = null!, moreButton = null!, goToGame = null!;
        Button enqueue = null!, toPlaylist = null!, rename = null!, edit = null!, playlistImage = null!, vinylColor = null!, download = null!,
            favoriteSong = null!, editTrack = null!, downloadTrack = null!, removeDownload = null!, moveUp = null!, moveDown = null!, removeSong = null!, remove = null!;
        Label songHeading = null!;
        Control songLine = null!, removeLine = null!;
        Button Action(string name, string icon, string text, Action pressed, bool primary = false)
        {
            var button = PillButton(name, icon, text, primary);
            button.Pressed += pressed;
            actions.AddChild(button);
            return button;
        }
        Button MoreItem(string name, string text, Action pressed, bool danger = false)
        {
            var button = new Button { Name = name, Text = text, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(Px(300), 0) };
            foreach (string state in new[] { "normal", "disabled" })
                button.AddThemeStyleboxOverride(state, new StyleBoxEmpty { ContentMarginLeft = Px(14), ContentMarginRight = Px(14), ContentMarginTop = Px(9), ContentMarginBottom = Px(9) });
            button.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.08f), Px(10), padding: Px(9), left: Px(14)));
            button.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.14f), Px(10), padding: Px(9), left: Px(14)));
            button.AddThemeStyleboxOverride("focus", MusicBox(new Color(1, 1, 1, 0.12f), Px(10), new Color(1, 1, 1, 0.9f), 2, Px(9), Px(14)));
            button.AddThemeColorOverride("font_color", danger ? new Color("#ff8a8a") : style.Text);
            button.AddThemeColorOverride("font_hover_color", danger ? new Color("#ffa3a3") : style.Text);
            button.AddThemeColorOverride("font_focus_color", danger ? new Color("#ffa3a3") : style.Text);
            button.Pressed += () =>
            {
                CloseMore(focusButton: false);
                pressed();
            };
            button.FocusExited += () => Callable.From(() =>
            {
                if (!IsInstanceValid(more) || !more.Visible)
                    return;
                var owner = GetViewport().GuiGetFocusOwner();
                if (owner is null || !more.IsAncestorOf(owner) && owner != moreButton)
                    CloseMore(focusButton: false);
            }).CallDeferred();
            moreColumn.AddChild(button);
            return button;
        }
        Control MoreLine()
        {
            var line = new ColorRect { Color = new Color(1, 1, 1, 0.1f), CustomMinimumSize = new Vector2(0, 1) };
            moreColumn.AddChild(line);
            return line;
        }

        play = Action("MusicPlay", "play", T("Reproducir", "Play"), () => PlayShown(Math.Max(0, SelectedTrack()), shuffle: false), primary: true);
        shuffle = Action("MusicPlayShuffled", "shuffle", T("Aleatorio", "Shuffle"), () => PlayShown(0, shuffle: true));
        favorite = Action("MusicFavorite", "heart", "", ToggleFavorite);
        moreButton = Action("MusicMore", "options", T("Más…", "More…"), () =>
        {
            if (more.Visible)
                CloseMore();
            else
                OpenMore();
        });
        goToGame = Action("MusicGoToGame", "controller", T("Ir al juego", "Go to the game"), GoToGame);

        enqueue = MoreItem("MusicEnqueue", T("Añadir a la cola", "Add to queue"), () =>
        {
            _music.Enqueue(shown.Select(item => item.Id).ToList());
            status.Text = T($"{shown.Count} canción(es) añadida(s) a la cola.", $"{shown.Count} song(s) added to the queue.");
        });
        toPlaylist = MoreItem("MusicAddToPlaylist", T("Añadir a una playlist…", "Add to a playlist…"), () =>
            ShowAddToPlaylist(profileId, moreButton, shown.Select(item => item.Id).ToList(), () => Reopen()));
        rename = MoreItem("MusicRename", T("Renombrar…", "Rename…"), () =>
        {
            if (open?.Playlist is { } playlist)
                ShowPlaylistName(profileId, moreButton, playlist, id => { RefreshGrid(); OpenKey($"playlist:{id}"); });
            else if (open?.Album is { } album)
                ShowAlbumRename(moreButton, album, () => Reopen());
        });
        edit = MoreItem("MusicEdit", T("Editar álbum…", "Edit album…"), () =>
        {
            if (open?.Album is { } album)
                ShowMusicAlbumEditor(profile, moreButton, album, () => ShowMusic(profile, returnTo, tab, album.Id));
        });
        playlistImage = MoreItem("MusicPlaylistImage", T("Imagen de la playlist…", "Playlist image…"), () =>
        {
            if (open?.Playlist is { } playlist)
                ShowPlaylistImage(profileId, moreButton, playlist, () => { RefreshGrid(); OpenKey($"playlist:{playlist.Id}"); });
        });
        vinylColor = MoreItem("MusicVinylColor", T("Cambiar color de vinilo…", "Change record colour…"), () =>
        {
            if (open?.Album is { } album)
                ShowVinylColor(album, moreButton, () => Reopen());
        });
        download = MoreItem("MusicDownload", T("Descargar para escuchar sin conexión", "Download to listen offline"), () =>
        {
            if (open?.Album is { } album)
                DownloadYouTube(album, null, status, () => Reopen());
        });
        songLine = MoreLine();
        songHeading = new Label { Name = "MusicMoreSong", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true,
            CustomMinimumSize = new Vector2(Px(300), 0) };
        songHeading.AddThemeFontSizeOverride("font_size", Px(12));
        songHeading.AddThemeColorOverride("font_color", dim);
        var songHeadingMargin = new MarginContainer();
        songHeadingMargin.AddThemeConstantOverride("margin_left", Px(14));
        songHeadingMargin.AddThemeConstantOverride("margin_top", Px(4));
        songHeadingMargin.AddChild(songHeading);
        moreColumn.AddChild(songHeadingMargin);
        favoriteSong = MoreItem("MusicFavoriteSong", "", () =>
        {
            if (SelectedSong() is { } song)
            {
                int index = SelectedTrack();
                _database.Music.SetFavoriteTrack(profileId, song.Id, !favoriteTracks.Contains(song.Id));
                Reopen(index);
            }
        });
        editTrack = MoreItem("MusicEditTrack", T("Editar canción…", "Edit song…"), () =>
        {
            if (SelectedSong() is { } song)
            {
                int index = SelectedTrack();
                ShowMusicTrackEditor(moreButton, song, () => Reopen(index));
            }
        });
        downloadTrack = MoreItem("MusicDownloadTrack", T("Descargar canción", "Download song"), () =>
        {
            if (SelectedSong() is { } song && _database.Music.Album(song.AlbumId) is { } album)
            {
                int index = SelectedTrack();
                DownloadYouTube(album, song, status, () => Reopen(index));
            }
        });
        removeDownload = MoreItem("MusicRemoveDownload", T("Quitar descarga", "Remove download"), () =>
        {
            if (SelectedSong() is not { } track)
                return;
            int index = SelectedTrack();
            ConfirmMusic(moreButton, "MusicRemoveDownloadConfirm",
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
        moveUp = MoreItem("MusicMoveUp", T("Subir en la playlist", "Move up"), () => MoveSong(-1));
        moveDown = MoreItem("MusicMoveDown", T("Bajar en la playlist", "Move down"), () => MoveSong(1));
        removeSong = MoreItem("MusicRemoveSong", T("Quitar de la playlist", "Remove from the playlist"), () =>
        {
            if (open?.Playlist is { } playlist && SelectedTrack() is int index and >= 0)
            {
                _database.Music.RemoveFromPlaylist(playlist.Id, index);
                Reopen(Math.Max(0, index - 1));
            }
        });
        removeLine = MoreLine();
        remove = MoreItem("MusicDelete", "", () =>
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
        gridView.SetPressedNoSignal(!_musicListView);
        listView.SetPressedNoSignal(_musicListView);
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
            RefreshGrid();
        };
        onlyOffline.Toggled += on =>
        {
            _musicOnlyOffline = on;
            RefreshGrid();
        };
        settings.Pressed += () => ShowMusicPreferences(profileId, settings);
        back.Pressed += () => returnTo();
        import.Pressed += () => ShowMusicImport(profile, import, () => ShowMusic(profile, returnTo, tab), (section, album) => ShowMusic(profile, returnTo, section, album));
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
                    OpenMore();
            }
            else if (filters.GetChildren().OfType<Control>().Any(control => control.HasFocus()) || header.GetChildren().OfType<Control>().Any(control => control.HasFocus()))
                FocusMain();
            else
                tabs[tab].GrabFocus();
        };
        _interfaceShortcut = false;

        SetView(_musicListView, refresh: false);
        ShowSection(tab, focus: false);
        if (selectedAlbum != 0 && entries.FirstOrDefault(entry => entry.Album?.Id == selectedAlbum
            || entry.Versions?.Any(version => version.Id == selectedAlbum) == true) is { } wanted)
            OpenEntry(wanted.Versions?.FirstOrDefault(version => version.Id == selectedAlbum) is { } version ? wanted with { Album = version, Title = version.Title } : wanted);
        else if (selectedAlbum != 0 && _database.Music.Album(selectedAlbum) is { } other)
            OpenEntry(new MusicEntry(MusicEntryKind.Album, $"album:{other.Id}", other.Title, other.Artist, other));
        else
            FocusMain();
        return;

        Button PillButton(string name, string icon, string text, bool primary = false)
        {
            var button = new Button { Name = name, Text = text, Icon = icon.Length > 0 ? UniversalIcons.Get(icon, Px(18)) : null, ExpandIcon = false };
            button.AddThemeConstantOverride("h_separation", Px(8));
            int side = text.Length == 0 ? Px(13) : Px(18);
            var fill = primary ? style.Accent : new Color(1, 1, 1, 0.07f);
            var border = primary ? style.Accent : new Color(1, 1, 1, 0.1f);
            button.AddThemeStyleboxOverride("normal", MusicBox(fill, Px(999), border, 1, Px(9), side));
            button.AddThemeStyleboxOverride("hover", MusicBox(primary ? style.Accent.Lightened(0.1f) : new Color(1, 1, 1, 0.13f), Px(999), border, 1, Px(9), side));
            button.AddThemeStyleboxOverride("pressed", MusicBox(primary ? style.Accent.Darkened(0.1f) : new Color(1, 1, 1, 0.18f), Px(999), border, 1, Px(9), side));
            button.AddThemeStyleboxOverride("disabled", MusicBox(new Color(1, 1, 1, 0.03f), Px(999), new Color(1, 1, 1, 0.05f), 1, Px(9), side));
            button.AddThemeStyleboxOverride("focus", MusicFocus(Px(999)));
            var ink = primary ? new Color(0.08f, 0.02f, 0.04f) : style.Text;
            foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color", "icon_normal_color", "icon_hover_color", "icon_pressed_color", "icon_focus_color" })
                button.AddThemeColorOverride(state, ink);
            button.AddThemeColorOverride("font_disabled_color", style.TextDim.Darkened(0.3f));
            return button;
        }

        // A toggle in a pill: the sections, the filters and the view. Pressed, it turns white with dark text.
        Button Segment(string name, string icon, string text, ButtonGroup? group, bool pill = false)
        {
            var button = new Button { Name = name, Text = text, ToggleMode = true, ButtonGroup = group, Icon = icon.Length > 0 ? UniversalIcons.Get(icon, Px(18)) : null,
                ExpandIcon = false, TooltipText = text, ActionMode = BaseButton.ActionModeEnum.Press };
            button.AddThemeConstantOverride("h_separation", Px(8));
            var idle = pill ? MusicBox(new Color(1, 1, 1, 0.07f), Px(999), new Color(1, 1, 1, 0.1f), 1, Px(9), Px(16))
                : MusicBox(Colors.Transparent, Px(999), padding: Px(7), left: Px(16));
            var on = pill ? MusicBox(style.Text, Px(999), style.Text, 1, Px(9), Px(16)) : MusicBox(style.Text, Px(999), padding: Px(7), left: Px(16));
            button.AddThemeStyleboxOverride("normal", idle);
            button.AddThemeStyleboxOverride("hover", pill ? MusicBox(new Color(1, 1, 1, 0.13f), Px(999), new Color(1, 1, 1, 0.1f), 1, Px(9), Px(16))
                : MusicBox(new Color(1, 1, 1, 0.08f), Px(999), padding: Px(7), left: Px(16)));
            button.AddThemeStyleboxOverride("pressed", on);
            button.AddThemeStyleboxOverride("hover_pressed", on);
            button.AddThemeStyleboxOverride("focus", MusicFocus(Px(999)));
            var ink = new Color(0.05f, 0.05f, 0.06f);
            foreach (string state in new[] { "font_pressed_color", "font_hover_pressed_color", "icon_pressed_color", "icon_hover_pressed_color" })
                button.AddThemeColorOverride(state, ink);
            foreach (string state in new[] { "font_color", "font_hover_color", "font_focus_color", "icon_normal_color", "icon_hover_color", "icon_focus_color" })
                button.AddThemeColorOverride(state, style.Text);
            return button;
        }

        // A tab of the open entry: its name, underlined in the accent colour when chosen.
        Button UnderlineTab(string name, string text)
        {
            var button = new Button { Name = name, Text = text, ToggleMode = true, ButtonGroup = detailGroup, ActionMode = BaseButton.ActionModeEnum.Press };
            var idle = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = Colors.Transparent, BorderWidthBottom = 3, ContentMarginBottom = Px(10), ContentMarginLeft = Px(2), ContentMarginRight = Px(2) };
            var on = (StyleBoxFlat)idle.Duplicate();
            on.BorderColor = style.Accent;
            var focus = MusicFocus(Px(8));
            button.AddThemeStyleboxOverride("normal", idle);
            button.AddThemeStyleboxOverride("hover", idle);
            button.AddThemeStyleboxOverride("pressed", on);
            button.AddThemeStyleboxOverride("hover_pressed", on);
            button.AddThemeStyleboxOverride("focus", focus);
            button.AddThemeFontSizeOverride("font_size", Px(17));
            button.AddThemeColorOverride("font_color", dim);
            button.AddThemeColorOverride("font_hover_color", style.Text);
            button.AddThemeColorOverride("font_pressed_color", style.Text);
            button.AddThemeColorOverride("font_hover_pressed_color", style.Text);
            button.AddThemeColorOverride("font_focus_color", style.Text);
            detailTabs.AddChild(button);
            return button;
        }

        Label FieldCaption(string text)
        {
            var caption = new Label { Text = text.ToUpperInvariant() };
            caption.AddThemeFontSizeOverride("font_size", Px(12));
            caption.AddThemeColorOverride("font_color", dim);
            return caption;
        }

        LineEdit InfoField(string name, string caption)
        {
            var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            box.AddThemeConstantOverride("separation", Px(6));
            box.AddChild(FieldCaption(caption));
            var field = new LineEdit { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            field.AddThemeStyleboxOverride("normal", MusicBox(new Color(1, 1, 1, 0.06f), Px(12), new Color(1, 1, 1, 0.12f), 1, Px(10), Px(14)));
            field.AddThemeStyleboxOverride("focus", MusicFocus(Px(12)));
            box.AddChild(field);
            infoGrid.AddChild(box);
            return field;
        }

        // The library is gone through by rows: the header, the filters, the cards (with the selected entry beside
        // them) and the bar. An open entry has its actions, its tabs and their page, with the sleeve on the left.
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
            var bottom = bar.FindChildren("*", "Control", owned: false).OfType<Control>()
                .Where(control => control.Visible && control.FocusMode == FocusModeEnum.All && control is BaseButton or HSlider).ToList();
            Row(bottom);
            // The bar is the last row: down stays put instead of jumping sideways.
            foreach (var control in bottom)
                Link(control, Godot.Side.Bottom, control);
            var heads = Usable(header).Concat(Usable(viewRow)).ToList();
            Row(heads);
            var filterRow = Usable(filters);
            Row(filterRow);
            var sectionTab = tabs[tab];
            var previewRow = Usable(previewActions);
            Row(previewRow);
            if (open is null)
            {
                Control firstContent = cards.Count > 0 ? cards[0] : previewRow.FirstOrDefault() ?? (Control)sectionTab;
                foreach (var control in heads)
                {
                    Link(control, Godot.Side.Top, control);
                    Link(control, Godot.Side.Bottom, sectionTab);
                }
                foreach (var control in filterRow)
                {
                    Link(control, Godot.Side.Top, gridView);
                    Link(control, Godot.Side.Bottom, firstContent);
                }
                int columns = Math.Max(1, grid.Columns);
                Control beside = previewRow.FirstOrDefault() ?? (Control)sectionTab;
                for (int index = 0; index < cards.Count; index++)
                {
                    var card = cards[index];
                    Link(card, Godot.Side.Left, index % columns == 0 ? card : cards[index - 1]);
                    Link(card, Godot.Side.Right, index % columns == columns - 1 || index == cards.Count - 1 ? beside : cards[index + 1]);
                    if (index < columns)
                        Link(card, Godot.Side.Top, sectionTab);
                    if (index + columns >= cards.Count && bottom.Count > 0)
                        Link(card, Godot.Side.Bottom, bottom[0]);
                }
                Control back = previewedIndex >= 0 && previewedIndex < cards.Count ? cards[previewedIndex] : cards.FirstOrDefault() ?? (Control)sectionTab;
                foreach (var control in previewRow)
                {
                    Link(control, Godot.Side.Top, filterRow[^1]);
                    if (bottom.Count > 0)
                        Link(control, Godot.Side.Bottom, bottom[^1]);
                }
                if (previewRow.Count > 0)
                    Link(previewRow[0], Godot.Side.Left, back);
                foreach (var control in bottom)
                    Link(control, Godot.Side.Top, back);
                return;
            }
            var actionRow = Usable(actions);
            Row(actionRow);
            var tabRow = Usable(detailTabs);
            Row(tabRow);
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
            {
                Link(actionRow[0], Godot.Side.Left, inspect.Visible ? inspect : actionRow[0]);
                inspect.FocusNeighborRight = inspect.GetPathTo(actionRow[0]);
            }
            Link(inspect, Godot.Side.Left, inspect);
            Link(inspect, Godot.Side.Top, inspect);
            foreach (var control in tabRow)
            {
                Link(control, Godot.Side.Top, actionRow.FirstOrDefault() ?? control);
                Link(control, Godot.Side.Bottom, pageFirst);
            }
            Link(tracks, Godot.Side.Top, currentTab);
            Link(tracks, Godot.Side.Left, inspect.Visible ? inspect : tracks);
            Link(tracks, Godot.Side.Right, tracks);
            if (bottom.Count > 0)
            {
                Link(tracks, Godot.Side.Bottom, bottom[0]);
                foreach (var control in bottom)
                    Link(control, Godot.Side.Top, tracks.Visible ? tracks : pageFirst);
            }
            var versionButtons = versions.GetChildren().OfType<Button>().ToList();
            for (int index = 0; index < versionButtons.Count; index++)
            {
                Link(versionButtons[index], Godot.Side.Top, index == 0 ? currentTab : versionButtons[index - 1]);
                Link(versionButtons[index], Godot.Side.Bottom, index == versionButtons.Count - 1 ? (bottom.FirstOrDefault() ?? versionButtons[index]) : versionButtons[index + 1]);
            }
            var artButtons = artPage.FindChildren("*", "Button", owned: false).OfType<Button>().ToList();
            Row([.. artButtons]);
            foreach (var button in artButtons)
                Link(button, Godot.Side.Top, currentTab);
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
            else if (cards.Count > 0)
                cards[Math.Clamp(previewedIndex, 0, cards.Count - 1)].GrabFocus();
            else
                tabs[tab].GrabFocus();
        }

        void SetView(bool list, bool refresh = true)
        {
            _musicListView = list;
            gridView.SetPressedNoSignal(!list);
            listView.SetPressedNoSignal(list);
            listHeader.Visible = list;
            grid.Columns = list ? 1 : GridColumns();
            grid.AddThemeConstantOverride("v_separation", list ? Px(4) : Px(24));
            if (!refresh)
                return;
            RefreshGrid();
            (list ? listView : gridView).GrabFocus();
        }

        void ShowSection(MusicTab section, bool focus = true)
        {
            tab = section;
            foreach (var (key, button) in tabs)
                button.SetPressedNoSignal(key == section);
            open = null;
            CloseMore(focusButton: false);
            detail.Visible = false;
            header.Visible = filters.Visible = body.Visible = true;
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
                T($"{playlist.TrackCount} canción(es)", $"{playlist.TrackCount} song(s)"), Playlist: playlist);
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
                    T($"Automática · {favoriteTracks.Count} canción(es)", $"Automatic · {favoriteTracks.Count} song(s)")));
                int downloaded = _database.Music.DownloadedTracks().Count;
                playlistEntries.Add(new MusicEntry(MusicEntryKind.Downloaded, "downloaded", T("Descargadas", "Downloaded"),
                    T($"Automática · {downloaded} canción(es)", $"Automatic · {downloaded} song(s)")));
            }
            else if (_musicOnlyFavorites && !_musicOnlyOffline && text.Length == 0 && favoriteTracks.Count > 0)
                playlistEntries.Add(new MusicEntry(MusicEntryKind.FavoriteSongs, "favorites", T("Canciones favoritas", "Favourite songs"),
                    T($"Automática · {favoriteTracks.Count} canción(es)", $"Automatic · {favoriteTracks.Count} song(s)")));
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
            tabs[MusicTab.All].Text = $"{T("Todo", "All")}   {albumEntries.Count + soundtrackEntries.Count + playlistEntries.Count(entry => entry.Kind == MusicEntryKind.Playlist)}";
            tabs[MusicTab.Albums].Text = $"{T("Álbumes", "Albums")}   {albumEntries.Count}";
            tabs[MusicTab.Soundtracks].Text = $"{T("Bandas sonoras", "Soundtracks")}   {soundtrackEntries.Count}";
            tabs[MusicTab.Playlists].Text = $"{T("Playlists", "Playlists")}   {playlistEntries.Count}";
            sort.Text = _musicSort switch
            {
                0 => T("Añadidos recientemente", "Recently added"),
                1 => T("Título", "Title"),
                2 => T("Artista", "Artist"),
                _ => T("Año", "Year")
            };
            sort.TooltipText = T("Cambiar el orden", "Change the order");
            var everything = text.Length == 0 && !_musicOnlyFavorites && !_musicOnlyOffline ? all : _database.Music.Albums();
            long totalTracks = everything.Sum(album => (long)album.TrackCount), totalTime = everything.Sum(album => album.DurationMs);
            int playlistCount = _database.Music.Playlists(profileId).Count;
            summary.Text = string.Join(" · ", new[]
            {
                T($"{everything.Count} álbum(es)", $"{everything.Count} album(s)"), T($"{playlistCount} playlist(s)", $"{playlistCount} playlist(s)"),
                T($"{totalTracks} canción(es)", $"{totalTracks} song(s)"), totalTime > 0 ? LongMusicTime(totalTime) : ""
            }.Where(part => part.Length > 0));

            foreach (var child in grid.GetChildren())
            {
                grid.RemoveChild(child);
                child.QueueFree();
            }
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
                var card = _musicListView ? MusicEntryRow(entry, index, style, streaming, favoriteAlbums) : MusicEntryCard(entry, index, shownSide, style, streaming, favoriteAlbums);
                card.Pressed += () => OpenEntry(entry);
                card.FocusEntered += () => ShowPreview(entry, at);
                card.MouseEntered += () => ShowPreview(entry, at);
                grid.AddChild(card);
                cards.Add(card);
            }
            empty.Text = entries.Count > 0 ? "" : text.Length > 0 || _musicOnlyFavorites || _musicOnlyOffline
                ? T("Nada coincide con la búsqueda o los filtros.", "Nothing matches the search or the filters.")
                : tab == MusicTab.Playlists ? T("Crea una con «Nueva playlist».", "Create one with \"New playlist\".")
                : T("Aún no hay música aquí. Usa «Importar música».", "No music here yet. Use \"Import music\".");
            empty.Visible = empty.Text.Length > 0;
            if (entries.Count > 0)
                ShowPreview(entries[Math.Clamp(previewedIndex, 0, entries.Count - 1)], Math.Clamp(previewedIndex, 0, entries.Count - 1));
            else
                ShowPreview(null, -1);
            WireMusicFocus();
        }

        // The entry beside the cards: its sleeve, data, the first songs and a way to play it without opening it.
        void ShowPreview(MusicEntry? entry, int index)
        {
            previewed = entry;
            previewedIndex = index;
            preview.Visible = entry is not null;
            if (entry is null)
                return;
            var art = MusicEntryArt(entry);
            previewArt.Cover.Texture = art;
            var palette = MusicPalette(entry.Key, art);
            previewArt.SetLabel(ToColor(palette.Accent, 1));
            glowGradient.Colors = [ToColor(palette.Accent, 0.22f), ToColor(palette.Accent, 0)];
            var songs = EntryTracks(entry);
            previewKind.Text = EntryKind(entry);
            previewTitle.Text = entry.Title;
            previewFacts.Text = entry.Album is { } album
                ? string.Join(" · ", new[] { album.Artist, album.Year, T($"{album.TrackCount} canción(es)", $"{album.TrackCount} song(s)"), MusicTime(album.DurationMs) }.Where(value => value.Length > 0))
                : string.Join(" · ", new[] { T($"{songs.Count} canción(es)", $"{songs.Count} song(s)"), songs.Count > 0 ? MusicTime(songs.Sum(song => song.DurationMs)) : "" }.Where(value => value.Length > 0));
            previewPlay.Disabled = previewShuffle.Disabled = songs.Count == 0;
            previewFavorite.Visible = entry.Album is not null;
            if (entry.Album is { } liked)
            {
                bool on = favoriteAlbums.Contains(liked.Id);
                previewFavorite.Modulate = on ? style.Accent.Lightened(0.2f) : Colors.White;
                previewFavorite.TooltipText = previewFavorite.AccessibilityName = on ? T("Quitar de favoritos", "Unfavourite") : T("Favorito", "Favourite");
            }
            foreach (var child in previewSongs.GetChildren())
            {
                previewSongs.RemoveChild(child);
                child.QueueFree();
            }
            for (int at = 0; at < Math.Min(4, songs.Count); at++)
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", Px(12));
                var number = new Label { Text = (at + 1).ToString(), CustomMinimumSize = new Vector2(Px(20), 0) };
                number.AddThemeColorOverride("font_color", dim);
                line.AddChild(number);
                var name = new Label { Text = songs[at].Title, SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
                name.AddThemeColorOverride("font_color", style.Text);
                line.AddChild(name);
                var length = new Label { Text = MusicTime(songs[at].DurationMs) };
                length.AddThemeColorOverride("font_color", dim);
                line.AddChild(length);
                foreach (var label in new[] { number, name, length })
                    label.AddThemeFontSizeOverride("font_size", Px(14));
                previewSongs.AddChild(line);
            }
            if (songs.Count > 4)
            {
                var rest = new Label { Text = T($"y {songs.Count - 4} más", $"and {songs.Count - 4} more") };
                rest.AddThemeFontSizeOverride("font_size", Px(13));
                rest.AddThemeColorOverride("font_color", dim);
                previewSongs.AddChild(rest);
            }
            previewSongsTitle.Visible = songs.Count > 0;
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

        void OpenKey(string key)
        {
            if (entries.FirstOrDefault(entry => entry.Key == key) is { } entry)
                OpenEntry(entry);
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
            header.Visible = filters.Visible = body.Visible = false;
            detail.Visible = true;
            status.Text = "";
            title.Text = entry.Title;
            var art = MusicEntryArt(entry);
            sleeve.Cover.Texture = art;
            sleeve.SetLabel(ToColor(MusicPalette(entry.Key, art).Accent, 1));
            glowGradient.Colors = [ToColor(MusicPalette(entry.Key, art).Accent, 0.22f), ToColor(MusicPalette(entry.Key, art).Accent, 0)];
            kindLabel.Text = EntryKind(entry);
            shown = EntryTracks(entry);
            string section = entry.Album is { } placed ? MusicSectionName(placed.Section) : T("Playlists", "Playlists");
            breadcrumb.Text = $"{T("Biblioteca de música", "Music library")}  ›  {section}";
            facts.Text = entry.Album is { } album
                ? string.Join(" · ", new[] { album.Artist, album.Year, album.Genre, T($"{album.TrackCount} canción(es)", $"{album.TrackCount} song(s)"), MusicTime(album.DurationMs) }.Where(value => value.Length > 0))
                : string.Join(" · ", new[] { T($"{shown.Count} canción(es)", $"{shown.Count} song(s)"), shown.Count > 0 ? MusicTime(shown.Sum(item => item.DurationMs)) : "",
                    entry.Kind switch
                    {
                        MusicEntryKind.Playlist => T("Cada canción cuenta en su sección original.", "Each song counts in its original section."),
                        MusicEntryKind.FavoriteSongs => T("Se actualiza sola con tus canciones favoritas.", "Updates by itself with your favourite songs."),
                        MusicEntryKind.Downloaded => T("Se actualiza sola con las canciones descargadas.", "Updates by itself with the downloaded songs."),
                        _ => ""
                    } }.Where(value => value.Length > 0));
            int online = shown.Count(item => !MusicStore.IsOffline(item));
            offline.Text = shown.Count == 0 ? "" : online == 0
                ? T("✓ Disponible sin conexión", "✓ Available offline")
                : online == shown.Count ? T("☁ Se reproduce en línea", "☁ Plays online")
                : T($"☁ {shown.Count - online} de {shown.Count} canciones disponibles sin conexión", $"☁ {shown.Count - online} of {shown.Count} songs available offline");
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
                buttons[at].SetPressedNoSignal(at == index);
            tracks.Visible = index == 0;
            infoPage.Visible = index == 1;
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
            kindBox.Visible = album;
            infoTitle.GetParent().GetChild<Label>(0).Text = (album ? T("Título", "Title") : T("Nombre", "Name")).ToUpperInvariant();
            if (entry.Album is { } item)
            {
                infoTitle.Text = item.Title;
                infoArtist.Text = item.Artist;
                infoYear.Text = item.Year;
                infoGenre.Text = item.Genre;
                infoGame.Text = item.GameTitle ?? "";
                infoPlatform.Text = item.GamePlatform ?? "";
                infoKind.Select(infoKind.GetItemIndex((int)item.Kind));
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
                    _database.Music.UpdateAlbum(album.Id, infoTitle.Text, infoArtist.Text, infoYear.Text, infoGenre.Text, (MusicKind)infoKind.GetSelectedId());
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
            foreach (var child in artPage.GetChildren())
            {
                artPage.RemoveChild(child);
                child.QueueFree();
            }
            void Tile(string name, string caption, Texture2D? texture, string note, bool round, Action change)
            {
                var tile = new VBoxContainer { Name = name };
                tile.AddThemeConstantOverride("separation", Px(8));
                if (round)
                {
                    var disc = MusicSleeve(name + "Disc", Px(200), Px(200), 0, 0, discOnly: true);
                    disc.SetLabel(texture is null ? ToColor(MusicPalette(entry.Key, MusicEntryArt(entry)).Accent, 1) : Colors.Transparent);
                    if (texture is not null)
                        disc.Cover.Texture = texture;
                    tile.AddChild(disc.Root);
                }
                else
                {
                    // An empty picture still shows its place, with a soft frame and an image icon.
                    var frame = new PanelContainer { CustomMinimumSize = new Vector2(Px(200), Px(200)), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
                    frame.AddThemeStyleboxOverride("panel", texture is null ? MusicBox(new Color(1, 1, 1, 0.05f), Px(12), new Color(1, 1, 1, 0.1f), 1) : new StyleBoxEmpty());
                    frame.AddChild(texture is null
                        ? new TextureRect { Texture = UniversalIcons.Get("image", Px(40)), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = new Color(1, 1, 1, 0.3f) }
                        : new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Texture = texture,
                            Material = RoundedCorners(0.05f) });
                    tile.AddChild(frame);
                }
                var label = new Label { Text = caption };
                label.AddThemeFontSizeOverride("font_size", Px(16));
                label.AddThemeColorOverride("font_color", style.Text);
                tile.AddChild(label);
                var hint = new Label { Text = note };
                hint.AddThemeFontSizeOverride("font_size", Px(13));
                hint.AddThemeColorOverride("font_color", dim);
                tile.AddChild(hint);
                var button = PillButton(name + "Change", "image", T("Cambiar…", "Change…"));
                button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
                button.Pressed += change;
                tile.AddChild(button);
                artPage.AddChild(tile);
            }
            Texture2D? Load(string? path) => path is null ? null : LoadGridMedia(path, reduceMotion: true)?.Frames[0];
            if (entry.Album is { } album)
            {
                void Images(Button? from) => ShowAlbumResources(musicContext, album, from ?? moreButton);
                Tile("MusicArtCover", T("Portada", "Front cover"), Load(album.Cover), album.Cover is null ? T("Sin imagen", "No image") : "", false, () => Images(GetViewport().GuiGetFocusOwner() as Button));
                Tile("MusicArtBack", T("Contraportada", "Back cover"), Load(album.Back), album.Back is null ? T("Sin imagen", "No image") : "", false, () => Images(GetViewport().GuiGetFocusOwner() as Button));
                Tile("MusicArtVinyl", T("Vinilo", "Record"), Load(album.Vinyl), album.Vinyl is null ? T("Etiqueta generada con la portada", "Label made from the cover") : "", true,
                    () => Images(GetViewport().GuiGetFocusOwner() as Button));
            }
            else if (entry.Playlist is { } playlist)
                Tile("MusicArtPlaylist", T("Imagen", "Image"), MusicEntryArt(entry), playlist.Image is null ? T("Generada con sus portadas", "Made from its covers") : "", false,
                    () => ShowPlaylistImage(profileId, moreButton, playlist, () => { RefreshGrid(); OpenKey($"playlist:{playlist.Id}"); }));
        }

        void FillVersions(MusicEntry entry)
        {
            foreach (var child in versions.GetChildren())
            {
                versions.RemoveChild(child);
                child.QueueFree();
            }
            var list = entry.Versions;
            if (list is not { Count: > 1 })
                return;
            for (int index = 0; index < list.Count; index++)
            {
                var version = list[index];
                bool current = version.Id == entry.Album?.Id;
                string caption = string.Join(" · ", new[] { version.GamePlatform ?? "", version.Year, T($"{version.TrackCount} canción(es)", $"{version.TrackCount} song(s)") }
                    .Where(part => part.Length > 0));
                var button = new Button { Name = $"MusicVersion{index}", Text = caption, Alignment = HorizontalAlignment.Left, TooltipText = version.Title,
                    Icon = UniversalIcons.Get(current ? "check" : "disc", Px(18)), ExpandIcon = false, CustomMinimumSize = new Vector2(Px(520), 0),
                    SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
                button.AddThemeConstantOverride("h_separation", Px(12));
                button.AddThemeStyleboxOverride("normal", MusicBox(current ? new Color(1, 1, 1, 0.1f) : new Color(1, 1, 1, 0.04f), Px(14), padding: Px(14), left: Px(18)));
                button.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.12f), Px(14), padding: Px(14), left: Px(18)));
                button.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.16f), Px(14), padding: Px(14), left: Px(18)));
                button.AddThemeStyleboxOverride("focus", MusicFocus(Px(14)));
                button.AddThemeColorOverride("font_color", style.Text);
                button.AddThemeColorOverride("icon_normal_color", current ? style.Accent : dim);
                button.Pressed += () =>
                {
                    string name = button.Name;
                    OpenEntry(entry with { Album = version, Title = version.Title }, page: 3);
                    if (versions.GetChildren().OfType<Button>().FirstOrDefault(other => other.Name == name) is { } again)
                        again.GrabFocus();
                };
                versions.AddChild(button);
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
            var check = UniversalIcons.Get("check", Px(18));
            var cloud = UniversalIcons.Get("cloud", Px(18));
            var heart = UniversalIcons.Get("heart", Px(18));
            for (int index = 0; index < shown.Count; index++)
            {
                var item = shown[index];
                var row = tracks.CreateItem(root);
                row.SetMetadata(0, index);
                bool playing = _music.Track?.Id == item.Id;
                string number = playing ? "▶" : !mixed && item.Number > 0 ? (showDisc ? $"{item.Disc}-{item.Number:00}" : item.Number.ToString()) : (index + 1).ToString();
                row.SetText(0, number);
                row.SetCustomColor(0, playing ? style.Accent.Lightened(0.2f) : dim);
                string from = mixed && albums.GetValueOrDefault(item.AlbumId) is { } album ? album.Title : "";
                row.SetText(1, item.Title);
                row.SetTooltipText(1, item.Title);
                if (playing)
                    row.SetCustomColor(1, style.Accent.Lightened(0.3f));
                string artist = item.Artist.Length > 0 ? item.Artist : albumArtist;
                row.SetText(2, mixed && from.Length > 0 ? (artist.Length > 0 ? $"{artist} · {from}" : from) : artist);
                row.SetCustomColor(2, dim);
                row.SetText(3, MusicTime(item.DurationMs));
                row.SetCustomColor(3, dim);
                bool liked = favoriteTracks.Contains(item.Id);
                row.AddButton(4, heart, 0, false, liked ? T("Quitar de favoritos", "Unfavourite") : T("Canción favorita", "Favourite song"));
                row.SetButtonColor(4, 0, liked ? style.Accent.Lightened(0.2f) : new Color(1, 1, 1, 0.22f));
                bool local = MusicStore.IsOffline(item);
                row.SetIcon(5, local ? check : cloud);
                row.SetIconModulate(5, local ? dim : style.Accent);
                row.SetTooltipText(5, local ? T("Disponible sin conexión", "Available offline") : T("En línea (YouTube)", "Online (YouTube)"));
            }
            if (root.GetChildCount() > 0)
            {
                var chosen = root.GetChild(Math.Clamp(track, 0, root.GetChildCount() - 1));
                chosen.Select(0);
                tracks.ScrollToItem(chosen);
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
            detail.Visible = false;
            header.Visible = filters.Visible = body.Visible = true;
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

        void OpenMore()
        {
            if (open is null)
                return;
            UpdateActions();
            more.Visible = true;
            more.ResetSize();
            var at = moreButton.GlobalPosition - detail.GlobalPosition + new Vector2(0, moreButton.Size.Y + Px(8));
            at.Y = Math.Min(at.Y, Math.Max(0, detail.Size.Y - more.Size.Y));
            at.X = Math.Min(at.X, Math.Max(0, detail.Size.X - more.Size.X));
            more.Position = at;
            WireMusicFocus();
            moreColumn.GetChildren().OfType<Button>().FirstOrDefault(button => button.Visible)?.GrabFocus();
        }

        void CloseMore(bool focusButton = true)
        {
            if (!IsInstanceValid(more) || !more.Visible)
                return;
            more.Visible = false;
            if (focusButton)
                moreButton.GrabFocus();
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
            {
                bool on = favoriteAlbums.Contains(liked.Id);
                favorite.Modulate = on ? style.Accent.Lightened(0.2f) : Colors.White;
                favorite.TooltipText = favorite.AccessibilityName = on ? T("Quitar álbum de favoritos", "Unfavourite album") : T("Álbum favorito", "Favourite album");
            }
            enqueue.Visible = toPlaylist.Visible = songs;
            rename.Visible = album || playlist;
            edit.Visible = vinylColor.Visible = album;
            playlistImage.Visible = playlist;
            download.Visible = album && shown.Any(item => YouTubeLinks.IsStream(item.Path));
            songLine.Visible = songHeading.GetParent<Control>()!.Visible = song is not null;
            songHeading.Text = song is null ? "" : T($"CANCIÓN: {song.Title}", $"SONG: {song.Title}").ToUpperInvariant();
            favoriteSong.Visible = editTrack.Visible = song is not null;
            favoriteSong.Text = song is not null && favoriteTracks.Contains(song.Id) ? T("Quitar canción de favoritos", "Unfavourite song") : T("Canción favorita", "Favourite song");
            downloadTrack.Visible = song is not null && YouTubeLinks.IsStream(song.Path);
            removeDownload.Visible = song is not null && !YouTubeLinks.IsStream(song.Path) && _database.Music.TrackSource(song.Id) is not null;
            moveUp.Visible = moveDown.Visible = removeSong.Visible = playlist && song is not null;
            removeLine.Visible = remove.Visible = album || playlist;
            remove.Text = playlist ? T("Eliminar playlist…", "Delete playlist…") : T("Quitar de la biblioteca…", "Remove from library…");
            moreButton.Disabled = !moreColumn.GetChildren().OfType<Button>().Any(button => button.Visible);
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
            discControl.DrawCircle(centre, radius, new Color("#0d0d0f"));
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

    /// <summary>
    /// A card of the library: the square sleeve with soft corners and its record behind it, which slides out a little
    /// while the card is selected; the name and the artist underneath, and its offline and favourite marks.
    /// </summary>
    private Button MusicEntryCard(MusicEntry entry, int index, int side, LauncherStyle style, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites)
    {
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        var card = new Button { Name = $"MusicCard{index}", CustomMinimumSize = new Vector2(side, side + font * 3.6f), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{entry.Title} · {entry.Subtitle}", TooltipText = entry.Title };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            card.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        column.AddThemeConstantOverride("separation", 6);
        card.AddChild(column);
        var art = MusicEntryArt(entry);
        int disc = (int)(side * 0.9f), rest = (int)(side * 0.05f);
        var sleeve = MusicSleeve("MusicCardCover", side, disc, rest, rest);
        sleeve.Cover.Texture = art;
        sleeve.SetLabel(ToColor(MusicPalette(entry.Key, art).Accent, 1));
        column.AddChild(sleeve.Root);
        // The selection: a white ring around the sleeve, and the record slides out to the right.
        var ring = new Panel { Name = "MusicCardRing", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false, Size = new Vector2(side, side) };
        var ringBox = MusicBox(Colors.Transparent, Math.Max(6, side / 28), new Color(1, 1, 1, 0.95f), 3);
        ringBox.DrawCenter = false;
        ringBox.ExpandMarginLeft = ringBox.ExpandMarginRight = ringBox.ExpandMarginTop = ringBox.ExpandMarginBottom = 4;
        ring.AddThemeStyleboxOverride("panel", ringBox);
        sleeve.Root.AddChild(ring);
        Tween? slide = null;
        void Slide(bool selected)
        {
            ring.Visible = selected;
            // Over its neighbour while selected, so the record that slides out is not hidden under the next card.
            card.ZIndex = selected ? 1 : 0;
            float target = selected ? side * 0.3f : rest;
            slide?.Kill();
            if (_display.ReduceMotion || !card.IsInsideTree())
            {
                sleeve.Disc.Position = new Vector2(target, rest);
                return;
            }
            slide = card.CreateTween();
            slide.TweenProperty(sleeve.Disc, "position:x", target, 0.22).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        card.FocusEntered += () => Slide(true);
        card.FocusExited += () => Slide(false);
        var name = new Label { Name = "MusicCardTitle", Text = entry.Title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(side, 0) };
        name.AddThemeColorOverride("font_color", style.Text);
        column.AddChild(name);
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddChild(line);
        var subtitle = new Label { Name = "MusicCardArtist", Text = entry.Subtitle, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        subtitle.AddThemeColorOverride("font_color", style.TextDim);
        subtitle.AddThemeFontSizeOverride("font_size", Math.Max(12, font - 2));
        line.AddChild(subtitle);
        AddMusicMarks(line, entry, style, streaming, favorites, font);
        return card;
    }

    /// <summary>A row of the list view: a small cover, title and artist, type, year, songs, length and the marks.</summary>
    private Button MusicEntryRow(MusicEntry entry, int index, LauncherStyle style, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites)
    {
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var row = new Button { Name = $"MusicCard{index}", CustomMinimumSize = new Vector2(0, Px(70)), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{entry.Title} · {entry.Subtitle}", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (string state in new[] { "normal", "disabled" })
            row.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        row.AddThemeStyleboxOverride("hover", MusicBox(new Color(1, 1, 1, 0.05f), Px(12)));
        row.AddThemeStyleboxOverride("pressed", MusicBox(new Color(1, 1, 1, 0.1f), Px(12)));
        row.AddThemeStyleboxOverride("hover_pressed", MusicBox(new Color(1, 1, 1, 0.1f), Px(12)));
        row.AddThemeStyleboxOverride("focus", MusicBox(new Color(1, 1, 1, 0.08f), Px(12), new Color(1, 1, 1, 0.92f), 2));
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var (edge, value) in new[] { ("left", 14), ("right", 14), ("top", 7), ("bottom", 7) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        row.AddChild(margin);
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", Px(14));
        margin.AddChild(line);
        line.AddChild(new TextureRect { Name = "MusicCardCover", Texture = MusicEntryArt(entry), CustomMinimumSize = new Vector2(Px(56), Px(56)),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            Material = RoundedCorners(0.08f), MouseFilter = Control.MouseFilterEnum.Ignore });
        var names = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        names.AddThemeConstantOverride("separation", 0);
        line.AddChild(names);
        var title = new Label { Name = "MusicCardTitle", Text = entry.Title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        title.AddThemeColorOverride("font_color", style.Text);
        names.AddChild(title);
        var artist = new Label { Name = "MusicCardArtist", Text = entry.Album?.Artist is { Length: > 0 } who ? who : entry.Subtitle,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        artist.AddThemeColorOverride("font_color", style.TextDim);
        artist.AddThemeFontSizeOverride("font_size", Math.Max(12, font - 2));
        names.AddChild(artist);
        string kind = entry.Album is { } album ? MusicKindName(album.Kind) + (album.GamePlatform is { Length: > 0 } platform ? " · " + platform : "")
            : entry.Kind == MusicEntryKind.Playlist ? T("Playlist", "Playlist") : entry.Kind == MusicEntryKind.Songs ? T("Búsqueda", "Search") : T("Playlist automática", "Automatic playlist");
        var songs = entry.Album is { } counted ? counted.TrackCount : entry.Playlist?.TrackCount ?? -1;
        foreach (var (text, width) in new[]
        {
            (kind, 200), (entry.Album?.Year ?? "", 64), (songs >= 0 ? songs.ToString() : "", 96), (entry.Album is { } timed ? MusicTime(timed.DurationMs) : "", 90)
        })
        {
            var label = new Label { Text = text, CustomMinimumSize = new Vector2(Px(width), 0), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true,
                VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            label.AddThemeColorOverride("font_color", style.Text.Darkened(0.2f));
            label.AddThemeFontSizeOverride("font_size", Math.Max(12, font - 2));
            line.AddChild(label);
        }
        var marks = new HBoxContainer { CustomMinimumSize = new Vector2(Px(28), 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddChild(marks);
        AddMusicMarks(marks, entry, style, streaming, favorites, font);
        return row;
    }

    // Offline mark of an album: a check when every song is on the computer, a cloud when some still stream; a heart for a favourite.
    private void AddMusicMarks(HBoxContainer line, MusicEntry entry, LauncherStyle style, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites, int font)
    {
        if (entry.Album is not { } album)
            return;
        int online = streaming.GetValueOrDefault(album.Id);
        line.AddChild(new TextureRect
        {
            Name = online == 0 ? "MusicCardOffline" : "MusicCardOnline", Texture = UniversalIcons.Get(online == 0 ? "check" : "cloud", font),
            StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Stop,
            Modulate = online == 0 ? style.TextDim : style.Accent,
            TooltipText = online == 0 ? T("Disponible sin conexión", "Available offline")
                : online >= album.TrackCount ? T("Se reproduce en línea", "Plays online") : T($"{online} canción(es) en línea", $"{online} song(s) online")
        });
        if (favorites.Contains(album.Id))
            line.AddChild(new TextureRect { Texture = UniversalIcons.Get("heart", font), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                Modulate = style.Accent, MouseFilter = Control.MouseFilterEnum.Ignore });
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
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicPlaylistImageDialog", T("Imagen de la playlist", "Playlist image"), opener);
        apply.Text = T("Guardar", "Save");
        body.AddChild(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Elige una imagen tuya, o vuelve a la generada con las portadas de sus canciones.", "Choose an image of your own, or go back to the one generated from its songs' covers.") });
        var row = new HBoxContainer();
        var path = new LineEdit { Name = "MusicPlaylistImagePath", SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = T("Imagen (PNG, JPEG, WebP…)", "Image (PNG, JPEG, WebP…)") };
        row.AddChild(path);
        var browse = new Button { Name = "MusicPlaylistImageBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
        row.AddChild(browse);
        body.AddChild(row);
        var generated = new CheckBox { Name = "MusicPlaylistImageGenerated", Text = T("Usar la imagen generada", "Use the generated image"), ButtonPressed = playlist.Image is null };
        body.AddChild(generated);
        var status = new Label { Name = "MusicPlaylistImageStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        path.TextChanged += text => generated.ButtonPressed = text.Trim().Length == 0 && generated.ButtonPressed;
        apply.Pressed += () =>
        {
            try
            {
                if (path.Text.Trim().Length > 0)
                    _database.Music.SetPlaylistImage(profileId, playlist.Id, path.Text.Trim());
                else if (generated.ButtonPressed)
                    _database.Music.SetPlaylistImage(profileId, playlist.Id, null);
                dialog.Hide();
                saved();
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.Print($"Playlist image rejected: {error.GetType().Name}");
                status.Text = T("Revisa la imagen: PNG, JPEG, WebP, BMP o GIF de hasta 20 MB.", "Check the image: PNG, JPEG, WebP, BMP or GIF up to 20 MB.");
            }
        };
        SetPreferencesFocus(apply, cancel, browse, generated);
        OpenPreferencesDialog(dialog, new Vector2I(560, 340), path);
    }

    /// <summary>
    /// The mini player (R8): cover, song and artist, the transport controls, progress, volume, the queue and, in the
    /// library, the button of the full-screen player. Shared by the library and the quick menu (two rows there).
    /// </summary>
    /// <summary>
    /// The height the controller hints take at the bottom of the window (they float over every interface): the
    /// library's bar leaves this strip free under its controls, so the hints never cover the volume or the time.
    /// </summary>
    private static int HintStrip(int font) => (int)Math.Round(font * 2.4f) + 14;

    private Control BuildMusicBar(Container parent, LauncherProfile profile, bool library = false)
    {
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var bar = new PanelContainer { Name = "MusicBar" };
        bar.AddThemeStyleboxOverride("panel", library
            ? new StyleBoxFlat { BgColor = new Color("#121215"), BorderColor = new Color(1, 1, 1, 0.07f), BorderWidthTop = 1,
                ContentMarginLeft = Px(40), ContentMarginRight = Px(40), ContentMarginTop = Px(14), ContentMarginBottom = Px(10) + HintStrip(font) }
            : new StyleBoxEmpty());
        parent.AddChild(bar);
        var rows = new VBoxContainer();
        bar.AddChild(rows);
        // The library's bar is simple (2026-12-18): the song, its progress and Previous, Play and Next, then the
        // library's own buttons; shuffle, repeat, the volume and the queue are in the quick menu and the full players.
        var first = new HBoxContainer { Name = "MusicBarRow" };
        first.AddThemeConstantOverride("separation", Px(14));
        rows.AddChild(first);
        var row = library ? first : new HBoxContainer();
        if (!library)
            rows.AddChild(row);
        var art = new TextureRect { Name = "MusicBarCover", CustomMinimumSize = new Vector2(Px(52), Px(52)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.1f), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        first.AddChild(art);
        var texts = new VBoxContainer { CustomMinimumSize = new Vector2(Px(library ? 340 : 300), 0), SizeFlagsHorizontal = library ? SizeFlags.Fill : SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center };
        texts.AddThemeConstantOverride("separation", library ? Px(4) : 0);
        first.AddChild(texts);
        var now = new Label { Name = "MusicNowPlaying", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        texts.AddChild(now);
        var artist = new Label { Name = "MusicNowArtist", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, Modulate = new Color(1, 1, 1, 0.62f) };
        if (!library)
            texts.AddChild(artist);
        Button Transport(string name, string icon, string tooltip, Action pressed)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, Px(22)), TooltipText = tooltip, AccessibilityName = tooltip, ExpandIcon = false,
                SizeFlagsVertical = SizeFlags.ShrinkCenter };
            button.Pressed += pressed;
            row.AddChild(button);
            return button;
        }
        // In the library the progress sits under the song's name, with the time on both sides.
        var timeline = library ? new HBoxContainer() : row;
        if (library)
        {
            timeline.AddThemeConstantOverride("separation", Px(10));
            texts.AddChild(timeline);
        }
        Transport("MusicPrevious", "previous", T("Anterior", "Previous"), _music.Previous);
        var toggle = Transport("MusicToggle", "play", T("Reproducir", "Play"), _music.Toggle);
        Transport("MusicNext", "next", T("Siguiente", "Next"), _music.Next);
        Button? shuffle = library ? null : Transport("MusicShuffle", "shuffle", T("Aleatorio", "Shuffle"), () => _music.SetShuffle(!_music.Queue.Shuffle));
        Button? repeat = library ? null : Transport("MusicRepeat", "repeat", T("Repetir", "Repeat"), () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)));
        var position = new Label { Name = "MusicPosition", Modulate = new Color(1, 1, 1, 0.62f), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        timeline.AddChild(position);
        var progress = new HSlider { Name = "MusicProgress", SizeFlagsHorizontal = SizeFlags.ExpandFill, MinValue = 0, MaxValue = 1, Step = 0.001,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Posición", "Position"), CustomMinimumSize = new Vector2(Px(120), 0) };
        timeline.AddChild(progress);
        MusicSlider(progress, Px(4));
        var time = new Label { Name = "MusicTime", Modulate = new Color(1, 1, 1, 0.62f), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        timeline.AddChild(time);
        if (library)
        {
            foreach (var label in new[] { position, time })
                label.AddThemeFontSizeOverride("font_size", Math.Max(12, font - 3));
            progress.FocusMode = FocusModeEnum.None;
        }
        HSlider? volume = null;
        if (!library)
        {
            row.AddChild(new TextureRect { Texture = UniversalIcons.Get("audio", Px(20)), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = new Color(1, 1, 1, 0.62f) });
            volume = new HSlider { Name = "MusicVolume", MinValue = 0, MaxValue = 100, Step = 5, CustomMinimumSize = new Vector2(Px(100), 0),
                SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Volumen", "Volume"), Value = _music.Volume };
            row.AddChild(volume);
            MusicSlider(volume, Px(4));
            Transport("MusicQueueButton", "queue", T("Cola", "Queue"), () => ShowMusicQueue(row));
        }
        var accent = LauncherStyles.For(StyleScope.Music, _display.HighContrast).Accent;
        if (!library)
            SteppedSlider(progress, row, accent);
        if (volume is not null)
            SteppedSlider(volume, row, accent);
        bool updating = false;
        long shownAlbum = -1;
        progress.ValueChanged += value =>
        {
            if (!updating && _music.LengthMs > 0)
                _music.Seek((long)(value * _music.LengthMs));
        };
        if (volume is not null)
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
            now.Text = _music.Track is { } track
                ? (_music.Loading ? T("Cargando… ", "Loading… ") : "") + track.Title
                : T("Sin reproducción", "Nothing playing");
            artist.Text = _music.Track is { } song
                ? string.Join(" · ", new[] { song.Artist, _music.Album?.Title ?? "" }.Where(value => value.Length > 0))
                : T("Elige un álbum o una playlist.", "Choose an album or a playlist.");
            long album = _music.Album?.Id ?? 0;
            if (album != shownAlbum)
            {
                shownAlbum = album;
                art.Texture = _music.Album is { } playing && (playing.Cover ?? playing.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
            }
            art.Visible = art.Texture is not null || library;
            toggle.Icon = UniversalIcons.Get(_music.Playing ? "pause" : "play", Px(22));
            toggle.TooltipText = toggle.AccessibilityName = _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play");
            if (shuffle is not null)
            {
                shuffle.Modulate = _music.Queue.Shuffle ? accent : new Color(1, 1, 1, 0.7f);
                shuffle.TooltipText = shuffle.AccessibilityName = _music.Queue.Shuffle ? T("Aleatorio: sí", "Shuffle: on") : T("Aleatorio: no", "Shuffle: off");
            }
            if (repeat is not null)
            {
                repeat.Icon = UniversalIcons.Get(_music.Queue.Repeat == MusicRepeat.One ? "repeat-one" : "repeat", Px(22));
                repeat.Modulate = _music.Queue.Repeat == MusicRepeat.Off ? new Color(1, 1, 1, 0.7f) : accent;
                repeat.TooltipText = repeat.AccessibilityName = _music.Queue.Repeat switch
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
            if (volume is not null)
                volume.Value = _music.Volume;
            updating = false;
        }
        _music.Changed += Update;
        bar.TreeExiting += () => _music.Changed -= Update;
        var clock = new Godot.Timer { WaitTime = 0.25, Autostart = true };
        clock.Timeout += Update;
        bar.AddChild(clock);
        Update();
        _ = profile;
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
