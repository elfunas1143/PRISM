using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;

/// <summary>
/// The music section: a modern player with soundtracks and albums kept apart, playlists, favourites, statistics,
/// search, the queue and the player bar. Import asks for every album's kind; the suggestion is only a starting point.
/// </summary>
public partial class ProfilesScreen
{
    private enum MusicTab { All, Albums, Soundtracks, Playlists }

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

    private static int Selected(ItemList list) => list.GetSelectedItems() is { Length: > 0 } items ? items[0] : -1;

    /// <summary>The playing album's data or images changed: the player reads it again.</summary>
    private void PlayingAlbumChanged(long albumId) => _music.ReloadAlbum(albumId);

    private void ShowMusicQueue(Control opener)
    {
        var (window, ui, column, close) = CreateMusicBox("MusicQueue", T("Cola de reproducción", "Play queue"), opener, 900, 720);
        var dialog = window.Dialog;
        var items = new ItemList { AccessibilityName = T("Cola de reproducción", "Play queue"), Name = "MusicQueueList", SizeFlagsVertical = SizeFlags.ExpandFill };
        items.AddThemeFontSizeOverride("font_size", ui.Fs(20));
        items.AddThemeConstantOverride("v_separation", ui.Pi(16));
        column.AddChild(items);
        var foot = ui.Row(14);
        column.AddChild(foot);
        var remove = ui.Button("MusicQueueRemove", T("Quitar de la cola", "Remove from queue"), "prism-close");
        var clear = ui.Button("MusicQueueClear", T("Vaciar cola", "Clear queue"), "trash");
        foot.AddChild(remove);
        foot.AddChild(clear);
        foot.AddChild(PrismUi.Spring());
        var apply = ui.Button("Apply", T("Reproducir", "Play"), "prism-run", PrismButton.Main);
        foot.AddChild(apply);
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
        SetFocusRows(null, [close], [items], [remove, clear, apply]);
        OpenFullScreenWindow(dialog, items);
    }

    /// <summary>The quick menu opened from anywhere with F5 or the music button of the controller.</summary>
    private void ShowMusicQuickMenu(LauncherProfile profile)
    {
        var opener = GetViewport().GuiGetFocusOwner();
        var (window, ui, column, close) = CreateMusicBox("MusicQuickMenu", T("Música", "Music"), opener, 1080);
        var dialog = window.Dialog;
        BuildMusicBar(ui, column);
        var buttons = column.FindChildren("*", "Button", owned: false).OfType<Button>().Where(button => button != close && button.Visible).ToArray();
        var foot = ui.Row(14);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var apply = ui.Button("Apply", T("Abrir Música", "Open Music"), "music", PrismButton.Main);
        foot.AddChild(apply);
        var returnScreen = CurrentScreen(profile);
        apply.Pressed += () =>
        {
            dialog.Hide();
            ShowMusic(profile, returnScreen);
        };
        SetFocusRows(null, [close], buttons, [apply]);
        OpenFullScreenWindow(dialog, buttons.Single(button => button.Name == "MusicToggle"));
    }

    /// <summary>Where Back returns from the music section: the interface or menu shown now.</summary>
    private Action CurrentScreen(LauncherProfile profile) => _interfaceBrowser?.Name.ToString() switch
    {
        "GridBrowser" => () => ShowInterface(profile, LauncherInterface.Grid),
        "ShelfBrowser" => () => ShowInterface(profile, LauncherInterface.Shelf),
        "XmbBrowser" => () => ShowInterface(profile, LauncherInterface.Xmb),
        "PanelBrowser" when _panel is { } panel => panel.Return(),
        "WiiBrowser" when _wii is { } wii => wii.Return(),
        "SpiralBrowser" when _spiral is { } spiral => spiral.Return(),
        "ConsoleBrowser" when _consoleDeck is { } console => console.Return(),
        _ => () => ReturnToLauncher(profile)
    };

