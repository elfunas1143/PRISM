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
            SetFocusRows(null, [query], [list], [choose, back]);
        else
            SetFocusRows(null, kindButtons, [query], [list], [choose, back]);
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
