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
    /// <summary>Replaces Wikidata's game suggestions in the controller regression.</summary>
    internal IGameReleaseFinder? GameReleaseFinderOverride { get; set; }
    private IGameReleaseFinder GameReleases => GameReleaseFinderOverride ?? new WikidataGameReleases(YouTubeHttp);

    /// <summary>
    /// What a YouTube search looks for: the soundtrack of a game (from the library, with <see cref="Game"/>, or any game
    /// typed by name) on a platform, or ordinary music for the Albums section.
    /// </summary>
    private sealed record SoundtrackTarget(string Title, string Platform, GameEntry? Game, IReadOnlyList<string> Queries, bool Music = false,
        MusicKind Kind = MusicKind.Game)
    {
        public static SoundtrackTarget ForMusic() => new("", "", null, [], Music: true);

        public static SoundtrackTarget ForGame(string title, string platform) => ForWork(title, platform, MusicKind.Game);

        /// <summary>The soundtrack of any work: a game on its platform, or a film, a series, an anime or another work.</summary>
        public static SoundtrackTarget ForWork(string title, string platform, MusicKind kind) =>
            new(title, kind == MusicKind.Game ? platform : "", null,
                SoundtrackQueries.For(new GameEntry(0, GameSource.Cloud, "", title, kind == MusicKind.Game ? platform : "", ""), new GameDetails()), Kind: kind);
    }

    /// <summary>The kinds of work an external soundtrack belongs to, with their icon and names (instrucción del usuario, 2026-12-14).</summary>
    private (MusicKind Kind, string Icon, string Name, string Placeholder, string Empty)[] WorkKinds() =>
    [
        (MusicKind.Game, "controller", T("Videojuego", "Video game"), T("Nombre del videojuego", "Video game name"),
            T("Cada videojuego aparece una vez por consola, porque a veces cada una tiene su propia banda sonora.",
                "Each video game appears once per console, because each one sometimes has its own soundtrack.")),
        (MusicKind.Movie, "video", T("Película", "Film"), T("Título de la película", "Film title"),
            T("Escribe el título de la película y elige la que buscas.", "Type the film's title and pick the one you mean.")),
        (MusicKind.Series, "monitor", T("Serie", "Series"), T("Título de la serie", "Series title"),
            T("Escribe el título de la serie y elige la que buscas.", "Type the series' title and pick the one you mean.")),
        (MusicKind.Anime, "star", T("Anime", "Anime"), T("Título del anime", "Anime title"),
            T("Escribe el título del anime y elige el que buscas.", "Type the anime's title and pick the one you mean.")),
        (MusicKind.OtherMedia, "collection", T("Otra obra", "Other work"), T("Título de la obra", "Title of the work"),
            T("Un musical, un libro, una obra de teatro, un evento… Escribe su título y elige una sugerencia o busca tal como lo escribiste.",
                "A musical, a book, a play, an event… Type its title and pick a suggestion or search as typed."))
    ];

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

    private void ShowSoundtrackSearch(LauncherProfile active, GameEntry game, Action returnTo, Action<IReadOnlyList<long>>? finished = null) =>
        ShowSoundtrackSearch(active, new SoundtrackTarget(game.Title, game.Platform, game, SoundtrackQueries.For(game, _database.Metadata.GetDetails(game.Id))),
            returnTo, finished);

    /// <summary>
    /// Searches YouTube Music albums and YouTube playlists, official or not, shows the songs of the selected one and
    /// imports it once confirmed. Without <paramref name="finished"/> the import returns to <paramref name="returnTo"/>.
    /// </summary>
    private void ShowSoundtrackSearch(LauncherProfile active, SoundtrackTarget target, Action returnTo, Action<IReadOnlyList<long>>? finished = null)
    {
        var game = target.Game;
        bool musicSearch = target.Music;
        var searcher = Soundtracks;
        StopSoundtrackPreview();
        string platformCaption = target.Platform.Trim().Length > 0 ? " · " + target.Platform.Trim() : "";
        var page = BeginUniversalPage("SoundtrackSearch", "music", musicSearch ? T("Buscar música en YouTube", "Find music on YouTube") : T("Buscar banda sonora", "Find soundtrack"),
            musicSearch ? "" : target.Title + platformCaption);
        CancellationTokenSource? running = null;
        _back = () =>
        {
            running?.Cancel();
            StopSoundtrackPreview();
            returnTo();
        };
        var queries = target.Queries;
        if (musicSearch)
            PageNote(page.Main, "SoundtrackMusicHint",
                T("Escribe el título de una canción o de un álbum, o el nombre de un artista. Lo que importes se guarda en Álbumes.",
                    "Type the title of a song or an album, or an artist's name. What you import goes to Albums."));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", page.Px(10));
        page.Main.AddChild(row);
        var query = PageField(page, row, "SoundtrackQuery", musicSearch ? T("Canción, álbum o artista", "Song, album or artist") : T("Términos de búsqueda", "Search terms"),
            musicSearch ? "" : queries.FirstOrDefault() ?? target.Title);
        query.AccessibilityName = T("Términos de búsqueda", "Search terms");
        query.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var suggestions = new OptionButton { Name = "SoundtrackSuggestions", AccessibilityName = T("Búsquedas sugeridas", "Suggested searches"),
            TooltipText = T("Otros nombres del juego: original, sin edición, saga…", "Other names of the game: original, without edition, franchise…"),
            CustomMinimumSize = new Vector2(page.Px(240), page.Px(42)), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, FitToLongestItem = false };
        foreach (string text in queries)
            suggestions.AddItem(text);
        suggestions.Visible = queries.Count > 1;
        row.AddChild(suggestions);
        // The console is part of the search: some games have another soundtrack on each one.
        string console = SoundtrackPlatforms.QueryName(target.Platform);
        var usePlatform = new CheckBox { Name = "SoundtrackUsePlatform", ButtonPressed = true, Visible = !musicSearch && console.Length > 0,
            Text = T($"Tener en cuenta la consola ({console})", $"Take the console into account ({console})"), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        page.Main.AddChild(usePlatform);
        Button Action(Container parent, string name, string icon, string text, Action pressed, bool primary = false) =>
            PageButton(page, parent, name, icon, text, pressed, primary);
        var status = PageNote(page.Main, "SoundtrackStatus");
        var results = PageList(page, page.Main, "SoundtrackResults", T("Resultados", "Results"), new Vector2I(page.Px(64), page.Px(64)));
        // The card: the chosen result's cover, its details, its songs and the preview.
        var picture = PagePicture(page, page.Side, "SoundtrackPicture", 150);
        var detail = new Label { Name = "SoundtrackDetail", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(page.Px(220), 0) };
        var detailScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, page.Px(110)),
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.7f, FocusMode = FocusModeEnum.None };
        detailScroll.AddChild(detail);
        detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        page.Side.AddChild(detailScroll);
        var tracks = new ItemList { Name = "SoundtrackTracks", SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, page.Px(140)),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AccessibilityName = T("Canciones", "Songs") };
        page.Side.AddChild(tracks);
        var cardActions = page.Actions;
        Button find = null!, cancel = null!, choose = null!, preview = null!, stop = null!, import = null!;
        var candidates = new List<SoundtrackCandidate>();
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var loaded = new Dictionary<string, MusicAlbumProposal>(StringComparer.Ordinal);
        IReadOnlyDictionary<string, long> inLibrary = new Dictionary<string, long>();
        var linked = game is null ? new HashSet<long>() : _database.Music.GameAlbums(game.Id).Select(album => album.Id).ToHashSet();
        int generation = 0;

        find = Action(row, "SoundtrackSearchButton", "search", T("Buscar", "Search"), () => Search());
        import = Action(page.Actions, "SoundtrackImport", "import", T("Importar elegidas…", "Import chosen…"), () => ConfirmImport(), primary: true);
        choose = Action(cardActions, "SoundtrackChoose", "check", T("Elegir", "Choose"), () => Toggle());
        preview = Action(cardActions, "SoundtrackPreview", "play", T("Escuchar vista previa", "Play preview"), () => Preview());
        stop = Action(cardActions, "SoundtrackPreviewStop", "pause", T("Detener vista previa", "Stop preview"), () =>
        {
            StopSoundtrackPreview();
            status.Text = "";
        });
        cancel = Action(page.Actions, "SoundtrackCancel", "error", T("Cancelar", "Cancel"), () =>
        {
            running?.Cancel();
            status.Text = T("Operación cancelada.", "Operation cancelled.");
        });
        var back = Action(page.Actions, "SoundtrackSearchBack", "back", T("Volver", "Back"), () => _back!());
        var actionsRow = page.Actions;
        cancel.Disabled = true;
        // By rows: the search, the console, the actions, then the results beside their songs.
        SetFocusRows(find, [query, query.GetParent().GetChild<Control>(1), suggestions, find], [usePlatform], [results, tracks], actionsRow.GetChildren().OfType<Control>());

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
        if (!musicSearch)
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
                var progress = new Progress<string>(step =>
                {
                    // Progress is posted later; once the search has ended it must not replace the result or the error.
                    if (IsInstanceValid(status) && search == generation && running?.Token == token)
                        status.Text = step.StartsWith("album ", StringComparison.Ordinal)
                            ? T($"Leyendo álbumes de YouTube Music ({step[6..]})…", $"Reading YouTube Music albums ({step[6..]})…")
                            : step == "playlists" ? T("Buscando listas de YouTube…", "Searching YouTube playlists…")
                            : T("Buscando álbumes de YouTube Music…", "Searching YouTube Music albums…");
                });
                var found = musicSearch
                    ? await searcher.SearchMusicAsync(text, 10, progress, token)
                    : await searcher.SearchAsync(text, target.Title, 8, progress, token, usePlatform.Visible && usePlatform.ButtonPressed ? target.Platform : null);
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
                    ? musicSearch ? T("No se encontraron álbumes ni listas. Prueba otros términos.", "No albums or playlists were found. Try other words.")
                        : T("No se encontraron bandas sonoras. Prueba otros términos o una búsqueda sugerida.", "No soundtracks were found. Try other words or a suggested search.")
                    : T($"{candidates.Count} resultado(s): oficiales y no oficiales. Revisa las canciones de cada uno e impórtalo; puedes elegir varios con Confirmar o «Elegir». Nada se importa sin tu confirmación.",
                        $"{candidates.Count} result(s), official and unofficial. Check each one's songs and import it; you can choose several with Confirm or \"Choose\". Nothing is imported without your confirmation.");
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
                parts.Add(game is not null && linked.Contains(id) ? T("ya asociada", "already associated") : T("ya en la biblioteca", "already in the library"));
            return string.Join(" · ", parts);
        }

        string SourceName(SoundtrackCandidate candidate) => candidate.Source == SoundtrackSource.YouTubeMusicAlbum
            ? T("Álbum de YouTube Music", "YouTube Music album") : T("Lista de YouTube", "YouTube playlist");

        async void LoadThumbnail(int index, int search)
        {
            if (candidates[index].Covers.Count == 0)
                return;
            byte[]? bytes;
            try { bytes = (await YouTubeMusic.FirstImageAsync(YouTubeBackendFor(), candidates[index].Covers, CancellationToken.None))?.Bytes; }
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
            ShowPicture();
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
                ? T("Lanzamiento oficial: álbum que YouTube Music generó a partir de la distribución de un sello o artista, con todas las canciones en canales oficiales de artista. Puede ser un arreglo de otro artista; revisa las versiones alternativas.",
                    "Official release: an album YouTube Music generated from a label's or artist's distribution, with every song on official artist channels. It can be another artist's arrangement; check alternative versions.")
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

        ISoundtrackProvider Provider() => searcher.Providers[0];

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

        void ShowPicture()
        {
            var selected = results.GetSelectedItems();
            picture.Texture = selected.Length > 0 && selected[0] < results.ItemCount ? results.GetItemIcon(selected[0]) : null;
            picture.Visible = picture.Texture is not null;
        }

        void UpdateButtons()
        {
            ShowPicture();
            bool selected = Current() is not null;
            choose.Disabled = !selected;
            choose.Text = selected && chosen.Contains(Current()!.Url) ? T("Quitar de elegidas", "Unchoose") : T("Elegir", "Choose");
            preview.Disabled = !selected || tracks.GetSelectedItems().Length == 0 || !(loaded.ContainsKey(Current()!.Url) || Current()!.Album is not null);
            stop.Disabled = _soundtrackPreview is not { Active: true };
            // With nothing chosen, the selected result is the one imported.
            import.Disabled = chosen.Count == 0 && !selected;
            import.Text = chosen.Count > 0 ? T($"Importar elegidas ({chosen.Count})…", $"Import chosen ({chosen.Count})…") : T("Importar…", "Import…");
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
            if (picked.Length == 0 && Current() is { } selected)
                picked = [selected];
            if (picked.Length == 0)
                return;
            int known = picked.Count(candidate => inLibrary.ContainsKey(candidate.Url));
            string names = string.Join("\n", picked.Select(candidate =>
            {
                int? songs = loaded.TryGetValue(candidate.Url, out var read) ? read.Tracks.Count : candidate.Album?.Tracks.Count ?? candidate.TrackCount;
                return "• " + candidate.Title + (songs is { } count ? T($" ({count} canción(es))", $" ({count} song(s))") : "");
            }));
            string question = game is not null
                ? T($"¿Importar y asociar con «{game.Title}»?", $"Import and associate with \"{game.Title}\"?")
                : musicSearch ? T("¿Importar en Álbumes?", "Import into Albums?")
                : T($"¿Importar como banda sonora de «{target.Title}»{platformCaption}?", $"Import as the soundtrack of \"{target.Title}\"{platformCaption}?");
            ConfirmMusic(import, "SoundtrackImportConfirm",
                T($"{question}\n{names}" + (known > 0 ? $"\n{known} ya está(n) en la biblioteca: no se duplicará(n)." : ""),
                  $"{question}\n{names}" + (known > 0 ? $"\n{known} already in the library: not duplicated." : "")),
                () => Import(picked));
        }

        async void Import(IReadOnlyList<SoundtrackCandidate> picked)
        {
            var token = Begin();
            var proposals = new List<MusicAlbumProposal>();
            var existingIds = new List<long>();
            try
            {
                for (int index = 0; index < picked.Count; index++)
                {
                    var candidate = picked[index];
                    if (inLibrary.TryGetValue(candidate.Url, out long existing))
                    {
                        if (game is not null)
                            _database.Music.LinkGame(game.Id, existing);
                        // An album already kept joins this game's versions unless it already belongs to a game.
                        if (!musicSearch && _database.Music.Album(existing) is { GameTitle: null, Section: MusicSection.Soundtracks })
                            _database.Music.SetGame(existing, target.Title, target.Platform);
                        existingIds.Add(existing);
                        continue;
                    }
                    status.Text = T($"Leyendo «{candidate.Title}» ({index + 1} de {picked.Count})…", $"Reading \"{candidate.Title}\" ({index + 1} of {picked.Count})…");
                    var album = loaded.GetValueOrDefault(candidate.Url) ?? await Provider().ReadAsync(candidate, token);
                    album = await YouTubeMusic.WithCover(YouTubeBackendFor(), album, candidate.Covers, token);
                    // A game's soundtrack is proposed as a game soundtrack, and ordinary music as an album; the user still
                    // confirms it. A soundtrack remembers its game and console, so one game's versions are shown together.
                    proposals.Add(musicSearch
                        ? album with { Suggested = album.Suggested.Section() == MusicSection.Albums ? album.Suggested : MusicKind.Album }
                        : album with { Suggested = target.Kind, GameTitle = target.Title, GamePlatform = target.Platform });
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
            IReadOnlyList<long> stored = [];
            if (proposals.Count == 0)
            {
                Finish();
                return;
            }
            ShowMusicClassification(import, proposals, Finish, ids =>
            {
                stored = ids;
                if (game is not null)
                    foreach (long id in ids)
                        _database.Music.LinkGame(game.Id, id);
                GD.Print($"YouTube {(musicSearch ? "albums" : "soundtracks")} imported: {ids.Count + existingIds.Count}");
            }, musicSearch ? MusicSection.Albums : MusicSection.Soundtracks);

            void Finish()
            {
                StopSoundtrackPreview();
                if (finished is null)
                    returnTo();
                else
                    finished([.. stored, .. existingIds]);
            }
        }
    }

    /// <summary>
    /// Chooses the game whose soundtrack is searched: one of the library (filtered as the user types) or any game typed
    /// by name, suggested while typing once per console it came out on. Choosing one searches YouTube at once.
    /// </summary>
    private void ShowSoundtrackGamePicker(LauncherProfile active, bool library, Action returnTo, Action<IReadOnlyList<long>> finished, string typed = "",
        MusicKind kind = MusicKind.Game)
    {
        StopSoundtrackPreview();
        var kinds = WorkKinds();
        var page = BeginUniversalPage("SoundtrackGamePicker", "music",
            library ? T("Banda sonora de un juego de tu biblioteca", "Soundtrack of a game in your library") : T("Banda sonora externa", "External soundtrack"),
            library
                ? T("Elige el juego: se buscarán en YouTube sus bandas sonoras, oficiales y no oficiales, teniendo en cuenta su consola.",
                    "Choose the game: its soundtracks, official and unofficial, are searched on YouTube taking its console into account.")
                : T("De un videojuego, una película, una serie, un anime u otra obra: elige qué es, escribe su título y elige una sugerencia.",
                    "From a video game, a film, a series, an anime or another work: choose what it is, type its title and pick a suggestion."));
        // External soundtracks: one pill per kind of work, the chosen one in the accent colour.
        var kindRow = new HBoxContainer { Name = "SoundtrackWorkKinds" };
        kindRow.AddThemeConstantOverride("separation", page.Px(10));
        var kindButtons = new List<Button>();
        if (!library)
        {
            page.Main.AddChild(kindRow);
        }
        CancellationTokenSource? running = null;
        int generation = 0;
        _back = () =>
        {
            running?.Cancel();
            returnTo();
        };
        var query = PageField(page, page.Main, "SoundtrackGameQuery",
            library ? T("Filtrar por nombre o consola", "Filter by name or console") : kinds.First(work => work.Kind == kind).Placeholder, typed);
        query.AccessibilityName = library ? T("Filtrar juegos", "Filter games") : T("Título de la obra", "Title of the work");
        var status = PageNote(page.Main, "SoundtrackGameStatus");
        var list = PageList(page, page.Main, "SoundtrackGames", library ? T("Juegos", "Games") : T("Sugerencias", "Suggestions"));
        // Before anything is typed (or with nothing found) a message in the middle replaces the empty list.
        var empty = new VBoxContainer { Name = "SoundtrackGameEmpty", SizeFlagsVertical = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, Visible = false };
        empty.AddThemeConstantOverride("separation", page.Px(12));
        page.Main.AddChild(empty);
        var emptyIcon = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, CustomMinimumSize = new Vector2(0, page.Px(80)),
            Modulate = new Color(1, 1, 1, 0.5f) };
        empty.AddChild(emptyIcon);
        var emptyTitle = PageSection(page, empty, "");
        emptyTitle.HorizontalAlignment = HorizontalAlignment.Center;
        var emptyText = PageNote(empty, "SoundtrackGameEmptyText");
        emptyText.HorizontalAlignment = HorizontalAlignment.Center;
        var shownGames = new List<GameEntry>();
        var releases = new List<GameRelease>();
        var card = PageGameCard(page, active);
        Button choose = PageButton(page, page.Actions, "SoundtrackGameChoose", "search", T("Buscar su banda sonora", "Find its soundtrack"), () => Choose(), primary: true);
        Button back = PageButton(page, page.Actions, "SoundtrackGameBack", "back", T("Volver", "Back"), () => _back!());
        if (!library)
        {
            var group = new ButtonGroup();
            foreach (var work in kinds)
            {
                var chosen = work.Kind;
                var pill = PageButton(page, kindRow, "SoundtrackWork" + chosen, work.Icon, work.Name, () =>
                {
                    if (kind == chosen)
                        return;
                    kind = chosen;
                    ShowKind();
                    Suggest();
                });
                pill.ToggleMode = true;
                pill.ButtonGroup = group;
                pill.ButtonPressed = chosen == kind;
                pill.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                if (!_display.HighContrast)
                {
                    var on = PageBox(_style.Selection.Darkened(0.1f), 22, 0);
                    on.ContentMarginLeft = on.ContentMarginRight = page.Px(16);
                    pill.AddThemeStyleboxOverride("pressed", on);
                    pill.AddThemeStyleboxOverride("hover_pressed", on);
                }
                kindButtons.Add(pill);
            }
        }
        if (library)
            SetFocusRows(null, [query, query.GetParent().GetChild<Control>(1)], [list], [choose, back]);
        else
            SetFocusRows(null, kindButtons, [query, query.GetParent().GetChild<Control>(1)], [list], [choose, back]);
        ShowKind();
        list.ItemSelected += index => ShowGame((int)index);
        card(0, null, "", "");

        var games = library
            ? _library.ListAll(active.Id).OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(game => game.Platform, StringComparer.CurrentCultureIgnoreCase).ToArray()
            : [];
        var wait = new Godot.Timer { Name = "SoundtrackGameWait", OneShot = true, WaitTime = 0.6 };
        page.Root.AddChild(wait);
        wait.Timeout += () => Suggest();
        query.TextChanged += _ =>
        {
            if (library)
                Filter();
            else
                wait.Start();
        };
        query.TextSubmitted += _ =>
        {
            if (list.ItemCount > 0 && (library || releases.Count > 0))
            {
                list.Select(0);
                list.GrabFocus();
            }
            else if (!library)
                Choose();
        };
        list.ItemActivated += _ => Choose();
        list.TreeExiting += () => running?.Cancel();
        if (library)
            Filter();
        else if (typed.Trim().Length >= 2)
            Suggest();
        else
            Waiting();
        query.GrabFocus();
        return;

        // The kind changes the field's hint, the message and the icon of the empty list.
        void ShowKind()
        {
            if (library)
                return;
            var work = kinds.First(item => item.Kind == kind);
            query.PlaceholderText = work.Placeholder;
            emptyIcon.Texture = UniversalIcons.Get(work.Icon, page.Px(72));
            foreach (var pill in kindButtons)
                pill.SetPressedNoSignal(pill.Name == "SoundtrackWork" + kind);
        }

        void Waiting(string? title = null)
        {
            var work = kinds.First(item => item.Kind == kind);
            status.Text = "";
            emptyTitle.Text = title ?? T("¿De qué obra es la banda sonora?", "Which work is the soundtrack from?");
            emptyText.Text = title is null ? work.Empty : T("Puedes buscar con el título tal como lo escribiste.", "You can search with the title as typed.");
            Empty(true);
        }

        void Empty(bool shown)
        {
            empty.Visible = shown;
            list.Visible = !shown;
        }

        void Filter()
        {
            string text = SoundtrackQueries.Normalize(query.Text);
            shownGames.Clear();
            shownGames.AddRange(text.Length == 0 ? games : games.Where(game =>
                SoundtrackQueries.Normalize(game.Title + " " + game.Platform).Contains(text, StringComparison.Ordinal)));
            list.Clear();
            foreach (var game in shownGames)
                list.AddItem(game.Title + (game.Platform.Trim().Length > 0 ? " · " + game.Platform.Trim() : ""));
            if (list.ItemCount > 0)
                list.Select(0);
            ShowGame(list.ItemCount > 0 ? 0 : -1);
            status.Text = games.Length == 0 ? T("Tu biblioteca no tiene juegos todavía.", "Your library has no games yet.")
                : shownGames.Count == 0 ? T("Ningún juego coincide.", "No game matches.")
                : T($"{shownGames.Count} juego(s).", $"{shownGames.Count} game(s).");
            choose.Disabled = shownGames.Count == 0;
        }

        async void Suggest()
        {
            string text = query.Text.Trim();
            running?.Cancel();
            int search = ++generation;
            releases.Clear();
            list.Clear();
            ShowGame(-1);
            if (text.Length < 2)
            {
                Waiting();
                return;
            }
            Empty(false);
            running = new CancellationTokenSource();
            var token = running.Token;
            status.Text = T("Buscando juegos…", "Looking for games…");
            try
            {
                var found = await GameReleases.SuggestWorksAsync(text, kind, _language, token);
                if (!IsInstanceValid(list) || search != generation)
                    return;
                releases.AddRange(found);
                foreach (var release in releases)
                    list.AddItem(string.Join(" · ", new[] { release.Title,
                        release.Platform.Length > 0 || kind != MusicKind.Game ? release.Platform : T("consola desconocida", "unknown console"), release.Year }
                        .Where(part => part.Length > 0)));
                if (list.ItemCount > 0)
                    list.Select(0);
                ShowGame(list.ItemCount > 0 ? 0 : -1);
                if (releases.Count == 0)
                    Waiting(T("Sin sugerencias", "No suggestions"));
                else
                    status.Text = kind == MusicKind.Game ? T($"{releases.Count} sugerencia(s), una por consola.", $"{releases.Count} suggestion(s), one per console.")
                        : T($"{releases.Count} sugerencia(s).", $"{releases.Count} suggestion(s).");
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is HttpRequestException or IOException or System.Text.Json.JsonException or InvalidOperationException)
            {
                GD.Print($"Game suggestions failed: {error.GetType().Name}: {error.Message}");
                if (IsInstanceValid(status) && search == generation)
                    status.Text = error is HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests or System.Net.HttpStatusCode.ServiceUnavailable }
                        ? T("Wikidata está ocupado: espera un momento y vuelve a escribir, o busca con el nombre tal como lo escribiste.",
                            "Wikidata is busy: wait a moment and type again, or search with the name as typed.")
                        : T($"No se pudieron cargar sugerencias ({error.Message}). Puedes buscar con el nombre tal como lo escribiste.",
                            $"Suggestions could not be loaded ({error.Message}). You can search with the name as typed.");
            }
        }

        // The card shows the game of the library with its cover, or the suggestion with its console and year.
        void ShowGame(int index)
        {
            if (library && index >= 0 && index < shownGames.Count)
            {
                var game = shownGames[index];
                int albums = _database.Music.GameAlbums(game.Id).Count;
                card(game.Id, game.Title, game.Platform.Trim(), albums > 0 ? T($"Ya tiene {albums} banda(s) sonora(s).", $"It already has {albums} soundtrack(s).")
                    : T("Todavía no tiene banda sonora.", "It has no soundtrack yet."));
            }
            else if (!library && index >= 0 && index < releases.Count)
            {
                var release = releases[index];
                // The same game on several consoles shares one picture: the finder keeps it for the session.
                card(-1 - index, release.Title, string.Join(" · ", new[] { release.Platform, release.Year }.Where(part => part.Length > 0)), release.Description,
                    () => GameReleases.ImageAsync(release, CancellationToken.None));
            }
            else
                card(0, null, "", "");
        }

        void Choose()
        {
            int index = list.GetSelectedItems() is { Length: > 0 } selected ? selected[0] : -1;
            string text = query.Text;
            var chosenKind = kind;
            Action reopen = () => ShowSoundtrackGamePicker(active, library, returnTo, finished, text, chosenKind);
            running?.Cancel();
            if (library)
            {
                if (index >= 0 && index < shownGames.Count)
                    ShowSoundtrackSearch(active, shownGames[index], reopen, finished);
                return;
            }
            if (index >= 0 && index < releases.Count)
                ShowSoundtrackSearch(active, SoundtrackTarget.ForWork(releases[index].Title, releases[index].Platform, kind), reopen, finished);
            else if (text.Trim().Length >= 2)
                ShowSoundtrackSearch(active, SoundtrackTarget.ForWork(text.Trim(), "", kind), reopen, finished);
            else
                status.Text = T("Escribe el título de la obra.", "Type the work's title.");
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
