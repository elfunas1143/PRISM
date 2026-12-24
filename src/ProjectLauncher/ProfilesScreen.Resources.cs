using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    // The booklet, the full cover and the inside are no longer resources to choose (user's decisions, 2026-12-12): the
    // digital booklet prints the front cover, and the front and back tabs cut their side out of the full covers found.
    // Stored ones are still counted, shown and, for a full cover, split.
    private static readonly ResourceKind[] ResourceKinds = [.. Enum.GetValues<ResourceKind>().Where(kind => kind is not (ResourceKind.Booklet or ResourceKind.FullCover or ResourceKind.Interior))];
    /// <summary>The kinds the launcher looks for by itself: it no longer downloads screenshots.</summary>
    private static readonly ResourceKind[] WizardKinds = [.. ResourceKinds.Where(kind => kind != ResourceKind.Screenshot)];

    /// <summary>The resources of a game: the tab «Recursos» of its details since 2026-12-24 (before, a page of its own).</summary>
    private void ShowResources(LauncherProfile active, GameEntry game, Action returnToLibrary, ResourceKind? select = null) =>
        ShowMetadata(active, game, returnToLibrary, "Resources", select);

    /// <summary>Files and bytes under a folder, without following links.</summary>
    private static (int Files, long Bytes) FolderSize(string folder)
    {
        int files = 0;
        long bytes = 0;
        if (!Directory.Exists(folder))
            return (0, 0);
        var pending = new Stack<DirectoryInfo>([new DirectoryInfo(folder)]);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            try
            {
                foreach (var entry in directory.EnumerateFileSystemInfos())
                {
                    if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        continue;
                    if (entry is DirectoryInfo child)
                        pending.Push(child);
                    else if (entry is FileInfo file)
                    {
                        files++;
                        bytes += file.Length;
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return (files, bytes);
    }

    private void ShowResourcePreferences(LauncherProfile? profile, LauncherInterface interfaces,
        ResourcePreferences initial, Action<ResourcePreferences> save, Button opener)
    {
        var (dialog, content, apply, cancel) = CreatePreferencesDialog("ResourcePreferencesDialog",
            T("Recursos y descargas", "Resources and downloads"), opener);
        var mode = new OptionButton();
        mode.AddItem(T("Bajo demanda", "On demand"));
        mode.AddItem(T("Descarga anticipada", "Prefetch"));
        mode.Select((int)initial.Mode);
        content.AddChild(new Label { Text = T("Modo de descarga", "Download mode") });
        content.AddChild(mode);
        content.AddChild(new Label { Text = T("Tipos para las interfaces elegidas", "Types for selected interfaces") });
        var grid = new GridContainer { Columns = 2 };
        content.AddChild(grid);
        CheckBox[] types = WizardKinds.Select(kind => new CheckBox
        {
            Text = ResourceName(kind),
            ButtonPressed = initial.Includes(kind),
            Disabled = !ResourceStore.Uses(interfaces, kind),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        }).ToArray();
        var summary = new Label { Name = "LocalStorageEstimate", Text = T("Calculando espacio local…", "Calculating local storage…"), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var queue = new Label { Name = "QueuedDownloadsEstimate", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        int estimate = 0;
        foreach (var type in types)
        {
            grid.AddChild(type);
            type.Toggled += enabled => { _ = RefreshEstimate(); };
        }
        content.AddChild(summary);
        content.AddChild(queue);
        apply.Pressed += () =>
        {
            save(Read());
            dialog.Hide();
        };
        SetPreferencesFocus(apply, cancel, [mode, .. types]);
        OpenPreferencesDialog(dialog, new Vector2I(610, 475), mode);
        _ = RefreshEstimate();

        ResourcePreferences Read()
        {
            // What is not listed stays as it was.
            int mask = initial.Kinds & ~WizardKinds.Sum(ResourcePreferences.Bit);
            for (int index = 0; index < WizardKinds.Length; index++)
            {
                if (types[index].ButtonPressed)
                    mask |= ResourcePreferences.Bit(WizardKinds[index]);
            }
            return new ResourcePreferences(mask, (ResourceDownloadMode)mode.Selected);
        }

        async Task RefreshEstimate()
        {
            int current = ++estimate;
            ResourcePreferences draft = Read();
            try
            {
                var (usage, remaining, unknown, count) = await Task.Run(() =>
                {
                    var usage = _database.Resources.Usage(interfaces, preferences: draft);
                    var pending = profile is null ? [] : _database.Downloads.List(profile)
                        .Where(item => draft.Allows(interfaces, item.Kind)).ToArray();
                    long remaining = pending.Sum(item => Math.Max(0, (item.TotalBytes ?? 0) - item.ReceivedBytes));
                    return (usage, remaining, pending.Count(item => item.TotalBytes is null), pending.Length);
                });
                if (IsInstanceValid(dialog) && dialog.Visible && current == estimate)
                {
                    summary.Text = T($"Espacio local: {FormatUsage(usage)}", $"Local storage: {FormatUsage(usage)}");
                    queue.Text = count == 0 ? T("Sin descargas en cola para esta selección.", "No queued downloads for this selection.")
                        : T($"Cola: {FormatBytes(remaining)} pendientes de tamaño conocido · Sin tamaño: {unknown}",
                            $"Queue: {FormatBytes(remaining)} remaining of known size · Unknown size: {unknown}");
                }
            }
            catch (Exception error)
            {
                GD.PushWarning($"Setup storage estimate failed ({error.GetType().Name}).");
                if (IsInstanceValid(dialog) && dialog.Visible && current == estimate)
                {
                    summary.Text = T("No se pudo calcular el almacenamiento.", "Could not calculate storage.");
                    queue.Text = "";
                }
            }
        }
    }

    /// <summary>A small centred confirmation in the universal style (R12: no longer a Godot dialog, P-R2-02).</summary>
    private void ConfirmDisabledResources(Action<bool> save, Button opener)
    {
        var window = CreateUniversalWindow("DisabledResourcesConfirm", T("Recursos desactivados", "Disabled resources"), opener);
        window.Body.AddChild(new Label
        {
            Name = "ConfirmMessage",
            Text = T("Puedes conservar los archivos o quitar solo las asociaciones que ningún perfil siga usando.",
                "Keep the files or remove only the associations that no profile still uses."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var keep = window.Apply;
        keep.Text = T("Conservar", "Keep");
        window.Cancel.Text = T("Volver", "Back");
        var remove = new Button { Name = "RemoveUnshared", Text = T("Quitar los no compartidos", "Remove unshared") };
        remove.AddThemeColorOverride("font_color", new Color("#ff8a80"));
        window.Actions.AddChild(remove);
        window.Actions.MoveChild(remove, 0);
        keep.Pressed += () =>
        {
            window.Dialog.Hide();
            save(false);
        };
        remove.Pressed += () =>
        {
            window.Dialog.Hide();
            save(true);
        };
        SetFocusCycle([keep, remove, window.Cancel]);
        foreach (var (button, left, right) in new[] { (remove, keep, window.Cancel), (window.Cancel, remove, keep), (keep, window.Cancel, remove) })
        {
            button.FocusNeighborLeft = button.GetPathTo(left);
            button.FocusNeighborRight = button.GetPathTo(right);
        }
        OpenPreferencesDialog(window.Dialog, new Vector2I(600, 220), keep);
    }

    private string FormatUsage(ResourceUsage usage)
    {
        string present = usage.UniqueFiles == 1 ? T("1 archivo único", "1 unique file")
            : T($"{usage.UniqueFiles} archivos únicos", $"{usage.UniqueFiles} unique files");
        string missing = usage.MissingFiles == 1 ? T("1 archivo ausente", "1 missing file")
            : T($"{usage.MissingFiles} archivos ausentes", $"{usage.MissingFiles} missing files");
        string occupied = FormatBytes(usage.Bytes - usage.CompressionSavings);
        if (usage.CompressionSavings > 0)
        {
            string saved = FormatBytes(usage.CompressionSavings);
            occupied = T($"{occupied} en disco ({saved} ahorrados)", $"{occupied} on disk ({saved} saved)");
        }
        return $"{occupied} · {present} · {missing}";
    }

    private static string FormatBytes(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1048576 => $"{bytes / 1024d:0.##} KiB",
        < 1073741824 => $"{bytes / 1048576d:0.##} MiB",
        _ => $"{bytes / 1073741824d:0.##} GiB"
    };

    private string ResourceName(ResourceKind kind) => kind switch
    {
        ResourceKind.Icon => T("Icono", "Icon"), ResourceKind.Logo => "Logo",
        ResourceKind.Card => T("Tarjeta", "Card"), ResourceKind.Background => T("Fondo", "Background"),
        ResourceKind.Screenshot => T("Captura", "Screenshot"), ResourceKind.Music => T("Música", "Music"),
        ResourceKind.FrontCover => T("Portada", "Front cover"), ResourceKind.BackCover => T("Contraportada", "Back cover"),
        ResourceKind.Spine => T("Lomo", "Spine"), ResourceKind.Interior => "Interior",
        ResourceKind.FullCover => T("Carátula completa", "Full cover"), ResourceKind.Disc => T("Disco o cartucho", "Disc or cartridge"),
        ResourceKind.Manual => "Manual", ResourceKind.Booklet => T("Folleto", "Booklet"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
