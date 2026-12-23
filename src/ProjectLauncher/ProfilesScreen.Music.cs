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
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicQueue", T("Cola de reproducción", "Play queue"), opener);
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
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicQuickMenu", T("Música", "Music"), opener);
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

    /// <summary>
    /// Imports music from a folder or from YouTube. <paramref name="showTab"/> opens a section of the library with an
    /// album selected, where the YouTube searches go once something is imported.
    /// </summary>
    private void ShowMusicImport(LauncherProfile profile, Control opener, Action done, Action<MusicTab, long> showTab)
    {
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicImportDialog", T("Importar música", "Import music"), opener);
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
            ShowYouTubeImport(profile, opener, done, showTab, () => ShowMusicImport(profile, opener, done, showTab));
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
        OpenPreferencesDialog(dialog, new Vector2I(620, 380), folder);
    }

    /// <summary>Every album needs a confirmed kind before it is stored; each starts on the suggestion.</summary>
    /// <summary>With a <paramref name="section"/>, only that section's kinds are offered (a music search goes to Albums).</summary>
    private void ShowMusicClassification(Control opener, IReadOnlyList<MusicAlbumProposal> proposals, Action done, Action<IReadOnlyList<long>>? imported = null,
        MusicSection? section = null)
    {
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicClassify", T("Clasificar antes de importar", "Classify before importing"), opener);
        apply.Text = T("Importar", "Import");
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Revisa la clasificación propuesta. Las bandas sonoras y los álbumes se muestran y cuentan por separado; puedes cambiarla después.",
                "Check the proposed classification. Soundtracks and albums are shown and counted apart; you can change it later.")
        });
        var fields = new List<BaseButton>();
        var choices = new List<(CheckBox Include, OptionButton Kind)>();
        var kinds = section is { } only ? MusicKinds.In(only).ToArray() : Enum.GetValues<MusicKind>();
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
            kind.Select(Math.Max(0, Array.IndexOf(kinds, proposal.Suggested)));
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
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicAlbumEditor", T("Editar álbum", "Edit album"), opener);
        apply.Text = T("Guardar", "Save");
        var fields = new List<Control>();
        LineEdit Field(string name, string caption, string value)
        {
            body.AddChild(new Label { Text = caption });
            var row = new HBoxContainer();
            var edit = new LineEdit { Name = name, Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(edit);
            body.AddChild(row);
            fields.Add(edit);
            return edit;
        }
        var titleField = Field("MusicAlbumTitle", T("Título", "Title"), album.Title);
        var artistField = Field("MusicAlbumArtist", T("Artista", "Artist"), album.Artist);
        var yearField = Field("MusicAlbumYear", T("Año", "Year"), album.Year);
        var genreField = Field("MusicAlbumGenre", T("Género", "Genre"), album.Genre);
        // The game and console of a soundtrack: soundtracks with the same game share a card, one version per console.
        var gameField = Field("MusicAlbumGame", T("Juego (bandas sonoras)", "Game (soundtracks)"), album.GameTitle ?? "");
        var platformField = Field("MusicAlbumPlatform", T("Consola", "Console"), album.GamePlatform ?? "");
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
                _database.Music.SetGame(album.Id, gameField.Text, platformField.Text);
                foreach (var (art, path, clear) in arts)
                {
                    if (path.Text.Trim().Length > 0)
                        _database.Music.SetArt(album.Id, art, path.Text.Trim());
                    else if (clear.ButtonPressed)
                        _database.Music.SetArt(album.Id, art, null);
                }
                PlayingAlbumChanged(album.Id);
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
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicTrackEditor", T("Editar canción", "Edit song"), opener);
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
        SetPreferencesFocus(apply, cancel, title, artist);
        OpenPreferencesDialog(dialog, new Vector2I(520, 480), title);
    }

    private void ShowPlaylistName(long profileId, Control opener, MusicPlaylist? existing, Action<long> saved)
    {
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicPlaylistName",
            existing is null ? T("Nueva lista", "New playlist") : T("Renombrar lista", "Rename playlist"), opener);
        apply.Text = T("Guardar", "Save");
        var row = new HBoxContainer();
        var name = new LineEdit { Name = "MusicPlaylistNameField", Text = existing?.Name ?? "", MaxLength = MusicStore.NameLimit, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(name);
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
                status.Text = PlaylistNameError(error.Message);
            }
        };
        SetPreferencesFocus(apply, cancel, name);
        OpenPreferencesDialog(dialog, new Vector2I(480, 260), name);
    }

    private string PlaylistNameError(string reason) => reason switch
    {
        "duplicate" => T("Ya existe una lista con ese nombre.", "A playlist with that name already exists."),
        "limit" => T("Has alcanzado el límite de listas.", "You have reached the playlist limit."),
        _ => T("Escribe un nombre para la lista.", "Enter a name for the playlist.")
    };

    /// <summary>Renames an album (2026-12-18): one field with its title, from «Más…» in its page.</summary>
    private void ShowAlbumRename(Control opener, MusicAlbum album, Action saved)
    {
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicAlbumRename", T("Renombrar álbum", "Rename album"), opener);
        apply.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = T("Título", "Title") });
        var name = new LineEdit { Name = "MusicAlbumRenameTitle", Text = album.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill, SelectAllOnFocus = true };
        body.AddChild(name);
        var status = new Label { Name = "MusicAlbumRenameStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        void Save()
        {
            if (name.Text.Trim().Length == 0)
            {
                status.Text = T("Escribe un título.", "Enter a title.");
                return;
            }
            var current = _database.Music.Album(album.Id) ?? album;
            _database.Music.UpdateAlbum(album.Id, name.Text, current.Artist, current.Year, current.Genre, current.Kind);
            PlayingAlbumChanged(album.Id);
            dialog.Hide();
            saved();
        }
        apply.Pressed += Save;
        name.TextSubmitted += _ => Save();
        SetPreferencesFocus(apply, cancel, name);
        OpenPreferencesDialog(dialog, new Vector2I(520, 260), name);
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
        var (dialog, body, apply, cancel) = CreateMusicDialog("MusicAddToPlaylistDialog", T("Añadir a una lista", "Add to a playlist"), opener);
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
        var (dialog, body, apply, cancel) = CreateMusicDialog(name, T("Confirmar", "Confirm"), opener);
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
