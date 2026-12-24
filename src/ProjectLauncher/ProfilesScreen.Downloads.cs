using Godot;
using ProjectLauncher.Core;
using HttpClient = System.Net.Http.HttpClient;

public partial class ProfilesScreen
{
    private static readonly HttpClient DownloadClient = new(new HttpClientHandler { UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };
    // A manual's PDF can take minutes on a slow connection.
    private static readonly HttpClient DocumentClient = new(new HttpClientHandler { UseCookies = false })
    {
        Timeout = TimeSpan.FromMinutes(10)
    };
    private static readonly HttpClient CommonsClient = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };
    private static readonly CommonsArtwork CommonsProvider = new(CommonsClient);
    private CancellationTokenSource? _downloadCancellation;

    private void StartBackgroundWork()
    {
        // The artwork providers' errors go to the log (provider, outcome and status; never keys or addresses).
        ArtworkProviders.Diagnostics ??= line => GD.Print(line);
        if (DisplayServer.GetName() == "headless" || OS.GetCmdlineUserArgs().Contains("--controller-smoke"))
            return;
        var lifetime = _downloadCancellation = new CancellationTokenSource();
        CancellationToken cancellation = lifetime.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.WhenAll(
                    Process(() => _database.Downloads.RunBatchAsync(DownloadClient, cancellation: cancellation, commonsClient: CommonsClient)),
                    Process(() => _database.ArtworkPrefetch.RunNextAsync(DownloadClient, IsTutorialSample, cancellation: cancellation)),
                    Process(() => _database.Metadata.RunNextAsync(GameMetadataProvider, cancellation: cancellation)),
                    Process(() => Task.Run(() => _database.Steam.RefreshIfEnabled(), cancellation), TimeSpan.FromMinutes(5)),
                    Process(() => Task.Run(() => _database.Epic.RefreshIfEnabled(), cancellation), TimeSpan.FromMinutes(5)),
                    Process(() => Task.Run(() => _database.Presentation.RemoveExpired(), cancellation), TimeSpan.FromHours(24)));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            finally
            {
                lifetime.Dispose();
            }
        });

        async Task Process(Func<Task> work, TimeSpan? period = null)
        {
            using var timer = new PeriodicTimer(period ?? TimeSpan.FromSeconds(3));
            do
            {
                cancellation.ThrowIfCancellationRequested();
                try { await work(); }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    GD.PushWarning($"Launcher background work unavailable ({error.GetType().Name}).");
                }
            } while (await timer.WaitForNextTickAsync(cancellation));
        }
    }

    /// <summary>
    /// A direct HTTPS link as a resource of the game, in a page of the game library (2026-12-18): the type, the link and
    /// the file name, then «Añadir a la cola» or «Descargar ahora», which open Downloads.
    /// </summary>
    /// <summary>A resource from the direct link of its file (look «Vitrina» of the canvas approved 2026-12-24), over the screen on show.</summary>
    private void ShowLinkDownload(LauncherProfile active, GameEntry game, Action returnToResources)
    {
        var types = ResourceKinds.Where(kind => active.Settings.Resources.Allows(active.Settings.Interfaces, kind)).ToArray();
        var (window, ui, column) = CreatePrismBox("LinkDownload", T("Añadir un enlace", "Add a link"), GetViewport().GuiGetFocusOwner(), 980, 0, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Añadir un enlace", "Add a link"), window.Dialog);
        close.Name = "LinkDownloadBack";
        var about = ui.Row(16);
        column.AddChild(about);
        about.AddChild(GamePicture(ui, game.Id, 64, 64, 9, 128));
        about.AddChild(ui.Two(game.Title, T("El enlace tiene que ser del archivo, no de una página web", "The link must be of the file, not of a web page"), 22));
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "LinkDownloadStatus");
        if (types.Length == 0)
        {
            status.Text = T("Activa algún tipo de recurso en el perfil.", "Enable at least one resource type in the profile.");
            column.AddChild(status);
            SetFocusCycle([close]);
            OpenPrismPage(window, close, null);
            return;
        }
        var chosen = types.Contains(ResourceKind.FrontCover) ? ResourceKind.FrontCover : types[0];
        var (group, flow) = ChipGroup(ui, T("Qué es", "What it is"), "LinkDownloadKind");
        column.AddChild(group);
        var chips = new List<Button>();
        foreach (var kind in types)
        {
            var chip = IconChip(ui, $"LinkDownloadKind{kind}", ResourceName(kind), kind switch
            {
                ResourceKind.Music => "music", ResourceKind.Manual or ResourceKind.Booklet => "document", ResourceKind.Disc => "disc", _ => "image"
            }, kind == chosen);
            chip.Pressed += () =>
            {
                chosen = kind;
                foreach (var each in chips)
                    ui.MarkChip(each, each == chip);
            };
            flow.AddChild(chip);
            chips.Add(chip);
        }
        var url = ui.Input("LinkDownloadUrl", placeholder: "https://", height: 54);
        column.AddChild(ui.Field(T("Enlace directo al archivo", "Direct link to the file"), url));
        var name = ui.Input("LinkDownloadName", placeholder: T("portada.png", "cover.png"), height: 54);
        name.MaxLength = 255;
        column.AddChild(ui.Field(T("Nombre con extensión", "Name with its extension"), name));
        column.AddChild(status);
        var foot = ui.Row(16);
        column.AddChild(foot);
        var queue = ui.Button("LinkDownloadQueue", T("Añadir a la cola", "Add to the queue"), "plus");
        queue.Pressed += () => Queue(false);
        var now = ui.Button("LinkDownloadNow", T("Descargar ahora", "Download now"), "download", PrismButton.Main);
        now.Pressed += () => Queue(true);
        foot.AddChild(queue);
        foot.AddChild(PrismUi.Spring());
        foot.AddChild(now);
        // The name is taken from the link until one is typed.
        bool typed = false;
        name.TextChanged += _ => typed = name.Text.Length > 0;
        url.TextChanged += text =>
        {
            if (!typed && Uri.TryCreate(text.Trim(), UriKind.Absolute, out var link) && Path.GetFileName(Uri.UnescapeDataString(link.AbsolutePath)) is { Length: > 0 } file && Path.HasExtension(file))
                name.Text = file;
        };
        SetFocusRows(null, [close], chips, [url], [name], [queue, now]);
        OpenPrismPage(window, chips[Array.IndexOf(types, chosen)], null);

        void Queue(bool immediate)
        {
            try
            {
                if (_database.Downloads.Enqueue(active.Id, game.Id, chosen, url.Text, name.Text, immediate))
                {
                    window.Dialog.Hide();
                    ShowDownloads(active, returnToResources);
                }
                else
                    status.Text = T("Ese enlace ya está en la cola. Puedes iniciarlo desde Descargas.", "That link is already queued. Start it from Downloads.");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Enqueue failed ({error.GetType().Name}).");
                status.Text = T("Revisa el enlace HTTPS y que el nombre tenga la extensión correcta.", "Check the HTTPS link and the file name extension.");
            }
        }
    }

    /// <summary>R14: one card of the downloads screen (a queued resource, a finished one or a YouTube download).</summary>
    private sealed record DownloadCard(string Key, DownloadState State, string Title, string Caption, string Status, double? Progress,
        bool CanRetry, bool CanCancel, long GameId, string Icon, string? ResourceId = null, string? ActivityId = null);

    private readonly DownloadActivity _downloadActivity = new();

    private DownloadState? _downloadsFilter;

    /// <summary>
    /// The downloads (look «Bandeja» of the canvas approved 2026-12-23): the violet panel filters them by state, each with
    /// its count, and at the right they are in groups; the one selected shows what can be done with it.
    /// </summary>
    private void ShowDownloads(LauncherProfile active, Action? returnTo = null, string? focusKey = null)
    {
        active = FreshProfile(active);
        Action close = returnTo ?? (() => ReturnToLauncher(active));
        var (ui, board) = BeginPrism("DownloadsScreen", close, active: active);
        var browser = _interfaceBrowser!;
        DownloadState?[] filters = [null, DownloadState.Active, DownloadState.Pending, DownloadState.Failed, DownloadState.Completed];
        string[] filterIcons = ["download", "play", "clock", "warning", "check"];
        _downloadsFilter = null;

        var side = PrismSide(ui, board, "DownloadsSidebar", 800);
        var left = ui.Column();
        ui.Pin(side, left, 24, 48, 24, null);
        left.AddChild(ui.Inset(ui.Label(T("Descargas", "Downloads"), 46, 700, line: 58, name: "DownloadsHeading"), 20, 0, 20, 0));
        left.AddChild(ui.Gap(6));
        var summary = ui.Label("", 19, 400, ui.Soft, 28, wrap: true, name: "DownloadsSummary");
        left.AddChild(ui.Inset(summary, 20, 0, 20, 0));
        left.AddChild(ui.Gap(28));
        var nav = ui.Column(6, "DownloadsFilters");
        left.AddChild(nav);
        var tabs = new List<(Button Tab, Label Count)>();
        for (int index = 0; index < filters.Length; index++)
        {
            var state = filters[index];
            var tab = ui.SideTab($"DownloadsFilter{(state is { } known ? known.ToString() : "All")}", state is { } named ? StateName(named) : T("Todas", "All"), filterIcons[index],
                index == 0, 60, 21);
            nav.AddChild(tab);
            tabs.Add((tab, ui.TabCount(tab, "0", 21)));
        }

        var column = ui.Column();
        ui.Pin(board, column, ui.SideWidth + 56, 42, 72, 82);
        var scroll = ui.Scroll("DownloadsScroll", bar: false);
        column.AddChild(ScrollRoom(ui, scroll));
        var groups = ui.Column(26, "DownloadsGroups");
        var inset = ui.Inset(groups, 6, 6, 6, 6);
        SetWide(inset);
        inset.SizeFlagsVertical = SizeFlags.ExpandFill;
        scroll.AddChild(inset);
        column.AddChild(ui.Gap(18));
        var footer = ui.Row(16, "DownloadsActions");
        column.AddChild(footer);
        var back = ui.Back_("DownloadsBack", T("Volver", "Back"));
        back.Pressed += close;
        footer.AddChild(back);
        footer.AddChild(PrismUi.Spring());
        var clear = ui.Button("DownloadsClear", T("Quitar completadas", "Clear finished"), "check", height: 60, size: 21);
        footer.AddChild(clear);

        var cards = new Dictionary<string, (PrismCard Card, PanelContainer Box, HBoxContainer Actions, ProgressBar Bar, Label Status, DownloadCard Model)>();
        string? selected = focusKey;
        string layout = "";
        PrismCard? FirstCard() => cards.Values.FirstOrDefault().Card;
        for (int index = 0; index < filters.Length; index++)
        {
            var state = filters[index];
            tabs[index].Tab.FocusEntered += () => Filter(state);
            tabs[index].Tab.Pressed += () =>
            {
                Filter(state);
                FirstCard()?.GrabFocus();
            };
        }
        var timer = new Godot.Timer { WaitTime = 1, Autostart = true };
        browser.AddChild(timer);
        timer.Timeout += Refresh;
        Refresh();
        if (focusKey is not null && cards.TryGetValue(focusKey, out var wanted))
            wanted.Card.GrabFocus();
        else
            (FirstCard() as Control ?? back).GrabFocus();

        clear.Pressed += () =>
        {
            _database.Downloads.ClearCompleted(active.Id);
            foreach (var item in _downloadActivity.List().Where(item => item.State == DownloadState.Completed))
                _downloadActivity.Cancel(item.Id);
            Refresh();
            (FirstCard() as Control ?? back).GrabFocus();
        };

        void Filter(DownloadState? state)
        {
            if (_downloadsFilter == state)
                return;
            _downloadsFilter = state;
            for (int index = 0; index < filters.Length; index++)
                ui.MarkTab(tabs[index].Tab, filters[index] == state);
            scroll.ScrollVertical = 0;
            Refresh();
        }

        void Retry(DownloadCard card)
        {
            if (card is not { CanRetry: true, ResourceId: { } id })
                return;
            _database.Downloads.RequestNow(active.Id, id);
            Refresh();
        }

        void Cancel(DownloadCard card) => ConfirmDataChange(T("¿Cancelar esta descarga?", "Cancel this download?"),
            T("Se descartará lo que se haya descargado de esta tarea.", "Any partial bytes for this task will be discarded."),
            T("Cancelar descarga", "Cancel download"), () =>
            {
                if (card.ResourceId is { } resource)
                    _database.Downloads.Remove(active.Id, resource);
                else if (card.ActivityId is { } activity)
                    _downloadActivity.Cancel(activity);
                Refresh();
                (FirstCard() as Control ?? back).GrabFocus();
            });

        void Refresh()
        {
            if (!IsInstanceValid(groups))
                return;
            var every = DownloadCards(active);
            var models = every.Where(model => _downloadsFilter is null || model.State == _downloadsFilter).ToList();
            int Count(DownloadState state) => every.Count(model => model.State == state);
            summary.Text = every.Count == 0 ? T("Nada en curso", "Nothing in progress")
                : T($"{Count(DownloadState.Active)} en curso · {Count(DownloadState.Pending)} pendientes · {Count(DownloadState.Failed)} con error",
                    $"{Count(DownloadState.Active)} in progress · {Count(DownloadState.Pending)} pending · {Count(DownloadState.Failed)} failed");
            // «Descarga anticipada» at work: how much it has left.
            if (_database.ArtworkPrefetch.Pending is > 0 and var pending)
                summary.Text += "\n" + (pending == 1 ? T("Buscando 1 imagen por adelantado", "Finding 1 image in advance")
                    : T($"Buscando {pending} imágenes por adelantado", $"Finding {pending} images in advance"));
            for (int index = 0; index < filters.Length; index++)
                tabs[index].Count.Text = (filters[index] is { } state ? Count(state) : every.Count).ToString();
            clear.Visible = Count(DownloadState.Completed) > 0;
            string next = $"{_downloadsFilter}#{every.Count}#" + string.Join("|", models.Select(model => $"{model.Key}:{model.State}:{model.CanRetry}:{model.CanCancel}"));
            if (next != layout)
            {
                layout = next;
                string? focused = GetViewport()?.GuiGetFocusOwner() is { } owner
                    ? cards.FirstOrDefault(entry => entry.Value.Box.IsAncestorOf(owner)).Key : null;
                foreach (Node child in groups.GetChildren())
                {
                    groups.RemoveChild(child);
                    child.QueueFree();
                }
                cards.Clear();
                foreach (var (tab, _) in tabs)
                    tab.FocusNeighborRight = new NodePath();
                if (models.Count == 0)
                    groups.AddChild(Empty(every.Count == 0));
                foreach (var state in new[] { DownloadState.Active, DownloadState.Pending, DownloadState.Failed, DownloadState.Completed })
                {
                    var members = models.Where(model => model.State == state).ToArray();
                    if (members.Length == 0)
                        continue;
                    var group = ui.Column(12);
                    groups.AddChild(group);
                    group.AddChild(ui.Label(StateName(state) + $" · {members.Length}", 20, 700, ui.Soft, 28, name: $"DownloadsGroup{state}"));
                    var grid = new GridContainer { Name = $"DownloadsCards{state}", Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
                    grid.AddThemeConstantOverride("h_separation", ui.Pi(14));
                    grid.AddThemeConstantOverride("v_separation", ui.Pi(14));
                    group.AddChild(grid);
                    foreach (var model in members)
                        cards[model.Key] = BuildCard(grid, model);
                    // A lone card keeps the width of its column.
                    if (members.Length == 1)
                        grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
                }
                if (selected is null || !cards.ContainsKey(selected))
                    selected = cards.Keys.FirstOrDefault();
                if (focused is not null)
                    ((cards.TryGetValue(focused, out var again) ? again.Card : FirstCard()) as Control ?? back).GrabFocus();
                foreach (var (tab, _) in tabs)
                    tab.FocusNeighborRight = tab.GetPathTo(FirstCard() as Control ?? back);
            }
            foreach (var model in models)
                if (cards.TryGetValue(model.Key, out var entry))
                {
                    cards[model.Key] = entry with { Model = model };
                    entry.Status.Text = model.Status;
                    entry.Bar.Visible = model.State == DownloadState.Active && model.Progress is not null;
                    entry.Bar.Value = (model.Progress ?? 0) * 100;
                    entry.Card.AccessibilityName = $"{model.Title} · {model.Caption} · {model.Status}";
                }
            Mark();
        }

        // Only the selected download shows its actions.
        void Mark()
        {
            foreach (var (key, entry) in cards)
            {
                bool on = key == selected;
                var look = ui.Box(on ? ui.CardOn : ui.Card, 18, 2, on ? ui.Main : entry.Model.State == DownloadState.Failed ? ui.ErrorEdge : ui.EdgeLow, 14, 14);
                if (entry.Card.HasFocus())
                {
                    // The ring of the selection goes around the whole box, actions included.
                    look.BorderColor = ui.FocusRing;
                    look.SetBorderWidthAll(Math.Max(2, ui.Pi(4)));
                    look.SetExpandMarginAll(ui.Px(2));
                }
                entry.Box.AddThemeStyleboxOverride("panel", look);
                entry.Actions.Visible = on && (entry.Model.CanRetry || entry.Model.CanCancel);
            }
        }

        Control Empty(bool none)
        {
            var center = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            var stack = ui.Column();
            stack.CustomMinimumSize = ui.V(720, 0);
            center.AddChild(stack);
            stack.AddChild(new PrismHex(ui, 240, 280) { Faceted = true, Frame = 10, Icon = "download", IconSize = 96, IconColor = ui.Main });
            stack.AddChild(ui.Gap(32));
            stack.AddChild(ui.Label(none ? T("No hay descargas", "No downloads") : T("Nada en este estado", "Nothing in this state"), 38, 700, line: 48, align: HorizontalAlignment.Center, name: "DownloadsEmpty"));
            stack.AddChild(ui.Gap(10));
            stack.AddChild(ui.Label(T("Aquí aparecen las imágenes, la música y los vídeos que se descargan.", "Artwork, music and videos being downloaded appear here."), 21, 400, ui.Dim, 32,
                wrap: true, align: HorizontalAlignment.Center));
            return center;
        }

        (PrismCard, PanelContainer, HBoxContainer, ProgressBar, Label, DownloadCard) BuildCard(GridContainer grid, DownloadCard model)
        {
            var box = new PanelContainer { Name = $"DownloadBox{model.Key}", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
            grid.AddChild(box);
            var stack = ui.Column();
            box.AddChild(stack);
            var card = new PrismCard($"DownloadCard{model.Key}");
            ui.Paint(card, Colors.Transparent, null, ui.Text, 12, 0);
            foreach (string state in new[] { "hover", "pressed", "hover_pressed", "focus" })
                card.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            stack.AddChild(card);
            var body = ui.Column(14);
            card.Content.AddChild(body);
            var row = ui.Row(18);
            body.AddChild(row);
            var picture = new PrismPicture(ui, null, 76, 76, 12, ui.Badge) { Name = "Picture", SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(picture);
            var icon = ui.Icon(model.Icon, 35);
            picture.AddChild(icon);
            icon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            if (model.GameId != 0)
                RequestGameArt(active, model.GameId, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 256, (texture, _) =>
                {
                    if (!IsInstanceValid(picture) || texture is null)
                        return;
                    picture.Show(texture);
                    icon.Hide();
                });
            var texts = ui.Column();
            texts.Alignment = BoxContainer.AlignmentMode.Center;
            SetWide(texts);
            row.AddChild(texts);
            texts.AddChild(ui.Label(model.Title, 22, 700, line: 30, cut: true));
            texts.AddChild(ui.Label(model.Caption, 16, 400, ui.Dim, 23, cut: true));
            bool failed = model.State == DownloadState.Failed;
            var status = ui.Label(model.Status, 17, 500, failed ? ui.Error : ui.Soft, 24, cut: !failed, wrap: failed, name: "Status");
            texts.AddChild(status);
            var bar = new ProgressBar { Name = "Progress", MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(0, ui.Px(10)), MouseFilter = MouseFilterEnum.Ignore };
            bar.AddThemeStyleboxOverride("background", ui.Box(ui.EdgeLow, 5));
            bar.AddThemeStyleboxOverride("fill", ui.Box(ui.Main, 5));
            body.AddChild(bar);
            var actions = ui.Row(12);
            // Its gap over the card comes and goes with it.
            stack.AddThemeConstantOverride("separation", ui.Pi(14));
            stack.AddChild(actions);
            string key = model.Key;
            var buttons = new List<Control>();
            Button Action(string name, string glyph, string text, bool main, Action<DownloadCard> run)
            {
                var button = ui.Button(name, text, glyph, main ? PrismButton.Main : PrismButton.Plain, 48, 18, 22, padLeft: 20, padRight: 20, radius: 12);
                ui.Style(button, 18, 700);
                if (!main)
                    ui.Paint(button, Colors.Transparent, ui.EdgeStrong, ui.Text, 12, 2, 20, 20);
                button.AddThemeConstantOverride("h_separation", ui.Pi(10));
                button.Pressed += () => run(cards.TryGetValue(key, out var entry) ? entry.Model : model);
                actions.AddChild(button);
                buttons.Add(button);
                return button;
            }
            if (model.CanRetry)
                Action("DownloadsRetry", "refresh", failed ? T("Reintentar", "Retry") : T("Descargar ahora", "Download now"), true, Retry);
            if (model.CanCancel)
                Action("DownloadsCancel", "trash", T("Cancelar", "Cancel"), false, Cancel);
            LinkFocus(buttons, vertical: false);
            card.FocusEntered += () =>
            {
                selected = key;
                Mark();
            };
            card.FocusExited += () => Callable.From(() =>
            {
                if (IsInstanceValid(box) && box.IsInsideTree())
                    Mark();
            }).CallDeferred();
            card.Pressed += () =>
            {
                selected = key;
                Mark();
                buttons.FirstOrDefault()?.GrabFocus();
            };
            return (card, box, actions, bar, status, model);
        }
    }

    private string StateName(DownloadState state) => state switch
    {
        DownloadState.Active => T("En curso", "In progress"),
        DownloadState.Pending => T("Pendientes", "Pending"),
        DownloadState.Failed => T("Con error", "Failed"),
        _ => T("Completadas", "Finished")
    };

    /// <summary>R14: every download of the profile as cards: the resource queue, its finished items and YouTube downloads.</summary>
    private List<DownloadCard> DownloadCards(LauncherProfile active)
    {
        var cards = new List<DownloadCard>();
        foreach (var item in _database.Downloads.List(active))
        {
            DownloadState state = item.Failed ? DownloadState.Failed : item.Active ? DownloadState.Active : DownloadState.Pending;
            string bytes = item.TotalBytes is long total
                ? $"{FormatBytes(item.ReceivedBytes)} / {FormatBytes(total)}"
                : item.ReceivedBytes > 0 ? FormatBytes(item.ReceivedBytes) : T("Tamaño desconocido", "Unknown size");
            double? progress = item.TotalBytes is long size and > 0 ? Math.Clamp((double)item.ReceivedBytes / size, 0, 1) : null;
            string status = state switch
            {
                DownloadState.Failed => T("El servidor rechazó la descarga o el archivo no es válido", "The server rejected the download or the file is invalid"),
                DownloadState.Active => string.Join(" · ", new[]
                {
                    progress is { } part ? $"{part:P0}" : null, bytes,
                    item.BytesPerSecond is { } speed ? FormatBytes((long)speed) + "/s" : null,
                    item.Remaining is { } left ? T($"quedan {FormatRemaining(left)}", $"{FormatRemaining(left)} left") : null
                }.Where(part => part is not null)),
                _ => item switch
                {
                    { Allowed: false } => T("En pausa por las preferencias del perfil", "Paused by profile preferences"),
                    { Attempts: > 0 } => T($"Esperando reintento ({item.Attempts}) · {bytes}", $"Waiting to retry ({item.Attempts}) · {bytes}"),
                    { Ready: false } when active.Settings.Resources.Mode == ResourceDownloadMode.OnDemand =>
                        T("Bajo demanda: pulsa «Descargar ahora»", "On demand: press \"Download now\""),
                    _ => T($"En cola · {bytes}", $"Queued · {bytes}")
                }
            };
            cards.Add(new DownloadCard("res" + item.Id, state, item.Game, $"{ResourceName(item.Kind)} · {item.Host}", status, progress,
                CanRetry: state != DownloadState.Active && item.Allowed, CanCancel: true, item.GameId, "image", ResourceId: item.Id));
        }
        foreach (var item in _downloadActivity.List())
        {
            string kind = item.Kind switch
            {
                "video" => T("Vídeo", "Video"),
                "album" => T("Álbum", "Album"),
                _ => T("Canción", "Song")
            };
            string status = item.State switch
            {
                DownloadState.Failed => T($"Falló: {item.Error}", $"Failed: {item.Error}"),
                DownloadState.Completed => T("Completada · disponible sin conexión", "Finished · available offline"),
                _ => string.Join(" · ", new[]
                {
                    item.Fraction is { } part ? $"{part:P0}" : T("Preparando…", "Preparing…"),
                    item.Remaining is { } left ? T($"quedan {FormatRemaining(left)}", $"{FormatRemaining(left)} left") : null
                }.Where(part => part is not null))
            };
            string caption = $"{kind} · YouTube" + (item.Detail.Length > 0 ? " · " + item.Detail : "");
            cards.Add(new DownloadCard("act" + item.Id, item.State, item.Title, caption, status,
                item.State == DownloadState.Completed ? 1 : item.Fraction, CanRetry: false, CanCancel: item.CanCancel, 0,
                item.Kind == "video" ? "video" : "music", ActivityId: item.Id));
        }
        foreach (var item in _database.Downloads.Completed(active.Id))
            cards.Add(new DownloadCard("done" + item.Id, DownloadState.Completed, item.Game, $"{ResourceName(item.Kind)} · {item.Name}",
                T($"Completada · {FormatBytes(item.Bytes)} · {item.At.ToLocalTime():t}", $"Finished · {FormatBytes(item.Bytes)} · {item.At.ToLocalTime():t}"),
                1, CanRetry: false, CanCancel: false, item.GameId, "image"));
        return cards;
    }

    private string FormatRemaining(TimeSpan left) => left.TotalHours >= 1
        ? $"{(int)left.TotalHours} h {left.Minutes:00} min"
        : left.TotalMinutes >= 1 ? $"{(int)left.TotalMinutes} min {left.Seconds:00} s" : $"{Math.Max(1, (int)Math.Ceiling(left.TotalSeconds))} s";
}