    /// <summary>The data and pictures of an album, from the cabinet of the Shelf and the XMB; the library has them in its page.</summary>
    private void ShowMusicAlbumEditor(LauncherProfile profile, Control opener, MusicAlbum album, Action saved)
    {
        var (window, ui, column, close) = CreateMusicBox("MusicAlbumEditor", T("Editar álbum", "Edit album"), opener, 1240, 860);
        var scroll = ui.Scroll("MusicAlbumScroll");
        column.AddChild(ScrollRoom(ui, scroll));
        var body = ui.Column(18);
        var inset = ui.Inset(body, 6, 4, 14, 4);
        SetWide(inset);
        scroll.AddChild(inset);
        var rows = new List<Control?[]> { new Control?[] { close } };
        LineEdit[] Pair(params (string Name, string Caption, string Value)[] fields)
        {
            var line = ui.Row(18);
            body.AddChild(line);
            var edits = fields.Select(field =>
            {
                var edit = ui.Input(field.Name, field.Value);
                var holder = ui.Field(field.Caption, edit);
                SetWide(holder);
                line.AddChild(holder);
                return edit;
            }).ToArray();
            rows.Add([.. edits]);
            return edits;
        }
        var names = Pair(("MusicAlbumTitle", T("Título", "Title"), album.Title), ("MusicAlbumArtist", T("Artista", "Artist"), album.Artist));
        var facts = Pair(("MusicAlbumYear", T("Año", "Year"), album.Year), ("MusicAlbumGenre", T("Género", "Genre"), album.Genre));
        // The game and console of a soundtrack: soundtracks with the same game share a card, one version per console.
        var game = Pair(("MusicAlbumGame", T("Juego", "Game"), album.GameTitle ?? ""), ("MusicAlbumPlatform", T("Consola", "Console"), album.GamePlatform ?? ""));
        var kind = new PrismChoice(ui, "MusicAlbumKind", T("Clasificación", "Classification"));
        foreach (var value in Enum.GetValues<MusicKind>())
            kind.AddItem(MusicKindShort(value));
        kind.Select((int)album.Kind);
        body.AddChild(kind);
        rows.Add([.. kind.First?.GetParent().GetChildren().OfType<Control>() ?? []]);
        var arts = new List<(MusicArt Art, LineEdit Path, PrismToggle Clear)>();
        foreach (var (art, caption, current) in new[]
        {
            (MusicArt.Cover, T("Portada", "Front cover"), album.Cover), (MusicArt.Back, T("Contraportada", "Back cover"), album.Back),
            (MusicArt.Vinyl, T("Vinilo", "Record"), album.Vinyl), (MusicArt.Cd, "CD", album.Cd)
        })
        {
            var line = ui.Row(12);
            var path = ui.Input($"MusicArt{art}", placeholder: current is null ? T("Sin imagen", "No image") : T("Tiene imagen: elige otra para cambiarla", "It has an image: choose another to change it"));
            line.AddChild(path);
            var browse = ui.Button($"MusicArt{art}Browse", T("Explorar", "Browse"), "folder", height: 56);
            browse.Pressed += () => SelectPath(path, GameSource.Rom, folder: false, "*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif", T("Imágenes", "Images"));
            line.AddChild(browse);
            var clear = new PrismToggle(ui, $"MusicArt{art}Clear", T("Quitar", "Remove"), null, false, height: 56, size: 18) { Disabled = current is null, Visible = current is not null };
            clear.CustomMinimumSize = ui.V(210, 56);
            line.AddChild(clear);
            body.AddChild(ui.Field(caption, line));
            rows.Add([path, browse, clear.Visible ? clear : null]);
            arts.Add((art, path, clear));
        }
        var (status, apply) = MusicFoot(ui, column, "MusicAlbumStatus", T("Guardar", "Save"), "check");
        rows.Add([apply]);
        apply.Pressed += () =>
        {
            try
            {
                _database.Music.UpdateAlbum(album.Id, names[0].Text, names[1].Text, facts[0].Text, facts[1].Text, (MusicKind)kind.Selected);
                _database.Music.SetGame(album.Id, game[0].Text, game[1].Text);
                foreach (var (art, path, clear) in arts)
                {
                    if (path.Text.Trim().Length > 0)
                        _database.Music.SetArt(album.Id, art, path.Text.Trim());
                    else if (clear.ButtonPressed)
                        _database.Music.SetArt(album.Id, art, null);
                }
                PlayingAlbumChanged(album.Id);
                window.Dialog.Hide();
                saved();
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.Print($"Music album edit rejected: {error.GetType().Name}");
                status.Text = error is ArgumentException && names[0].Text.Trim().Length == 0
                    ? T("El álbum necesita un título.", "The album needs a title.")
                    : T("Revisa las imágenes: PNG, JPEG, WebP, BMP o GIF de hasta 20 MB.", "Check the images: PNG, JPEG, WebP, BMP or GIF up to 20 MB.");
            }
        };
        SetFocusRows(null, [.. rows]);
        OpenFullScreenWindow(window.Dialog, names[0]);
        _ = profile;
    }

