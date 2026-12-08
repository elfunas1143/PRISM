using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;

/// <summary>
/// The music section: a modern player with soundtracks and albums kept apart, playlists, favourites, statistics,
/// search, the queue and the player bar. Import asks for every album's kind; the suggestion is only a starting point.
/// </summary>
public partial class ProfilesScreen
{
    private enum MusicTab { Soundtracks, Albums, Playlists, Favorites, Statistics }

    private string MusicKindName(MusicKind kind) => kind switch
    {
        MusicKind.Game => T("Banda sonora · videojuego", "Soundtrack · video game"),
        MusicKind.Movie => T("Banda sonora · película", "Soundtrack · film"),
        MusicKind.Series => T("Banda sonora · serie", "Soundtrack · series"),
        MusicKind.Anime => T("Banda sonora · anime", "Soundtrack · anime"),
        MusicKind.OtherMedia => T("Banda sonora · otros medios", "Soundtrack · other media"),
        MusicKind.Album => T("Álbum", "Album"),
        MusicKind.Single => T("Single", "Single"),
        MusicKind.Ep => T("EP", "EP"),
        MusicKind.Compilation => T("Recopilación", "Compilation"),
        _ => T("Concierto", "Concert")
    };

    private string MusicSectionName(MusicSection section) => section == MusicSection.Soundtracks ? T("Bandas sonoras", "Soundtracks") : T("Álbumes", "Albums");

    private static string MusicTime(long milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{time.Minutes}:{time.Seconds:00}";
    }

