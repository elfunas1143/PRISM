using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The music library (R8), inspired by Apple Music with an identity of its own: a full-screen dark view with a side bar
/// (Albums, Soundtracks, Playlists, Favourites, Search and Statistics), square covers with the album and artist
/// underneath, an album view with a large cover and its song list, the mini player at the bottom and the full-screen
/// player with the colours of the cover. Automatic playlists: favourite songs and downloaded songs. Every song and album
/// says whether it plays without a connection. No lyrics.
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

    private void ShowMusic(LauncherProfile profile, Action returnTo, MusicTab tab = MusicTab.Albums, long selectedAlbum = 0)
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

        var layout = new HBoxContainer { Name = "MusicLayout", SizeFlagsVertical = SizeFlags.ExpandFill };
        layout.AddThemeConstantOverride("separation", 0);
        browser.AddChild(layout);

        // ---- Side bar ----
        var side = new PanelContainer { Name = "MusicSidebar", CustomMinimumSize = new Vector2(Px(250), 0) };
        side.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("#18181b"), BorderColor = new Color(1, 1, 1, 0.06f), BorderWidthRight = 1,
            ContentMarginLeft = Px(18), ContentMarginRight = Px(18), ContentMarginTop = Px(26), ContentMarginBottom = Px(18) });
        layout.AddChild(side);
        var sideColumn = new VBoxContainer();
        sideColumn.AddThemeConstantOverride("separation", Px(4));
        side.AddChild(sideColumn);
        var heading = new Label { Name = "MusicHeading", Text = T("Música", "Music") };
        heading.AddThemeFontSizeOverride("font_size", Px(30));
        heading.AddThemeColorOverride("font_color", style.Text);
        sideColumn.AddChild(heading);
        sideColumn.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(14)) });
        var group = new ButtonGroup();
        var tabs = new Dictionary<MusicTab, Button>();
        foreach (var (key, name, icon, text) in new[]
        {
            (MusicTab.Albums, "MusicAlbums", "music", T("Álbumes", "Albums")),
            (MusicTab.Soundtracks, "MusicSoundtracks", "controller", T("Bandas sonoras", "Soundtracks")),
            (MusicTab.Playlists, "MusicPlaylists", "queue", T("Playlists", "Playlists")),
            (MusicTab.Favorites, "MusicFavorites", "heart", T("Favoritos", "Favourites")),
            (MusicTab.Search, "MusicSearchTab", "search", T("Buscar", "Search")),
            (MusicTab.Statistics, "MusicStatistics", "stats", T("Estadísticas", "Statistics"))
        })
        {
            var button = SideButton(name, icon, text, toggle: true);
            button.ButtonGroup = group;
            sideColumn.AddChild(button);
            tabs[key] = button;
        }
        sideColumn.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var import = SideButton("MusicImport", "import", T("Importar…", "Import…"));
        var settings = SideButton("MusicPreferencesButton", "settings", T("Preferencias…", "Preferences…"));
        var back = SideButton("MusicBack", "back", T("Volver", "Back"));
        foreach (var button in new[] { import, settings, back })
            sideColumn.AddChild(button);
        settings.Pressed += () => ShowMusicPreferences(profileId, settings);
        back.Pressed += returnTo;

        Button SideButton(string name, string icon, string text, bool toggle = false)
        {
            var button = new Button { Name = name, Text = text, ToggleMode = toggle, Alignment = HorizontalAlignment.Left, Icon = UniversalIcons.Get(icon, Px(22)),
                ExpandIcon = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, TooltipText = text };
            button.AddThemeConstantOverride("h_separation", Px(12));
            button.AddThemeFontSizeOverride("font_size", Px(18));
            foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
                button.AddThemeStyleboxOverride(state, state switch
                {
                    "normal" or "disabled" => new StyleBoxEmpty { ContentMarginLeft = Px(12), ContentMarginTop = Px(9), ContentMarginBottom = Px(9) },
                    "hover" => MusicBox(new Color(1, 1, 1, 0.06f), Px(10), padding: Px(9), left: Px(12)),
                    "focus" => MusicFocus(Px(10)),
                    _ => MusicBox(new Color(1, 1, 1, 0.12f), Px(10), padding: Px(9), left: Px(12))
                });
            button.AddThemeColorOverride("font_color", style.TextDim);
            button.AddThemeColorOverride("font_pressed_color", style.Text);
            button.AddThemeColorOverride("font_hover_pressed_color", style.Text);
            button.AddThemeColorOverride("font_focus_color", style.Text);
            button.AddThemeColorOverride("icon_pressed_color", style.Accent);
            button.AddThemeColorOverride("icon_hover_pressed_color", style.Accent);
            return button;
        }

        // ---- Main area ----
        var mainMargin = new MarginContainer { Name = "MusicMain", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 40), ("right", 40), ("top", 30), ("bottom", 12) })
            mainMargin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        layout.AddChild(mainMargin);
        var main = new VBoxContainer();
        main.AddThemeConstantOverride("separation", Px(14));
        mainMargin.AddChild(main);

        // Grid page: the section title, the search field (Search), and the cards.
        var gridPage = new VBoxContainer { Name = "MusicGridPage", SizeFlagsVertical = SizeFlags.ExpandFill };
        gridPage.AddThemeConstantOverride("separation", Px(14));
        main.AddChild(gridPage);
        var gridHead = new HBoxContainer();
        gridPage.AddChild(gridHead);
        var sectionTitle = new Label { Name = "MusicSectionTitle", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sectionTitle.AddThemeFontSizeOverride("font_size", Px(34));
        sectionTitle.AddThemeColorOverride("font_color", style.Text);
        gridHead.AddChild(sectionTitle);
        var newPlaylist = PillButton("MusicNewPlaylist", "edit", T("Nueva playlist…", "New playlist…"));
        gridHead.AddChild(newPlaylist);
        var searchRow = new HBoxContainer { Name = "MusicSearchRow" };
        gridPage.AddChild(searchRow);
        var search = new LineEdit { Name = "MusicSearch", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = T("Álbumes, canciones, artistas o playlists", "Albums, songs, artists or playlists") };
        search.AddThemeStyleboxOverride("normal", MusicBox(new Color(1, 1, 1, 0.08f), Px(10), padding: Px(8), left: Px(14)));
        search.AddThemeStyleboxOverride("focus", MusicFocus(Px(10)));
        searchRow.AddChild(search);
        searchRow.AddChild(TextEntry.KeyboardButton(search, () => _language == LauncherLanguage.Spanish));
        var empty = new Label { Name = "MusicEmpty", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        empty.AddThemeColorOverride("font_color", style.TextDim);
        empty.AddThemeFontSizeOverride("font_size", Px(18));
        gridPage.AddChild(empty);
        var gridScroll = new ScrollContainer { Name = "MusicGridScroll", SizeFlagsVertical = SizeFlags.ExpandFill, FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        gridPage.AddChild(gridScroll);
        var gridMargin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (string edge in new[] { "left", "top", "right", "bottom" })
            gridMargin.AddThemeConstantOverride($"margin_{edge}", Px(6));
        gridScroll.AddChild(gridMargin);
        var grid = new GridContainer { Name = "MusicGrid", Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", Px(26));
        grid.AddThemeConstantOverride("v_separation", Px(26));
        gridMargin.AddChild(grid);
        int coverSide = Px(190);
        gridScroll.Resized += () =>
        {
            int fit = Math.Max(1, (int)((gridScroll.Size.X - Px(12)) / (coverSide + Px(26))));
            if (fit != grid.Columns)
                grid.Columns = fit;
        };

        // Detail page: large cover, title, facts, offline state, actions and the songs.
        var detail = new VBoxContainer { Name = "MusicDetail", SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        detail.AddThemeConstantOverride("separation", Px(18));
        main.AddChild(detail);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", Px(32));
        detail.AddChild(top);
        var cover = new TextureRect { Name = "MusicCover", CustomMinimumSize = new Vector2(Px(270), Px(270)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.04f) };
        top.AddChild(cover);
        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.End };
        info.AddThemeConstantOverride("separation", Px(6));
        top.AddChild(info);
        var kindLabel = new Label { Name = "MusicKind", Uppercase = true };
        kindLabel.AddThemeColorOverride("font_color", style.Accent);
        kindLabel.AddThemeFontSizeOverride("font_size", Px(14));
        info.AddChild(kindLabel);
        var title = new Label { Name = "MusicTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        title.AddThemeFontSizeOverride("font_size", Px(38));
        title.AddThemeColorOverride("font_color", style.Text);
        info.AddChild(title);
        var facts = new Label { Name = "MusicFacts", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        facts.AddThemeColorOverride("font_color", style.TextDim);
        facts.AddThemeFontSizeOverride("font_size", Px(17));
        info.AddChild(facts);
        var offline = new Label { Name = "MusicOffline", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        offline.AddThemeColorOverride("font_color", style.TextDim);
        offline.AddThemeFontSizeOverride("font_size", Px(15));
        info.AddChild(offline);
        // One game's soundtracks on several consoles: a button per version to move between them.
        var versions = new HFlowContainer { Name = "MusicVersions", Visible = false };
        versions.AddThemeConstantOverride("h_separation", Px(8));
        versions.AddThemeConstantOverride("v_separation", Px(6));
        info.AddChild(versions);
        info.AddChild(new Control { CustomMinimumSize = new Vector2(0, Px(6)) });
        var actions = new HFlowContainer { Name = "MusicActions" };
        actions.AddThemeConstantOverride("h_separation", Px(10));
        actions.AddThemeConstantOverride("v_separation", Px(8));
        info.AddChild(actions);
        var tracks = new ItemList { Name = "MusicTracks", AccessibilityName = T("Canciones", "Songs"), SizeFlagsVertical = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, FixedIconSize = new Vector2I(Px(18), Px(18)), IconMode = ItemList.IconModeEnum.Left };
        tracks.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        tracks.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        tracks.AddThemeStyleboxOverride("selected", MusicBox(new Color(1, 1, 1, 0.08f), Px(8)));
        tracks.AddThemeStyleboxOverride("selected_focus", MusicBox(new Color(1, 1, 1, 0.14f), Px(8), new Color(1, 1, 1, 0.85f), 2));
        tracks.AddThemeStyleboxOverride("cursor", new StyleBoxEmpty());
        tracks.AddThemeStyleboxOverride("cursor_unfocused", new StyleBoxEmpty());
        tracks.AddThemeConstantOverride("v_separation", Px(10));
        tracks.AddThemeColorOverride("font_color", style.Text);
        tracks.AddThemeColorOverride("guide_color", new Color(1, 1, 1, 0.06f));
        tracks.AddThemeFontSizeOverride("font_size", Px(17));
        detail.AddChild(tracks);

        var stats = new RichTextLabel { Name = "MusicStatisticsText", SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false, FocusMode = FocusModeEnum.All,
            ScrollFollowing = false, SelectionEnabled = false, BbcodeEnabled = true };
        stats.AddThemeFontSizeOverride("normal_font_size", Px(17));
        main.AddChild(stats);
        var status = new Label { Name = "MusicStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        status.AddThemeColorOverride("font_color", style.TextDim);
        main.AddChild(status);
        var bar = BuildMusicBar(browser, profile, library: true);

        // ---- State ----
        var entries = new List<MusicEntry>();
        var cards = new List<Button>();
        MusicEntry? open = null;
        IReadOnlyList<MusicTrack> shown = [];
        var favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
        var favoriteTracks = _database.Music.FavoriteTracks(profileId);
        IReadOnlyDictionary<long, int> streaming = new Dictionary<long, int>();

        Button play = null!, shuffle = null!, enqueue = null!, toPlaylist = null!, favorite = null!, edit = null!, editTrack = null!, inspect = null!, vinylColor = null!,
            download = null!, downloadTrack = null!, removeDownload = null!, remove = null!, renamePlaylist = null!, playlistImage = null!, removeSong = null!,
            moveUp = null!, moveDown = null!;
        Button Action(string name, string icon, string text, Action pressed, bool primary = false)
        {
            var button = PillButton(name, icon, text, primary);
            button.Pressed += pressed;
            actions.AddChild(button);
            return button;
        }
        Button PillButton(string name, string icon, string text, bool primary = false)
        {
            var button = new Button { Name = name, Text = text, Icon = icon.Length > 0 ? UniversalIcons.Get(icon, Px(18)) : null, ExpandIcon = false };
            button.AddThemeConstantOverride("h_separation", Px(8));
            var fill = primary ? style.Accent : new Color(1, 1, 1, 0.1f);
            button.AddThemeStyleboxOverride("normal", MusicBox(fill, Px(999), padding: Px(8), left: Px(18)));
            button.AddThemeStyleboxOverride("hover", MusicBox(primary ? style.Accent.Lightened(0.1f) : new Color(1, 1, 1, 0.16f), Px(999), padding: Px(8), left: Px(18)));
            button.AddThemeStyleboxOverride("pressed", MusicBox(primary ? style.Accent.Darkened(0.1f) : new Color(1, 1, 1, 0.2f), Px(999), padding: Px(8), left: Px(18)));
            button.AddThemeStyleboxOverride("disabled", MusicBox(new Color(1, 1, 1, 0.04f), Px(999), padding: Px(8), left: Px(18)));
            button.AddThemeStyleboxOverride("focus", MusicFocus(Px(999)));
            button.AddThemeColorOverride("font_color", style.Text);
            button.AddThemeColorOverride("font_disabled_color", style.TextDim.Darkened(0.3f));
            return button;
        }
        play = Action("MusicPlay", "play", T("Reproducir", "Play"), () => PlayShown(Math.Max(0, Selected(tracks)), shuffle: false), primary: true);
        shuffle = Action("MusicPlayShuffled", "shuffle", T("Aleatorio", "Shuffle"), () => PlayShown(0, shuffle: true));
        enqueue = Action("MusicEnqueue", "queue", T("Añadir a la cola", "Add to queue"), () =>
        {
            var ids = SelectedOrAll();
            _music.Enqueue(ids);
            status.Text = T($"{ids.Count} canción(es) añadida(s) a la cola.", $"{ids.Count} song(s) added to the queue.");
        });
        toPlaylist = Action("MusicAddToPlaylist", "collection", T("Añadir a una playlist…", "Add to a playlist…"), () =>
            ShowAddToPlaylist(profileId, toPlaylist, SelectedOrAll(), () => Reopen()));
        favorite = Action("MusicFavorite", "heart", "", ToggleFavorite);
        download = Action("MusicDownload", "download", T("Descargar álbum", "Download album"), () =>
        {
            if (open?.Album is { } album)
                DownloadYouTube(album, null, status, () => Reopen());
        });
        downloadTrack = Action("MusicDownloadTrack", "download", T("Descargar canción", "Download song"), () =>
        {
            if (Selected(tracks) is int index and >= 0 && index < shown.Count && _database.Music.Album(shown[index].AlbumId) is { } album)
                DownloadYouTube(album, shown[index], status, () => Reopen(index));
        });
        removeDownload = Action("MusicRemoveDownload", "trash", T("Quitar descarga", "Remove download"), () =>
        {
            if (Selected(tracks) is not (int index and >= 0) || index >= shown.Count)
                return;
            var track = shown[index];
            ConfirmMusic(removeDownload, "MusicRemoveDownloadConfirm",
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
        edit = Action("MusicEdit", "edit", T("Editar…", "Edit…"), () =>
        {
            if (open?.Album is { } album)
                ShowMusicAlbumEditor(profile, edit, album, () => ShowMusic(profile, returnTo, album.Kind.Section() == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums, album.Id));
        });
        editTrack = Action("MusicEditTrack", "text", T("Editar canción…", "Edit song…"), () =>
        {
            if (Selected(tracks) is int index and >= 0 && index < shown.Count)
                ShowMusicTrackEditor(editTrack, shown[index], () => Reopen(index));
        });
        inspect = Action("MusicInspect", "disc", T("Inspeccionar vinilo", "Inspect record"), () =>
        {
            if (open?.Album is { } album)
                ShowVinylInspection(profile, album, inspect, [.. entries.Select(entry => entry.Album).OfType<MusicAlbum>()]);
        });
        vinylColor = Action("MusicVinylColor", "palette", T("Cambiar color de vinilo", "Change record colour"), () =>
        {
            if (open?.Album is { } album)
                ShowVinylColor(album, vinylColor);
        });
        renamePlaylist = Action("MusicRenamePlaylist", "text", T("Renombrar…", "Rename…"), () =>
        {
            if (open?.Playlist is { } playlist)
                ShowPlaylistName(profileId, renamePlaylist, playlist, id => { RefreshGrid(); OpenKey($"playlist:{id}"); });
        });
        playlistImage = Action("MusicPlaylistImage", "image", T("Imagen…", "Image…"), () =>
        {
            if (open?.Playlist is { } playlist)
                ShowPlaylistImage(profileId, playlistImage, playlist, () => { RefreshGrid(); OpenKey($"playlist:{playlist.Id}"); });
        });
        removeSong = Action("MusicRemoveSong", "trash", T("Quitar canción", "Remove song"), () =>
        {
            if (open?.Playlist is { } playlist && Selected(tracks) is int index and >= 0)
            {
                _database.Music.RemoveFromPlaylist(playlist.Id, index);
                Reopen(Math.Max(0, index - 1));
            }
        });
        moveUp = Action("MusicMoveUp", "", T("Subir", "Move up"), () => MoveSong(-1));
        moveDown = Action("MusicMoveDown", "", T("Bajar", "Move down"), () => MoveSong(1));
        remove = Action("MusicDelete", "trash", "", () =>
        {
            if (open?.Playlist is { } playlist)
                ConfirmMusic(remove, "MusicDeleteConfirm", T($"¿Eliminar la playlist «{playlist.Name}»?", $"Delete the playlist \"{playlist.Name}\"?"), () =>
                {
                    _database.Music.DeletePlaylist(profileId, playlist.Id);
                    CloseEntry();
                });
            else if (open?.Album is { } album)
                ConfirmMusic(remove, "MusicDeleteConfirm", T($"¿Quitar «{album.Title}» de la biblioteca? Los archivos no se borran.",
                    $"Remove \"{album.Title}\" from the library? The files are not deleted."), () =>
                {
                    _database.Music.DeleteAlbum(album.Id);
                    CloseEntry();
                });
        });

        foreach (var (key, button) in tabs)
        {
            var section = key;
            button.Pressed += () => ShowSection(section);
        }
        import.Pressed += () => ShowMusicImport(profile, import, () => ShowMusic(profile, returnTo, tab), (section, album) => ShowMusic(profile, returnTo, section, album));
        newPlaylist.Pressed += () => ShowPlaylistName(profileId, newPlaylist, null, id => { RefreshGrid(); OpenKey($"playlist:{id}"); });
        search.TextChanged += _ => RefreshGrid();
        search.TextSubmitted += _ =>
        {
            if (cards.Count > 0)
                cards[0].GrabFocus();
        };
        tracks.ItemActivated += index => PlayShown((int)index, shuffle: false);
        tracks.ItemSelected += _ => UpdateActions();
        tracks.FocusEntered += UpdateActions;
        tracks.FocusExited += UpdateActions;

        // Back leaves an open album first, then the library.
        _back = () =>
        {
            if (open is not null)
                CloseEntry();
            else
                returnTo();
        };
        _viewOptions = _ =>
        {
            if (sideColumn.GetChildren().OfType<Button>().Any(button => button.HasFocus()))
                FocusMain();
            else
                tabs[tab].GrabFocus();
        };
        _interfaceShortcut = false;

        ShowSection(tab, focus: false);
        if (selectedAlbum != 0 && entries.FirstOrDefault(entry => entry.Album?.Id == selectedAlbum
            || entry.Versions?.Any(version => version.Id == selectedAlbum) == true) is { } wanted)
            OpenEntry(wanted.Versions?.FirstOrDefault(version => version.Id == selectedAlbum) is { } version ? wanted with { Album = version, Title = version.Title } : wanted);
        else if (selectedAlbum != 0 && _database.Music.Album(selectedAlbum) is { } other)
            OpenEntry(new MusicEntry(MusicEntryKind.Album, $"album:{other.Id}", other.Title, other.Artist, other));
        else
            FocusMain();
        return;

        // The library is gone through by zones: the side bar on the left, the section (its search or new-playlist
        // button, then the cards) or the open album (its versions, its actions, then its songs), and the player bar.
        // Left from the main area goes to the section's tab; the edges keep the selection instead of jumping across.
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
            var sectionTab = tabs[tab];
            var sideButtons = sideColumn.GetChildren().OfType<Button>().Where(button => button.Visible).ToList();
            Control mainTarget = open is not null ? (play.Disabled ? tracks : play) : cards.Count > 0 ? cards[0] : stats.Visible ? stats
                : searchRow.Visible ? search : newPlaylist.Visible ? newPlaylist : sectionTab;
            foreach (var button in sideButtons)
            {
                Link(button, Godot.Side.Left, button);
                Link(button, Godot.Side.Right, mainTarget == sectionTab ? button : mainTarget);
            }
            // The player bar keeps its ends.
            // Its controls are one row, the sliders included (they let left and right pass, SteppedSlider): left and
            // right go to the neighbour, never up to the songs.
            var barRow = bar.FindChildren("*", "Control", owned: false).OfType<Control>()
                .Where(control => control.Visible && control.FocusMode == FocusModeEnum.All && control is BaseButton or HSlider).ToList();
            for (int index = 0; index < barRow.Count; index++)
            {
                Link(barRow[index], Godot.Side.Left, barRow[Math.Max(0, index - 1)]);
                Link(barRow[index], Godot.Side.Right, barRow[Math.Min(barRow.Count - 1, index + 1)]);
            }
            var headRow = searchRow.Visible ? searchRow.GetChildren().OfType<Control>().Where(control => control.Visible && control.FocusMode != FocusModeEnum.None).ToList()
                : newPlaylist.Visible ? [newPlaylist] : new List<Control>();
            for (int index = 0; index < headRow.Count; index++)
            {
                Link(headRow[index], Godot.Side.Left, index == 0 ? sectionTab : headRow[index - 1]);
                Link(headRow[index], Godot.Side.Right, index == headRow.Count - 1 ? headRow[index] : headRow[index + 1]);
                Link(headRow[index], Godot.Side.Top, headRow[index]);
                Link(headRow[index], Godot.Side.Bottom, cards.Count > 0 ? cards[0] : headRow[index]);
            }
            int columns = Math.Max(1, grid.Columns);
            for (int index = 0; index < cards.Count; index++)
            {
                var card = cards[index];
                if (index % columns == 0)
                    Link(card, Godot.Side.Left, sectionTab);
                if (index % columns == columns - 1 || index == cards.Count - 1)
                    Link(card, Godot.Side.Right, card);
                if (index < columns)
                    Link(card, Godot.Side.Top, headRow.Count > 0 ? headRow[Math.Min(index * headRow.Count / columns, headRow.Count - 1)] : card);
            }
            stats.FocusNeighborLeft = stats.GetPathTo(sectionTab);
            if (open is null)
                return;
            var versionButtons = versions.Visible ? versions.GetChildren().OfType<Button>().Where(button => button.Visible).ToList() : [];
            var actionButtons = actions.GetChildren().OfType<Button>().Where(button => button.Visible && !button.Disabled).ToList();
            float firstLine = actionButtons.Count > 0 ? actionButtons.Min(button => button.Position.Y) : 0;
            Control belowActions = tracks.ItemCount > 0 ? tracks : actionButtons.FirstOrDefault() ?? (Control)sectionTab;
            for (int index = 0; index < versionButtons.Count; index++)
            {
                Link(versionButtons[index], Godot.Side.Left, index == 0 ? sectionTab : versionButtons[index - 1]);
                Link(versionButtons[index], Godot.Side.Right, index == versionButtons.Count - 1 ? versionButtons[index] : versionButtons[index + 1]);
                Link(versionButtons[index], Godot.Side.Top, versionButtons[index]);
                Link(versionButtons[index], Godot.Side.Bottom, actionButtons.FirstOrDefault() ?? belowActions);
            }
            for (int index = 0; index < actionButtons.Count; index++)
            {
                var action = actionButtons[index];
                Link(action, Godot.Side.Left, index == 0 ? sectionTab : actionButtons[index - 1]);
                Link(action, Godot.Side.Right, index == actionButtons.Count - 1 ? action : actionButtons[index + 1]);
                if (action.Position.Y <= firstLine + 1)
                    Link(action, Godot.Side.Top, versionButtons.Count > 0 ? versionButtons[0] : action);
                // Down goes to the nearest button of the next line of actions, and from the last line to the songs.
                var nextLine = actionButtons.Where(other => other.Position.Y > action.Position.Y + 1).ToList();
                if (nextLine.Count == 0)
                    Link(action, Godot.Side.Bottom, belowActions);
                else
                {
                    float lineY = nextLine.Min(other => other.Position.Y);
                    float centre = action.Position.X + action.Size.X / 2;
                    Link(action, Godot.Side.Bottom, nextLine.Where(other => other.Position.Y <= lineY + 1)
                        .MinBy(other => Math.Abs(other.Position.X + other.Size.X / 2 - centre))!);
                }
            }
            Link(tracks, Godot.Side.Left, sectionTab);
            Link(tracks, Godot.Side.Right, tracks);
            Link(tracks, Godot.Side.Top, actionButtons.FirstOrDefault() ?? versionButtons.FirstOrDefault() ?? (Control)tracks);
        }).CallDeferred();

        void FocusMain()
        {
            if (open is not null)
                play.GrabFocus();
            else if (tab == MusicTab.Search && cards.Count == 0)
                search.GrabFocus();
            else if (cards.Count > 0)
                cards[0].GrabFocus();
            else if (tab == MusicTab.Statistics)
                stats.GrabFocus();
            else
                tabs[tab].GrabFocus();
        }

        void ShowSection(MusicTab section, bool focus = true)
        {
            tab = section;
            foreach (var (key, button) in tabs)
                button.SetPressedNoSignal(key == section);
            open = null;
            detail.Visible = false;
            bool statistics = section == MusicTab.Statistics;
            gridPage.Visible = !statistics;
            stats.Visible = statistics;
            searchRow.Visible = section == MusicTab.Search;
            newPlaylist.Visible = section == MusicTab.Playlists;
            status.Text = "";
            sectionTitle.Text = section switch
            {
                MusicTab.Albums => T("Álbumes", "Albums"),
                MusicTab.Soundtracks => T("Bandas sonoras", "Soundtracks"),
                MusicTab.Playlists => T("Playlists", "Playlists"),
                MusicTab.Favorites => T("Favoritos", "Favourites"),
                MusicTab.Search => T("Buscar", "Search"),
                _ => T("Estadísticas", "Statistics")
            };
            if (statistics)
                stats.Text = StatisticsText();
            else
                RefreshGrid();
            WireMusicFocus();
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
            MusicEntry Favorites() => new(MusicEntryKind.FavoriteSongs, "favorites", T("Canciones favoritas", "Favourite songs"),
                T($"Automática · {favoriteTracks.Count} canción(es)", $"Automatic · {favoriteTracks.Count} song(s)"));
            // The soundtracks of one game share a card where the first of them stands.
            IEnumerable<MusicEntry> SoundtrackEntries(IReadOnlyList<MusicAlbum> albums)
            {
                var groups = albums.Where(album => album.GameKey is not null).GroupBy(album => album.GameKey!)
                    .Where(group => group.Count() > 1).ToDictionary(group => group.Key, group => group.OrderBy(album => album.Id).ToArray());
                var done = new HashSet<string>(StringComparer.Ordinal);
                foreach (var album in albums)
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
            switch (tab)
            {
                case MusicTab.Albums:
                    entries.AddRange(_database.Music.Albums(MusicSection.Albums).Select(AlbumEntry));
                    break;
                case MusicTab.Soundtracks:
                    entries.AddRange(SoundtrackEntries(_database.Music.Albums(MusicSection.Soundtracks)));
                    break;
                case MusicTab.Playlists:
                    // The automatic playlists come first and are always there, like the user's own.
                    entries.Add(Favorites());
                    int downloaded = _database.Music.DownloadedTracks().Count;
                    entries.Add(new MusicEntry(MusicEntryKind.Downloaded, "downloaded", T("Descargadas", "Downloaded"),
                        T($"Automática · {downloaded} canción(es)", $"Automatic · {downloaded} song(s)")));
                    entries.AddRange(_database.Music.Playlists(profileId).Select(PlaylistEntry));
                    break;
                case MusicTab.Favorites:
                    if (favoriteTracks.Count > 0)
                        entries.Add(Favorites());
                    entries.AddRange(_database.Music.Albums().Where(album => favoriteAlbums.Contains(album.Id)).Select(AlbumEntry));
                    break;
                case MusicTab.Search when text.Length > 0:
                    int songs = _database.Music.SearchTracks(text).Count;
                    if (songs > 0)
                        entries.Add(new MusicEntry(MusicEntryKind.Songs, "songs", T("Canciones", "Songs"),
                            T($"{songs} coincidencia(s) con «{text}»", $"{songs} match(es) for \"{text}\"")));
                    entries.AddRange(_database.Music.Albums(null, text).Select(AlbumEntry));
                    entries.AddRange(_database.Music.Playlists(profileId).Where(playlist => playlist.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
                        .Select(PlaylistEntry));
                    break;
            }
            foreach (var child in grid.GetChildren())
            {
                grid.RemoveChild(child);
                child.QueueFree();
            }
            cards.Clear();
            for (int index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                var card = MusicEntryCard(entry, index, coverSide, style, streaming, favoriteAlbums);
                card.Pressed += () => OpenEntry(entry);
                grid.AddChild(card);
                cards.Add(card);
            }
            empty.Text = entries.Count > 0 ? "" : tab switch
            {
                MusicTab.Favorites => T("Marca álbumes o canciones como favoritos para verlos aquí.", "Mark albums or songs as favourites to see them here."),
                MusicTab.Search when text.Length == 0 => T("Escribe para buscar en toda tu música.", "Type to search all your music."),
                MusicTab.Search => T("Nada coincide con la búsqueda.", "Nothing matches the search."),
                _ => T("Aún no hay música en esta sección. Usa «Importar…».", "No music in this section yet. Use \"Import…\".")
            };
            empty.Visible = empty.Text.Length > 0;
            WireMusicFocus();
        }

        void OpenKey(string key)
        {
            if (entries.FirstOrDefault(entry => entry.Key == key) is { } entry)
                OpenEntry(entry);
        }

        void OpenEntry(MusicEntry entry, int track = 0)
        {
            favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
            favoriteTracks = _database.Music.FavoriteTracks(profileId);
            // An album or playlist may have changed (renamed, new image, songs): read it again.
            if (entry.Album is { } stale && _database.Music.Album(stale.Id) is { } fresh)
                entry = entry with { Album = fresh, Title = fresh.Title };
            FillVersions(entry);
            if (entry.Playlist is { } old && _database.Music.Playlists(profileId).FirstOrDefault(item => item.Id == old.Id) is { } current)
                entry = entry with { Playlist = current, Title = current.Name };
            open = entry;
            gridPage.Visible = false;
            stats.Visible = false;
            detail.Visible = true;
            title.Text = entry.Title;
            cover.Texture = MusicEntryArt(entry);
            switch (entry.Kind)
            {
                case MusicEntryKind.Album when entry.Album is { } album:
                    kindLabel.Text = MusicKindName(album.Kind) + (album.GamePlatform is { Length: > 0 } platform ? " · " + platform : "");
                    shown = _database.Music.Tracks(album.Id);
                    facts.Text = string.Join(" · ", new[] { album.Artist, album.Year, album.Genre,
                        T($"{album.TrackCount} canción(es)", $"{album.TrackCount} song(s)"), MusicTime(album.DurationMs) }.Where(value => value.Length > 0));
                    break;
                case MusicEntryKind.Playlist when entry.Playlist is { } playlist:
                    kindLabel.Text = T("Playlist", "Playlist");
                    shown = _database.Music.PlaylistTracks(playlist.Id);
                    facts.Text = TracksFacts(T("Cada canción cuenta en su sección original.", "Each song counts in its original section."));
                    break;
                case MusicEntryKind.FavoriteSongs:
                    kindLabel.Text = T("Playlist automática", "Automatic playlist");
                    shown = _database.Music.TracksById(favoriteTracks).Values.OrderBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
                    facts.Text = TracksFacts(T("Se actualiza sola con tus canciones favoritas.", "Updates by itself with your favourite songs."));
                    break;
                case MusicEntryKind.Downloaded:
                    kindLabel.Text = T("Playlist automática", "Automatic playlist");
                    shown = _database.Music.DownloadedTracks();
                    facts.Text = TracksFacts(T("Se actualiza sola con las canciones descargadas.", "Updates by itself with the downloaded songs."));
                    break;
                default:
                    kindLabel.Text = T("Búsqueda", "Search");
                    shown = _database.Music.SearchTracks(search.Text.Trim());
                    facts.Text = TracksFacts("");
                    break;
            }
            int online = shown.Count(item => !MusicStore.IsOffline(item));
            offline.Text = shown.Count == 0 ? "" : online == 0
                ? T("✓ Disponible sin conexión", "✓ Available offline")
                : online == shown.Count ? T("☁ Se reproduce en línea", "☁ Plays online")
                : T($"☁ {shown.Count - online} de {shown.Count} canciones disponibles sin conexión", $"☁ {shown.Count - online} of {shown.Count} songs available offline");
            FillTracks(track);
            UpdateActions();
            WireMusicFocus();
            play.GrabFocus();
        }

        void FillVersions(MusicEntry entry)
        {
            foreach (var child in versions.GetChildren())
            {
                versions.RemoveChild(child);
                child.QueueFree();
            }
            var list = entry.Versions;
            versions.Visible = list is { Count: > 1 };
            if (list is not { Count: > 1 })
                return;
            versions.AddChild(new Label { Text = T("Versiones:", "Versions:"), VerticalAlignment = VerticalAlignment.Center });
            for (int index = 0; index < list.Count; index++)
            {
                var version = list[index];
                bool shared = list.Count(other => string.Equals(other.GamePlatform, version.GamePlatform, StringComparison.OrdinalIgnoreCase)) > 1;
                string caption = version.GamePlatform is { Length: > 0 } platform && !shared ? platform
                    : version.GamePlatform is { Length: > 0 } same ? $"{same} · {version.Title}" : version.Title;
                var button = PillButton($"MusicVersion{index}", version.Id == entry.Album?.Id ? "check" : "disc", caption, version.Id == entry.Album?.Id);
                button.TooltipText = version.Title;
                button.Pressed += () =>
                {
                    OpenEntry(entry with { Album = version, Title = version.Title });
                    if (versions.GetChildren().OfType<Button>().FirstOrDefault(other => other.Name == button.Name) is { } again)
                        again.GrabFocus();
                };
                versions.AddChild(button);
            }
        }

        string TracksFacts(string note)
        {
            long total = shown.Sum(item => item.DurationMs);
            return string.Join(" · ", new[] { T($"{shown.Count} canción(es)", $"{shown.Count} song(s)"), total > 0 ? MusicTime(total) : "", note }
                .Where(value => value.Length > 0));
        }

        void FillTracks(int track)
        {
            tracks.Clear();
            bool showDisc = shown.Select(item => item.Disc).Distinct().Count() > 1;
            bool mixed = open?.Kind != MusicEntryKind.Album;
            var albums = mixed ? shown.Select(item => item.AlbumId).Distinct().ToDictionary(id => id, id => _database.Music.Album(id)) : [];
            var check = UniversalIcons.Get("check", Px(18));
            var cloud = UniversalIcons.Get("cloud", Px(18));
            foreach (var item in shown)
            {
                string number = !mixed && item.Number > 0 ? (showDisc ? $"{item.Disc}-{item.Number:00}   " : $"{item.Number:00}   ") : "";
                string from = mixed && albums.GetValueOrDefault(item.AlbumId) is { } album ? " · " + album.Title : "";
                int at = tracks.AddItem($"{number}{(favoriteTracks.Contains(item.Id) ? "♥ " : "")}{item.Title}{(item.Artist.Length > 0 ? " — " + item.Artist : "")}{from}   {MusicTime(item.DurationMs)}",
                    MusicStore.IsOffline(item) ? check : cloud);
                tracks.SetItemTooltip(at, MusicStore.IsOffline(item) ? T("Disponible sin conexión", "Available offline") : T("En línea (YouTube)", "Online (YouTube)"));
                tracks.SetItemIconModulate(at, MusicStore.IsOffline(item) ? style.TextDim : style.Accent);
            }
            if (tracks.ItemCount > 0)
                tracks.Select(Math.Clamp(track, 0, tracks.ItemCount - 1));
        }

        void Reopen(int track = 0)
        {
            if (open is { } entry)
            {
                bool listFocused = tracks.HasFocus();
                RefreshGrid();
                var again = entries.FirstOrDefault(item => item.Key == entry.Key) ?? entry;
                // A game's card keeps showing the version that was open.
                if (again.Versions?.FirstOrDefault(version => version.Id == entry.Album?.Id) is { } version)
                    again = again with { Album = version, Title = version.Title };
                OpenEntry(again, track);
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
            detail.Visible = false;
            gridPage.Visible = true;
            status.Text = "";
            RefreshGrid();
            int index = entries.FindIndex(entry => entry.Key == key);
            if (index >= 0)
                cards[index].GrabFocus();
            else
                FocusMain();
        }

        void UpdateActions()
        {
            if (!IsInstanceValid(actions))
                return;
            bool album = open?.Album is not null, playlist = open?.Playlist is not null, songs = shown.Count > 0;
            int selected = Selected(tracks);
            var song = selected >= 0 && selected < shown.Count ? shown[selected] : null;
            play.Disabled = shuffle.Disabled = enqueue.Disabled = toPlaylist.Disabled = !songs;
            favorite.Visible = album || songs;
            favorite.Text = FavoriteTextFor();
            edit.Visible = inspect.Visible = vinylColor.Visible = album;
            download.Visible = album && shown.Any(item => YouTubeLinks.IsStream(item.Path));
            downloadTrack.Visible = song is not null && YouTubeLinks.IsStream(song.Path);
            removeDownload.Visible = song is not null && !YouTubeLinks.IsStream(song.Path) && _database.Music.TrackSource(song.Id) is not null;
            editTrack.Visible = songs;
            remove.Visible = album || playlist;
            remove.Text = playlist ? T("Eliminar playlist…", "Delete playlist…") : T("Quitar de la biblioteca…", "Remove from library…");
            renamePlaylist.Visible = playlistImage.Visible = removeSong.Visible = moveUp.Visible = moveDown.Visible = playlist;
            removeSong.Disabled = moveUp.Disabled = moveDown.Disabled = !songs;
            WireMusicFocus();
        }

        // The favourite button acts on the album, or on the selected song while the song list has the focus.
        string FavoriteTextFor()
        {
            if (open?.Album is { } album && !tracks.HasFocus())
                return favoriteAlbums.Contains(album.Id) ? T("Quitar álbum de favoritos", "Unfavourite album") : T("Álbum favorito", "Favourite album");
            return Selected(tracks) is int index and >= 0 && index < shown.Count && favoriteTracks.Contains(shown[index].Id)
                ? T("Quitar canción de favoritos", "Unfavourite song") : T("Canción favorita", "Favourite song");
        }

        void ToggleFavorite()
        {
            int track = Math.Max(0, Selected(tracks));
            if (open?.Album is { } album && !tracks.HasFocus())
                _database.Music.SetFavoriteAlbum(profileId, album.Id, !favoriteAlbums.Contains(album.Id));
            else if (track < shown.Count)
                _database.Music.SetFavoriteTrack(profileId, shown[track].Id, !favoriteTracks.Contains(shown[track].Id));
            bool list = tracks.HasFocus();
            Reopen(track);
            if (!list)
                favorite.GrabFocus();
        }

        void MoveSong(int step)
        {
            int index = Selected(tracks);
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
        }

        List<long> SelectedOrAll()
        {
            if (tracks.HasFocus() && Selected(tracks) is int index and >= 0 && index < shown.Count)
                return [shown[index].Id];
            return shown.Select(item => item.Id).ToList();
        }

        string StatisticsText()
        {
            var lines = new List<string>();
            foreach (var section in new[] { MusicSection.Soundtracks, MusicSection.Albums })
            {
                var result = _database.Music.Statistics(profileId, section);
                lines.Add($"[font_size={Px(22)}][b]{MusicSectionName(section)}[/b][/font_size]");
                lines.Add(T($"Reproducciones: {result.Plays} · Tiempo escuchado: {MusicTime(result.Seconds * 1000)}",
                    $"Plays: {result.Plays} · Time listened: {MusicTime(result.Seconds * 1000)}"));
                foreach (var (caption, rows) in new[] { (T("Canciones", "Songs"), result.Tracks), (T("Álbumes", "Albums"), result.Albums), (T("Artistas", "Artists"), result.Artists) })
                {
                    if (rows.Count == 0)
                        continue;
                    lines.Add($"[color=#{style.TextDim.ToHtml(false)}]{caption}[/color]");
                    lines.AddRange(rows.Select((row, rank) => $"  {rank + 1}. {row.Name}{(row.Detail.Length > 0 ? " · " + row.Detail : "")} — " +
                        T($"{row.Plays} repr. · {MusicTime(row.Seconds * 1000)}", $"{row.Plays} plays · {MusicTime(row.Seconds * 1000)}")));
                }
                if (result.Plays == 0 && result.Seconds == 0)
                    lines.Add(T("  Sin escuchas todavía.", "  Nothing heard yet."));
                lines.Add("");
            }
            return string.Join("\n", lines);
        }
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

    /// <summary>A card of the library: the square cover with soft corners, the name and the artist underneath, and its offline mark.</summary>
    private Button MusicEntryCard(MusicEntry entry, int index, int side, LauncherStyle style, IReadOnlyDictionary<long, int> streaming, IReadOnlySet<long> favorites)
    {
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        var card = new Button { Name = $"MusicCard{index}", CustomMinimumSize = new Vector2(side, side + font * 3.4f), FocusMode = FocusModeEnum.All,
            AccessibilityName = $"{entry.Title} · {entry.Subtitle}", TooltipText = entry.Title };
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
            card.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        var focus = MusicFocus(12);
        focus.ExpandMarginLeft = focus.ExpandMarginRight = focus.ExpandMarginTop = 8;
        focus.ExpandMarginBottom = 4;
        card.AddThemeStyleboxOverride("focus", focus);
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        column.AddThemeConstantOverride("separation", 4);
        card.AddChild(column);
        var picture = new TextureRect { Name = "MusicCardCover", CustomMinimumSize = new Vector2(side, side), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Texture = MusicEntryArt(entry), MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = RoundedCorners(0.05f) };
        column.AddChild(picture);
        var name = new Label { Name = "MusicCardTitle", Text = entry.Title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(side, 0) };
        name.AddThemeColorOverride("font_color", style.Text);
        column.AddChild(name);
        var line = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        column.AddChild(line);
        var subtitle = new Label { Name = "MusicCardArtist", Text = entry.Subtitle, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        subtitle.AddThemeColorOverride("font_color", style.TextDim);
        line.AddChild(subtitle);
        // Offline mark of an album: a check when every song is on the computer, a cloud when some still stream.
        if (entry.Album is { } album)
        {
            int online = streaming.GetValueOrDefault(album.Id);
            var mark = new TextureRect
            {
                Name = online == 0 ? "MusicCardOffline" : "MusicCardOnline", Texture = UniversalIcons.Get(online == 0 ? "check" : "cloud", font),
                StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Stop,
                Modulate = online == 0 ? style.TextDim : style.Accent,
                TooltipText = online == 0 ? T("Disponible sin conexión", "Available offline")
                    : online >= album.TrackCount ? T("Se reproduce en línea", "Plays online") : T($"{online} canción(es) en línea", $"{online} song(s) online")
            };
            line.AddChild(mark);
            if (favorites.Contains(album.Id))
                line.AddChild(new TextureRect { Texture = UniversalIcons.Get("heart", font), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
                    Modulate = style.Accent, MouseFilter = Control.MouseFilterEnum.Ignore });
        }
        return card;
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
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicPlaylistImageDialog", T("Imagen de la playlist", "Playlist image"), opener);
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
            ? new StyleBoxFlat { BgColor = new Color("#1c1c1f"), BorderColor = new Color(1, 1, 1, 0.07f), BorderWidthTop = 1,
                ContentMarginLeft = Px(18), ContentMarginRight = Px(18), ContentMarginTop = Px(10), ContentMarginBottom = Px(10) + HintStrip(font) }
            : new StyleBoxEmpty());
        parent.AddChild(bar);
        var rows = new VBoxContainer();
        bar.AddChild(rows);
        var first = new HBoxContainer();
        first.AddThemeConstantOverride("separation", Px(14));
        rows.AddChild(first);
        var row = library ? first : new HBoxContainer();
        if (!library)
            rows.AddChild(row);
        var art = new TextureRect { Name = "MusicBarCover", CustomMinimumSize = new Vector2(Px(52), Px(52)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Material = RoundedCorners(0.1f) };
        first.AddChild(art);
        var texts = new VBoxContainer { CustomMinimumSize = new Vector2(Px(library ? 260 : 300), 0), SizeFlagsHorizontal = library ? SizeFlags.Fill : SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center };
        texts.AddThemeConstantOverride("separation", 0);
        first.AddChild(texts);
        var now = new Label { Name = "MusicNowPlaying", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true };
        texts.AddChild(now);
        var artist = new Label { Name = "MusicNowArtist", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, Modulate = new Color(1, 1, 1, 0.62f) };
        texts.AddChild(artist);
        Button Transport(string name, string icon, string tooltip, Action pressed)
        {
            var button = new Button { Name = name, Icon = UniversalIcons.Get(icon, Px(22)), TooltipText = tooltip, AccessibilityName = tooltip, ExpandIcon = false };
            button.Pressed += pressed;
            row.AddChild(button);
            return button;
        }
        Transport("MusicPrevious", "previous", T("Anterior", "Previous"), _music.Previous);
        var toggle = Transport("MusicToggle", "play", T("Reproducir", "Play"), _music.Toggle);
        Transport("MusicNext", "next", T("Siguiente", "Next"), _music.Next);
        var shuffle = Transport("MusicShuffle", "shuffle", T("Aleatorio", "Shuffle"), () => _music.SetShuffle(!_music.Queue.Shuffle));
        var repeat = Transport("MusicRepeat", "repeat", T("Repetir", "Repeat"), () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)));
        var position = new Label { Name = "MusicPosition", Modulate = new Color(1, 1, 1, 0.62f), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(position);
        var progress = new HSlider { Name = "MusicProgress", SizeFlagsHorizontal = SizeFlags.ExpandFill, MinValue = 0, MaxValue = 1, Step = 0.001,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Posición", "Position"), CustomMinimumSize = new Vector2(Px(120), 0) };
        row.AddChild(progress);
        MusicSlider(progress, Px(4));
        var time = new Label { Name = "MusicTime", Modulate = new Color(1, 1, 1, 0.62f), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(time);
        row.AddChild(new TextureRect { Texture = UniversalIcons.Get("audio", Px(20)), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Modulate = new Color(1, 1, 1, 0.62f) });
        var volume = new HSlider { Name = "MusicVolume", MinValue = 0, MaxValue = 100, Step = 5, CustomMinimumSize = new Vector2(Px(100), 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Volumen", "Volume"), Value = _music.Volume };
        row.AddChild(volume);
        MusicSlider(volume, Px(4));
        Transport("MusicQueueButton", "queue", T("Cola", "Queue"), () => ShowMusicQueue(row));
        if (library)
            Transport("MusicFullPlayerButton", "fullscreen", T("Reproductor a pantalla completa", "Full-screen player"), () => ShowMusicPlayer(row));
        var accent = LauncherStyles.For(StyleScope.Music, _display.HighContrast).Accent;
        SteppedSlider(progress, row, accent);
        SteppedSlider(volume, row, accent);
        bool updating = false;
        long shownAlbum = -1;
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
            shuffle.Modulate = _music.Queue.Shuffle ? accent : new Color(1, 1, 1, 0.7f);
            shuffle.TooltipText = shuffle.AccessibilityName = _music.Queue.Shuffle ? T("Aleatorio: sí", "Shuffle: on") : T("Aleatorio: no", "Shuffle: off");
            repeat.Icon = UniversalIcons.Get(_music.Queue.Repeat == MusicRepeat.One ? "repeat-one" : "repeat", Px(22));
            repeat.Modulate = _music.Queue.Repeat == MusicRepeat.Off ? new Color(1, 1, 1, 0.7f) : accent;
            repeat.TooltipText = repeat.AccessibilityName = _music.Queue.Repeat switch
            {
                MusicRepeat.Off => T("Repetir: no", "Repeat: off"),
                MusicRepeat.All => T("Repetir: todo", "Repeat: all"),
                _ => T("Repetir: una", "Repeat: one")
            };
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
