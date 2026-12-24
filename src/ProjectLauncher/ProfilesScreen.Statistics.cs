using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private const int StatisticsHistoryLimit = 30;

    /// <summary>
    /// «Tablero» of the canvas: the figures and the sections in the violet panel, and a card for each reading. Games and
    /// music are kept apart (and music in its two sections); every figure comes from what was recorded: game sessions with
    /// their dates, and music totals per song. Each row opens its game or its album.
    /// </summary>
    private void ShowStatistics(LauncherProfile active, bool music = false, MusicSection section = MusicSection.Albums)
    {
        active = FreshProfile(active);
        var (ui, board) = BeginPrism("StatisticsScreen", () => ReturnToLauncher(active), active: active);
        float wide = 380 * (1 + (ui.TextScale - 1) * 0.7f);
        var panel = new Control { Name = "StatisticsSide", MouseFilter = MouseFilterEnum.Ignore };
        ui.Pin(board, panel, 0, 0, null, 0);
        panel.OffsetRight = ui.Px(wide);
        var facets = new PrismFacets(ui, 380, 1050).Face(ui.PanelMid, 0, 0, 380, 0, 380, 1050, 0, 1050).Face(ui.PanelTop, 0, 0, 380, 0, 380, 130, 190, 240, 0, 130)
            .Face(ui.PanelDark, 0, 1050, 0, 560, 190, 450, 380, 560, 380, 1050);
        panel.AddChild(facets);
        facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (ui.Contrast)
            ui.Pin(panel, new ColorRect { Color = ui.Edge, CustomMinimumSize = new Vector2(Math.Max(1, ui.Px(2)), 0), MouseFilter = MouseFilterEnum.Ignore }, null, 0, 0, 0);
        var head = ui.Column();
        ui.Pin(panel, head, 34, 36, 20, null);
        head.AddChild(ui.Label(T("Estadísticas", "Statistics"), 36, 700, line: 46, cut: true, name: "StatisticsHeading"));
        head.AddChild(ui.Label(T($"Perfil de {active.Name}", $"{active.Name}'s profile"), 18, 400, ui.Soft, 26, cut: true));
        head.AddChild(ui.Gap(30));
        var tabs = ui.Column(8, "StatisticsTabs");
        ui.Pin(panel, tabs, 20, 36 + (72 * ui.TextScale) + 30, 20, null);
        Button Tab(string name, string icon, string text, bool current, Action open)
        {
            var tab = ui.SideTab(name, text, icon, current);
            (tab.ToggleMode, tab.ButtonPressed) = (true, current);
            tab.Pressed += () =>
            {
                tab.SetPressedNoSignal(current);
                if (!current)
                    open();
            };
            tabs.AddChild(tab);
            return tab;
        }
        var chosenTab = new[]
        {
            Tab("StatisticsGames", "controller", T("Juegos", "Games"), !music, () => ShowStatistics(active)),
            Tab("StatisticsMusicAlbums", "disc", T("Álbumes", "Albums"), music && section == MusicSection.Albums, () => ShowStatistics(active, true, MusicSection.Albums)),
            Tab("StatisticsMusicSoundtracks", "music", T("Bandas sonoras", "Soundtracks"), music && section == MusicSection.Soundtracks, () => ShowStatistics(active, true, MusicSection.Soundtracks))
        }.Single(tab => tab.ButtonPressed);
        var figures = ui.Column(20, "StatisticsFigures");
        ui.Pin(panel, figures, 34, 526, 20, null);
        void Figure(string caption, string value)
        {
            var pair = ui.Column();
            pair.AddChild(ui.Label(caption, 17, 400, ui.Soft, 24, cut: true));
            pair.AddChild(ui.Label(value, 32, 700, line: 42, cut: true, name: "StatisticsFigure"));
            figures.AddChild(pair);
        }
        var back = ui.Back_("StatisticsBack", T("Volver", "Back"));
        back.Pressed += () => ReturnToLauncher(active);
        ui.Pin(panel, back, 20, null, null, 30);

        var main = ui.Column(20, "StatisticsMain");
        ui.Pin(board, main, wide + 40, 36, 56, 78);
        var culture = PlayCulture();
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
            Empty(main);
            Nothing(T("No se pudieron leer las estadísticas", "Could not read the statistics"), "");
        }
        chosenTab.GrabFocus();
        RefreshInputHints();

        void FillGames()
        {
            var platforms = _database.Sessions.ByPlatform(active.Id);
            int launches = platforms.Sum(platform => platform.Launches);
            if (launches == 0)
            {
                Nothing(T("Aún no hay partidas", "No sessions yet"), T("Juega algo y aquí verás tu tiempo y tus juegos favoritos.", "Play something and your time and favourite games will show here."));
                return;
            }
            var ranking = _database.Sessions.MostPlayed(active.Id, 5000);
            Figure(T("Tiempo jugado", "Time played"), PlayLength(TimeSpan.FromTicks(platforms.Sum(platform => platform.Observed.Ticks))));
            Figure(T("Partidas", "Sessions"), launches.ToString(culture));
            Figure(T("Juegos distintos", "Different games"), ranking.Count.ToString(culture));
            // What was opened but could not be measured (a game in the cloud, for example) is told apart.
            if (platforms.Sum(platform => platform.UnmeasuredLaunches) is int unmeasured and > 0)
                figures.AddChild(ui.Label(T($"{unmeasured} sin duración medida", $"{unmeasured} without a measured duration"), 17, 400, ui.Soft, 24, wrap: true, name: "StatisticsUnmeasured"));

            var top = Line(0);
            top.CustomMinimumSize = new Vector2(0, ui.Ph(380));
            var months = _database.Sessions.ByMonth(active.Id, TimeZoneInfo.Local, DateTimeOffset.Now);
            var (monthBody, monthNote, _) = Card(top, T("Por mes", "By month"), 1.55f);
            monthBody.AddChild(MonthColumns(ui, months, culture, monthNote));
            var (platformBody, _, _) = Card(top, T("Por plataforma", "By platform"), 1);
            var platformList = Rows(platformBody, "StatisticsPlatforms", 6);
            double longest = Math.Max(1, platforms.Max(platform => platform.Observed.TotalSeconds));
            foreach (var platform in platforms)
                Bar(platformList, "StatisticsPlatform", platform.Platform, PlayLength(platform.Observed), T($"{Many(platform.Games, "juego", "juegos")} · {Many(platform.Launches, "partida", "partidas")}",
                    $"{Many(platform.Games, "game", "games")} · {Many(platform.Launches, "session", "sessions")}") + Unmeasured(platform.UnmeasuredLaunches), platform.Observed.TotalSeconds / longest);

            var bottom = Line(1);
            var (rankBody, _, rankHead) = Card(bottom, T("Más jugados", "Most played"), 1.55f);
            var all = ui.Button("StatisticsAll", T("Ver todos", "See all"), "queue", height: 46, size: 17, padLeft: 16, padRight: 16);
            all.Pressed += () => ShowAllPlayed(active, ranking, all);
            rankHead.AddChild(all);
            var rankList = Rows(rankBody, "StatisticsRanking", 8);
            double most = Math.Max(1, ranking[0].Observed.TotalSeconds);
            foreach (var game in ranking.Take(10))
                Ranked(rankList, "StatisticsGame", GamePicture(ui, game.GameId, 52, 52, 8, 128), game.Title, PlayLength(game.Observed),
                    Many(game.Launches, T("partida", "session"), T("partidas", "sessions")), game.Observed.TotalSeconds / most, () => OpenPlayed(active, game.GameId));
            var (recentBody, _, _) = Card(bottom, T("Últimas partidas", "Latest sessions"), 1);
            var recentList = Rows(recentBody, "StatisticsRecent", 4);
            foreach (var record in _database.Sessions.History(active.Id, limit: StatisticsHistoryLimit))
            {
                var (row, line) = Row(recentList, "StatisticsSession", SessionLine(record, includeTitle: true), 4);
                row.Pressed += () => OpenPlayed(active, record.GameId);
                line.AddChild(GamePicture(ui, record.GameId, 46, 46, 8, 128));
                var texts = ui.Column();
                SetWide(texts);
                line.AddChild(texts);
                texts.AddChild(ui.Label(record.Title, 18, 700, line: 24, cut: true));
                texts.AddChild(ui.Label(RecentDay(record.LaunchedAt), 16, 400, ui.Dim, 21, cut: true));
                line.AddChild(ui.Label(record.Duration is { } length ? PlayLength(length) : T("sin medir", "not measured"), 18, 700));
            }
        }

        void FillMusic()
        {
            var stats = _database.Music.Statistics(active.Id, section);
            bool albums = section == MusicSection.Albums;
            if (stats.Plays == 0 && stats.Seconds == 0)
            {
                Nothing(albums ? T("Aún no has escuchado álbumes", "No albums played yet") : T("Aún no has escuchado bandas sonoras", "No soundtracks played yet"),
                    T("Pon música y aquí verás lo que más escuchas.", "Play some music and what you listen to most will show here."));
                return;
            }
            string Plays(MusicPlayCount item) => Many(item.Plays, T("escucha", "play"), T("escuchas", "plays"));
            string Time(long seconds) => PlayLength(TimeSpan.FromSeconds(seconds));
            Figure(T("Tiempo escuchado", "Time listened"), Time(stats.Seconds));
            Figure(T("Escuchas", "Plays"), stats.Plays.ToString(culture));
            Figure(T("Canciones distintas", "Different songs"), stats.Songs.ToString(culture));
            var covers = _database.Music.Albums().ToDictionary(album => album.Id);
            void Listened(VBoxContainer list, string name, IReadOnlyList<MusicPlayCount> items, float side)
            {
                double most = Math.Max(1, items.Count == 0 ? 1 : items.Max(item => item.Plays));
                foreach (var item in items)
                {
                    var art = covers.GetValueOrDefault(item.AlbumId) is { } album && (album.Cover ?? album.Cd) is { } media ? LoadGridMedia(media, reduceMotion: true)?.Frames[0] : null;
                    Ranked(list, name, new PrismPicture(ui, art, side, side, 8, ui.PanelLight) { SizeFlagsVertical = SizeFlags.ShrinkCenter }, item.Name, Plays(item), Time(item.Seconds), item.Plays / most,
                        () => ShowMusic(active, () => ShowStatistics(active, true, section), albums ? MusicTab.Albums : MusicTab.Soundtracks, item.AlbumId));
                }
            }
            var top = Line(1);
            var (albumBody, _, _) = Card(top, albums ? T("Álbumes más escuchados", "Most played albums") : T("Bandas sonoras más escuchadas", "Most played soundtracks"), 1.3f);
            Listened(Rows(albumBody, "StatisticsAlbums", 8), "StatisticsAlbum", stats.Albums, 64);
            var (artistBody, _, _) = Card(top, T("Por artista", "By artist"), 1);
            var artistList = Rows(artistBody, "StatisticsArtists", 6);
            double loudest = Math.Max(1, stats.Artists.Count == 0 ? 1 : stats.Artists.Max(artist => artist.Plays));
            foreach (var artist in stats.Artists)
                Bar(artistList, "StatisticsArtist", artist.Name.Length == 0 ? T("Sin artista", "No artist") : artist.Name is "Various Artists" ? T("Varios artistas", "Various artists") : artist.Name,
                    Plays(artist), Time(artist.Seconds), artist.Plays / loudest);
            var (songBody, _, _) = Card(Line(1), T("Canciones más escuchadas", "Most played songs"), 1);
            Listened(Rows(songBody, "StatisticsSongs", 8), "StatisticsSong", stats.Tracks, 52);
            var note = ui.Row(12);
            note.AddChild(ui.Icon("info", 22, ui.Dim));
            note.AddChild(ui.Label(T("La música guarda el total de escuchas, no su fecha.", "Music keeps the total plays, not their dates."), 17, 400, ui.Dim, 24, cut: true));
            main.AddChild(note);
        }

        void Nothing(string title, string about)
        {
            var page = ui.Column(0, "StatisticsEmpty");
            page.SizeFlagsVertical = SizeFlags.ExpandFill;
            page.Alignment = BoxContainer.AlignmentMode.Center;
            main.AddChild(page);
            var mark = ui.Badged("stats", 150);
            mark.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            page.AddChild(mark);
            page.AddChild(ui.Gap(26));
            page.AddChild(ui.Label(title, 34, 700, line: 44, wrap: true, align: HorizontalAlignment.Center, name: "StatisticsEmptyTitle"));
            page.AddChild(ui.Gap(14));
            page.AddChild(ui.Label(about, 20, 400, ui.Dim, 29, wrap: true, align: HorizontalAlignment.Center));
        }

        HBoxContainer Line(float share)
        {
            var line = ui.Row(20);
            if (share > 0)
                line.SizeFlagsVertical = SizeFlags.ExpandFill;
            main.AddChild(line);
            return line;
        }

        (VBoxContainer Body, Label Note, HBoxContainer Head) Card(HBoxContainer line, string title, float share)
        {
            var card = ui.Panel(ui.Card, 20, 2, ui.EdgeLow, 24, 18);
            card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            card.SizeFlagsStretchRatio = share;
            line.AddChild(card);
            var body = ui.Column(12);
            card.AddChild(body);
            var row = ui.Row(14);
            row.CustomMinimumSize = new Vector2(0, ui.Ph(34));
            body.AddChild(row);
            row.AddChild(ui.Label(title, 22, 700, line: 30, cut: true));
            var note = ui.Label("", 17, 400, ui.Dim, 24);
            row.AddChild(note);
            return (body, note, row);
        }

        VBoxContainer Rows(VBoxContainer body, string name, float gap)
        {
            var scroll = ui.Scroll(name + "Scroll");
            body.AddChild(ScrollRoom(ui, scroll));
            var list = ui.Column(gap, name);
            var inset = ui.Inset(list, 6, 4, 10, 4);
            SetWide(inset);
            scroll.AddChild(inset);
            return list;
        }

        (PrismCard Row, HBoxContainer Line) Row(VBoxContainer list, string name, string spoken, float padY)
        {
            var row = new PrismCard(name + list.GetChildCount()) { AccessibilityName = spoken, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.Pad(ui, 4, padY, 8, padY);
            ui.Paint(row, Colors.Transparent, null, ui.Text, 14, 0, 0, 0);
            var line = ui.Row(14);
            row.Content.AddChild(line);
            list.AddChild(row);
            return (row, line);
        }

        void Bar(VBoxContainer list, string name, string title, string value, string about, double share)
        {
            var (row, line) = Row(list, name, $"{title}: {value}, {about}", 4);
            row.MouseDefaultCursorShape = CursorShape.Arrow;
            var texts = ui.Column(7);
            SetWide(texts);
            line.AddChild(texts);
            var names = ui.Row(12);
            texts.AddChild(names);
            names.AddChild(ui.Label(title, 19, 700, line: 26, cut: true));
            names.AddChild(ui.Label(value, 18, 700));
            texts.AddChild(ShareBar(ui, share));
            texts.AddChild(ui.Label(about, 16, 400, ui.Dim, 22, cut: true));
        }

        void Ranked(VBoxContainer list, string name, Control picture, string title, string value, string about, double share, Action open)
        {
            int place = list.GetChildCount() + 1;
            var (row, line) = Row(list, name, $"{place}. {title}: {value}, {about}", 7);
            row.Pressed += open;
            // The one the selection was last on keeps its fill, as the first one does at the start.
            void Mark(PrismCard each, bool on) => ui.Paint(each, on ? ui.Picked : Colors.Transparent, null, ui.Text, 14, 0, 0, 0);
            Mark(row, place == 1);
            row.FocusEntered += () =>
            {
                foreach (var each in list.GetChildren().OfType<PrismCard>())
                    Mark(each, each == row);
            };
            line.AddChild(PlaceNumber(ui, place));
            line.AddChild(picture);
            var texts = ui.Column(6);
            SetWide(texts);
            texts.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            line.AddChild(texts);
            var names = ui.Row(12);
            texts.AddChild(names);
            names.AddChild(ui.Label(title, 18, 700, line: 24, cut: true));
            names.AddChild(ui.Label(value, 18, 700, line: 24));
            var measure = ui.Row(14);
            texts.AddChild(measure);
            var bar = ShareBar(ui, share);
            SetWide(bar);
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            measure.AddChild(bar);
            var more = ui.Label(about, 16, 400, ui.Dim, 20, align: HorizontalAlignment.Right);
            more.CustomMinimumSize = new Vector2(ui.Px(104) * ui.TextScale, 0);
            measure.AddChild(more);
        }
    }

    private static Label PlaceNumber(PrismUi ui, int place)
    {
        var number = ui.Label(place.ToString(System.Globalization.CultureInfo.InvariantCulture), 18, 700, ui.Main, align: HorizontalAlignment.Center);
        number.CustomMinimumSize = new Vector2(ui.Px(28) * ui.TextScale, 0);
        return number;
    }

    private static string Many(int count, string one, string several) => $"{count} {(count == 1 ? one : several)}";

    /// <summary>A part of the largest one: a track with its fill.</summary>
    private static Control ShareBar(PrismUi ui, double share)
    {
        var track = ui.Panel(ui.Picked, 4);
        track.CustomMinimumSize = ui.V(0, 14);
        track.MouseFilter = MouseFilterEnum.Ignore;
        var room = new Control { MouseFilter = MouseFilterEnum.Ignore };
        track.AddChild(room);
        var fill = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        fill.AddThemeStyleboxOverride("panel", ui.Box(ui.Bar, 4));
        room.AddChild(fill);
        fill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        fill.AnchorRight = (float)Math.Clamp(share, 0.015, 1);
        fill.OffsetRight = 0;
        return track;
    }

    /// <summary>
    /// The time of each month as a column. The month chosen (the present one at first) says its figures over the chart, and
    /// it and the best month carry their time on top.
    /// </summary>
    private Control MonthColumns(PrismUi ui, IReadOnlyList<MonthlyPlay> months, System.Globalization.CultureInfo culture, Label note)
    {
        var row = ui.Row(0, "StatisticsMonths");
        row.SizeFlagsVertical = SizeFlags.ExpandFill;
        double most = Math.Max(1, months.Max(month => month.Observed.TotalSeconds));
        int best = months.Select((month, index) => (month.Observed, index)).Max().index;
        var marks = new List<Action<bool>>();
        for (int index = 0; index < months.Count; index++)
        {
            var month = months[index];
            int at = index;
            string full = culture.DateTimeFormat.GetMonthName(month.Month);
            string says = T($"{char.ToUpper(full[0], culture)}{full[1..]} de {month.Year}", $"{full} {month.Year}") + " · " + (month.Launches == 0 ? T("sin partidas", "no sessions")
                : $"{PlayLength(month.Observed)} · {Many(month.Launches, T("partida", "session"), T("partidas", "sessions"))}{Unmeasured(month.UnmeasuredLaunches)}");
            var column = new Button { Name = "StatisticsMonth" + index, AccessibilityName = says, TooltipText = says, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseDefaultCursorShape = CursorShape.PointingHand };
            ui.Paint(column, Colors.Transparent, null, ui.Text, 10, 0, 0, 0);
            row.AddChild(column);
            var line = new ColorRect { Color = ui.Edge, MouseFilter = MouseFilterEnum.Ignore };
            var bar = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = month.Observed > TimeSpan.Zero };
            var value = ui.Label(PlayLength(month.Observed) is var length && length.Contains(" h ") ? length.Replace(" min", "") : PlayLength(month.Observed), 16, 700, line: 20, align: HorizontalAlignment.Center);
            var name = ui.Label(culture.DateTimeFormat.GetAbbreviatedMonthName(month.Month).TrimEnd('.'), 16, 400, ui.Soft, 22, align: HorizontalAlignment.Center);
            foreach (var part in new Control[] { line, bar, value, name })
                column.AddChild(part);
            void Place()
            {
                float foot = ui.Px(34) * ui.TextScale, floor = column.Size.Y - foot, high = (float)(month.Observed.TotalSeconds / most) * floor * 0.82f, side = ui.Px(24);
                (line.Position, line.Size) = (new Vector2(0, floor), new Vector2(column.Size.X, Math.Max(1, ui.Px(2))));
                high = Math.Max(high, ui.Px(4));
                (bar.Position, bar.Size) = (new Vector2((column.Size.X - side) / 2, floor - high), new Vector2(side, high));
                var needs = value.GetCombinedMinimumSize();
                (value.Position, value.Size) = (new Vector2((column.Size.X - needs.X) / 2, floor - high - needs.Y - ui.Px(4)), needs);
                (name.Position, name.Size) = (new Vector2(0, floor + ui.Px(6)), new Vector2(column.Size.X, foot - ui.Px(6)));
            }
            column.Resized += Place;
            marks.Add(on =>
            {
                var fill = ui.Box(on ? ui.Main : ui.Contrast ? ui.Bar : new Color("#8E6BE6"), 4);
                fill.CornerRadiusBottomLeft = fill.CornerRadiusBottomRight = 0;
                bar.AddThemeStyleboxOverride("panel", fill);
                value.Visible = bar.Visible && (on || at == best);
                ui.Style(name, 16, on ? 700 : 400, 22);
                name.AddThemeColorOverride("font_color", on ? ui.Text : ui.Soft);
            });
            void Choose()
            {
                for (int each = 0; each < marks.Count; each++)
                    marks[each](each == at);
                note.Text = says;
            }
            column.FocusEntered += Choose;
            column.Pressed += Choose;
            if (index == months.Count - 1)
                Choose();
        }
        return row;
    }

    private void OpenPlayed(LauncherProfile active, long gameId)
    {
        if (_library.ListAll(active.Id).FirstOrDefault(game => game.Id == gameId) is { } game)
            ShowMetadata(active, game, () => ShowStatistics(active));
    }

    /// <summary>Every game played, in a table that can be ordered.</summary>
    private void ShowAllPlayed(LauncherProfile active, IReadOnlyList<GameRanking> games, Control opener)
    {
        var (window, ui, column) = CreatePrismBox("StatisticsAllGames", T("Todos los juegos", "Every game"), opener, 1300, 880, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Todos los juegos", "Every game"), window.Dialog);
        var (group, flow) = ChipGroup(ui, T("Ordenar por", "Order by"), "StatisticsOrder");
        column.AddChild(group);
        string[] orders = [T("Tiempo", "Time"), T("Partidas", "Sessions"), T("Nombre", "Name")];
        var chips = orders.Select((text, index) => ui.Chip("StatisticsOrder" + index, text, index == 0)).ToArray();
        void Cells(HBoxContainer line, string title, string platform, string time, string sessions, string last, bool caption)
        {
            void Cell(string text, float width, bool strong, float share = 0)
            {
                var cell = ui.Label(text, caption ? 16 : 18, caption || strong ? 700 : 400, caption ? ui.Main : strong ? ui.Text : ui.Soft, 25, cut: true);
                if (share > 0)
                    cell.SizeFlagsStretchRatio = share;
                else
                {
                    cell.SizeFlagsHorizontal = SizeFlags.Fill;
                    cell.CustomMinimumSize = new Vector2(ui.Px(width) * ui.TextScale, cell.CustomMinimumSize.Y);
                }
                line.AddChild(cell);
            }
            Cell(title, 0, true, 1.6f);
            Cell(platform, 0, false, 1);
            Cell(time, 130, true);
            Cell(sessions, 90, false);
            Cell(last, 130, false);
        }
        var names = ui.Row(18);
        column.AddChild(ui.Inset(names, 86, 0, 30, 0));
        Cells(names, T("Juego", "Game"), T("Plataforma", "Platform"), T("Tiempo", "Time"), T("Partidas", "Sessions"), T("Última", "Last"), true);
        var scroll = ui.Scroll("StatisticsTableScroll");
        column.AddChild(ScrollRoom(ui, scroll));
        var list = ui.Column(10, "StatisticsTable");
        var inset = ui.Inset(list, 6, 6, 14, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        void Fill(int order)
        {
            for (int index = 0; index < chips.Length; index++)
                ui.MarkChip(chips[index], index == order);
            Empty(list);
            var sorted = order switch
            {
                1 => games.OrderByDescending(game => game.Launches).ThenByDescending(game => game.Observed),
                2 => games.OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase),
                _ => games.OrderByDescending(game => game.Observed).ThenByDescending(game => game.Launches)
            };
            var rows = new List<PrismCard>();
            foreach (var game in sorted)
            {
                var row = new PrismCard("StatisticsRow" + rows.Count, ui.Ph(62)) { SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AccessibilityName = $"{game.Title}, {game.Platform}, {PlayLength(game.Observed)}, {Many(game.Launches, T("partida", "session"), T("partidas", "sessions"))}, {FormatDate(game.LastLaunched)}" };
                row.Pad(ui, 14, 7, 20, 7);
                ui.Paint(row, ui.Card, ui.EdgeLow, ui.Text, 14, 2, 0, 0);
                var line = ui.Row(18);
                row.Content.AddChild(line);
                line.AddChild(GamePicture(ui, game.GameId, 46, 46, 8, 128));
                Cells(line, game.Title, game.Platform, PlayLength(game.Observed), game.Launches.ToString(PlayCulture()), FormatDay(game.LastLaunched), false);
                row.Pressed += () =>
                {
                    window.Dialog.Hide();
                    OpenPlayed(active, game.GameId);
                };
                list.AddChild(row);
                rows.Add(row);
            }
            SetFocusRows(null, [[close], chips, .. rows.Select(row => new Control?[] { row })]);
        }
        for (int index = 0; index < chips.Length; index++)
        {
            int order = index;
            flow.AddChild(chips[index]);
            chips[index].Pressed += () => Fill(order);
        }
        Fill(0);
        OpenFullScreenWindow(window.Dialog, chips[0]);
    }

    /// <summary>A time as the charts write it: round hours do not say their zero minutes.</summary>
    private string PlayLength(TimeSpan time) => FormatPlayTime(time) is var text && text.EndsWith(" 0 min", StringComparison.Ordinal) ? text[..^6] : text;

    private string RecentDay(DateTimeOffset value)
    {
        var local = value.ToLocalTime();
        string day = (DateTime.Today - local.Date).Days switch
        {
            0 => T("Hoy", "Today"),
            1 => T("Ayer", "Yesterday"),
            _ => local.ToString(local.Year == DateTime.Today.Year ? "d MMM" : "d MMM yyyy", PlayCulture())
        };
        return $"{day}, {local.ToString("t", PlayCulture())}";
    }

    /// <summary>Every session of a game: its day, its time and how long it was (look «Portada» of the canvas).</summary>
    private void ShowSessionHistory(LauncherProfile profile, GameEntry game, Button opener)
    {
        var (window, ui, column) = CreatePrismBox("SessionHistory", T("Historial de partidas", "Session history"), opener, 900, 780, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Historial de partidas", "Session history"), window.Dialog);
        column.AddChild(GameFigures(ui, profile.Id, game.Id, "History").Row);
        var records = _database.Sessions.History(profile.Id, game.Id, 500);
        if (records.Count == 0)
        {
            column.AddChild(ui.Label(T("Sin partidas registradas.", "No sessions recorded."), 20, 400, ui.Soft, 30));
            SetFocusCycle([close]);
            OpenFullScreenWindow(window.Dialog, close);
            return;
        }
        var scroll = ui.Scroll("SessionHistoryScroll");
        column.AddChild(ScrollRoom(ui, scroll));
        var list = ui.Column(10, "SessionHistoryList");
        var inset = ui.Inset(list, 6, 6, 14, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        var rows = new List<PrismCard>();
        foreach (var record in records)
        {
            var row = new PrismCard("SessionHistoryRow" + rows.Count, ui.Ph(52)) { AccessibilityName = SessionLine(record, includeTitle: false), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseDefaultCursorShape = CursorShape.Arrow };
            row.Pad(ui, 22, 6, 22, 6);
            ui.Paint(row, rows.Count % 2 == 0 ? ui.CardOn : Colors.Transparent, null, ui.Text, 12, 0, 0, 0);
            var line = ui.Row(16);
            row.Content.AddChild(line);
            line.AddChild(ui.Label(FormatDay(record.LaunchedAt), 19, 700, line: 28, cut: true));
            line.AddChild(ui.Label(record.LaunchedAt.ToLocalTime().ToString("t", PlayCulture()), 19, 400, ui.Soft, 28, cut: true, align: HorizontalAlignment.Center));
            line.AddChild(ui.Label(record.Duration is { } length ? FormatPlayTime(length) : T("sin duración medida", "no measured duration"), 19, 500, line: 28, cut: true, align: HorizontalAlignment.Right));
            list.AddChild(row);
            rows.Add(row);
        }
        SetFocusRows(null, [[close], .. rows.Select(row => new Control?[] { row })]);
        OpenFullScreenWindow(window.Dialog, rows[0]);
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