    private void ShowMusic(LauncherProfile profile, Action returnTo, MusicTab tab = MusicTab.Soundtracks, long selectedAlbum = 0)
    {
        var browser = BeginInterface(profile, "MusicBrowser", null);
        _back = returnTo;
        long profileId = profile.Id;
        var tools = new HBoxContainer();
        var heading = new Label { Text = T("Música", "Music"), SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        tools.AddChild(heading);
        // The tabs have a row of their own and shrink with the window.
        var tabRow = new HBoxContainer { Name = "MusicTabs" };
        var tabs = new Dictionary<MusicTab, Button>();
        var group = new ButtonGroup();
        foreach (var (key, name, text) in new[]
        {
            (MusicTab.Soundtracks, "MusicSoundtracks", T("Bandas sonoras", "Soundtracks")),
            (MusicTab.Albums, "MusicAlbums", T("Álbumes", "Albums")),
            (MusicTab.Playlists, "MusicPlaylists", T("Listas", "Playlists")),
            (MusicTab.Favorites, "MusicFavorites", T("Favoritos", "Favourites")),
            (MusicTab.Statistics, "MusicStatistics", T("Estadísticas", "Statistics"))
        })
        {
            var button = new Button { Name = name, Text = text, ToggleMode = true, ButtonGroup = group, ButtonPressed = key == tab,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, ClipText = true, TooltipText = text };
            button.Pressed += () => ShowMusic(profile, returnTo, key);
            tabRow.AddChild(button);
            tabs[key] = button;
        }
        var import = new Button { Name = "MusicImport", Text = T("Importar…", "Import…") };
        tools.AddChild(import);
        var settings = new Button { Name = "MusicPreferencesButton", Text = T("Preferencias…", "Preferences…") };
        settings.Pressed += () => ShowMusicPreferences(profileId, settings);
        tools.AddChild(settings);
        var back = new Button { Name = "MusicBack", Text = T("Volver", "Back") };
        back.Pressed += returnTo;
        tools.AddChild(back);
        browser.AddChild(tools);
        browser.AddChild(tabRow);

        var searchRow = new HBoxContainer();
        var search = new LineEdit { Name = "MusicSearch", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = T("Buscar álbumes, canciones o artistas", "Search albums, songs or artists") };
        searchRow.AddChild(search);
        var keyboard = TextEntry.KeyboardButton(search, () => _language == LauncherLanguage.Spanish);
        searchRow.AddChild(keyboard);
        browser.AddChild(searchRow);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        browser.AddChild(body);
        var list = new ItemList { AccessibilityName = T("Álbumes", "Albums"), Name = "MusicList", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            AutoHeight = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        body.AddChild(list);
        var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        body.AddChild(detail);
        var top = new HBoxContainer();
        detail.AddChild(top);
        var cover = new TextureRect { Name = "MusicCover", CustomMinimumSize = new Vector2(96, 96), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        top.AddChild(cover);
        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        top.AddChild(info);
        var title = new Label { Name = "MusicTitle", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        title.AddThemeFontSizeOverride("font_size", Theme.DefaultFontSize + 4);
        info.AddChild(title);
        var facts = new Label { Name = "MusicFacts", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        info.AddChild(facts);
        var tracks = new ItemList { AccessibilityName = T("Canciones del álbum", "Album tracks"), Name = "MusicTracks", SizeFlagsVertical = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        detail.AddChild(tracks);
        var stats = new RichTextLabel { Name = "MusicStatisticsText", SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false, FocusMode = FocusModeEnum.All,
            ScrollFollowing = false, SelectionEnabled = false };
        detail.AddChild(stats);
        var actions = new HFlowContainer { Name = "MusicActions" };
        detail.AddChild(actions);
        var status = new Label { Name = "MusicStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        browser.AddChild(status);
        var bar = BuildMusicBar(browser, profile);

        // What the left list shows, and what the right side lists for the selected entry.
        var albums = new List<MusicAlbum>();
        var playlists = new List<MusicPlaylist>();
        IReadOnlyList<MusicTrack> shown = [];
        var favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
        var favoriteTracks = _database.Music.FavoriteTracks(profileId);
        bool favoriteSongs = false;

        Button play = null!, shuffle = null!, enqueue = null!, toPlaylist = null!, favorite = null!, edit = null!, editTrack = null!, inspect = null!, download = null!, downloadTrack = null!, remove = null!, newPlaylist = null!, renamePlaylist = null!, removeSong = null!, moveUp = null!, moveDown = null!;
        Button Action(string name, string text, Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += pressed;
            actions.AddChild(button);
            return button;
        }
        play = Action("MusicPlay", T("Reproducir", "Play"), () => PlayShown(Math.Max(0, Selected(tracks)), shuffle: false));
        shuffle = Action("MusicPlayShuffled", T("Aleatorio", "Shuffle"), () => PlayShown(0, shuffle: true));
        enqueue = Action("MusicEnqueue", T("Añadir a la cola", "Add to queue"), () =>
        {
            var ids = SelectedOrAll();
            _music.Enqueue(ids);
            status.Text = T($"{ids.Count} canción(es) añadida(s) a la cola.", $"{ids.Count} song(s) added to the queue.");
        });
        toPlaylist = Action("MusicAddToPlaylist", T("Añadir a una lista…", "Add to a playlist…"), () => ShowAddToPlaylist(profileId, actions, SelectedOrAll(), () => Refresh()));
        favorite = Action("MusicFavorite", "", ToggleFavorite);
        edit = Action("MusicEdit", T("Editar…", "Edit…"), () =>
        {
            if (CurrentAlbum() is { } album)
                ShowMusicAlbumEditor(profile, actions, album, () => ShowMusic(profile, returnTo, album.Kind.Section() == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums, album.Id));
        });
        editTrack = Action("MusicEditTrack", T("Editar canción…", "Edit song…"), () =>
        {
            if (Selected(tracks) is int index and >= 0 && index < shown.Count)
                ShowMusicTrackEditor(actions, shown[index], () => Refresh());
        });
        inspect = Action("MusicInspect", T("Inspeccionar vinilo", "Inspect record"), () =>
        {
            if (CurrentAlbum() is { } album)
                ShowVinylInspection(profile, album, actions);
        });
        download = Action("MusicDownload", T("Descargar álbum", "Download album"), () =>
        {
            if (CurrentAlbum() is { } album)
                DownloadYouTube(album, null, status, () => Refresh(album.Id, Math.Max(0, Selected(tracks))));
        });
        downloadTrack = Action("MusicDownloadTrack", T("Descargar canción", "Download song"), () =>
        {
            if (Selected(tracks) is int index and >= 0 && index < shown.Count && _database.Music.Album(shown[index].AlbumId) is { } album)
            {
                long selected = CurrentAlbum()?.Id ?? CurrentPlaylist()?.Id ?? 0;
                DownloadYouTube(album, shown[index], status, () => Refresh(selected, index));
            }
        });
        remove = Action("MusicDelete", "", () =>
        {
            if (tab == MusicTab.Playlists && CurrentPlaylist() is { } playlist)
                ConfirmMusic(actions, "MusicDeleteConfirm", T($"¿Eliminar la lista «{playlist.Name}»?", $"Delete the playlist \"{playlist.Name}\"?"), () =>
                {
                    _database.Music.DeletePlaylist(profileId, playlist.Id);
                    Refresh();
                });
            else if (CurrentAlbum() is { } album)
                ConfirmMusic(actions, "MusicDeleteConfirm", T($"¿Quitar «{album.Title}» de la biblioteca? Los archivos no se borran.",
                    $"Remove \"{album.Title}\" from the library? The files are not deleted."), () =>
                {
                    _database.Music.DeleteAlbum(album.Id);
                    Refresh();
                });
        });
        newPlaylist = Action("MusicNewPlaylist", T("Nueva lista…", "New playlist…"), () => ShowPlaylistName(profileId, actions, null, id => Refresh(id)));
        renamePlaylist = Action("MusicRenamePlaylist", T("Renombrar…", "Rename…"), () =>
        {
            if (CurrentPlaylist() is { } playlist)
                ShowPlaylistName(profileId, actions, playlist, id => Refresh(id));
        });
        removeSong = Action("MusicRemoveSong", T("Quitar canción", "Remove song"), () =>
        {
            if (CurrentPlaylist() is { } playlist && Selected(tracks) is int index and >= 0)
            {
                _database.Music.RemoveFromPlaylist(playlist.Id, index);
                Refresh(playlist.Id, Math.Max(0, index - 1));
            }
        });
        moveUp = Action("MusicMoveUp", T("Subir", "Move up"), () => MoveSong(-1));
        moveDown = Action("MusicMoveDown", T("Bajar", "Move down"), () => MoveSong(1));

        import.Pressed += () => ShowMusicImport(profile, import, () => ShowMusic(profile, returnTo, tab));
        search.TextSubmitted += _ => Refresh();
        search.TextChanged += _ => Refresh();
        list.ItemSelected += _ => ShowEntry();
        list.ItemActivated += _ => PlayShown(0, shuffle: false);
        tracks.ItemActivated += index => PlayShown((int)index, shuffle: false);
        tracks.ItemSelected += _ => UpdateActions();

        Refresh(selectedAlbum);
        (list.ItemCount > 0 ? (Control)list : tabs[tab]).GrabFocus();
        _viewOptions = _ =>
        {
            if (tools.GetChildren().OfType<Button>().Concat(tabRow.GetChildren().OfType<Button>()).Any(button => button.HasFocus()))
                list.GrabFocus();
            else
                tabs[tab].GrabFocus();
        };
        _interfaceShortcut = false;
        return;

        void Refresh(long select = 0, int track = 0)
        {
            favoriteAlbums = _database.Music.FavoriteAlbums(profileId);
            favoriteTracks = _database.Music.FavoriteTracks(profileId);
            list.Clear();
            albums.Clear();
            playlists.Clear();
            favoriteSongs = false;
            string text = search.Text.Trim();
            switch (tab)
            {
                case MusicTab.Soundtracks:
                case MusicTab.Albums:
                    albums.AddRange(_database.Music.Albums(tab == MusicTab.Soundtracks ? MusicSection.Soundtracks : MusicSection.Albums, text));
                    break;
                case MusicTab.Favorites:
                    // Favourite songs come first as one entry, then the favourite albums of both sections.
                    favoriteSongs = favoriteTracks.Count > 0;
                    if (favoriteSongs)
                        list.AddItem(T($"♥ Canciones favoritas ({favoriteTracks.Count})", $"♥ Favourite songs ({favoriteTracks.Count})"));
                    albums.AddRange(_database.Music.Albums(null, text).Where(album => favoriteAlbums.Contains(album.Id)));
                    break;
                case MusicTab.Playlists:
                    playlists.AddRange(_database.Music.Playlists(profileId).Where(playlist => text.Length == 0
                        || playlist.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)));
                    foreach (var playlist in playlists)
                        list.AddItem(T($"{playlist.Name} · {playlist.TrackCount} canción(es)", $"{playlist.Name} · {playlist.TrackCount} song(s)"));
                    break;
            }
            foreach (var album in albums)
                list.AddItem($"{(favoriteAlbums.Contains(album.Id) ? "♥ " : "")}{album.Title}{(album.Artist.Length > 0 ? " — " + album.Artist : "")}");
            bool statistics = tab == MusicTab.Statistics;
            list.Visible = !statistics;
            stats.Visible = statistics;
            tracks.Visible = top.Visible = !statistics;
            if (statistics)
            {
                stats.Text = StatisticsText();
                UpdateActions();
                return;
            }
            int index = 0;
            if (select != 0)
            {
                int offset = favoriteSongs ? 1 : 0;
                int found = tab == MusicTab.Playlists ? playlists.FindIndex(item => item.Id == select) : albums.FindIndex(item => item.Id == select);
                index = found < 0 ? 0 : found + offset;
            }
            if (list.ItemCount > 0)
            {
                list.Select(index);
                list.EnsureCurrentIsVisible();
            }
            ShowEntry(track);
        }

        void ShowEntry(int track = 0)
        {
            tracks.Clear();
            cover.Texture = null;
            shown = [];
            if (CurrentAlbum() is { } album)
            {
                title.Text = album.Title;
                facts.Text = string.Join(" · ", new[] { album.Artist, album.Year, MusicKindName(album.Kind), album.Genre,
                    T($"{album.TrackCount} canción(es)", $"{album.TrackCount} song(s)"), MusicTime(album.DurationMs) }.Where(value => value.Length > 0));
                cover.Texture = LoadGridMedia(album.Cover ?? album.Cd, reduceMotion: true)?.Frames[0];
                shown = _database.Music.Tracks(album.Id);
            }
            else if (CurrentPlaylist() is { } playlist)
            {
                title.Text = playlist.Name;
                facts.Text = T("Lista personal: cada canción cuenta en su sección original.", "Personal playlist: each song counts in its original section.");
                shown = _database.Music.PlaylistTracks(playlist.Id);
            }
            else if (favoriteSongs && list.IsSelected(0))
            {
                title.Text = T("Canciones favoritas", "Favourite songs");
                facts.Text = "";
                shown = _database.Music.TracksById(favoriteTracks).Values.OrderBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
            }
            else
            {
                title.Text = list.ItemCount == 0 ? EmptyText() : "";
                facts.Text = "";
            }
            bool showDisc = shown.Select(item => item.Disc).Distinct().Count() > 1;
            foreach (var item in shown)
            {
                string number = item.Number > 0 ? (showDisc ? $"{item.Disc}-{item.Number:00}. " : $"{item.Number:00}. ") : "";
                tracks.AddItem($"{(favoriteTracks.Contains(item.Id) ? "♥ " : "")}{number}{item.Title}{(item.Artist.Length > 0 ? " — " + item.Artist : "")}  {MusicTime(item.DurationMs)}{(YouTubeLinks.IsStream(item.Path) ? " · YouTube" : "")}");
            }
            if (tracks.ItemCount > 0)
                tracks.Select(Math.Clamp(track, 0, tracks.ItemCount - 1));
            UpdateActions();
        }

        string EmptyText() => tab switch
        {
            MusicTab.Playlists => T("Aún no hay listas. Crea una con «Nueva lista…».", "No playlists yet. Create one with \"New playlist…\"."),
            MusicTab.Favorites => T("Marca álbumes o canciones como favoritos para verlos aquí.", "Mark albums or songs as favourites to see them here."),
            _ when search.Text.Trim().Length > 0 => T("Nada coincide con la búsqueda.", "Nothing matches the search."),
            _ => T("Aún no hay música en esta sección. Usa «Importar…».", "No music in this section yet. Use \"Import…\".")
        };

        void UpdateActions()
        {
            bool statistics = tab == MusicTab.Statistics, playlistTab = tab == MusicTab.Playlists;
            bool album = CurrentAlbum() is not null;
            bool songs = shown.Count > 0;
            play.Visible = shuffle.Visible = enqueue.Visible = toPlaylist.Visible = !statistics;
            play.Disabled = shuffle.Disabled = enqueue.Disabled = toPlaylist.Disabled = !songs;
            favorite.Visible = !statistics && !playlistTab && (album || songs);
            favorite.Text = FavoriteTextFor();
            edit.Visible = inspect.Visible = album;
            download.Visible = album && shown.Any(item => YouTubeLinks.IsStream(item.Path));
            downloadTrack.Visible = !statistics && Selected(tracks) is int song and >= 0 && song < shown.Count && YouTubeLinks.IsStream(shown[song].Path);
            editTrack.Visible = songs && !statistics;
            remove.Visible = album || playlistTab && CurrentPlaylist() is not null;
            remove.Text = playlistTab ? T("Eliminar lista…", "Delete playlist…") : T("Quitar de la biblioteca…", "Remove from library…");
            newPlaylist.Visible = playlistTab;
            renamePlaylist.Visible = removeSong.Visible = moveUp.Visible = moveDown.Visible = playlistTab && CurrentPlaylist() is not null;
            removeSong.Disabled = moveUp.Disabled = moveDown.Disabled = !songs;
        }

        // The favourite button acts on the album, or on the selected song when the song list has the focus.
        string FavoriteTextFor()
        {
            if (CurrentAlbum() is { } album && !tracks.HasFocus())
                return FavoriteText(favoriteAlbums.Contains(album.Id), album: true);
            return Selected(tracks) is int index and >= 0 && index < shown.Count
                ? FavoriteText(favoriteTracks.Contains(shown[index].Id), album: false) : FavoriteText(false, album: false);
        }

        string FavoriteText(bool on, bool album = true) => (on, album) switch
        {
            (true, true) => T("Quitar álbum de favoritos", "Unfavourite album"),
            (false, true) => T("Álbum favorito", "Favourite album"),
            (true, false) => T("Quitar canción de favoritos", "Unfavourite song"),
            _ => T("Canción favorita", "Favourite song")
        };

        void ToggleFavorite()
        {
            int track = Math.Max(0, Selected(tracks));
            long select = CurrentAlbum()?.Id ?? 0;
            if (CurrentAlbum() is { } album && !tracks.HasFocus())
                _database.Music.SetFavoriteAlbum(profileId, album.Id, !favoriteAlbums.Contains(album.Id));
            else if (track < shown.Count)
                _database.Music.SetFavoriteTrack(profileId, shown[track].Id, !favoriteTracks.Contains(shown[track].Id));
            Refresh(select, track);
        }

        void MoveSong(int step)
        {
            int index = Selected(tracks);
            if (CurrentPlaylist() is not { } playlist || index < 0)
                return;
            int target = index + step;
            if (target < 0 || target >= shown.Count)
                return;
            _database.Music.MoveInPlaylist(playlist.Id, index, target);
            Refresh(playlist.Id, target);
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

        MusicAlbum? CurrentAlbum()
        {
            int index = Selected(list) - (favoriteSongs ? 1 : 0);
            return tab is MusicTab.Soundtracks or MusicTab.Albums or MusicTab.Favorites && index >= 0 && index < albums.Count ? albums[index] : null;
        }

        MusicPlaylist? CurrentPlaylist()
        {
            int index = Selected(list);
            return tab == MusicTab.Playlists && index >= 0 && index < playlists.Count ? playlists[index] : null;
        }

        string StatisticsText()
        {
            var lines = new List<string>();
            foreach (var section in new[] { MusicSection.Soundtracks, MusicSection.Albums })
            {
                var result = _database.Music.Statistics(profileId, section);
                lines.Add($"[b]{MusicSectionName(section)}[/b]");
                lines.Add(T($"Reproducciones: {result.Plays} · Tiempo escuchado: {MusicTime(result.Seconds * 1000)}",
                    $"Plays: {result.Plays} · Time listened: {MusicTime(result.Seconds * 1000)}"));
                foreach (var (caption, rows) in new[] { (T("Canciones", "Songs"), result.Tracks), (T("Álbumes", "Albums"), result.Albums), (T("Artistas", "Artists"), result.Artists) })
                {
                    if (rows.Count == 0)
                        continue;
                    lines.Add(caption + ":");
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

    private static int Selected(ItemList list) => list.GetSelectedItems() is { Length: > 0 } items ? items[0] : -1;

    /// <summary>The now-playing line, the transport controls, progress and volume, shared by the music section and the quick menu.</summary>
    private Control BuildMusicBar(Container parent, LauncherProfile profile)
    {
        var bar = new VBoxContainer { Name = "MusicBar" };
        parent.AddChild(bar);
        var now = new Label { Name = "MusicNowPlaying", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        bar.AddChild(now);
        var row = new HBoxContainer();
        bar.AddChild(row);
        Button Control(string name, string text, Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += pressed;
            row.AddChild(button);
            return button;
        }
        Control("MusicPrevious", "⏮", _music.Previous).TooltipText = T("Anterior", "Previous");
        var toggle = Control("MusicToggle", "", _music.Toggle);
        Control("MusicNext", "⏭", _music.Next).TooltipText = T("Siguiente", "Next");
        var shuffle = Control("MusicShuffle", "", () => _music.SetShuffle(!_music.Queue.Shuffle));
        var repeat = Control("MusicRepeat", "", () => _music.SetRepeat((MusicRepeat)(((int)_music.Queue.Repeat + 1) % 3)));
        var progress = new HSlider { Name = "MusicProgress", SizeFlagsHorizontal = SizeFlags.ExpandFill, MinValue = 0, MaxValue = 1, Step = 0.001,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Posición", "Position") };
        row.AddChild(progress);
        var time = new Label { Name = "MusicTime" };
        row.AddChild(time);
        var volume = new HSlider { Name = "MusicVolume", MinValue = 0, MaxValue = 100, Step = 5, CustomMinimumSize = new Vector2(90, 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, AccessibilityName = T("Volumen", "Volume"), Value = _music.Volume };
        row.AddChild(volume);
        Control("MusicQueueButton", T("Cola", "Queue"), () => ShowMusicQueue(row));
        bool updating = false;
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
                ? $"{(_music.Loading ? T("Cargando…", "Loading…") : _music.Playing ? "▶" : "⏸")} {track.Title}{(track.Artist.Length > 0 ? " — " + track.Artist : "")}{(_music.Album is { } album ? " · " + album.Title : "")}"
                : T("Sin reproducción. Elige un álbum o una lista.", "Nothing playing. Choose an album or a playlist.");
            toggle.Text = _music.Playing ? "⏸" : "▶";
            toggle.TooltipText = _music.Playing ? T("Pausa", "Pause") : T("Reproducir", "Play");
            shuffle.Text = _music.Queue.Shuffle ? T("Aleatorio: sí", "Shuffle: on") : T("Aleatorio: no", "Shuffle: off");
            repeat.Text = _music.Queue.Repeat switch
            {
                MusicRepeat.Off => T("Repetir: no", "Repeat: off"),
                MusicRepeat.All => T("Repetir: todo", "Repeat: all"),
                _ => T("Repetir: una", "Repeat: one")
            };
            long length = _music.LengthMs;
            if (!progress.HasFocus() || !Input.IsMouseButtonPressed(MouseButton.Left))
                progress.Value = length > 0 ? Math.Clamp(_music.PositionMs / (double)length, 0, 1) : 0;
            time.Text = _music.Active ? $"{MusicTime(_music.PositionMs)} / {MusicTime(length)}" : "";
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

    private void ShowMusicQueue(Control opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicQueue", T("Cola de reproducción", "Play queue"), opener);
        apply.Text = T("Reproducir", "Play");
        cancel.Text = T("Cerrar", "Close");
        var items = new ItemList { AccessibilityName = T("Cola de reproducción", "Play queue"), Name = "MusicQueueList", CustomMinimumSize = new Vector2(0, 240), SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(items);
        var row = new HBoxContainer();
        var remove = new Button { Name = "MusicQueueRemove", Text = T("Quitar de la cola", "Remove from queue") };
        var clear = new Button { Name = "MusicQueueClear", Text = T("Vaciar cola", "Clear queue") };
        row.AddChild(remove);
        row.AddChild(clear);
        body.AddChild(row);
        void Fill()
        {
            items.Clear();
            var known = _database.Music.TracksById(_music.Queue.Tracks);
            for (int index = 0; index < _music.Queue.Tracks.Count; index++)
            {
                var track = known.GetValueOrDefault(_music.Queue.Tracks[index]);
                items.AddItem($"{(index == _music.Queue.Current ? "▶ " : "")}{track?.Title ?? "?"}{(track is { Artist.Length: > 0 } ? " — " + track.Artist : "")}");
            }
            if (_music.Queue.Current >= 0)
                items.Select(_music.Queue.Current);
            else if (items.ItemCount == 0)
                items.AddItem(T("La cola está vacía.", "The queue is empty."), selectable: false);
        }
        Fill();
        apply.Pressed += () =>
        {
            if (Selected(items) is int index and >= 0 && index < _music.Queue.Tracks.Count)
                _music.JumpTo(index);
            dialog.Hide();
        };
        items.ItemActivated += index =>
        {
            if (index < _music.Queue.Tracks.Count)
                _music.JumpTo((int)index);
            dialog.Hide();
        };
        remove.Pressed += () =>
        {
            int index = Selected(items);
            if (index < 0 || index >= _music.Queue.Tracks.Count)
                return;
            bool current = index == _music.Queue.Current;
            _music.Queue.RemoveAt(index);
            if (current)
            {
                if (_music.Queue.CurrentTrack is null)
                    _music.Stop();
                else
                    _music.JumpTo(_music.Queue.Current);
            }
            Fill();
        };
        clear.Pressed += () =>
        {
            _music.Stop();
            _music.Queue.Clear();
            Fill();
        };
        SetPreferencesFocus(apply, cancel, remove, clear);
        items.FocusNeighborBottom = items.GetPathTo(remove);
        remove.FocusNeighborTop = clear.FocusNeighborTop = remove.GetPathTo(items);
        OpenPreferencesDialog(dialog, new Vector2I(620, 520), items);
    }

    /// <summary>The quick menu opened from anywhere with F5 or the music button of the controller.</summary>
    private void ShowMusicQuickMenu(LauncherProfile profile)
    {
        var opener = GetViewport().GuiGetFocusOwner();
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicQuickMenu", T("Música", "Music"), opener);
        apply.Text = T("Abrir Música", "Open Music");
        cancel.Text = T("Cerrar", "Close");
        BuildMusicBar(body, profile);
        var buttons = FindChildren("*", "Button", owned: false).OfType<Button>().Where(button => body.IsAncestorOf(button)).ToArray();
        var returnScreen = CurrentScreen(profile);
        apply.Pressed += () =>
        {
            dialog.Hide();
            ShowMusic(profile, returnScreen);
        };
        SetPreferencesFocus(apply, cancel, buttons);
        OpenPreferencesDialog(dialog, new Vector2I(760, 300), buttons.Single(button => button.Name == "MusicToggle"));
    }

    /// <summary>Where Back returns from the music section: the interface or menu shown now.</summary>
    private Action CurrentScreen(LauncherProfile profile) => _interfaceBrowser?.Name.ToString() switch
    {
        "GridBrowser" => () => ShowInterface(profile, LauncherInterface.Grid),
        "ShelfBrowser" => () => ShowInterface(profile, LauncherInterface.Shelf),
        "XmbBrowser" => () => ShowInterface(profile, LauncherInterface.Xmb),
        _ => () => ReturnToLauncher(profile)
    };

    private void ShowMusicImport(LauncherProfile profile, Control opener, Action done)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicImportDialog", T("Importar música", "Import music"), opener);
        apply.Text = T("Buscar", "Search");
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Elige una carpeta. Los archivos se quedan donde están; después confirmarás si cada álbum es una banda sonora o un álbum.",
                "Choose a folder. The files stay where they are; next you confirm whether each album is a soundtrack or an album.")
        });
        var row = new HBoxContainer();
        var folder = new LineEdit { Name = "MusicImportFolder", SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = T("Carpeta de música", "Music folder") };
        row.AddChild(folder);
        var browse = new Button { Name = "MusicImportBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(folder, GameSource.Rom, folder: true);
        row.AddChild(browse);
        body.AddChild(row);
        var subfolders = new CheckBox { Name = "MusicImportSubfolders", Text = T("Incluir subcarpetas", "Include subfolders"), ButtonPressed = true };
        body.AddChild(subfolders);
        var youtube = new Button { Name = "MusicImportYouTube", Text = T("Desde YouTube…", "From YouTube…") };
        youtube.Pressed += () =>
        {
            dialog.Hide();
            ShowYouTubeImport(profile, opener, done);
        };
        body.AddChild(youtube);
        var status = new Label { Name = "MusicImportStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        apply.Pressed += async () =>
        {
            string path = folder.Text.Trim();
            apply.Disabled = true;
            status.Text = T("Buscando música…", "Looking for music…");
            try
            {
                bool deep = subfolders.ButtonPressed;
                var proposals = await Task.Run(() => _database.Music.Scan(path, deep, new VlcAudioProbe()));
                if (!IsInstanceValid(dialog))
                    return;
                if (proposals.Count == 0)
                {
                    status.Text = T("No se encontró música nueva en esa carpeta.", "No new music was found in that folder.");
                    apply.Disabled = false;
                    return;
                }
                dialog.Hide();
                ShowMusicClassification(opener, proposals, done);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                GD.Print($"Music folder rejected: {error.GetType().Name}");
                status.Text = T("No se pudo abrir esa carpeta.", "That folder could not be opened.");
                apply.Disabled = false;
            }
        };
        SetPreferencesFocus(apply, cancel, browse, subfolders, youtube);
        folder.FocusNeighborBottom = folder.GetPathTo(browse);
        OpenPreferencesDialog(dialog, new Vector2I(620, 380), folder);
    }

    /// <summary>Every album needs a confirmed kind before it is stored; each starts on the suggestion.</summary>
    private void ShowMusicClassification(Control opener, IReadOnlyList<MusicAlbumProposal> proposals, Action done, Action<IReadOnlyList<long>>? imported = null)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicClassify", T("Clasificar antes de importar", "Classify before importing"), opener);
        apply.Text = T("Importar", "Import");
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Revisa la clasificación propuesta. Las bandas sonoras y los álbumes se muestran y cuentan por separado; puedes cambiarla después.",
                "Check the proposed classification. Soundtracks and albums are shown and counted apart; you can change it later.")
        });
        var fields = new List<BaseButton>();
        var choices = new List<(CheckBox Include, OptionButton Kind)>();
        var kinds = Enum.GetValues<MusicKind>();
        for (int index = 0; index < proposals.Count; index++)
        {
            var proposal = proposals[index];
            var include = new CheckBox
            {
                Name = $"MusicClassifyInclude{index}", ButtonPressed = true, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = $"{proposal.Title}{(proposal.Artist.Length > 0 ? " — " + proposal.Artist : "")} · " +
                    T($"{proposal.Tracks.Count} canción(es)", $"{proposal.Tracks.Count} song(s)")
            };
            body.AddChild(include);
            var kind = new OptionButton { Name = $"MusicClassifyKind{index}", AccessibilityName = T("Clasificación", "Classification") };
            foreach (var value in kinds)
                kind.AddItem(MusicKindName(value) + (value == proposal.Suggested ? T(" (sugerencia)", " (suggested)") : ""));
            kind.Select((int)proposal.Suggested);
            body.AddChild(kind);
            fields.Add(include);
            fields.Add(kind);
            choices.Add((include, kind));
        }
        var status = new Label { Name = "MusicClassifyStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        apply.Pressed += () =>
        {
            var stored = new List<long>();
            for (int index = 0; index < proposals.Count; index++)
            {
                if (!choices[index].Include.ButtonPressed)
                    continue;
                try
                {
                    stored.Add(_database.Music.Import(proposals[index], kinds[choices[index].Kind.Selected]));
                }
                catch (Exception error) when (error is ArgumentException or Microsoft.Data.Sqlite.SqliteException or IOException)
                {
                    GD.Print($"Music album skipped: {error.GetType().Name}");
                }
            }
            dialog.Hide();
            imported?.Invoke(stored);
            done();
            GD.Print($"Music import: {stored.Count} album(s)");
        };
        SetPreferencesFocus(apply, cancel, [.. fields]);
        OpenPreferencesDialog(dialog, new Vector2I(700, 640), fields.Count > 0 ? fields[0] : apply);
    }

    private void ShowMusicAlbumEditor(LauncherProfile profile, Control opener, MusicAlbum album, Action saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicAlbumEditor", T("Editar álbum", "Edit album"), opener);
        apply.Text = T("Guardar", "Save");
        var fields = new List<BaseButton>();
        LineEdit Field(string name, string caption, string value)
        {
            body.AddChild(new Label { Text = caption });
            var row = new HBoxContainer();
            var edit = new LineEdit { Name = name, Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(edit);
            var keyboard = TextEntry.KeyboardButton(edit, () => _language == LauncherLanguage.Spanish);
            row.AddChild(keyboard);
            body.AddChild(row);
            fields.Add(keyboard);
            return edit;
        }
        var titleField = Field("MusicAlbumTitle", T("Título", "Title"), album.Title);
        var artistField = Field("MusicAlbumArtist", T("Artista", "Artist"), album.Artist);
        var yearField = Field("MusicAlbumYear", T("Año", "Year"), album.Year);
        var genreField = Field("MusicAlbumGenre", T("Género", "Genre"), album.Genre);
        var kind = ShelfChoice(body, "MusicAlbumKind", T("Clasificación", "Classification"), (int)album.Kind, [.. Enum.GetValues<MusicKind>().Select(MusicKindName)]);
        fields.Add(kind);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Cambiar entre banda sonora y álbum mueve también sus estadísticas.", "Switching between soundtrack and album also moves its statistics.")
        });
        var arts = new List<(MusicArt Art, LineEdit Path, CheckBox Clear)>();
        foreach (var (art, caption, current) in new[]
        {
            (MusicArt.Cover, T("Portada", "Front cover"), album.Cover), (MusicArt.Back, T("Reverso", "Back cover"), album.Back),
            (MusicArt.Vinyl, T("Arte del vinilo", "Record label art"), album.Vinyl), (MusicArt.Cd, T("Arte del CD", "CD art"), album.Cd)
        })
        {
            body.AddChild(new Label { Text = caption + (current is null ? T(" · sin imagen", " · no image") : T(" · con imagen", " · has image")) });
            var row = new HBoxContainer();
            var path = new LineEdit { Name = $"MusicArt{art}", SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = T("Imagen nueva (opcional)", "New image (optional)") };
            row.AddChild(path);
            var browse = new Button { Name = $"MusicArt{art}Browse", Text = T("Explorar…", "Browse…") };
            browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
            row.AddChild(browse);
            body.AddChild(row);
            var clear = new CheckBox { Name = $"MusicArt{art}Clear", Text = T("Quitar imagen", "Remove image"), Disabled = current is null };
            body.AddChild(clear);
            fields.Add(browse);
            fields.Add(clear);
            arts.Add((art, path, clear));
        }
        var status = new Label { Name = "MusicAlbumStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        apply.Pressed += () =>
        {
            try
            {
                _database.Music.UpdateAlbum(album.Id, titleField.Text, artistField.Text, yearField.Text, genreField.Text, (MusicKind)kind.Selected);
                foreach (var (art, path, clear) in arts)
                {
                    if (path.Text.Trim().Length > 0)
                        _database.Music.SetArt(album.Id, art, path.Text.Trim());
                    else if (clear.ButtonPressed)
                        _database.Music.SetArt(album.Id, art, null);
                }
                dialog.Hide();
                saved();
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.Print($"Music album edit rejected: {error.GetType().Name}");
                status.Text = error is ArgumentException && titleField.Text.Trim().Length == 0
                    ? T("El álbum necesita un título.", "The album needs a title.")
                    : T("Revisa las imágenes: PNG, JPEG, WebP, BMP o GIF de hasta 20 MB.", "Check the images: PNG, JPEG, WebP, BMP or GIF up to 20 MB.");
            }
        };
        SetPreferencesFocus(apply, cancel, [.. fields]);
        OpenPreferencesDialog(dialog, new Vector2I(640, 760), titleField);
        _ = profile;
    }

    private void ShowMusicTrackEditor(Control opener, MusicTrack track, Action saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicTrackEditor", T("Editar canción", "Edit song"), opener);
        apply.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = T("Título", "Title") });
        var title = new LineEdit { Name = "MusicTrackTitle", Text = track.Title };
        body.AddChild(title);
        body.AddChild(new Label { Text = T("Artista", "Artist") });
        var artist = new LineEdit { Name = "MusicTrackArtist", Text = track.Artist };
        body.AddChild(artist);
        var disc = new SpinBox { Name = "MusicTrackDisc", MinValue = 1, MaxValue = 99, Value = track.Disc, Prefix = T("Disco", "Disc") };
        body.AddChild(disc);
        var number = new SpinBox { Name = "MusicTrackNumber", MinValue = 0, MaxValue = 9999, Value = track.Number, Prefix = T("Pista", "Track") };
        body.AddChild(number);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        var keyboard = TextEntry.KeyboardButton(title, () => _language == LauncherLanguage.Spanish);
        body.AddChild(keyboard);
        apply.Pressed += () =>
        {
            try
            {
                _database.Music.UpdateTrack(track.Id, title.Text, artist.Text, (int)disc.Value, (int)number.Value);
                dialog.Hide();
                saved();
            }
            catch (ArgumentException)
            {
                status.Text = T("La canción necesita un título.", "The song needs a title.");
            }
        };
        SetPreferencesFocus(apply, cancel, keyboard);
        OpenPreferencesDialog(dialog, new Vector2I(520, 480), title);
    }

    private void ShowPlaylistName(long profileId, Control opener, MusicPlaylist? existing, Action<long> saved)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicPlaylistName",
            existing is null ? T("Nueva lista", "New playlist") : T("Renombrar lista", "Rename playlist"), opener);
        apply.Text = T("Guardar", "Save");
        var row = new HBoxContainer();
        var name = new LineEdit { Name = "MusicPlaylistNameField", Text = existing?.Name ?? "", MaxLength = MusicStore.NameLimit, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(name);
        var keyboard = TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish);
        row.AddChild(keyboard);
        body.AddChild(row);
        var status = new Label { Name = "MusicPlaylistStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        apply.Pressed += () =>
        {
            try
            {
                long id = existing?.Id ?? 0;
                if (existing is null)
                    id = _database.Music.CreatePlaylist(profileId, name.Text);
                else
                    _database.Music.RenamePlaylist(profileId, existing.Id, name.Text);
                dialog.Hide();
                saved(id);
            }
            catch (InvalidPlaylistNameException error)
            {
                status.Text = error.Message switch
                {
                    "duplicate" => T("Ya existe una lista con ese nombre.", "A playlist with that name already exists."),
                    "limit" => T("Has alcanzado el límite de listas.", "You have reached the playlist limit."),
                    _ => T("Escribe un nombre para la lista.", "Enter a name for the playlist.")
                };
            }
        };
        SetPreferencesFocus(apply, cancel, keyboard);
        name.FocusNeighborRight = name.GetPathTo(keyboard);
        OpenPreferencesDialog(dialog, new Vector2I(480, 260), name);
    }

    private void ShowAddToPlaylist(long profileId, Control opener, IReadOnlyList<long> tracks, Action added)
    {
        var playlists = _database.Music.Playlists(profileId);
        if (playlists.Count == 0)
        {
            ShowPlaylistName(profileId, opener, null, id =>
            {
                _database.Music.AddToPlaylist(id, tracks);
                added();
            });
            return;
        }
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MusicAddToPlaylistDialog", T("Añadir a una lista", "Add to a playlist"), opener);
        apply.Text = T("Añadir", "Add");
        body.AddChild(new Label { Text = T($"{tracks.Count} canción(es)", $"{tracks.Count} song(s)") });
        var choice = new OptionButton { Name = "MusicPlaylistChoice", AccessibilityName = T("Lista", "Playlist") };
        foreach (var playlist in playlists)
            choice.AddItem(playlist.Name);
        choice.Select(0);
        body.AddChild(choice);
        apply.Pressed += () =>
        {
            _database.Music.AddToPlaylist(playlists[choice.Selected].Id, tracks);
            dialog.Hide();
            added();
        };
        SetPreferencesFocus(apply, cancel, choice);
        OpenPreferencesDialog(dialog, new Vector2I(460, 260), choice);
    }

    private void ConfirmMusic(Control opener, string name, string question, Action confirmed)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog(name, T("Confirmar", "Confirm"), opener);
        apply.Text = T("Sí", "Yes");
        body.AddChild(new Label { Text = question, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        apply.Pressed += () =>
        {
            dialog.Hide();
            confirmed();
        };
        SetPreferencesFocus(apply, cancel);
        OpenPreferencesDialog(dialog, new Vector2I(460, 240), cancel);
    }
}