    private void ShowMusicTrackEditor(Control opener, MusicTrack track, Action saved)
    {
        var (window, ui, column, close) = CreateMusicBox("MusicTrackEditor", T("Editar canción", "Edit song"), opener, 820);
        var title = ui.Input("MusicTrackTitle", track.Title);
        column.AddChild(ui.Field(T("Título", "Title"), title));
        var artist = ui.Input("MusicTrackArtist", track.Artist);
        column.AddChild(ui.Field(T("Artista", "Artist"), artist));
        var pair = ui.Row(18);
        column.AddChild(pair);
        LineEdit Number(string name, string caption, int value)
        {
            var input = ui.Input(name, value.ToString());
            input.MaxLength = 4;
            var field = ui.Field(caption, input);
            SetWide(field);
            pair.AddChild(field);
            return input;
        }
        var disc = Number("MusicTrackDisc", T("Disco", "Disc"), track.Disc);
        var number = Number("MusicTrackNumber", T("Pista", "Track"), track.Number);
        var (status, apply) = MusicFoot(ui, column, "MusicTrackStatus", T("Guardar", "Save"), "check");
        apply.Pressed += () =>
        {
            if (!int.TryParse(disc.Text.Trim(), out int onDisc) || onDisc is < 1 or > 99 || !int.TryParse(number.Text.Trim(), out int at) || at is < 0 or > 9999)
            {
                status.Text = T("Escribe el disco y la pista con números.", "Type the disc and the track as numbers.");
                return;
            }
            try
            {
                _database.Music.UpdateTrack(track.Id, title.Text, artist.Text, onDisc, at);
                window.Dialog.Hide();
                saved();
            }
            catch (ArgumentException)
            {
                status.Text = T("La canción necesita un título.", "The song needs a title.");
            }
        };
        SetFocusRows(null, [close], [title], [artist], [disc, number], [apply]);
        OpenFullScreenWindow(window.Dialog, title);
    }

    /// <summary>Takes a text out of the titles of an album's songs («OST», the album's name…), showing first how they are left.</summary>
    private void ShowMusicStripText(Control opener, MusicAlbum album, Action<int> saved)
    {
        var (window, ui, column, close) = CreateMusicBox("MusicStripTextDialog", T("Quitar un texto de los títulos", "Remove a text from the titles"), opener, 900, 640);
        column.AddChild(ui.Label(T($"Se quita de todas las canciones de «{album.Title}» que lo tengan. Los archivos no cambian.",
            $"It is removed from every song of \"{album.Title}\" that has it. The files do not change."), 18, 400, ui.Soft, 26, wrap: true));
        var text = ui.Input("MusicStripInput", "");
        text.MaxLength = 120;
        column.AddChild(ui.Field(T("Palabra o texto", "Word or text"), text));
        var scroll = ui.Scroll("MusicStripPreview");
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(scroll);
        var list = ui.Column(8);
        SetWide(list);
        scroll.AddChild(list);
        var (status, apply) = MusicFoot(ui, column, "MusicStripStatus", T("Quitar", "Remove"), "check");
        status.AddThemeColorOverride("font_color", ui.Soft);
        var songs = _database.Music.Tracks(album.Id);
        (long Id, string Title)[] changes = [];
        void Preview()
        {
            EmptyBox(list);
            changes = [.. songs.Select(song => (song.Id, Before: song.Title, Title: MusicStore.WithoutText(song.Title, text.Text))).Where(song => song.Title != song.Before)
                .Select(song => (song.Id, song.Title))];
            foreach (var (id, title) in changes)
            {
                var pair = ui.Two(title, songs.First(song => song.Id == id).Title, 19);
                pair.Name = "MusicStripLine";
                list.AddChild(pair);
            }
            apply.Disabled = changes.Length == 0;
            status.Text = text.Text.Trim().Length == 0 ? T("Escribe lo que quieras quitar.", "Type what you want to remove.")
                : changes.Length == 0 ? T("Ninguna canción lo tiene.", "No song has it.")
                : changes.Length == 1 ? T("Cambia 1 canción.", "1 song changes.") : T($"Cambian {changes.Length} canciones.", $"{changes.Length} songs change.");
        }
        text.TextChanged += _ => Preview();
        text.TextSubmitted += _ =>
        {
            if (!apply.Disabled)
                apply.GrabFocus();
        };
        apply.Pressed += () =>
        {
            int count = changes.Length;
            _database.Music.RenameTracks(changes);
            window.Dialog.Hide();
            saved(count);
        };
        Preview();
        SetFocusRows(null, [close], [text], [apply]);
        OpenFullScreenWindow(window.Dialog, text);
    }

