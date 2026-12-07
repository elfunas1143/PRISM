using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Soundtracks of a game, opened from its details in every interface: the albums associated with it, the search of
/// YouTube Music albums and YouTube playlists with a preview, and the import that the user confirms and classifies.
/// Removing an association never removes the album from the music library.
/// </summary>
public partial class ProfilesScreen
{
    private VlcStreamPlayer? _soundtrackPreview;
    /// <summary>Replaces the search providers in the controller regression.</summary>
    internal SoundtrackSearch? SoundtrackSearchOverride { get; set; }

    private SoundtrackSearch Soundtracks => SoundtrackSearchOverride ?? new SoundtrackSearch([new YouTubeSoundtrackProvider(YouTube.Backend)]);

    private void ShowGameSoundtracks(LauncherProfile active, GameEntry game, Action returnTo)
    {
        StopSoundtrackPreview();
        ClearScreen();
        _interfaceShortcut = true;
        _back = returnTo;
        AddHeading(T($"Bandas sonoras · {game.Title}", $"Soundtracks · {game.Title}"));
        var list = new ItemList { Name = "SoundtrackLinked", CustomMinimumSize = new Vector2(0, 220), SizeFlagsVertical = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AccessibilityName = T("Bandas sonoras asociadas", "Associated soundtracks") };
        _content.AddChild(list);
        var status = new Label { Name = "SoundtrackLinkedStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        var albums = new List<MusicAlbum>();
        Button unlink = null!, search = null!, link = null!, play = null!, open = null!, move = null!, back = null!;
        search = AddButton(T("Buscar banda sonora…", "Find soundtrack…"), () => ShowSoundtrackSearch(active, game, () => ShowGameSoundtracks(active, game, returnTo)));
        search.Name = "SoundtrackSearchOpen";
        link = AddButton(T("Asociar desde la biblioteca musical…", "Associate from the music library…"), () => ShowLinkExisting());
        link.Name = "SoundtrackLinkExisting";
        play = AddButton(T("Reproducir", "Play"), () =>
        {
            if (Current() is { } album)
            {
                var tracks = _database.Music.Tracks(album.Id).Select(track => track.Id).ToArray();
                if (tracks.Length > 0)
                    _music.Play(tracks);
            }
        });
        play.Name = "SoundtrackPlay";
        open = AddButton(T("Ver en Música", "Open in Music"), () =>
        {
            if (Current() is { } album)
                ShowMusic(active, () => ShowGameSoundtracks(active, game, returnTo), album.Section == MusicSection.Soundtracks ? MusicTab.Soundtracks : MusicTab.Albums, album.Id);
        });
        open.Name = "SoundtrackOpenMusic";
        move = AddButton(T("Asociar a otro juego…", "Associate with another game…"), () => ShowMove());
        move.Name = "SoundtrackMove";
        unlink = AddButton(T("Quitar asociación", "Remove association"), () =>
        {
            if (Current() is { } album)
                ConfirmMusic(unlink, "SoundtrackUnlinkConfirm", T($"¿Quitar «{album.Title}» de este juego? El álbum sigue en la biblioteca musical.",
                    $"Remove \"{album.Title}\" from this game? The album stays in the music library."), () =>
                {
                    _database.Music.UnlinkGame(game.Id, album.Id);
                    Refresh();
                });
        });
        unlink.Name = "SoundtrackUnlink";
        back = AddButton(T("Volver", "Back"), returnTo);
        back.Name = "SoundtrackBack";
        list.ItemActivated += _ => play.EmitSignal(BaseButton.SignalName.Pressed);
        list.ItemSelected += _ => Update();
        Refresh();
        (albums.Count > 0 ? (Control)list : search).GrabFocus();
        return;

        MusicAlbum? Current() => list.GetSelectedItems() is { Length: > 0 } selected && selected[0] < albums.Count ? albums[selected[0]] : null;

        void Refresh(long select = 0)
        {
            albums.Clear();
            albums.AddRange(_database.Music.GameAlbums(game.Id));
            list.Clear();
            foreach (var album in albums)
            {
                var tracks = _database.Music.Tracks(album.Id);
                int streamed = tracks.Count(track => YouTubeLinks.IsStream(track.Path));
                string where = streamed == 0 ? T("local", "local") : streamed == tracks.Count ? "YouTube" : T($"YouTube, {tracks.Count - streamed} descargada(s)", $"YouTube, {tracks.Count - streamed} downloaded");
                list.AddItem($"{album.Title}{(album.Artist.Length > 0 ? " — " + album.Artist : "")} · {T($"{album.TrackCount} canción(es)", $"{album.TrackCount} song(s)")} · {MusicTime(album.DurationMs)} · {where}");
            }
            if (albums.Count > 0)
                list.Select(Math.Max(0, albums.FindIndex(album => album.Id == select)));
            status.Text = albums.Count == 0
                ? T("Este juego aún no tiene bandas sonoras. Búscala o asocia un álbum que ya esté en la biblioteca musical.",
                    "This game has no soundtrack yet. Find one or associate an album already in the music library.")
                : T($"{albums.Count} álbum(es) asociado(s).", $"{albums.Count} associated album(s).");
            Update();
        }

        void Update()
        {
            bool selected = Current() is not null;
            play.Disabled = open.Disabled = move.Disabled = unlink.Disabled = !selected;
        }

        void ShowLinkExisting()
        {
            var linked = albums.Select(album => album.Id).ToHashSet();
            var available = _database.Music.Albums().Where(album => !linked.Contains(album.Id)).ToArray();
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("SoundtrackLinkDialog", T("Asociar desde la biblioteca", "Associate from the library"), link);
            var choice = new OptionButton { Name = "SoundtrackLibraryChoice", AccessibilityName = T("Álbum", "Album") };
            foreach (var album in available)
                choice.AddItem($"{album.Title}{(album.Artist.Length > 0 ? " — " + album.Artist : "")} · {MusicKindName(album.Kind)}");
            body.AddChild(available.Length > 0 ? choice : new Label { Text = T("Todos los álbumes de la biblioteca ya están asociados con este juego.", "Every album in the library is already associated with this game.") });
            apply.Disabled = available.Length == 0;
            apply.Pressed += () =>
            {
                if (choice.Selected >= 0 && choice.Selected < available.Length)
                {
                    _database.Music.LinkGame(game.Id, available[choice.Selected].Id);
                    dialog.Hide();
                    Refresh(available[choice.Selected].Id);
                    list.GrabFocus();
                }
            };
            SetPreferencesFocus(apply, cancel, choice);
            OpenPreferencesDialog(dialog, new Vector2I(600, 300), available.Length > 0 ? choice : cancel);
        }

        void ShowMove()
        {
            if (Current() is not { } album)
                return;
            var games = _library.ListAll(active.Id).Where(other => other.Id != game.Id).OrderBy(other => other.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
            var (dialog, body, apply, cancel) = CreatePreferencesDialog("SoundtrackMoveDialog", T("Asociar a otro juego", "Associate with another game"), move);
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T($"«{album.Title}» pasará al juego elegido y dejará de estar asociado con «{game.Title}».",
                    $"\"{album.Title}\" moves to the chosen game and is no longer associated with \"{game.Title}\".")
            });
            var choice = new OptionButton { Name = "SoundtrackMoveChoice", AccessibilityName = T("Juego", "Game") };
            foreach (var other in games)
                choice.AddItem($"{other.Title}{(other.Platform.Length > 0 ? " · " + other.Platform : "")}");
            body.AddChild(choice);
            apply.Disabled = games.Length == 0;
            apply.Pressed += () =>
            {
                if (choice.Selected < 0 || choice.Selected >= games.Length)
                    return;
                _database.Music.MoveGameLink(game.Id, album.Id, games[choice.Selected].Id);
                dialog.Hide();
                Refresh();
                status.Text = T($"«{album.Title}» ahora está asociado con «{games[choice.Selected].Title}».", $"\"{album.Title}\" is now associated with \"{games[choice.Selected].Title}\".");
                list.GrabFocus();
            };
            SetPreferencesFocus(apply, cancel, choice);
            OpenPreferencesDialog(dialog, new Vector2I(600, 320), games.Length > 0 ? choice : cancel);
        }
    }

