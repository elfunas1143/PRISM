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
    private void ShowLinkDownload(LauncherProfile active, GameEntry game, Action returnToResources)
    {
        var page = BeginUniversalPage("LinkDownload", "download", T("Añadir enlace HTTPS", "Add HTTPS link"), GameCaption(game));
        _back = returnToResources;
        var types = ResourceKinds.Where(kind => active.Settings.Resources.Allows(active.Settings.Interfaces, kind)).ToArray();
        PageSection(page, page.Side, T("Enlace directo", "Direct link"));
        PageNote(page.Side, "LinkDownloadHelp", T("Pega el enlace HTTPS del archivo (no el de una página web) y su nombre con la extensión, por ejemplo portada.png. La descarga aparece en Descargas.",
            "Paste the HTTPS link of the file (not of a web page) and its name with the extension, for example cover.png. The download appears in Downloads."));
        if (types.Length == 0)
        {
            PageNote(page.Main, "LinkDownloadStatus", T("Activa algún tipo de recurso en el perfil.", "Enable at least one resource type in the profile."));
            PageButton(page, page.Actions, "LinkDownloadBack", "back", T("Volver", "Back"), returnToResources).GrabFocus();
            return;
        }

        var kindPicker = PagePicker(page, page.Main, "LinkDownloadKind", T("Tipo", "Type"), types.Select(ResourceName));
        var url = PageFormField(page, page.Main, "LinkDownloadUrl", T("Enlace directo al archivo", "Direct file URL"), "https://");
        var name = PageFormField(page, page.Main, "LinkDownloadName", T("Nombre con extensión", "File name with extension"), maxLength: 255);
        var status = PageNote(page.Main, "LinkDownloadStatus");
        PageButton(page, page.Actions, "LinkDownloadQueue", "plus", T("Añadir a la cola", "Add to queue"), () => Queue(false), primary: true);
        PageButton(page, page.Actions, "LinkDownloadNow", "download", T("Descargar ahora", "Download now"), () => Queue(true));
        PageButton(page, page.Actions, "LinkDownloadBack", "back", T("Volver", "Back"), returnToResources);
        kindPicker.GrabFocus();

        void Queue(bool immediate)
        {
            try
            {
                ResourceKind kind = types[kindPicker.Selected];
                bool added = _database.Downloads.Enqueue(active.Id, game.Id, kind, url.Text, name.Text, immediate);
                if (added)
                    ShowDownloads(active, returnToResources);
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

    private void ShowDownloads(LauncherProfile active, Action? returnTo = null, string? focusKey = null)
    {
        active = FreshProfile(active);
        var browser = BeginInterface(active, "DownloadsScreen", null, StyleScope.Universal);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        Action close = returnTo ?? (() => ReturnToLauncher(active));
        _back = close;

        var margin = new MarginContainer { Name = "DownloadsMargin", SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 56), ("top", 34), ("bottom", 60) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        browser.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(12));
        margin.AddChild(column);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", Px(14));
        column.AddChild(top);
        var heading = new Label { Name = "DownloadsHeading", Text = T("Descargas", "Downloads"), ThemeTypeVariation = "UniversalHeader" };
        heading.AddThemeFontSizeOverride("font_size", Px(32));
        top.AddChild(heading);
        var summary = new Label
        {
            Name = "DownloadsSummary", ThemeTypeVariation = "UniversalCaption", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        top.AddChild(summary);

        var scroll = new ScrollContainer
        {
            Name = "DownloadsScroll", SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true
        };
        column.AddChild(scroll);
        var groups = new VBoxContainer { Name = "DownloadsGroups", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        groups.AddThemeConstantOverride("separation", Px(10));
        scroll.AddChild(groups);

        var actions = new HBoxContainer { Name = "DownloadsActions" };
        actions.AddThemeConstantOverride("separation", Px(10));
        column.AddChild(actions);
        Button Action(string name, string icon, string text)
        {
            var button = new Button { Name = name, Text = text, Icon = UniversalIcons.Get(icon, Px(20)), CustomMinimumSize = new Vector2(0, Px(42)) };
            actions.AddChild(button);
            return button;
        }
        var retry = Action("DownloadsRetry", "refresh", T("Descargar ahora o reintentar", "Download now or retry"));
        var cancel = Action("DownloadsCancel", "trash", T("Cancelar descarga", "Cancel download"));
        var clear = Action("DownloadsClear", "check", T("Quitar completadas", "Clear finished"));
        var back = Action("DownloadsBack", "back", T("Volver", "Back"));
        back.Pressed += close;

        var cards = new Dictionary<string, (Button Card, ProgressBar Bar, Label Status, DownloadCard Model)>();
        string? selected = focusKey;
        string layout = "";
        var timer = new Godot.Timer { WaitTime = 1, Autostart = true };
        browser.AddChild(timer);
        timer.Timeout += Refresh;
        Refresh();
        if (focusKey is not null && cards.TryGetValue(focusKey, out var wanted))
            wanted.Card.GrabFocus();
        else if (cards.Values.FirstOrDefault() is { Card: { } first })
            first.GrabFocus();
        else
            back.GrabFocus();

        retry.Pressed += () =>
        {
            if (Selected() is not { CanRetry: true, ResourceId: { } id })
                return;
            _database.Downloads.RequestNow(active.Id, id);
            Refresh();
        };
        cancel.Pressed += () =>
        {
            if (Selected() is not { CanCancel: true } card)
                return;
            ConfirmDataChange(T("¿Cancelar esta descarga?", "Cancel this download?"),
                T("Se descartará lo que se haya descargado de esta tarea.", "Any partial bytes for this task will be discarded."),
                T("Cancelar descarga", "Cancel download"), () =>
                {
                    if (card.ResourceId is { } resource)
                        _database.Downloads.Remove(active.Id, resource);
                    else if (card.ActivityId is { } activity)
                        _downloadActivity.Cancel(activity);
                    Refresh();
                    (cards.Values.FirstOrDefault().Card as Control ?? back).GrabFocus();
                });
        };
        clear.Pressed += () =>
        {
            _database.Downloads.ClearCompleted(active.Id);
            foreach (var item in _downloadActivity.List().Where(item => item.State == DownloadState.Completed))
                _downloadActivity.Cancel(item.Id);
            Refresh();
            (cards.Values.FirstOrDefault().Card as Control ?? back).GrabFocus();
        };

        DownloadCard? Selected() => selected is not null && cards.TryGetValue(selected, out var entry) ? entry.Model : null;

        void Refresh()
        {
            if (!IsInstanceValid(groups))
                return;
            var models = DownloadCards(active);
            string next = string.Join("|", models.Select(model => $"{model.Key}:{model.State}:{model.CanRetry}:{model.CanCancel}"));
            int active_ = models.Count(model => model.State == DownloadState.Active);
            int pending = models.Count(model => model.State == DownloadState.Pending);
            int failed = models.Count(model => model.State == DownloadState.Failed);
            int done = models.Count(model => model.State == DownloadState.Completed);
            summary.Text = models.Count == 0 ? T("No hay descargas.", "No downloads.")
                : T($"{active_} en curso · {pending} pendientes · {failed} con error · {done} completadas",
                    $"{active_} in progress · {pending} pending · {failed} failed · {done} finished");
            if (next != layout)
            {
                layout = next;
                string? focused = GetViewport()?.GuiGetFocusOwner() is Button { } owner && cards.Values.Any(entry => entry.Card == owner)
                    ? cards.First(entry => entry.Value.Card == owner).Key : null;
                foreach (Node child in groups.GetChildren())
                {
                    groups.RemoveChild(child);
                    child.QueueFree();
                }
                cards.Clear();
                if (models.Count == 0)
                    groups.AddChild(new Label
                    {
                        Name = "DownloadsEmpty", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        Text = T("Aquí aparecen las imágenes, la música y los vídeos que se descargan.", "Artwork, music and videos being downloaded appear here.")
                    });
                foreach (var state in new[] { DownloadState.Active, DownloadState.Pending, DownloadState.Failed, DownloadState.Completed })
                {
                    var members = models.Where(model => model.State == state).ToArray();
                    if (members.Length == 0)
                        continue;
                    var title = new Label { Name = $"DownloadsGroup{state}", Text = StateName(state) + $" · {members.Length}", ThemeTypeVariation = "UniversalHeader" };
                    title.AddThemeFontSizeOverride("font_size", Px(20));
                    groups.AddChild(title);
                    var flow = new HFlowContainer { Name = $"DownloadsCards{state}" };
                    flow.AddThemeConstantOverride("h_separation", Px(12));
                    flow.AddThemeConstantOverride("v_separation", Px(12));
                    groups.AddChild(flow);
                    foreach (var model in members)
                        cards[model.Key] = BuildCard(flow, model);
                }
                if (focused is not null && cards.TryGetValue(focused, out var again))
                    again.Card.GrabFocus();
                else if (focused is not null)
                    (cards.Values.FirstOrDefault().Card as Control ?? back).GrabFocus();
            }
            foreach (var model in models)
                if (cards.TryGetValue(model.Key, out var entry))
                {
                    cards[model.Key] = entry with { Model = model };
                    entry.Status.Text = model.Status;
                    entry.Bar.Visible = model.Progress is not null;
                    entry.Bar.Value = (model.Progress ?? 0) * 100;
                    entry.Card.AccessibilityName = $"{model.Title} · {model.Caption} · {model.Status}";
                }
            UpdateActions();
        }

        void UpdateActions()
        {
            var card = Selected();
            retry.Disabled = card is not { CanRetry: true };
            cancel.Disabled = card is not { CanCancel: true };
            clear.Disabled = !cards.Values.Any(entry => entry.Model.State == DownloadState.Completed);
        }

        (Button, ProgressBar, Label, DownloadCard) BuildCard(HFlowContainer flow, DownloadCard model)
        {
            var card = new Button { Name = $"DownloadCard{model.Key}", CustomMinimumSize = new Vector2(Px(400), Px(112)), FocusMode = FocusModeEnum.All };
            flow.AddChild(card);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            foreach (var side in new[] { Godot.Side.Left, Godot.Side.Right })
                row.SetAnchorAndOffset(side, side == Godot.Side.Left ? 0 : 1, side == Godot.Side.Left ? Px(10) : -Px(12));
            row.AddThemeConstantOverride("separation", Px(12));
            card.AddChild(row);
            var picture = new TextureRect
            {
                Name = "Picture", CustomMinimumSize = new Vector2(Px(68), Px(88)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Texture = UniversalIcons.Get(model.Icon, Px(48)), MouseFilter = MouseFilterEnum.Ignore
            };
            row.AddChild(picture);
            if (model.GameId != 0)
                RequestGameArt(active, model.GameId, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 128, (texture, _) =>
                {
                    if (IsInstanceValid(picture) && texture is not null)
                        picture.Texture = texture;
                });
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
            text.AddThemeConstantOverride("separation", Px(4));
            row.AddChild(text);
            var title = new Label { Text = model.Title, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Ignore };
            title.AddThemeFontSizeOverride("font_size", Px(17));
            text.AddChild(title);
            text.AddChild(new Label
            {
                Text = model.Caption, ThemeTypeVariation = "UniversalCaption", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore
            });
            var bar = new ProgressBar
            {
                Name = "Progress", MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(0, Px(6)),
                MouseFilter = MouseFilterEnum.Ignore
            };
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.12f), CornerRadiusTopLeft = Px(3), CornerRadiusTopRight = Px(3), CornerRadiusBottomLeft = Px(3), CornerRadiusBottomRight = Px(3) });
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = model.State == DownloadState.Failed ? new Color("#eb6263") : UniversalChart.Series[0], CornerRadiusTopLeft = Px(3), CornerRadiusTopRight = Px(3), CornerRadiusBottomLeft = Px(3), CornerRadiusBottomRight = Px(3) });
            text.AddChild(bar);
            var status = new Label
            {
                Name = "Status", ThemeTypeVariation = "UniversalCaption", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Ignore
            };
            text.AddChild(status);
            string key = model.Key;
            card.FocusEntered += () =>
            {
                selected = key;
                UpdateActions();
            };
            card.Pressed += () =>
            {
                selected = key;
                UpdateActions();
                if (!retry.Disabled)
                    retry.GrabFocus();
                else if (!cancel.Disabled)
                    cancel.GrabFocus();
            };
            return (card, bar, status, model);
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
