using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int StatisticsHistoryLimit = 30;

    /// <summary>
    /// R14: statistics as a full screen with charts. Games and music are kept apart (and music in its two sections);
    /// every figure comes from what was recorded: game sessions with their dates, and music totals per song.
    /// </summary>
    private void ShowStatistics(LauncherProfile active, bool music = false, MusicSection section = MusicSection.Albums)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "StatisticsScreen", null, StyleScope.Universal);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        _back = () => ReturnToLauncher(active);

        var margin = new MarginContainer { Name = "StatisticsMargin", SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 56), ("top", 34), ("bottom", 60) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        browser.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(12));
        margin.AddChild(column);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(top);
        var heading = new Label { Name = "StatisticsHeading", Text = T("Estadísticas", "Statistics"), ThemeTypeVariation = "UniversalHeader" };
        heading.AddThemeFontSizeOverride("font_size", Px(32));
        top.AddChild(heading);
        top.AddChild(new Label
        {
            Text = T($"Perfil · {active.Name}", $"Profile · {active.Name}"), ThemeTypeVariation = "UniversalCaption",
            SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center
        });
        Button Tab(string name, string icon, string text, bool current, Action open)
        {
            var button = new Button
            {
                Name = name, Text = text, Icon = UniversalIcons.Get(icon, Px(20)), ToggleMode = true, ButtonPressed = current,
                CustomMinimumSize = new Vector2(0, Px(40))
            };
            button.Pressed += () =>
            {
                if (current)
                    button.SetPressedNoSignal(true);
                else
                    open();
            };
            top.AddChild(button);
            return button;
        }
        var gamesTab = Tab("StatisticsGames", "controller", T("Juegos", "Games"), !music, () => ShowStatistics(active));
        var albumsTab = Tab("StatisticsMusicAlbums", "music", T("Álbumes", "Albums"), music && section == MusicSection.Albums,
            () => ShowStatistics(active, true, MusicSection.Albums));
        var soundtracksTab = Tab("StatisticsMusicSoundtracks", "disc", T("Soundtracks", "Soundtracks"), music && section == MusicSection.Soundtracks,
            () => ShowStatistics(active, true, MusicSection.Soundtracks));

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", Px(40));
        column.AddChild(body);
        var chartsScroll = new ScrollContainer
        {
            Name = "StatisticsCharts", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.5f,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        body.AddChild(chartsScroll);
        var charts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        charts.AddThemeConstantOverride("separation", Px(10));
        chartsScroll.AddChild(charts);
        var side = new VBoxContainer { Name = "StatisticsSide", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        side.AddThemeConstantOverride("separation", Px(8));
        body.AddChild(side);

        void Section(Container parent, string text)
        {
            var label = new Label { Text = text, ThemeTypeVariation = "UniversalHeader" };
            label.AddThemeFontSizeOverride("font_size", Px(20));
            parent.AddChild(label);
        }
        var summary = new Label { Name = "StatisticsSummary", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        summary.AddThemeFontSizeOverride("font_size", Px(18));
        charts.AddChild(summary);
        // The table view: every figure of the charts as text, reachable with the controller.
        Section(side, T("Detalle", "Details"));
        var list = new ItemList
        {
            AccessibilityName = T("Detalle de las estadísticas", "Statistics details"),
            Name = "StatisticsList", SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, Px(300)), AutoHeight = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        side.AddChild(list);
        var back = new Button { Name = "StatisticsBack", Text = T("Volver", "Back"), Icon = UniversalIcons.Get("back", Px(20)), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        back.Pressed += () => ReturnToLauncher(active);
        side.AddChild(back);

        try
        {
            if (music)
                FillMusic();
            else
                FillGames();
        }
        catch (Exception error)
        {
            GD.PushWarning($"Statistics unavailable ({error.GetType().Name}).");
            summary.Text = T("No se pudieron leer las estadísticas.", "Could not read the statistics.");
        }
        if (Enumerable.Range(0, list.ItemCount).FirstOrDefault(index => list.IsItemSelectable(index), -1) is int first and >= 0)
        {
            list.FocusNeighborBottom = list.FocusNext = list.GetPathTo(back);
            back.FocusNeighborTop = back.FocusPrevious = back.GetPathTo(list);
            list.FocusNeighborTop = list.GetPathTo(music ? (section == MusicSection.Albums ? albumsTab : soundtracksTab) : gamesTab);
            list.GrabFocus();
            list.Select(first);
        }
        else
        {
            list.Visible = false;
            back.GrabFocus();
        }

        void FillGames()
        {
            var platforms = _database.Sessions.ByPlatform(active.Id);
            int launches = platforms.Sum(platform => platform.Launches);
            int unmeasured = platforms.Sum(platform => platform.UnmeasuredLaunches);
            var observed = TimeSpan.FromTicks(platforms.Sum(platform => platform.Observed.Ticks));
            summary.Text = launches == 0 ? T("Sin partidas registradas.", "No sessions recorded.")
                : T($"Tiempo observado: {FormatPlayTime(observed)} · Partidas: {launches}", $"Observed time: {FormatPlayTime(observed)} · Sessions: {launches}")
                    + Unmeasured(unmeasured);
            if (launches == 0)
                return;
            Section(charts, T("Tiempo jugado por plataforma", "Play time by platform"));
            charts.AddChild(new UniversalChart(UniversalChart.ChartForm.Bars, platforms.Select(platform => new UniversalChart.Entry(platform.Platform,
                platform.Observed.TotalHours, FormatPlayTime(platform.Observed),
                T($"{platform.Games} juegos · {platform.Launches} partidas", $"{platform.Games} games · {platform.Launches} sessions"))).ToArray(), unit)
            { Name = "StatisticsPlatformChart" });

            var months = _database.Sessions.ByMonth(active.Id, TimeZoneInfo.Local, DateTimeOffset.Now);
            Section(charts, T("Tiempo jugado por mes · últimos 12 meses", "Play time per month · last 12 months"));
            var culture = PlayCulture();
            charts.AddChild(new UniversalChart(UniversalChart.ChartForm.Columns, months.Select(month => new UniversalChart.Entry(
                culture.DateTimeFormat.GetAbbreviatedMonthName(month.Month).TrimEnd('.'), month.Observed.TotalHours, FormatPlayTime(month.Observed),
                T($"{culture.DateTimeFormat.GetMonthName(month.Month)} {month.Year} · {month.Launches} partidas",
                    $"{culture.DateTimeFormat.GetMonthName(month.Month)} {month.Year} · {month.Launches} sessions"))).ToArray(), unit)
            {
                Name = "StatisticsMonthChart", ScaleText = hours => FormatPlayTime(TimeSpan.FromHours(hours))
            });

            var ranking = _database.Sessions.MostPlayed(active.Id);
            Section(charts, T("Más jugados", "Most played"));
            charts.AddChild(new UniversalChart(UniversalChart.ChartForm.Bars, ranking.Take(8).Select(game => new UniversalChart.Entry(game.Title,
                game.Observed.TotalHours, FormatPlayTime(game.Observed), T($"{game.Platform} · {game.Launches} partidas", $"{game.Platform} · {game.Launches} sessions"))).ToArray(), unit)
            { Name = "StatisticsGamesChart" });

            Header(T("Por plataforma", "By platform"));
            foreach (var platform in platforms)
                Entry(T($"{platform.Platform} · {FormatPlayTime(platform.Observed)} · {platform.Games} juegos · {platform.Launches} partidas",
                    $"{platform.Platform} · {FormatPlayTime(platform.Observed)} · {platform.Games} games · {platform.Launches} sessions")
                    + Unmeasured(platform.UnmeasuredLaunches));
            Header(T("Por mes", "By month"));
            foreach (var month in months.Reverse().Where(month => month.Launches > 0))
                Entry($"{culture.DateTimeFormat.GetMonthName(month.Month)} {month.Year} · {FormatPlayTime(month.Observed)} · "
                    + T($"{month.Launches} partidas", $"{month.Launches} sessions") + Unmeasured(month.UnmeasuredLaunches));
            Header(T("Más jugados", "Most played"));
            foreach (var game in ranking)
                Entry(T($"{game.Title} · {game.Platform} · {FormatPlayTime(game.Observed)} · {game.Launches} partidas · {FormatDate(game.LastLaunched)}",
                    $"{game.Title} · {game.Platform} · {FormatPlayTime(game.Observed)} · {game.Launches} sessions · {FormatDate(game.LastLaunched)}"));
            Header(T("Partidas recientes", "Recent sessions"));
            foreach (var record in _database.Sessions.History(active.Id, limit: StatisticsHistoryLimit))
                Entry(SessionLine(record, includeTitle: true));
        }

        void FillMusic()
        {
            var stats = _database.Music.Statistics(active.Id, section);
            string name = section == MusicSection.Albums ? T("álbumes", "albums") : T("soundtracks", "soundtracks");
            summary.Text = stats.Plays == 0 && stats.Seconds == 0 ? T($"Sin escuchas registradas en {name}.", $"No listening recorded in {name}.")
                : T($"Escuchas: {stats.Plays} · Tiempo escuchado: {FormatPlayTime(TimeSpan.FromSeconds(stats.Seconds))}",
                    $"Plays: {stats.Plays} · Time listened: {FormatPlayTime(TimeSpan.FromSeconds(stats.Seconds))}");
            if (stats.Plays == 0 && stats.Seconds == 0)
                return;
            UniversalChart.Entry Plays(MusicPlayCount item) => new(item.Name, item.Plays,
                item.Plays == 1 ? T("1 escucha", "1 play") : T($"{item.Plays} escuchas", $"{item.Plays} plays"),
                (item.Detail.Length > 0 ? item.Detail + " · " : "") + FormatPlayTime(TimeSpan.FromSeconds(item.Seconds)));
            Section(charts, T("Escuchas por artista", "Plays by artist"));
            charts.AddChild(new UniversalChart(UniversalChart.ChartForm.Bars, stats.Artists.Take(8).Select(Plays).ToArray(), unit) { Name = "StatisticsArtistChart" });
            Section(charts, section == MusicSection.Albums ? T("Álbumes más escuchados", "Most played albums") : T("Soundtracks más escuchados", "Most played soundtracks"));
            charts.AddChild(new UniversalChart(UniversalChart.ChartForm.Bars, stats.Albums.Take(8).Select(Plays).ToArray(), unit) { Name = "StatisticsAlbumChart" });
            Section(charts, T("Canciones más escuchadas", "Most played songs"));
            charts.AddChild(new UniversalChart(UniversalChart.ChartForm.Bars, stats.Tracks.Take(8).Select(Plays).ToArray(), unit) { Name = "StatisticsTrackChart" });
            charts.AddChild(new Label
            {
                ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("La música guarda el total de escuchas de cada canción, no su fecha: por eso no hay gráfica por mes.",
                    "Music keeps each song's total plays, not their dates: that is why there is no monthly chart.")
            });
            foreach (var (title, items) in new[] { (T("Artistas", "Artists"), stats.Artists), (T("Álbumes", "Albums"), stats.Albums), (T("Canciones", "Songs"), stats.Tracks) })
            {
                Header(title);
                foreach (var item in items)
                    Entry($"{item.Name}{(item.Detail.Length > 0 ? " · " + item.Detail : "")} · {Plays(item).ValueText} · {FormatPlayTime(TimeSpan.FromSeconds(item.Seconds))}");
            }
        }

        void Header(string text)
        {
            int index = list.AddItem(text, selectable: false);
            list.SetItemCustomFgColor(index, new Color(0.62f, 0.78f, 1f));
        }

        void Entry(string text)
        {
            int index = list.AddItem(text);
            list.SetItemTooltip(index, text);
        }
    }

    private void ShowSessionHistory(LauncherProfile profile, GameEntry game, Button opener)
    {
        var (dialog, body, close, cancel) = CreatePreferencesDialog("SessionHistory", T("Historial de partidas", "Session history"), opener);
        close.Text = T("Cerrar", "Close");
        cancel.Visible = false;
        close.Pressed += dialog.Hide;
        body.AddChild(new Label { Text = game.Title, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var records = _database.Sessions.History(profile.Id, game.Id);
        var list = new ItemList
        {
            AccessibilityName = T("Sesiones de juego", "Play sessions"),
            Name = "SessionHistoryList", CustomMinimumSize = new Vector2(0, 180), SizeFlagsVertical = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        foreach (var record in records)
            list.AddItem(SessionLine(record, includeTitle: false));
        if (records.Count == 0)
            body.AddChild(new Label { Text = T("Sin partidas registradas.", "No sessions recorded.") });
        else
            body.AddChild(list);
        if (records.Count > 0)
        {
            list.Select(0);
            list.FocusNeighborBottom = list.FocusNext = list.GetPathTo(close);
            close.FocusNeighborTop = close.FocusPrevious = close.GetPathTo(list);
        }
        OpenPreferencesDialog(dialog, new Vector2I(560, 380), records.Count > 0 ? list : close);
    }

    private string SessionLine(SessionRecord record, bool includeTitle)
    {
        string duration = record.Duration is { } length ? FormatPlayTime(length) : T("sin duración medida", "no measured duration");
        string when = record.LaunchedAt.ToLocalTime().ToString("g", PlayCulture());
        return includeTitle ? $"{when} · {record.Title} · {duration}" : $"{when} · {duration}";
    }

    private string Unmeasured(int count) => count == 0 ? ""
        : T($" ({count} sin duración medida)", $" ({count} without a measured duration)");

    private string FormatDate(DateTimeOffset value) => value.ToLocalTime().ToString("d", PlayCulture());

    private System.Globalization.CultureInfo PlayCulture() =>
        System.Globalization.CultureInfo.GetCultureInfo(_language == LauncherLanguage.Spanish ? "es-ES" : "en-US");
}