    private void ShowSoundtrackSearch(LauncherProfile active, GameEntry game, Action returnTo)
    {
        StopSoundtrackPreview();
        ClearScreen();
        _interfaceShortcut = true;
        CancellationTokenSource? running = null;
        _back = () =>
        {
            running?.Cancel();
            StopSoundtrackPreview();
            returnTo();
        };
        AddHeading(T($"Buscar banda sonora · {game.Title}", $"Find soundtrack · {game.Title}"));
        var queries = SoundtrackQueries.For(game, _database.Metadata.GetDetails(game.Id));
        var row = new HBoxContainer();
        _content.AddChild(row);
        var query = new LineEdit { Name = "SoundtrackQuery", Text = queries.FirstOrDefault() ?? game.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = T("Términos de búsqueda", "Search terms") };
        row.AddChild(query);
        var suggestions = new OptionButton { Name = "SoundtrackSuggestions", AccessibilityName = T("Búsquedas sugeridas", "Suggested searches"),
            TooltipText = T("Otros nombres del juego: original, sin edición, saga…", "Other names of the game: original, without edition, franchise…") };
        foreach (string text in queries)
            suggestions.AddItem(text);
        suggestions.Visible = queries.Count > 1;
        row.AddChild(suggestions);
        var actionsRow = new HFlowContainer();
        _content.AddChild(actionsRow);
        Button Action(string name, string text, Action pressed)
        {
            var button = new Button { Name = name, Text = text };
            button.Pressed += pressed;
            actionsRow.AddChild(button);
            return button;
        }
        var status = new Label { Name = "SoundtrackStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        var results = new ItemList { Name = "SoundtrackResults", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 240), FixedIconSize = new Vector2I(48, 48), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            AccessibilityName = T("Resultados", "Results") };
        var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var detail = new Label { Name = "SoundtrackDetail", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var tracks = new ItemList { Name = "SoundtrackTracks", SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 160),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AccessibilityName = T("Canciones", "Songs") };
        Button find = null!, cancel = null!, choose = null!, preview = null!, stop = null!, import = null!;
        var candidates = new List<SoundtrackCandidate>();
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var loaded = new Dictionary<string, MusicAlbumProposal>(StringComparer.Ordinal);
        IReadOnlyDictionary<string, long> inLibrary = new Dictionary<string, long>();
        var linked = _database.Music.GameAlbums(game.Id).Select(album => album.Id).ToHashSet();
        int generation = 0;

        find = Action("SoundtrackSearchButton", T("Buscar", "Search"), () => Search());
        cancel = Action("SoundtrackCancel", T("Cancelar", "Cancel"), () =>
        {
            running?.Cancel();
            status.Text = T("Operación cancelada.", "Operation cancelled.");
        });
        choose = Action("SoundtrackChoose", T("Elegir", "Choose"), () => Toggle());
        preview = Action("SoundtrackPreview", T("Escuchar vista previa", "Play preview"), () => Preview());
        stop = Action("SoundtrackPreviewStop", T("Detener vista previa", "Stop preview"), () =>
        {
            StopSoundtrackPreview();
            status.Text = "";
        });
        import = Action("SoundtrackImport", T("Importar elegidas…", "Import chosen…"), () => ConfirmImport());
        var back = Action("SoundtrackSearchBack", T("Volver", "Back"), () => _back!());
        _content.AddChild(status);
        _content.AddChild(split);
        split.AddChild(results);
        split.AddChild(side);
        side.AddChild(detail);
        side.AddChild(tracks);
        cancel.Disabled = true;
        results.FocusNeighborRight = results.GetPathTo(tracks);
        tracks.FocusNeighborLeft = tracks.GetPathTo(results);

        suggestions.ItemSelected += index => query.Text = suggestions.GetItemText((int)index);
        query.TextSubmitted += _ => Search();
        results.ItemSelected += _ => ShowCandidate();
        results.ItemActivated += _ => Toggle();
        tracks.ItemActivated += _ => Preview();
        results.TreeExiting += () =>
        {
            running?.Cancel();
            StopSoundtrackPreview();
        };
        UpdateButtons();
        Search();
        query.GrabFocus();
        return;

        SoundtrackCandidate? Current() => results.GetSelectedItems() is { Length: > 0 } selected && selected[0] < candidates.Count ? candidates[selected[0]] : null;

        CancellationToken Begin()
        {
            running?.Cancel();
            running = new CancellationTokenSource();
            cancel.Disabled = false;
            return running.Token;
        }

        void End(CancellationToken token)
        {
            if (running is not null && running.Token == token && IsInstanceValid(cancel))
            {
                running = null;
                cancel.Disabled = true;
            }
        }

        async void Search()
        {
            string text = query.Text.Trim();
            if (text.Length == 0)
            {
                status.Text = T("Escribe qué buscar.", "Type what to look for.");
                return;
            }
            if (!YouTube.Backend.Available && SoundtrackSearchOverride is null)
            {
                status.Text = T("Hace falta yt-dlp: instálalo en Música › Importar… › Desde YouTube…", "yt-dlp is needed: install it in Music › Import… › From YouTube…");
                return;
            }
            var token = Begin();
            int search = ++generation;
            StopSoundtrackPreview();
            candidates.Clear();
            chosen.Clear();
            results.Clear();
            tracks.Clear();
            detail.Text = "";
            status.Text = T($"Buscando «{text}» en YouTube Music y YouTube…", $"Searching YouTube Music and YouTube for \"{text}\"…");
            try
            {
                var found = await Soundtracks.SearchAsync(text, game.Title, 8, new Progress<string>(step =>
                {
                    // Progress is posted later; once the search has ended it must not replace the result or the error.
                    if (IsInstanceValid(status) && search == generation && running?.Token == token)
                        status.Text = step.StartsWith("album ", StringComparison.Ordinal)
                            ? T($"Leyendo álbumes de YouTube Music ({step[6..]})…", $"Reading YouTube Music albums ({step[6..]})…")
                            : step == "playlists" ? T("Buscando listas de YouTube…", "Searching YouTube playlists…")
                            : T("Buscando álbumes de YouTube Music…", "Searching YouTube Music albums…");
                }), token);
                if (!IsInstanceValid(results) || search != generation)
                    return;
                candidates.AddRange(found);
                inLibrary = _database.Music.AlbumsBySource(candidates.Select(candidate => candidate.Url));
                for (int index = 0; index < candidates.Count; index++)
                {
                    results.AddItem(Line(candidates[index]));
                    LoadThumbnail(index, search);
                }
                status.Text = candidates.Count == 0
                    ? T("No se encontraron bandas sonoras. Prueba otros términos o una búsqueda sugerida.", "No soundtracks were found. Try other words or a suggested search.")
                    : T($"{candidates.Count} resultado(s). Elige uno o varios con Confirmar o «Elegir»; nada se importa sin tu confirmación.",
                        $"{candidates.Count} result(s). Choose one or more with Confirm or \"Choose\"; nothing is imported without your confirmation.");
                if (candidates.Count > 0)
                {
                    results.Select(0);
                    ShowCandidate();
                    results.GrabFocus();
                }
            }
            catch (OperationCanceledException)
            {
                if (IsInstanceValid(status))
                    status.Text = T("Búsqueda cancelada.", "Search cancelled.");
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception
                or ArgumentException or HttpRequestException)
            {
                GD.Print($"Soundtrack search failed: {error.Message}");
                if (IsInstanceValid(status))
                    status.Text = T($"La búsqueda falló: {error.Message}", $"The search failed: {error.Message}");
            }
            finally
            {
                End(token);
                if (IsInstanceValid(results))
                    UpdateButtons();
            }
        }

        string Line(SoundtrackCandidate candidate)
        {
            var parts = new List<string> { (chosen.Contains(candidate.Url) ? "✓ " : "") + candidate.Title };
            if (candidate.Artist.Length > 0)
                parts.Add(candidate.Artist);
            int? count = loaded.TryGetValue(candidate.Url, out var album) ? album.Tracks.Count : candidate.TrackCount;
            if (count is { } songs)
                parts.Add(T($"{songs} canción(es)", $"{songs} song(s)"));
            long? length = album is not null ? album.Tracks.Sum(track => track.DurationMs) : candidate.DurationMs;
            if (length is > 0)
                parts.Add(MusicTime(length.Value));
            parts.Add(SourceName(candidate));
            if (candidate.Official)
                parts.Add(T("oficial", "official"));
            if (inLibrary.TryGetValue(candidate.Url, out long id))
                parts.Add(linked.Contains(id) ? T("ya asociada", "already associated") : T("ya en la biblioteca", "already in the library"));
            return string.Join(" · ", parts);
        }

        string SourceName(SoundtrackCandidate candidate) => candidate.Source == SoundtrackSource.YouTubeMusicAlbum
            ? T("Álbum de YouTube Music", "YouTube Music album") : T("Lista de YouTube", "YouTube playlist");

        async void LoadThumbnail(int index, int search)
        {
            if (candidates[index].Thumbnail is not { } link)
                return;
            byte[]? bytes;
            try { bytes = await YouTubeBackendFor().ImageAsync(link, CancellationToken.None); }
            catch (Exception error) when (error is IOException or HttpRequestException or TaskCanceledException) { return; }
            if (bytes is null || !IsInstanceValid(results) || search != generation || index >= results.ItemCount)
                return;
            var image = new Image();
            var loadedImage = YouTubeMusic.ImageExtension(bytes) switch
            {
                ".jpg" => image.LoadJpgFromBuffer(bytes),
                ".png" => image.LoadPngFromBuffer(bytes),
                ".webp" => image.LoadWebpFromBuffer(bytes),
                _ => Error.FileUnrecognized
            };
            if (loadedImage != Error.Ok)
                return;
            int side = Math.Min(image.GetWidth(), image.GetHeight());
            image = image.GetRegion(new Rect2I((image.GetWidth() - side) / 2, (image.GetHeight() - side) / 2, side, side));
            image.Resize(96, 96, Image.Interpolation.Bilinear);
            results.SetItemIcon(index, ImageTexture.CreateFromImage(image));
        }

        async void ShowCandidate()
        {
            tracks.Clear();
            UpdateButtons();
            if (Current() is not { } candidate)
            {
                detail.Text = "";
                return;
            }
            var lines = new List<string> { candidate.Title };
            if (candidate.Artist.Length > 0)
                lines.Add(T($"Artista o canal: {candidate.Artist}", $"Artist or channel: {candidate.Artist}"));
            lines.Add(T($"Fuente: {SourceName(candidate)}", $"Source: {SourceName(candidate)}"));
            lines.Add(candidate.Official
                ? T("Lanzamiento oficial: álbum de YouTube Music cuyas canciones proceden de canales de artista generados por YouTube para la música que entregan los sellos.",
                    "Official release: a YouTube Music album whose songs come from artist channels generated by YouTube for music delivered by labels.")
                : T("Sin evidencia de que sea oficial.", "No evidence that it is official."));
            if (candidate.Variants.Count > 0)
                lines.Add(T($"Versión alternativa: {string.Join(", ", candidate.Variants)}", $"Alternative version: {string.Join(", ", candidate.Variants)}"));
            lines.Add(candidate.Url);
            detail.Text = string.Join("\n", lines);
            var album = candidate.Album ?? (loaded.TryGetValue(candidate.Url, out var cached) ? cached : null);
            if (album is null)
            {
                tracks.AddItem(T("Cargando canciones…", "Loading songs…"));
                var token = Begin();
                try
                {
                    album = await Provider().ReadAsync(candidate, token);
                    loaded[candidate.Url] = album;
                }
                catch (OperationCanceledException) { return; }
                catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    GD.Print($"Soundtrack list unavailable: {error.Message}");
                    if (IsInstanceValid(tracks) && Current() == candidate)
                    {
                        tracks.Clear();
                        tracks.AddItem(T($"No se pudieron leer las canciones: {error.Message}", $"The songs could not be read: {error.Message}"));
                    }
                    return;
                }
                finally { End(token); }
                if (!IsInstanceValid(tracks) || Current() != candidate)
                    return;
                int index = candidates.IndexOf(candidate);
                if (index >= 0)
                    results.SetItemText(index, Line(candidate));
            }
            tracks.Clear();
            foreach (var track in album.Tracks)
                tracks.AddItem($"{track.Number:00}. {track.Title}{(track.Artist.Length > 0 && track.Artist != album.Artist ? " — " + track.Artist : "")}  {MusicTime(track.DurationMs)}");
            if (tracks.ItemCount > 0)
                tracks.Select(0);
            UpdateButtons();
        }

        ISoundtrackProvider Provider() => Soundtracks.Providers[0];

        IYouTubeBackend YouTubeBackendFor() => YouTube.Backend;

        void Toggle()
        {
            if (Current() is not { } candidate)
                return;
            if (!chosen.Remove(candidate.Url))
                chosen.Add(candidate.Url);
            results.SetItemText(candidates.IndexOf(candidate), Line(candidate));
            UpdateButtons();
        }

        void UpdateButtons()
        {
            bool selected = Current() is not null;
            choose.Disabled = !selected;
            choose.Text = selected && chosen.Contains(Current()!.Url) ? T("Quitar de elegidas", "Unchoose") : T("Elegir", "Choose");
            preview.Disabled = !selected || tracks.GetSelectedItems().Length == 0 || !(loaded.ContainsKey(Current()!.Url) || Current()!.Album is not null);
            stop.Disabled = _soundtrackPreview is not { Active: true };
            import.Disabled = chosen.Count == 0;
            import.Text = chosen.Count > 0 ? T($"Importar elegidas ({chosen.Count})…", $"Import chosen ({chosen.Count})…") : T("Importar elegidas…", "Import chosen…");
        }

        async void Preview()
        {
            if (Current() is not { } candidate || tracks.GetSelectedItems() is not { Length: > 0 } picked)
                return;
            var album = candidate.Album ?? loaded.GetValueOrDefault(candidate.Url);
            if (album is null || picked[0] >= album.Tracks.Count || YouTubeLinks.VideoId(album.Tracks[picked[0]].Path) is not { } id)
                return;
            var song = album.Tracks[picked[0]];
            status.Text = T($"Preparando la vista previa de «{song.Title}»…", $"Preparing the preview of \"{song.Title}\"…");
            var token = Begin();
            try
            {
                string location = await YouTubeBackendFor().ResolveAudioAsync(id, token);
                if (!IsInstanceValid(status))
                    return;
                if (_music.Playing)
                    _music.Pause();
                _soundtrackPreview ??= CreatePreviewPlayer();
                status.Text = _soundtrackPreview.Open(location, loop: false)
                    ? T($"Vista previa: «{song.Title}». Nada se ha importado.", $"Preview: \"{song.Title}\". Nothing has been imported.")
                    : T("La vista previa no se pudo reproducir.", "The preview could not be played.");
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                GD.Print($"Soundtrack preview failed: {error.Message}");
                if (IsInstanceValid(status))
                    status.Text = T($"La vista previa falló: {error.Message}", $"The preview failed: {error.Message}");
            }
            finally
            {
                End(token);
                if (IsInstanceValid(results))
                    UpdateButtons();
            }
        }

        void ConfirmImport()
        {
            var picked = candidates.Where(candidate => chosen.Contains(candidate.Url)).ToArray();
            if (picked.Length == 0)
                return;
            int known = picked.Count(candidate => inLibrary.ContainsKey(candidate.Url));
            string names = string.Join("\n", picked.Select(candidate => "• " + candidate.Title));
            ConfirmMusic(import, "SoundtrackImportConfirm",
                T($"¿Importar y asociar con «{game.Title}»?\n{names}" + (known > 0 ? $"\n{known} ya está(n) en la biblioteca: solo se asociará(n), sin duplicarse." : ""),
                  $"Import and associate with \"{game.Title}\"?\n{names}" + (known > 0 ? $"\n{known} already in the library: only associated, not duplicated." : "")),
                () => Import(picked));
        }

        async void Import(IReadOnlyList<SoundtrackCandidate> picked)
        {
            var token = Begin();
            var proposals = new List<MusicAlbumProposal>();
            int associated = 0;
            try
            {
                for (int index = 0; index < picked.Count; index++)
                {
                    var candidate = picked[index];
                    if (inLibrary.TryGetValue(candidate.Url, out long existing))
                    {
                        _database.Music.LinkGame(game.Id, existing);
                        associated++;
                        continue;
                    }
                    status.Text = T($"Leyendo «{candidate.Title}» ({index + 1} de {picked.Count})…", $"Reading \"{candidate.Title}\" ({index + 1} of {picked.Count})…");
                    var album = loaded.GetValueOrDefault(candidate.Url) ?? await Provider().ReadAsync(candidate, token);
                    if (album.EmbeddedCover is null && candidate.Thumbnail is { } thumbnail
                        && await YouTubeBackendFor().ImageAsync(thumbnail, token) is { } bytes && YouTubeMusic.ImageExtension(bytes) is { } extension)
                        album = album with { EmbeddedCover = bytes, EmbeddedExtension = extension };
                    // A game's soundtrack is proposed as a game soundtrack; the user still confirms it.
                    proposals.Add(album with { Suggested = MusicKind.Game });
                }
            }
            catch (OperationCanceledException)
            {
                if (IsInstanceValid(status))
                    status.Text = T("Importación cancelada. No se importó nada nuevo.", "Import cancelled. Nothing new was imported.");
                return;
            }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                GD.Print($"Soundtrack import failed: {error.Message}");
                if (IsInstanceValid(status))
                    status.Text = T($"No se pudo leer: {error.Message}", $"It could not be read: {error.Message}");
                return;
            }
            finally
            {
                End(token);
            }
            if (!IsInstanceValid(status))
                return;
            if (proposals.Count == 0)
            {
                returnTo();
                return;
            }
            ShowMusicClassification(import, proposals, returnTo, ids =>
            {
                foreach (long id in ids)
                    _database.Music.LinkGame(game.Id, id);
                GD.Print($"Soundtracks associated: {ids.Count + associated}");
            });
        }
    }

    private VlcStreamPlayer CreatePreviewPlayer()
    {
        var player = new VlcStreamPlayer { Name = "SoundtrackPreviewPlayer", Bus = LauncherMusic.Bus };
        AddChild(player);
        return player;
    }

    private void StopSoundtrackPreview()
    {
        if (_soundtrackPreview is { } player && IsInstanceValid(player))
            player.Close();
    }
}
