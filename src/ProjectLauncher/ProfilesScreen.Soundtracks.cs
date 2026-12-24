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
        MusicKind kind = MusicKind.Game, GameEntry? last = null)
    {
        StopSoundtrackPreview();
        if (library)
        {
            // The games of the library by their covers, as for a trailer (look «Vitrina»).
            ShowGamePicker(active, new GamePicker("SoundtrackGame", T("Elegir juego", "Choose game"), T("Para buscar su banda sonora", "To find its soundtrack"),
                T("Buscar su música", "Find its music"), "search", game => _database.Music.GameAlbums(game.Id).Count switch
                {
                    0 => T("Todavía no tiene banda sonora", "It has no soundtrack yet"),
                    1 => T("Ya tiene 1 banda sonora", "It already has 1 soundtrack"),
                    int count => T($"Ya tiene {count} bandas sonoras", $"It already has {count} soundtracks")
                }, game => ShowSoundtrackSearch(active, game, () => ShowSoundtrackGamePicker(active, true, returnTo, finished, last: game), finished)), last, returnTo);
            return;
        }
        var kinds = WorkKinds();
        CancellationTokenSource? running = null;
        int generation = 0;
        var (ui, board) = BeginPrism("SoundtrackGamePicker", () =>
        {
            running?.Cancel();
            returnTo();
        }, active: active, hintBottom: 26);
        var page = LayPrismPage(ui, board, T("Otra obra", "Another work"), T("Elige qué es y escribe su título.", "Choose what it is and type its title."), "SoundtrackGame");
        // The card of the suggestion under the selection.
        var card = ui.Column(14, "SoundtrackGameCard");
        page.Side.AddChild(card);
        var picture = new PrismPicture(ui, null, 270, 300, 14) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        card.AddChild(picture);
        var cardTitle = ui.Label("", 27, 700, line: 35, wrap: true, align: HorizontalAlignment.Center, name: "SoundtrackGameTitle");
        card.AddChild(cardTitle);
        var cardAbout = ui.Label("", 19, 400, ui.Soft, 28, wrap: true, align: HorizontalAlignment.Center, name: "SoundtrackGameAbout");
        cardAbout.MaxLinesVisible = 5;
        cardAbout.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        card.AddChild(cardAbout);
        page.Side.AddChild(PrismUi.Spring(vertical: true));
        var choose = WideButton(ui, "SoundtrackGameChoose", T("Buscar su música", "Find its music"), "search", PrismButton.Main, 64);
        Action pick = () => { }, refresh = () => { };
        choose.Pressed += () => pick();
        page.Side.AddChild(choose);
        var back = WideButton(ui, "SoundtrackGameBack", T("Volver", "Back"), "prism-back");
        back.Pressed += () => _back!();
        page.Side.AddChild(back);

        var kindRow = ui.Row(10, "SoundtrackWorkKinds");
        page.Main.AddChild(kindRow);
        var kindButtons = new List<Button>();
        foreach (var work in kinds)
        {
            var chosen = work.Kind;
            var chip = ui.Chip("SoundtrackWork" + chosen, work.Name, chosen == kind, 52, 19, 22);
            chip.ToggleMode = true;
            chip.Pressed += () =>
            {
                kind = chosen;
                refresh();
            };
            kindRow.AddChild(chip);
            kindButtons.Add(chip);
        }
        var query = ui.Input("SoundtrackGameQuery", typed, height: 58);
        query.AccessibilityName = T("Título de la obra", "Title of the work");
        page.Main.AddChild(query);
        var status = ui.Label("", 18, 400, ui.Dim, 26, wrap: true, name: "SoundtrackGameStatus");
        page.Main.AddChild(status);
        var scroll = ui.Scroll("SoundtrackGamesScroll");
        var listRoom = ScrollRoom(ui, scroll);
        page.Main.AddChild(listRoom);
        var list = ui.Column(10, "SoundtrackGames");
        var listInset = ui.Inset(list, 8, 6, 14, 6);
        SetWide(listInset);
        scroll.AddChild(listInset);
        // Before anything is typed (or with nothing found) a message in the middle replaces the empty list.
        var empty = ui.Column(12, "SoundtrackGameEmpty");
        empty.SizeFlagsVertical = SizeFlags.ExpandFill;
        empty.Alignment = BoxContainer.AlignmentMode.Center;
        empty.Visible = false;
        page.Main.AddChild(empty);
        var emptyIcon = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, CustomMinimumSize = ui.V(0, 96), Modulate = ui.Main, MouseFilter = MouseFilterEnum.Ignore };
        empty.AddChild(emptyIcon);
        var emptyTitle = ui.Label("", 28, 700, line: 38, align: HorizontalAlignment.Center);
        empty.AddChild(emptyTitle);
        var emptyText = ui.Label("", 20, 400, ui.Soft, 30, wrap: true, align: HorizontalAlignment.Center, name: "SoundtrackGameEmptyText");
        empty.AddChild(emptyText);
        var releases = new List<GameRelease>();
        var rows = new List<PrismLine>();
        int selected = -1, pictureOf = 0;
        var wait = new Godot.Timer { Name = "SoundtrackGameWait", OneShot = true, WaitTime = 0.6 };
        list.AddChild(wait, false, InternalMode.Front);
        wait.Timeout += () => Suggest();
        query.TextChanged += _ => wait.Start();
        query.TextSubmitted += _ =>
        {
            if (rows.Count > 0)
                rows[0].GrabFocus();
            else
                Choose();
        };
        pick = Choose;
        refresh = () =>
        {
            ShowKind();
            Suggest();
        };
        list.TreeExiting += () => running?.Cancel();
        ShowKind();
        FillRows();
        ShowGame(-1);
        if (typed.Trim().Length >= 2)
            Suggest();
        else
            Waiting();
        query.GrabFocus();
        RefreshInputHints();
        return;

        // The kind changes the field's hint, the message and the icon of the empty list.
        void ShowKind()
        {
            var work = kinds.First(item => item.Kind == kind);
            query.PlaceholderText = work.Placeholder;
            emptyIcon.Texture = UniversalIcons.Get(work.Icon, ui.Pi(84));
            foreach (var chip in kindButtons)
            {
                bool on = chip.Name == "SoundtrackWork" + kind;
                chip.SetPressedNoSignal(on);
                ui.MarkChip(chip, on);
            }
        }

        void Waiting(string? title = null)
        {
            var work = kinds.First(item => item.Kind == kind);
            status.Text = "";
            emptyTitle.Text = title ?? T("¿De qué obra es la banda sonora?", "Which work is the soundtrack from?");
            emptyText.Text = title is null ? work.Empty : T("Puedes buscar con el título tal como lo escribiste.", "You can search with the title as typed.");
            ShowEmpty(true);
        }

        void ShowEmpty(bool shown)
        {
            empty.Visible = shown;
            listRoom.Visible = !shown;
        }

        void FillRows()
        {
            foreach (var row in rows)
            {
                list.RemoveChild(row);
                row.QueueFree();
            }
            rows.Clear();
            for (int index = 0; index < releases.Count; index++)
            {
                int own = index;
                var release = releases[index];
                var row = new PrismLine(ui, $"SoundtrackGame{index}", kinds.First(item => item.Kind == kind).Icon, release.Title, string.Join(" · ", new[] {
                    release.Platform.Length > 0 || kind != MusicKind.Game ? release.Platform : T("consola desconocida", "unknown console"), release.Year }.Where(part => part.Length > 0)), 82);
                row.FocusEntered += () => ShowGame(own);
                row.Pressed += () =>
                {
                    ShowGame(own);
                    Choose();
                };
                list.AddChild(row);
                rows.Add(row);
            }
            IReadOnlyList<Control>[] main = [kindButtons, [query], .. rows.Select(row => new Control[] { row })];
            SetFocusRows(null, [.. main]);
            LinkPanel([choose, back], () => choose, main);
        }

        async void Suggest()
        {
            string text = query.Text.Trim();
            running?.Cancel();
            int search = ++generation;
            releases.Clear();
            FillRows();
            ShowGame(-1);
            if (text.Length < 2)
            {
                Waiting();
                return;
            }
            ShowEmpty(false);
            running = new CancellationTokenSource();
            var token = running.Token;
            status.Text = T("Buscando juegos…", "Looking for games…");
            try
            {
                var found = await GameReleases.SuggestWorksAsync(text, kind, _language, token);
                if (!IsInstanceValid(list) || search != generation)
                    return;
                releases.AddRange(found);
                FillRows();
                ShowGame(rows.Count > 0 ? 0 : -1);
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

        // The card shows the suggestion with its picture, console and year.
        void ShowGame(int index)
        {
            selected = index;
            card.Visible = index >= 0 && index < releases.Count;
            for (int at = 0; at < rows.Count; at++)
                rows[at].Mark(at == index);
            if (!card.Visible)
                return;
            var release = releases[index];
            cardTitle.Text = release.Title;
            cardAbout.Text = string.Join("\n", new[] { string.Join(" · ", new[] { release.Platform, release.Year }.Where(part => part.Length > 0)), release.Description }.Where(part => part.Length > 0));
            ShowPicture(release, ++pictureOf);
        }

        async void ShowPicture(GameRelease release, int turn)
        {
            picture.Visible = false;
            byte[]? bytes;
            // The same game on several consoles shares one picture: the finder keeps it for the session.
            try { bytes = await GameReleases.ImageAsync(release, CancellationToken.None); }
            catch (Exception error) when (error is HttpRequestException or IOException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
            {
                GD.Print($"Game picture failed: {error.GetType().Name}: {error.Message}");
                return;
            }
            if (!IsInstanceValid(picture) || turn != pictureOf || VideoThumbnail(bytes, 640) is not { } texture)
                return;
            picture.Show(texture);
            picture.Visible = true;
        }

        void Choose()
        {
            string text = query.Text;
            var chosenKind = kind;
            Action reopen = () => ShowSoundtrackGamePicker(active, false, returnTo, finished, text, chosenKind);
            running?.Cancel();
            if (selected >= 0 && selected < releases.Count)
                ShowSoundtrackSearch(active, SoundtrackTarget.ForWork(releases[selected].Title, releases[selected].Platform, kind), reopen, finished);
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