    /// <summary>A new playlist: its name and, if wanted, a picture of its own instead of the one made from its covers.</summary>
    private void ShowPlaylistName(long profileId, Control opener, MusicPlaylist? existing, Action<long> saved)
    {
        var (window, ui, column, close) = CreateMusicBox("MusicPlaylistName", existing is null ? T("Nueva playlist", "New playlist") : T("Renombrar playlist", "Rename playlist"), opener, 860);
        var body = ui.Row(28);
        column.AddChild(body);
        var left = ui.Column(14);
        left.CustomMinimumSize = ui.V(240, 0);
        left.Visible = existing is null;
        body.AddChild(left);
        var place = ui.Panel(ui.PanelMid, 16);
        place.CustomMinimumSize = ui.V(240, 236);
        left.AddChild(place);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        place.AddChild(center);
        var mark = ui.Icon("music", 84, ui.Main);
        center.AddChild(mark);
        var picture = new PrismPicture(ui, null, 240, 236, 16) { Visible = false };
        center.AddChild(picture);
        var choose = ui.Button("MusicPlaylistNameImage", T("Elegir imagen", "Choose image"), "image", height: 52, size: 19);
        left.AddChild(choose);
        string? image = null;
        var right = ui.Column(14);
        SetWide(right);
        body.AddChild(right);
        var name = ui.Input("MusicPlaylistNameField", existing?.Name ?? "", T("Escribe un nombre", "Type a name"));
        name.MaxLength = MusicStore.NameLimit;
        right.AddChild(ui.Field(T("Nombre", "Name"), name));
        var note = ui.Label(T("Sin imagen propia, se crea con las portadas de sus canciones.", "Without a picture of its own, it is made from its songs' covers."), 18, 400, ui.Soft, 27, wrap: true);
        note.Visible = existing is null;
        right.AddChild(note);
        var (status, apply) = MusicFoot(ui, column, "MusicPlaylistStatus", existing is null ? T("Crear", "Create") : T("Guardar", "Save"), "check");
        choose.Pressed += () => ShowFileBrowser("PathBrowser", T("Elegir una imagen", "Choose a picture"), choose, FileBrowserMode.OpenFile,
            [.. FileBrowsing.FromFilter("*.png,*.jpg,*.jpeg,*.webp,*.bmp,*.gif")], System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), null, path =>
            {
                byte[]? bytes = null;
                try { bytes = File.ReadAllBytes(path); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { GD.Print($"Playlist image not read: {error.GetType().Name}"); }
                image = path;
                var texture = VideoThumbnail(bytes, 480);
                picture.Show(texture);
                picture.Visible = texture is not null;
                mark.Visible = texture is null;
            });
        void Save()
        {
            try
            {
                long id = existing?.Id ?? 0;
                if (existing is null)
                    id = _database.Music.CreatePlaylist(profileId, name.Text);
                else
                    _database.Music.RenamePlaylist(profileId, existing.Id, name.Text);
                if (image is not null)
                {
                    try { _database.Music.SetPlaylistImage(profileId, id, image); }
                    catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
                    {
                        // The playlist exists already: it keeps the picture made from its covers.
                        GD.Print($"Playlist image rejected: {error.GetType().Name}");
                    }
                }
                window.Dialog.Hide();
                saved(id);
            }
            catch (InvalidPlaylistNameException error)
            {
                status.Text = PlaylistNameError(error.Message);
            }
        }
        apply.Pressed += Save;
        name.TextSubmitted += _ => Save();
        SetFocusRows(null, [close], existing is null ? [choose, name] : [name], [apply]);
        OpenFullScreenWindow(window.Dialog, name);
    }

