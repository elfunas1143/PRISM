using Godot;
using ProjectLauncher.Core;
using HttpClient = System.Net.Http.HttpClient;

public partial class ProfilesScreen
{
    private static readonly HttpClient DownloadClient = new(new HttpClientHandler { UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };
    private static readonly HttpClient CommonsClient = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };
    private static readonly CommonsArtwork CommonsProvider = new(CommonsClient);
    private CancellationTokenSource? _downloadCancellation;

    private void StartBackgroundWork()
    {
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

    private void ShowLinkDownload(LauncherProfile active, GameEntry game, Action returnToResources)
    {
        ClearScreen();
        _back = returnToResources;
        AddHeading(T("Añadir enlace HTTPS", "Add HTTPS link"));
        var types = ResourceKinds.Where(kind => active.Settings.Resources.Allows(active.Settings.Interfaces, kind)).ToArray();
        if (types.Length == 0)
        {
            _content.AddChild(new Label { Text = T("Activa algún tipo de recurso en el perfil.", "Enable at least one resource type in the profile.") });
            AddButton(T("Volver", "Back"), returnToResources).GrabFocus();
            return;
        }

        var kindPicker = AddOptions(T("Tipo", "Type"), types.Select(ResourceName).ToArray());
        var url = AddTextField(T("Enlace directo al archivo", "Direct file URL"));
        var name = AddTextField(T("Nombre con extensión", "File name with extension"), maxLength: 255);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);
        AddButton(T("Añadir a la cola", "Add to queue"), () => Queue(false));
        AddButton(T("Descargar ahora", "Download now"), () => Queue(true));
        AddButton(T("Volver", "Back"), returnToResources);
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

    private void ShowDownloads(LauncherProfile active, Action? returnTo = null)
    {
        ClearScreen();
        Action close = returnTo ?? (() => ReturnToLauncher(active));
        _back = close;
        AddHeading(T("Descargas de recursos", "Resource downloads"));
        var list = new ItemList { AccessibilityName = T("Descargas de recursos", "Resource downloads"), CustomMinimumSize = new Vector2(0, 210) };
        var details = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(list);
        _content.AddChild(details);
        IReadOnlyList<ResourceDownloadItem> items = [];
        var start = new Button { Text = T("Descargar o reintentar", "Download or retry") };
        var remove = new Button { Text = T("Quitar de la cola", "Remove from queue") };
        _content.AddChild(start);
        _content.AddChild(remove);
        start.Pressed += () =>
        {
            if (Selected() is { } item)
                _database.Downloads.RequestNow(active.Id, item.Id);
            Refresh();
        };
        remove.Pressed += () =>
        {
            if (Selected() is not { } item)
                return;
            ConfirmDataChange(T("¿Quitar esta descarga?", "Remove this download?"),
                T("Se descartará lo que se haya descargado de esta tarea.", "Any partial bytes for this task will be discarded."),
                T("Quitar", "Remove"), () =>
                {
                    _database.Downloads.Remove(active.Id, item.Id);
                    Refresh();
                });
        };
        var back = AddButton(T("Volver", "Back"), close);
        var timer = new Godot.Timer { WaitTime = 1.5, Autostart = true };
        list.AddChild(timer);
        timer.Timeout += Refresh;
        list.ItemSelected += _ => ShowDetails();
        Refresh();
        if (items.Count > 0)
            list.GrabFocus();
        else
            back.GrabFocus();

        ResourceDownloadItem? Selected()
        {
            int[] selection = list.GetSelectedItems();
            return selection.Length == 0 ? null : items[selection[0]];
        }

        void Refresh()
        {
            string? selected = Selected()?.Id;
            var next = _database.Downloads.List(active);
            if (!items.SequenceEqual(next))
            {
                items = next;
                list.Clear();
                foreach (var item in items)
                    list.AddItem($"{item.Game} · {item.Name}");
                if (items.Count > 0)
                {
                    int selectedIndex = items.ToList().FindIndex(item => item.Id == selected);
                    list.Select(Math.Max(0, selectedIndex));
                }
            }
            ShowDetails();
        }

        void ShowDetails()
        {
            var item = Selected();
            start.Disabled = item is null || !item.Allowed;
            remove.Disabled = item is null;
            if (item is null)
            {
                details.Text = T("La cola está vacía.", "The queue is empty.");
                return;
            }

            string state = item switch
            {
                { Allowed: false } => T("En pausa por las preferencias del perfil", "Paused by profile preferences"),
                { Failed: true } => T("El servidor rechazó la descarga o el archivo no es válido", "The server rejected the download or the file is invalid"),
                { Attempts: > 0 } => T("Esperando reintento", "Waiting to retry"),
                { Ready: false } when active.Settings.Resources.Mode == ResourceDownloadMode.OnDemand =>
                    T("Bajo demanda", "On demand"),
                _ => T("En cola o transfiriendo", "Queued or transferring")
            };
            string bytes = item.TotalBytes is long total
                ? $"{FormatBytes(item.ReceivedBytes)} / {FormatBytes(total)}"
                : $"{FormatBytes(item.ReceivedBytes)} · {T("Tamaño total desconocido", "Unknown total size")}";
            details.Text = $"{state} · {bytes}\n{item.Host}";
        }
    }
}
