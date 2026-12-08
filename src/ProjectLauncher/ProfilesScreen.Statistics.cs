using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int StatisticsHistoryLimit = 30;

    private void ShowStatistics(LauncherProfile active)
    {
        ClearScreen();
        _back = () => ReturnToLauncher(active);
        AddHeading(T("Estadísticas de juego", "Game statistics"));
        _content.AddChild(new Label { Text = T($"Perfil · {active.Name}", $"Profile · {active.Name}") });
        var list = new ItemList
        {
            AccessibilityName = T("Juegos por tiempo jugado", "Games by play time"),
            Name = "StatisticsList", CustomMinimumSize = new Vector2(0, 360), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutoHeight = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        try
        {
            var platforms = _database.Sessions.ByPlatform(active.Id);
            int launches = platforms.Sum(platform => platform.Launches);
            int unmeasured = platforms.Sum(platform => platform.UnmeasuredLaunches);
            var observed = TimeSpan.FromTicks(platforms.Sum(platform => platform.Observed.Ticks));
            var summary = new Label
            {
                Name = "StatisticsSummary", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = launches == 0 ? T("Sin partidas registradas.", "No sessions recorded.")
                    : T($"Tiempo observado: {FormatPlayTime(observed)} · Partidas: {launches}", $"Observed time: {FormatPlayTime(observed)} · Sessions: {launches}")
                        + Unmeasured(unmeasured)
            };
            _content.AddChild(summary);
            if (launches > 0)
            {
                Section(T("Por plataforma", "By platform"));
                foreach (var platform in platforms)
                    Entry(T($"{platform.Platform} · {FormatPlayTime(platform.Observed)} · {platform.Games} juegos · {platform.Launches} partidas",
                        $"{platform.Platform} · {FormatPlayTime(platform.Observed)} · {platform.Games} games · {platform.Launches} sessions")
                        + Unmeasured(platform.UnmeasuredLaunches));
                Section(T("Más jugados", "Most played"));
                foreach (var game in _database.Sessions.MostPlayed(active.Id))
                    Entry(T($"{game.Title} · {game.Platform} · {FormatPlayTime(game.Observed)} · {game.Launches} partidas · {FormatDate(game.LastLaunched)}",
                        $"{game.Title} · {game.Platform} · {FormatPlayTime(game.Observed)} · {game.Launches} sessions · {FormatDate(game.LastLaunched)}"));
                Section(T("Partidas recientes", "Recent sessions"));
                foreach (var record in _database.Sessions.History(active.Id, limit: StatisticsHistoryLimit))
                    Entry(SessionLine(record, includeTitle: true));
                _content.AddChild(list);
            }
        }
        catch (Exception error)
        {
            GD.PushWarning($"Game statistics unavailable ({error.GetType().Name}).");
            _content.AddChild(new Label { Text = T("No se pudieron leer las estadísticas.", "Could not read the statistics.") });
        }
        bool shown = list.IsInsideTree();
        if (!shown)
            list.Free();
        var back = AddButton(T("Volver", "Back"), () => ReturnToLauncher(active));
        if (shown && list.ItemCount > 0)
        {
            list.FocusNeighborBottom = list.FocusNext = list.GetPathTo(back);
            back.FocusNeighborTop = back.FocusPrevious = back.GetPathTo(list);
            list.GrabFocus();
            int first = Enumerable.Range(0, list.ItemCount).First(index => list.IsItemSelectable(index));
            list.Select(first);
        }
        else
            back.GrabFocus();

        void Section(string text)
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