    private string PlaylistNameError(string reason) => reason switch
    {
        "duplicate" => T("Ya existe una playlist con ese nombre.", "A playlist with that name already exists."),
        "limit" => T("Has alcanzado el límite de playlists.", "You have reached the playlist limit."),
        _ => T("Escribe un nombre para la playlist.", "Enter a name for the playlist.")
    };

    /// <summary>The playlists of the profile, to choose one, or a new one by its name.</summary>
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
        var (window, ui, column, close) = CreateMusicBox("MusicAddToPlaylistDialog", T("Añadir a una playlist", "Add to a playlist"), opener, 820, 640);
        column.AddChild(ui.Label(SongCount(tracks.Count), 20, 400, ui.Soft, 28));
        var scroll = ui.Scroll("MusicPlaylistScroll");
        column.AddChild(ScrollRoom(ui, scroll));
        var list = ui.Column(10, "MusicPlaylistChoice");
        var inset = ui.Inset(list, 6, 4, 14, 4);
        SetWide(inset);
        scroll.AddChild(inset);
        int chosen = 0;
        var rows = new List<PrismLine>();
        foreach (var playlist in playlists)
        {
            int index = rows.Count;
            var row = new PrismLine(ui, $"MusicPlaylist{index}", null, playlist.Name, SongCount(playlist.TrackCount), 88);
            var art = new PrismPicture(ui, MusicEntryArt(new MusicEntry(MusicEntryKind.Playlist, $"playlist:{playlist.Id}", playlist.Name, "", Playlist: playlist)), 64, 64, 10) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.Line.AddChild(art);
            row.Line.MoveChild(art, 0);
            row.Mark(index == 0);
            row.Pressed += () =>
            {
                chosen = index;
                for (int at = 0; at < rows.Count; at++)
                    rows[at].Mark(at == index);
            };
            list.AddChild(row);
            rows.Add(row);
        }
        var name = ui.Input("MusicPlaylistNewName", placeholder: T("Nombre de la playlist", "Playlist name"));
        name.MaxLength = MusicStore.NameLimit;
        column.AddChild(ui.Field(T("O crea una nueva", "Or create a new one"), name));
        // A name typed is the new playlist; without it, the one lit.
        name.TextChanged += text =>
        {
            for (int at = 0; at < rows.Count; at++)
                rows[at].Mark(at == chosen && text.Trim().Length == 0);
        };
        var (status, apply) = MusicFoot(ui, column, "MusicPlaylistStatus", T("Añadir", "Add"), "check");
        void Add()
        {
            try
            {
                long id = name.Text.Trim().Length > 0 ? _database.Music.CreatePlaylist(profileId, name.Text) : playlists[chosen].Id;
                _database.Music.AddToPlaylist(id, tracks);
                window.Dialog.Hide();
                added();
            }
            catch (InvalidPlaylistNameException error)
            {
                status.Text = PlaylistNameError(error.Message);
            }
        }
        apply.Pressed += Add;
        name.TextSubmitted += _ => Add();
        SetFocusRows(null, [[close], .. rows.Select(row => new Control?[] { row }), [name], [apply]]);
        OpenFullScreenWindow(window.Dialog, rows[0]);
    }

    /// <summary>A question of the music and video windows, in the band of the confirmations.</summary>
    private void ConfirmMusic(Control opener, string name, string question, Action confirmed) =>
        ShowConfirm(name, T("¿Continuar?", "Continue?"), question, T("Sí", "Yes"), confirmed, opener, destructive: name.Contains("Remove") || name.Contains("Delete") || name.Contains("Unlink"));

}
