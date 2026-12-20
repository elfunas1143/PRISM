using System.Globalization;
using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private string PlayTimePeriodName(PlayTimePeriod period) => period switch
    {
        PlayTimePeriod.Today => T("Hoy", "Today"),
        PlayTimePeriod.Week => T("Esta semana", "This week"),
        PlayTimePeriod.Month => T("Este mes", "This month"),
        PlayTimePeriod.Year => T("Este año", "This year"),
        _ => T("Tiempo total", "All time")
    };

    private string PlayTimeStyleName(PlayTimeStyle style) => style switch
    {
        PlayTimeStyle.Mechanical => T("Contador mecánico", "Mechanical counter"),
        PlayTimeStyle.Led => "LED",
        PlayTimeStyle.Flip => "Flip",
        PlayTimeStyle.ArcadeTicket => T("Ticket de arcade", "Arcade ticket"),
        PlayTimeStyle.Newspaper => T("Periódico", "Newspaper"),
        PlayTimeStyle.GameBoy => "Game Boy",
        PlayTimeStyle.Crt => "CRT",
        PlayTimeStyle.Synthwave => "Synthwave",
        PlayTimeStyle.Steampunk => "Steampunk",
        PlayTimeStyle.PhantomThief => T("Ladrón fantasma", "Phantom thief"),
        PlayTimeStyle.DarkHour => T("Hora oscura", "Dark Hour"),
        PlayTimeStyle.Fog => T("Niebla", "Fog"),
        PlayTimeStyle.Goal => T("Objetivo", "Goal"),
        PlayTimeStyle.Chart => T("Gráfico", "Chart"),
        PlayTimeStyle.Calendar => T("Calendario", "Calendar"),
        PlayTimeStyle.Hourglass => T("Reloj de arena", "Hourglass"),
        PlayTimeStyle.Medals => T("Medallas", "Medals"),
        PlayTimeStyle.Comparison => T("Comparativa", "Comparison"),
        _ => T("Joya preciosa", "Precious Jewel")
    };

    private static readonly ResourceKind[] PlayTimeSmallArt =
        [ResourceKind.Icon, ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Logo];
    private static readonly ResourceKind[] PlayTimeCoverArt =
        [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Icon, ResourceKind.Logo];
    private static readonly ResourceKind[] PlayTimeWideArt =
        [ResourceKind.Background, ResourceKind.Screenshot, ResourceKind.Card, ResourceKind.FrontCover, ResourceKind.Icon, ResourceKind.Logo];

    private GridPlayTimeFace PlayTimeFace(GridPlayTime options, (int Width, int Height) size, string? game) =>
        new(options, size, WidgetName(GridWidgetKind.PlayTime), PlayTimePeriodName(options.Period), game,
            T("HORAS JUGADAS", "HOURS PLAYED")) { Spanish = _language == LauncherLanguage.Spanish };

    private void BindPlayTime(GridTile tile, GridWidget widget, LauncherProfile profile)
    {
        var options = widget.PlayTime ?? new GridPlayTime();
        var game = options.Specific && options.GameId is { } id
            ? _database.Library.ListAll(profile.Id).FirstOrDefault(entry => entry.Id == id) : null;
        var face = PlayTimeFace(options, (widget.Width, widget.Height), game?.Title);
        tile.Title = game?.Title ?? WidgetName(widget.Kind);
        face.Statistics = PlayTimeStatistics(profile.Id, options);
        tile.SetPlayTime(face, () => _database.Sessions.ObservedPlayTime(profile.Id, options, DateTimeOffset.Now, TimeZoneInfo.Local));
        if (game is null)
            return;
        if (options.ShowImage)
        {
            var kinds = widget.Width == 1 ? PlayTimeSmallArt : options.Style is PlayTimeStyle.Crt or PlayTimeStyle.DarkHour or PlayTimeStyle.Fog
                ? PlayTimeWideArt : PlayTimeCoverArt;
            RequestGameArt(profile, game.Id, kinds, widget.Width == 1 ? 256 : 512, (texture, _) =>
            {
                if (!IsInstanceValid(tile) || !tile.HasPlayTime(face))
                    return;
                face.SetPicture(texture);
                tile.Refresh();
            });
        }
        if (options.ShowName && options.UseLogo)
            RequestGameArt(profile, game.Id, [ResourceKind.Logo], 512, (texture, _) =>
            {
                if (!IsInstanceValid(tile) || !tile.HasPlayTime(face))
                    return;
                face.Logo = texture;
                tile.Refresh();
            });
    }

    /// <summary>
    /// The history the play time styles beyond a figure read (2026-12-20): the previous period, each day of this week,
    /// the last 25 weeks, today and the whole library. Read again at most once a minute.
    /// </summary>
    private Func<PlayTimeStats> PlayTimeStatistics(long profileId, GridPlayTime options)
    {
        PlayTimeStats? cached = null;
        DateTime readAt = DateTime.MinValue;
        return () =>
        {
            if (cached is not null && (DateTime.Now - readAt).TotalSeconds < 60)
                return cached;
            readAt = DateTime.Now;
            var zone = TimeZoneInfo.Local;
            var sessions = _database.Sessions.History(profileId, options.Specific ? options.GameId : null, limit: 20000, libraryOnly: true);
            var today = DateTime.Today;
            var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var days = new float[7];
            var activity = new float[175];
            var spent = TimeSpan.Zero;
            var all = TimeSpan.Zero;
            var byGame = new Dictionary<string, TimeSpan>();
            var start = options.Start(DateTimeOffset.Now, zone)?.LocalDateTime;
            var (from, to) = (options.Period switch
            {
                PlayTimePeriod.Today => (today.AddDays(-1), today),
                PlayTimePeriod.Month => (new DateTime(today.Year, today.Month, 1).AddMonths(-1), new DateTime(today.Year, today.Month, 1)),
                PlayTimePeriod.Year => (new DateTime(today.Year - 1, 1, 1), new DateTime(today.Year, 1, 1)),
                _ => (monday.AddDays(-7), monday)
            });
            var previous = TimeSpan.Zero;
            foreach (var session in sessions)
            {
                var length = session.Duration ?? TimeSpan.Zero;
                var at = session.LaunchedAt.LocalDateTime;
                all += length;
                if (at >= monday)
                    days[Math.Clamp((at.Date - monday).Days, 0, 6)] += (float)length.TotalHours;
                int back = (today - at.Date).Days;
                if (back is >= 0 and < 175)
                    activity[174 - back] += (float)length.TotalMinutes;
                if (at.Date == today)
                    spent += length;
                if (at >= from && at < to)
                    previous += length;
                if (start is null || at >= start)
                    byGame[session.Title] = byGame.GetValueOrDefault(session.Title) + length;
            }
            var top = byGame.OrderByDescending(pair => pair.Value).FirstOrDefault();
            cached = new PlayTimeStats(previous, days, activity, spent, all, top.Key, top.Value);
            return cached;
        };
    }

    /// <summary>A game of the library, searched by name; the Shelf's decoration editor uses it in its own look.</summary>
    private void ChoosePlayTimeGame(LauncherProfile profile, long? current, Control opener, Action<long> confirmed, EditSkin skin = EditSkin.Grid)
    {
        var picker = CreateEditWindow(skin, "GridPlayTimeGamePicker", T("Elegir videojuego", "Choose game"), opener);
        var games = _database.Library.ListAll(profile.Id);
        long? selected = current;
        picker.Apply.Text = T("Seleccionar", "Select");
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 10);
        picker.Body.AddChild(header);
        var search = new LineEdit
        {
            Name = "GridPlayTimeSearch", PlaceholderText = T("Buscar por nombre", "Search by name"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, ClearButtonEnabled = true
        };
        header.AddChild(search);
        var results = new VBoxContainer();
        results.AddThemeConstantOverride("separation", 6);
        picker.Body.AddChild(results);
        search.TextChanged += _ => Build();
        picker.Apply.Pressed += () =>
        {
            if (selected is not long gameId || !games.Any(game => game.Id == gameId))
                return;
            picker.Dialog.Hide();
            confirmed(gameId);
        };
        var first = Build();
        OpenPreferencesDialog(picker.Dialog, new Vector2I(680, 650), (Control?)first ?? search);

        GridChoiceRow? Build()
        {
            foreach (var control in results.GetChildren())
            {
                results.RemoveChild(control);
                control.QueueFree();
            }
            var rows = new List<IEnumerable<Control?>> { new Control[] { search } };
            GridChoiceRow? chosen = null;
            string query = search.Text.Trim();
            foreach (var game in games.Where(entry => PlayCulture().CompareInfo.IndexOf(entry.Title, query,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))
            {
                var row = new GridChoiceRow($"GridPlayTimeGame{game.Id}", game.Title, game.Platform,
                    game.Id == selected, GridFont(800), GridFont()) { Thumbnail = UniversalIcons.Get("gamepad", 48) };
                row.Pressed += () =>
                {
                    selected = game.Id;
                    chosen?.SetChosen(false);
                    row.SetChosen(true);
                    chosen = row;
                    picker.Apply.Disabled = false;
                    SetFocusRows(picker.Cancel, [.. rows, [picker.Cancel, picker.Apply]]);
                };
                results.AddChild(row);
                rows.Add([row]);
                if (game.Id == selected)
                    chosen = row;
                RequestGameArt(profile, game.Id, PlayTimeSmallArt, 64, (texture, _) =>
                {
                    if (!IsInstanceValid(row) || !row.IsInsideTree() || texture is null)
                        return;
                    row.Thumbnail = texture;
                    row.QueueRedraw();
                });
            }
            if (rows.Count == 1)
                results.AddChild(GridOptionHeading(T("No se encontraron videojuegos", "No games found")));
            picker.Apply.Disabled = !games.Any(game => game.Id == selected);
            SetFocusRows(picker.Cancel, [.. rows, [picker.Cancel, picker.Apply.Disabled ? null : picker.Apply]]);
            return chosen;
        }
    }
}
