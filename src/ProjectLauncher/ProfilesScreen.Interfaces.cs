using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private VBoxContainer? _interfaceBrowser;
    private bool _interfaceShortcut;
    private Action<Control?>? _viewOptions;

    private void ShowStartupInterface(LauncherProfile profile) => ShowInterface(profile, profile.Settings.StartupInterface);

    private void ShowInterface(LauncherProfile profile, LauncherInterface type)
    {
        switch (type)
        {
            case LauncherInterface.Grid: _gridEditing = false; ShowGrid(profile); break;
            case LauncherInterface.Shelf: ShowShelf(profile); break;
            case LauncherInterface.Xmb: ShowXmb(profile); break;
            case LauncherInterface.Panel: ShowPanel(profile); break;
            case LauncherInterface.Wii: ShowWii(profile); break;
            case LauncherInterface.Spiral: ShowSpiral(profile); break;
            default: ShowConsole(profile, type); break;
        }
    }

    /// <summary>
    /// The stored version of a profile: interfaces rebuilt from a saved way back (after a game, a full screen or a
    /// change of settings in the menu) use the current settings, not the ones they were first built with.
    /// </summary>
    private LauncherProfile FreshProfile(LauncherProfile profile) =>
        _store.GetActiveProfile() is { } active && active.Id == profile.Id ? active : profile;

    /// <summary>
    /// The interfaces as they are, with example games when there are none (look «Vitrina» of the canvas approved 2026-12-24):
    /// one tab for each, the interface alive under them and, when it can be chosen from here, the button that does it.
    /// </summary>
    /// <param name="use">Takes the interface on show; null when there is nothing to choose.</param>
    private void ShowInterfacePreview(LauncherInterface type, LauncherProfile? profile, DisplayPreferences display, Button opener, Action<LauncherInterface>? use = null)
    {
        string title = T("Vista previa", "Preview");
        var (window, ui, column) = CreatePrismBox(type + "Preview", title, opener, 1300, 940, heading: false);
        RetireActions(window);
        ((StyleBoxFlat)column.GetParent<PanelContainer>().GetThemeStylebox("panel")).ContentMarginTop = ui.Px(26);
        column.AddThemeConstantOverride("separation", ui.Pi(18));
        var tabs = ui.Row(10, "InterfacePreviewTabs");
        var close = BoxHeading(ui, column, title, window.Dialog, tabs);
        Action<LauncherInterface> go = _ => { };
        var chips = new List<(LauncherInterface Type, Button Chip)>();
        foreach (var each in Interfaces)
        {
            var chip = IconChip(ui, $"InterfacePreview{each}", InterfaceName(each), "interfaces", each == type, 54);
            chip.Pressed += () => go(each);
            tabs.AddChild(chip);
            chips.Add((each, chip));
        }
        var frame = new PanelContainer { Name = "InterfacePreviewFrame", ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill, Theme = AppearanceTheme(display, _uiScale) };
        frame.AddThemeStyleboxOverride("panel", ui.Box(ui.Well, 18));
        frame.CustomMinimumSize = ui.V(0, 300);
        column.AddChild(frame);
        var foot = ui.Row(16);
        column.AddChild(foot);
        var about = ui.Two("", T("Muévete por ella como si ya la usaras", "Move around it as if you were already using it"), 22);
        foot.AddChild(about);
        Button? take = null;
        LauncherInterface shown = type;
        if (use is not null)
        {
            take = ui.Button("InterfacePreviewUse", T("Usar esta interfaz", "Use this interface"), "check", PrismButton.Main);
            take.Pressed += () =>
            {
                window.Dialog.Hide();
                use(shown);
            };
            foot.AddChild(take);
        }
        SetFocusRows(null, [.. new IEnumerable<Control?>[] { [.. chips.Select(chip => chip.Chip), close] }, take is null ? [] : [take]]);
        window.Dialog.WindowInput += input =>
        {
            int step = PairStep(input);
            if (step == 0)
                return;
            window.Dialog.SetInputAsHandled();
            int at = chips.FindIndex(chip => chip.Type == shown);
            Show(chips[(at + step + chips.Count) % chips.Count].Type);
        };
        go = Show;
        var first = Build(type);
        OpenFullScreenWindow(window.Dialog, first ?? close);

        void Show(LauncherInterface next)
        {
            if (next == shown)
                return;
            (Build(next) ?? close).GrabFocus();
        }

        Control? Build(LauncherInterface next)
        {
            shown = next;
            foreach (var (each, chip) in chips)
                ui.MarkChip(chip, each == next);
            about.GetChild<Label>(0).Text = InterfaceName(next);
            Empty(frame);
            var browser = new VBoxContainer { Name = "InterfacePreviewBody" };
            frame.AddChild(browser);
            return next switch
            {
                LauncherInterface.Shelf => BuildShelf(browser, profile, display, preview: true),
                LauncherInterface.Xmb => BuildXmb(browser, profile, display, preview: true),
                LauncherInterface.Panel => BuildPanel(browser, profile, display, preview: true),
                LauncherInterface.Wii => BuildWii(browser, profile, display, preview: true),
                LauncherInterface.Spiral => BuildSpiral(browser, profile, display, preview: true),
                _ when next.IsConsole() => BuildConsole(browser, next, profile, display, preview: true),
                _ => BuildGrid(browser, profile, preview: true)
            };
        }
    }

    private int _previewWrites;

    /// <param name="slot">The disc whose label is wanted (R7); a disc without its own uses disc 1's.</param>
    private ImageTexture? LoadPresentationArt(long game, ResourceKind kind, int slot = 0)
    {
        using var image = LoadPresentationImage(game, kind, kind == ResourceKind.Icon ? 192 : CurrentGraphics.TextureMax, slot);
        return image is null ? null : ImageTexture.CreateFromImage(image);
    }

    private void QueuePreviewWrite(PresentationCache cache, PresentationSource source, int limit, int generation, Image resized)
    {
        if (Interlocked.Increment(ref _previewWrites) > 2)
        {
            Interlocked.Decrement(ref _previewWrites);
            return;
        }
        var copy = new Image();
        copy.CopyFrom(resized);
        _ = Task.Run(() =>
        {
            using (copy)
            {
                try { cache.Write(source, limit, copy.SavePngToBuffer(), generation); }
                catch (Exception error) { GD.PushWarning($"Image cache write unavailable ({error.GetType().Name})."); }
                finally { Interlocked.Decrement(ref _previewWrites); }
            }
        });
    }

    private static Image? DecodePresentationImage(PresentationImage stored)
    {
        var image = new Image();
        Error decoded = stored.Extension switch
        {
            ".png" => image.LoadPngFromBuffer(stored.Bytes),
            ".webp" => image.LoadWebpFromBuffer(stored.Bytes),
            ".bmp" => image.LoadBmpFromBuffer(stored.Bytes),
            _ => image.LoadJpgFromBuffer(stored.Bytes)
        };
        if (decoded == Error.Ok && !image.IsEmpty())
            return image;
        image.Dispose();
        return null;
    }
}
