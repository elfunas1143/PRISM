using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The music tab of a game's resources (instrucción del usuario, 2026-12-17): searches the game's soundtrack on
/// YouTube, proposes one song (the title or main theme when there is one), and lets the user hear it, use it streamed
/// from YouTube without downloading it, download it as the game's own music, or import the whole album into the
/// music library as this game's soundtrack.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Builds the YouTube part of the music tab into <paramref name="into"/>.</summary>
    /// <param name="apply">Stores a change, asking first when it replaces the game's current music.</param>
    private void BuildThemeMusicPanel(Popup dialog, VBoxContainer into, Label status, GameEntry game, Action<Action> apply, Action forgotten)
    {
        var panel = new VBoxContainer { Name = "ThemeMusicPanel", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        panel.AddThemeConstantOverride("separation", 10);
        into.AddChild(panel);
        var note = ManagerText(T("Busca la banda sonora del juego en YouTube y elige la canción que suena al situarte sobre él. Puede sonar desde YouTube sin descargarla, o descargarse para oírla sin conexión.",
            "Find the game's soundtrack on YouTube and choose the song that plays when you are on it. It can play from YouTube without downloading it, or be downloaded to hear it offline."),
            14, ManagerMuted, name: "ThemeMusicNote");
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        panel.AddChild(note);
        var inUse = ManagerText("", 15, bold: true, name: "ThemeMusicInUse");
        inUse.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        panel.AddChild(inUse);

        var searchRow = new HBoxContainer();
        searchRow.AddThemeConstantOverride("separation", 8);
        panel.AddChild(searchRow);
        var queries = SoundtrackQueries.For(game, _database.Metadata.GetDetails(game.Id));
        var query = new LineEdit { Name = "ThemeMusicQuery", Text = queries.FirstOrDefault() ?? $"{game.Title} original soundtrack",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AccessibilityName = T("Buscar banda sonora", "Search soundtrack") };
        searchRow.AddChild(query);
        var search = new Button { Name = "ThemeMusicSearch", Text = T("Buscar en YouTube", "Search YouTube") };
        CardStyle(search, 999);
        searchRow.AddChild(search);

        var albums = new OptionButton { Name = "ThemeMusicAlbums", AccessibilityName = T("Banda sonora", "Soundtrack"), FitToLongestItem = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, Visible = false };
        panel.AddChild(albums);
        var tracks = new ItemList { Name = "ThemeMusicTracks", SizeFlagsVertical = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, ScaledWidth(180)),
            AccessibilityName = T("Canciones", "Songs"), Visible = false };
        panel.AddChild(tracks);

        // They wrap: with a song in use there is one more, and in one row they made the window wider than the screen.
        var actions = new HFlowContainer { Name = "ThemeMusicActions" };
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 8);
        panel.AddChild(actions);
        var listen = new Button { Name = "ThemeMusicListen", Text = T("Escuchar", "Listen") };
        var stop = new Button { Name = "ThemeMusicStop", Text = T("Detener", "Stop") };
        var stream = new Button { Name = "ThemeMusicStream", Text = T("Usar desde YouTube", "Use from YouTube"),
            TooltipText = T("Suena desde YouTube sin descargarla: necesita conexión.", "Plays from YouTube without downloading it: needs a connection.") };
        var download = new Button { Name = "ThemeMusicDownload", Text = T("Descargar y usar", "Download and use"),
            TooltipText = T("Guarda la canción como música del juego, para oírla sin conexión.", "Saves the song as the game's music, to hear it offline.") };
        var import = new Button { Name = "ThemeMusicImport", Text = T("Importar el álbum a la biblioteca…", "Import the album to the library…"),
            TooltipText = T("Añade la banda sonora entera a Música › Bandas sonoras, asociada con este juego.", "Adds the whole soundtrack to Music › Soundtracks, linked to this game.") };
        var forget = new Button { Name = "ThemeMusicForget", Text = T("Dejar de usar la de YouTube", "Stop using the YouTube one") };
        foreach (var button in new[] { listen, stop, stream, download, import, forget })
        {
            CardStyle(button, 10);
            actions.AddChild(button);
        }

        CancellationTokenSource? work = null;
        IReadOnlyList<SoundtrackCandidate> found = [];
        var read = new Dictionary<string, MusicAlbumProposal>(StringComparer.Ordinal);
        bool Ready() => YouTube.Backend.Available || SoundtrackSearchOverride is not null;
        dialog.PopupHide += () =>
        {
            work?.Cancel();
            StopSoundtrackPreview();
        };

        SoundtrackCandidate? Album() => albums.Selected >= 0 && albums.Selected < found.Count ? found[albums.Selected] : null;
        MusicAlbumProposal? Loaded() => Album() is { } album ? album.Album ?? read.GetValueOrDefault(album.Url) : null;
        MusicTrackProposal? Song() => Loaded() is { } album && tracks.GetSelectedItems() is { Length: > 0 } picked && picked[0] < album.Tracks.Count
            ? album.Tracks[picked[0]] : null;

        void Refresh()
        {
            var current = _database.Themes.Get(game.Id);
            inUse.Text = current is null ? "" : T($"En uso: «{current.Title}» desde YouTube, sin descargar ({current.AlbumTitle}).",
                $"In use: \"{current.Title}\" from YouTube, not downloaded ({current.AlbumTitle}).");
            inUse.Visible = current is not null;
            bool busy = work is not null;
            bool song = Song() is { } chosen && YouTubeLinks.VideoId(chosen.Path) is not null;
            search.Disabled = busy || !Ready();
            listen.Disabled = busy || !song;
            stream.Disabled = busy || !song;
            download.Disabled = busy || !song;
            import.Disabled = busy || Album() is null;
            stop.Disabled = _soundtrackPreview is not { Active: true };
            forget.Visible = current is not null;
        }

        CancellationToken Begin()
        {
            work?.Cancel();
            work = new CancellationTokenSource();
            Refresh();
            return work.Token;
        }

        void End(CancellationToken token)
        {
            if (work is { } running && running.Token == token)
            {
                work = null;
                running.Dispose();
            }
            if (IsInstanceValid(panel))
                Refresh();
        }

        async void Search()
        {
            string text = query.Text.Trim();
            if (text.Length == 0 || !Ready())
                return;
            var token = Begin();
            status.Text = T("Buscando la banda sonora en YouTube…", "Searching YouTube for the soundtrack…");
            try
            {
                found = await Soundtracks.SearchAsync(text, game.Title, 8, null, token, game.Platform);
                if (!IsInstanceValid(panel) || token.IsCancellationRequested)
                    return;
                albums.Clear();
                foreach (var candidate in found)
                    albums.AddItem($"{candidate.Title} · {candidate.Artist}{(candidate.TrackCount is { } count ? $" · {count} " + T("canciones", "songs") : "")}");
                albums.Visible = found.Count > 0;
                status.Text = found.Count == 0 ? T("No se encontró la banda sonora. Prueba con otro nombre.", "The soundtrack was not found. Try another name.")
                    : T("Banda sonora encontrada: se ha elegido una canción. Escúchala o elige otra.", "Soundtrack found: a song was chosen. Listen to it or pick another.");
            }
            catch (OperationCanceledException) { return; }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                if (IsInstanceValid(status))
                    status.Text = T($"La búsqueda falló: {error.Message}", $"The search failed: {error.Message}");
                return;
            }
            finally
            {
                End(token);
            }
            if (found.Count > 0)
            {
                albums.Select(0);
                ShowAlbum();
            }
        }

        async void ShowAlbum()
        {
            tracks.Clear();
            tracks.Visible = false;
            if (Album() is not { } candidate)
                return;
            var album = candidate.Album ?? read.GetValueOrDefault(candidate.Url);
            if (album is null)
            {
                var token = Begin();
                status.Text = T($"Leyendo «{candidate.Title}»…", $"Reading \"{candidate.Title}\"…");
                try
                {
                    album = await Soundtracks.Providers[0].ReadAsync(candidate, token);
                    read[candidate.Url] = album;
                }
                catch (OperationCanceledException) { return; }
                catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    if (IsInstanceValid(status))
                        status.Text = T($"No se pudo leer la lista: {error.Message}", $"The list could not be read: {error.Message}");
                    return;
                }
                finally
                {
                    End(token);
                }
                if (!IsInstanceValid(panel) || Album() != candidate)
                    return;
                status.Text = T("Se ha elegido una canción. Escúchala o elige otra.", "A song was chosen. Listen to it or pick another.");
            }
            foreach (var track in album.Tracks)
                tracks.AddItem(track.DurationMs > 0 ? $"{track.Title}  ·  {TimeSpan.FromMilliseconds(track.DurationMs):m\\:ss}" : track.Title);
            tracks.Visible = album.Tracks.Count > 0;
            int pick = GameThemeStore.Pick(album.Tracks);
            if (pick >= 0)
            {
                tracks.Select(pick);
                tracks.EnsureCurrentIsVisible();
            }
            Refresh();
        }

        async void Listen()
        {
            if (Song() is not { } song || YouTubeLinks.VideoId(song.Path) is not { } id)
                return;
            var token = Begin();
            status.Text = T($"Preparando «{song.Title}»…", $"Preparing \"{song.Title}\"…");
            try
            {
                string location = await YouTube.Backend.ResolveAudioAsync(id, token);
                if (!IsInstanceValid(status))
                    return;
                if (_music.Playing)
                    _music.Pause();
                _soundtrackPreview ??= CreatePreviewPlayer();
                status.Text = _soundtrackPreview.Open(location, loop: false)
                    ? T($"Escuchando «{song.Title}». Nada se ha guardado todavía.", $"Listening to \"{song.Title}\". Nothing has been saved yet.")
                    : T("La canción no se pudo reproducir.", "The song could not be played.");
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                if (IsInstanceValid(status))
                    status.Text = T($"No se pudo reproducir: {error.Message}", $"It could not be played: {error.Message}");
            }
            finally
            {
                End(token);
            }
        }

        void UseStream()
        {
            if (Song() is not { } song || YouTubeLinks.VideoId(song.Path) is not { } id || Album() is not { } album)
                return;
            StopSoundtrackPreview();
            // A downloaded song would play first: the streamed one replaces it, as any other music would.
            apply(() =>
            {
                if (_database.Resources.ReadMusic(game.Id) is not null)
                    _database.Resources.Remove(game.Id, ResourceKind.Music, 0);
                _database.Themes.Set(game.Id, id, song.Title, album.Url, album.Title);
            });
            Refresh();
        }

        async void Download()
        {
            if (Song() is not { } song || YouTubeLinks.VideoId(song.Path) is not { } id)
                return;
            StopSoundtrackPreview();
            var token = Begin();
            string folder = Path.Combine(_dataDirectory, "cache", "theme-downloads");
            string? file = null;
            try
            {
                Directory.CreateDirectory(folder);
                var progress = new Progress<double>(value =>
                {
                    if (IsInstanceValid(status))
                        status.Text = T($"Descargando «{song.Title}»… {value:P0}", $"Downloading \"{song.Title}\"… {value:P0}");
                });
                file = await YouTube.Backend.DownloadAsync(id, Path.Combine(folder, Guid.NewGuid().ToString("N")), progress, token);
                if (!IsInstanceValid(panel))
                    return;
                var info = new FileInfo(file);
                if (!info.Exists || info.Length is 0 or > ResourceStore.MusicLimit)
                {
                    status.Text = T("La canción descargada es demasiado grande para la música del juego.", "The downloaded song is too large for the game's music.");
                    return;
                }
                string extension = info.Extension.ToLowerInvariant();
                string name = string.Concat(song.Title.Where(character => !Path.GetInvalidFileNameChars().Contains(character))).Trim();
                name = (name.Length is > 0 and <= 120 ? name : "youtube-" + id) + extension;
                string downloaded = file;
                apply(() =>
                {
                    using var input = File.OpenRead(downloaded);
                    _database.Resources.ImportAt(game.Id, ResourceKind.Music, 0, name, input);
                    _database.Themes.Clear(game.Id);
                });
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or UnauthorizedAccessException
                or System.ComponentModel.Win32Exception or ArgumentException)
            {
                if (IsInstanceValid(status))
                    status.Text = T($"La descarga falló: {error.Message}", $"The download failed: {error.Message}");
            }
            finally
            {
                End(token);
            }
        }

        async void Import()
        {
            if (Album() is not { } candidate)
                return;
            if (_database.Music.AlbumsBySource([candidate.Url]).TryGetValue(candidate.Url, out long existing))
            {
                _database.Music.LinkGame(game.Id, existing);
                status.Text = T($"«{candidate.Title}» ya está en tu biblioteca; ahora está asociada con este juego.",
                    $"\"{candidate.Title}\" is already in your library; it is now linked to this game.");
                return;
            }
            var token = Begin();
            MusicAlbumProposal album;
            try
            {
                status.Text = T($"Preparando «{candidate.Title}»…", $"Preparing \"{candidate.Title}\"…");
                album = candidate.Album ?? read.GetValueOrDefault(candidate.Url) ?? await Soundtracks.Providers[0].ReadAsync(candidate, token);
                album = await YouTubeMusic.WithCover(YouTube.Backend, album, candidate.Covers, token);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception error) when (error is YouTubeException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                if (IsInstanceValid(status))
                    status.Text = T($"No se pudo leer: {error.Message}", $"It could not be read: {error.Message}");
                return;
            }
            finally
            {
                End(token);
            }
            if (!IsInstanceValid(panel))
                return;
            ShowMusicClassification(import, [album with { Suggested = MusicKind.Game, GameTitle = game.Title, GamePlatform = game.Platform }],
                () =>
                {
                    if (IsInstanceValid(import))
                        import.GrabFocus();
                },
                ids =>
                {
                    foreach (long id in ids)
                        _database.Music.LinkGame(game.Id, id);
                    if (IsInstanceValid(status))
                        status.Text = T($"«{candidate.Title}» se importó a Música › Bandas sonoras.", $"\"{candidate.Title}\" was imported to Music › Soundtracks.");
                }, MusicSection.Soundtracks);
        }

        search.Pressed += Search;
        query.TextSubmitted += _ => Search();
        albums.ItemSelected += _ => ShowAlbum();
        tracks.ItemSelected += _ => Refresh();
        tracks.ItemActivated += _ => Listen();
        listen.Pressed += Listen;
        stop.Pressed += () =>
        {
            StopSoundtrackPreview();
            Refresh();
        };
        stream.Pressed += UseStream;
        download.Pressed += Download;
        import.Pressed += Import;
        forget.Pressed += () =>
        {
            _database.Themes.Clear(game.Id);
            forgotten();
            status.Text = T("La canción de YouTube ya no se usa.", "The YouTube song is no longer used.");
            Refresh();
        };
        Refresh();
        if (!Ready())
        {
            // The YouTube tool is installed from here, like in the music section.
            AddYouTubeTool(dialog, panel, status, busy =>
            {
                search.Disabled = busy || !Ready();
                if (!busy && Ready())
                    Search();
            });
            status.Text = T("La búsqueda en YouTube necesita yt-dlp: descárgalo aquí.", "Searching YouTube needs yt-dlp: download it here.");
        }
        // Nothing chosen yet: the search starts by itself and proposes a song.
        else if (_database.Themes.Get(game.Id) is null && _database.Resources.ReadMusic(game.Id) is null)
            Callable.From(Search).CallDeferred();
    }
}
