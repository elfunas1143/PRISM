using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Settings › Storage (look «Bloques» of the canvas approved 2026-12-24): a block for each kind of content with what it
/// takes, the largest resources with their filters, and the ways to free space.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What a kind of content takes.</summary>
    private sealed record StorageSlice(string Name, long Bytes, int Files);

    private void ShowStorage(LauncherProfile active)
    {
        active = FreshProfile(active);
        var (ui, board) = BeginPrism("StorageScreen", () => ReturnToLauncher(active), active: active, hintBottom: 26);
        var page = LayPrismBoard(ui, board, T("Almacenamiento", "Storage"), T("Calculando…", "Calculating…"), "Storage");
        var total = page.About;
        total.Name = "StorageTotal";
        var blocks = PrismGrid(ui, "StorageBlocks", 4, 14);
        page.Main.AddChild(blocks);
        (string Icon, string Name)[] kinds =
        [
            ("video", T("Vídeos descargados", "Downloaded videos")), ("music", T("Música descargada", "Downloaded music")), ("disc", T("Música de los juegos", "Game music")),
            ("interfaces", T("Imágenes de las interfaces", "Interface images")), ("image", T("Carátulas y cajas", "Covers and boxes")), ("document", T("Discos y manuales", "Discs and manuals")),
            ("layers", T("Caché de presentación", "Presentation cache")), ("storage", T("Otras cachés", "Other caches"))
        ];
        ShowBlocks([.. kinds.Select(kind => new StorageSlice(kind.Name, 0, 0))], known: false);

        var body = ui.Row(36);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.Main.AddChild(body);
        var left = ui.Column(10, "StorageDetails");
        SetWide(left);
        left.SizeFlagsStretchRatio = 1.15f;
        body.AddChild(left);
        var right = ui.Column(10, "StorageActions");
        SetWide(right);
        body.AddChild(right);

        // ---- What takes most space ----
        var head = ui.Row(8);
        left.AddChild(head);
        head.AddChild(ui.Label(T("Lo que más ocupa", "What takes most"), 26, 700, line: 36, cut: true));
        string[] platforms = [.. _library.ListPlatforms()];
        PrismStepper Picker(string name, string caption, float width, IEnumerable<string> items)
        {
            var picker = new PrismStepper(ui, name, caption, 44) { TooltipText = caption, SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
            ui.Style(picker, 17, 500);
            ui.Paint(picker, ui.PanelMid, ui.EdgeStrong, ui.Text, 14, 2, 48, 48);
            picker.CustomMinimumSize = new Vector2(ui.Px(width), picker.CustomMinimumSize.Y);
            foreach (string item in items)
                picker.AddItem(item);
            picker.Select(0);
            head.AddChild(picker);
            return picker;
        }
        var platform = Picker("StoragePlatform", T("Plataforma", "Platform"), 306, [T("Todas las plataformas", "All platforms"), .. platforms]);
        var kind = Picker("StorageKind", T("Tipo de recurso", "Resource type"), 236, [T("Todos los tipos", "All types"), .. ResourceKinds.Select(ResourceName)]);
        var status = ui.Label("", 16, 400, ui.Dim, 22, cut: true, name: "StorageFilterUsage");
        left.AddChild(status);
        var scroll = ui.Scroll("StorageScroll");
        left.AddChild(ScrollRoom(ui, scroll));
        var largest = ui.Column(8, "StorageLargest");
        var inset = ui.Inset(largest, 6, 4, 6, 4);
        SetWide(inset);
        scroll.AddChild(inset);
        var shown = new List<Control>();

        // ---- Freeing space ----
        right.AddChild(ui.Heading(T("Liberar espacio", "Free up space")));
        (PrismLine Row, Button Button) Tool(string name, string icon, string title, string about, string text)
        {
            var row = new PrismLine(ui, name + "Row", icon, title, about, 80, 19);
            var button = ui.Button(name, text, icon, height: 48, size: 19);
            button.AccessibilityName = $"{text}: {title}";
            right.AddChild(row.Hold(button));
            return (row, button);
        }
        var (_, clean) = Tool("StorageClean", "trash", T("Recursos sin usar", "Unused resources"), T("Archivos que ya no son de ningún juego", "Files that no longer belong to any game"), T("Limpiar", "Clean up"));
        var (cacheRow, clearCache) = Tool("StorageClearCache", "refresh", T("Caché de presentación", "Presentation cache"), T("Se vuelve a crear sola", "It is made again on its own"), T("Vaciar", "Empty"));
        var (_, optimize) = Tool("StorageOptimize", "storage", T("Recursos guardados", "Stored resources"), T("Los comprime sin perder calidad", "Compresses them without losing quality"), T("Optimizar", "Optimize"));
        cacheRow.AboutLabel.Name = "PresentationCacheUsage";
        var portable = new PrismToggle(ui, "PreferPortableCompression", T("Preferir compresión portátil", "Prefer portable compression"),
            T("Usa la compresión de PRISM en vez de la de Windows", "Uses PRISM's compression instead of Windows'"), _database.Resources.PreferPortableCompression, 80, 19, 18, edge: ui.EdgeLow, icon: "layers");
        right.AddChild(portable);
        var note = ui.Label("", 18, 500, ui.Soft, 26, wrap: true, name: "StorageNote");
        right.AddChild(note);
        var back = ui.Back_("StorageBack", T("Volver", "Back"));
        back.Pressed += () => ReturnToLauncher(active);
        page.Foot.AddChild(back);

        int request = 0;
        clean.Pressed += () => ConfirmDataChange(T("¿Limpiar recursos?", "Clean up resources?"),
            T("Se borrarán los archivos administrados que ya no estén asociados a ningún juego.", "Managed files that are no longer associated with any game will be deleted."),
            T("Limpiar", "Clean up"), () =>
            {
                try
                {
                    var freed = _database.Resources.Prune();
                    GD.Print($"Resource cleanup: {freed.Files} files, {freed.Bytes} bytes.");
                    _ = RefreshStorage(T($"Recuperado: {FormatBytes(freed.Bytes)}.", $"Recovered: {FormatBytes(freed.Bytes)}."));
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Resource cleanup failed ({error.GetType().Name}).");
                    note.Text = T("No se pudo completar la limpieza.", "Could not complete the cleanup.");
                }
            });
        clearCache.Pressed += () => ConfirmDataChange(T("¿Vaciar la caché de presentación?", "Empty the presentation cache?"),
            T("Se borrarán las copias temporales que se generan al mostrar imágenes.", "Temporary copies generated when displaying images will be deleted."),
            T("Vaciar", "Empty"), () => _ = RefreshCache(clear: true));
        portable.Toggled += enabled =>
        {
            try { _database.Resources.PreferPortableCompression = enabled; }
            catch (Exception error)
            {
                GD.PushWarning($"Storage preference unavailable ({error.GetType().Name}).");
                portable.Set(!enabled);
                note.Text = T("No se pudo guardar la preferencia.", "Could not save the preference.");
            }
        };
        optimize.Pressed += async () =>
        {
            optimize.Disabled = portable.Disabled = true;
            note.Text = T("Comprobando recursos guardados…", "Checking stored resources…");
            try
            {
                var optimized = await Task.Run(() => _database.Resources.OptimizeStoredResources());
                if (IsInstanceValid(optimize) && optimize.IsInsideTree())
                    await RefreshStorage(T($"Archivos optimizados: {optimized.Files} · Ahorro: {FormatBytes(optimized.Bytes)}.",
                        $"Files optimized: {optimized.Files} · Saved: {FormatBytes(optimized.Bytes)}."));
            }
            catch (Exception error)
            {
                GD.PushWarning($"Stored resource optimization unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(note) && note.IsInsideTree())
                    note.Text = T("No se pudo completar la optimización.", "Could not complete optimization.");
            }
            finally
            {
                if (IsInstanceValid(optimize) && optimize.IsInsideTree())
                    optimize.Disabled = portable.Disabled = false;
            }
        };
        platform.ItemSelected += async index => await RefreshStorage();
        kind.ItemSelected += async index => await RefreshStorage();
        Wire();
        _ = RefreshStorage();
        _ = RefreshCache();
        _ = RefreshOverview();
        clean.GrabFocus();
        RefreshInputHints();

        void Wire()
        {
            Control[] tools = [clean, clearCache, optimize, portable];
            LinkFocus(tools, vertical: true);
            Control[] list = [platform, .. shown, back];
            LinkFocus(list, vertical: true);
            foreach (var tool in tools)
            {
                tool.FocusNeighborLeft = tool.GetPathTo(shown.FirstOrDefault() ?? platform);
                tool.FocusNeighborRight = tool.GetPathTo(tool);
            }
            foreach (var item in shown)
            {
                item.FocusNeighborRight = item.GetPathTo(clean);
                item.FocusNeighborLeft = item.GetPathTo(item);
            }
            clean.FocusNeighborTop = clean.GetPathTo(kind);
            portable.FocusNeighborBottom = portable.GetPathTo(back);
            kind.FocusNeighborBottom = kind.GetPathTo(shown.FirstOrDefault() ?? clean);
            kind.FocusNeighborTop = kind.GetPathTo(kind);
            back.FocusNeighborRight = back.GetPathTo(clean);
        }

        void ShowBlocks(IReadOnlyList<StorageSlice> slices, bool known)
        {
            Empty(blocks);
            long most = Math.Max(1, slices.Max(slice => slice.Bytes));
            foreach (var slice in slices.OrderByDescending(slice => slice.Bytes))
            {
                var block = ui.Panel(ui.Card, 18, 2, ui.EdgeLow, 18, 16);
                block.Name = "StorageBlock" + blocks.GetChildCount();
                block.AccessibilityName = $"{slice.Name}: {FormatBytes(slice.Bytes)}, " + (slice.Files == 1 ? T("1 archivo", "1 file") : T($"{slice.Files} archivos", $"{slice.Files} files"));
                block.TooltipText = block.AccessibilityName;
                block.MouseFilter = MouseFilterEnum.Pass;
                SetWide(block);
                blocks.AddChild(block);
                var stack = ui.Column(10);
                block.AddChild(stack);
                var name = ui.Row(12);
                stack.AddChild(name);
                name.AddChild(ui.Badged(kinds.First(kind => kind.Name == slice.Name).Icon, 40));
                name.AddChild(ui.Label(slice.Name, 18, 500, line: 24, cut: true));
                stack.AddChild(ui.Label(known ? FormatBytes(slice.Bytes) : "…", 30, 700, line: 38));
                stack.AddChild(new PrismMeter(ui, slice.Bytes / (float)most));
            }
        }

        async Task RefreshOverview()
        {
            try
            {
                string data = _dataDirectory;
                var slices = await Task.Run(() =>
                {
                    var byKind = _database.Resources.UsageByKind();
                    StorageSlice Group(int index, params ResourceKind[] members)
                    {
                        var parts = byKind.Where(item => members.Contains(item.Kind)).ToArray();
                        return new StorageSlice(kinds[index].Name, parts.Sum(item => item.Bytes), parts.Sum(item => item.Files));
                    }
                    StorageSlice Whole(int index, string folder)
                    {
                        var (files, bytes) = FolderSize(Path.Combine(data, folder));
                        return new StorageSlice(kinds[index].Name, bytes, files);
                    }
                    var (cacheFiles, cacheBytes) = FolderSize(Path.Combine(data, "cache"));
                    var presentation = Whole(6, Path.Combine("cache", "presentation-v1"));
                    return new[]
                    {
                        Whole(0, "video-downloads"), Whole(1, "music-downloads"), Group(2, ResourceKind.Music),
                        Group(3, ResourceKind.Icon, ResourceKind.Logo, ResourceKind.Card, ResourceKind.Background, ResourceKind.Screenshot),
                        Group(4, ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine, ResourceKind.Interior, ResourceKind.FullCover),
                        Group(5, ResourceKind.Disc, ResourceKind.Manual, ResourceKind.Booklet), presentation,
                        new StorageSlice(kinds[7].Name, Math.Max(0, cacheBytes - presentation.Bytes), Math.Max(0, cacheFiles - presentation.Files))
                    };
                });
                if (!IsInstanceValid(blocks) || !blocks.IsInsideTree())
                    return;
                ShowBlocks(slices, known: true);
                long bytes = slices.Sum(slice => slice.Bytes);
                int files = slices.Sum(slice => slice.Files);
                total.Text = files == 1 ? T($"{FormatBytes(bytes)} en 1 archivo", $"{FormatBytes(bytes)} in 1 file") : T($"{FormatBytes(bytes)} en {files:N0} archivos", $"{FormatBytes(bytes)} in {files:N0} files");
            }
            catch (Exception error)
            {
                GD.PushWarning($"Storage overview unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(total) && total.IsInsideTree())
                    total.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
            }
        }

        async Task RefreshCache(bool clear = false)
        {
            clearCache.Disabled = true;
            try
            {
                var cache = _database.Presentation;
                var usage = await Task.Run(() =>
                {
                    if (clear)
                        cache.Clear();
                    return cache.Inspect();
                });
                if (!IsInstanceValid(cacheRow) || !cacheRow.IsInsideTree())
                    return;
                cacheRow.About = T($"{FormatBytes(usage.Bytes)}. Se vuelve a crear sola", $"{FormatBytes(usage.Bytes)}. It is made again on its own");
                if (clear)
                    _ = RefreshOverview();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Presentation cache maintenance unavailable ({error.GetType().Name}).");
                if (IsInstanceValid(cacheRow) && cacheRow.IsInsideTree())
                    cacheRow.About = T("No se pudo acceder a ella.", "It could not be accessed.");
            }
            finally
            {
                if (IsInstanceValid(clearCache) && clearCache.IsInsideTree())
                    clearCache.Disabled = false;
            }
        }

        async Task RefreshStorage(string message = "")
        {
            int current = ++request;
            string? filterPlatform = platform.Selected > 0 ? platforms[platform.Selected - 1] : null;
            ResourceKind? filterKind = kind.Selected > 0 ? ResourceKinds[kind.Selected - 1] : null;
            status.Text = T("Calculando…", "Calculating…");
            clean.Disabled = true;
            if (message.Length > 0)
                note.Text = message;
            try
            {
                var (usage, found) = await Task.Run(() => (_database.Resources.Usage(platform: filterPlatform, kind: filterKind), _database.Resources.Largest(400)));
                if (!IsInstanceValid(status) || !status.IsInsideTree() || current != request)
                    return;
                status.Text = FormatUsage(usage);
                clean.Disabled = false;
                string? key = filterPlatform is null ? null : LibraryStoreKey(filterPlatform);
                var items = found.Where(item => (key is null || LibraryStoreKey(item.Platform) == key) && (filterKind is null || item.Kind == filterKind)).Take(30).ToArray();
                ShowLargest(items);
                if (message.Length > 0)
                    _ = RefreshOverview();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Storage calculation failed ({error.GetType().Name}).");
                if (IsInstanceValid(status) && status.IsInsideTree() && current == request)
                {
                    status.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
                    clean.Disabled = false;
                }
            }
        }

        void ShowLargest(IReadOnlyList<LargeResource> items)
        {
            bool held = shown.Any(row => IsInstanceValid(row) && row.HasFocus());
            Empty(largest);
            shown.Clear();
            if (items.Count == 0)
                largest.AddChild(ui.Note("info", T("No hay recursos guardados con estos filtros.", "No stored resources with these filters.")));
            long most = Math.Max(1, items.Count > 0 ? items.Max(item => item.Bytes) : 1);
            foreach (var item in items)
            {
                string about = $"{ResourceName(item.Kind)} · {item.Platform}" + (item.Games > 1 ? T($" · compartido por {item.Games} juegos", $" · shared by {item.Games} games") : "");
                var row = new PrismLine(ui, "StorageLargest" + shown.Count, null, item.Game, about, 68, 19);
                row.AccessibilityName = $"{item.Game}, {about}, {FormatBytes(item.Bytes)}";
                var cover = GamePicture(ui, item.GameId, 52, 52, 9, 128);
                row.Line.AddChild(cover);
                row.Line.MoveChild(cover, 0);
                var meter = new PrismMeter(ui, item.Bytes / (float)most) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
                meter.CustomMinimumSize = ui.V(170, 10);
                row.Line.AddChild(meter);
                var size = ui.Label(FormatBytes(item.Bytes), 19, 700, align: HorizontalAlignment.Right);
                size.CustomMinimumSize = ui.V(104, 0);
                row.Line.AddChild(size);
                row.Line.AddChild(ui.Icon("chevron", 22, ui.Main));
                row.Pressed += () =>
                {
                    if (_library.ListAll(active.Id).FirstOrDefault(game => game.Id == item.GameId) is not { } game)
                        return;
                    ShowMetadata(active, game, () => ShowStorage(active));
                    _detailsSelectTab?.Invoke("Resources");
                };
                largest.AddChild(row);
                shown.Add(row);
            }
            Wire();
            if (held)
                (shown.FirstOrDefault() ?? platform).GrabFocus();
        }
    }
}

/// <summary>A bar that fills as much as its part of the largest one.</summary>
public sealed partial class PrismMeter : Control
{
    private readonly PrismUi _ui;
    private float _part;

    public PrismMeter(PrismUi ui, float part)
    {
        (_ui, _part) = (ui, part);
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = ui.V(0, 10);
    }

    public float Part { get => _part; set { _part = value; QueueRedraw(); } }

    public override void _Draw()
    {
        float radius = Size.Y / 2 / Math.Max(0.01f, _ui.K);
        DrawStyleBox(_ui.Box(_ui.Picked, radius), new Rect2(Vector2.Zero, Size));
        if (_part > 0)
            DrawStyleBox(_ui.Box(_ui.Bar, radius), new Rect2(0, 0, Math.Max(Size.Y, Size.X * Math.Clamp(_part, 0, 1)), Size.Y));
    }
}
