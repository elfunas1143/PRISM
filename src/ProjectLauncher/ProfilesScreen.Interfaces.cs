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
        }
    }

    private void ShowInterfaceSelector(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, open, cancel) = CreatePreferencesDialog("InterfaceSelector",
            T("Cambiar de interfaz", "Switch interface"), opener);
        open.Text = T("Abrir", "Open");
        var choices = new OptionButton();
        foreach (var choice in Interfaces.Where(choice => profile.Settings.Interfaces.HasFlag(choice)))
            choices.AddItem(InterfaceName(choice), (int)choice);
        choices.Select(0);
        body.AddChild(choices);
        open.Pressed += () =>
        {
            var selected = (LauncherInterface)choices.GetSelectedId();
            dialog.Hide();
            ShowInterface(profile, selected);
        };
        SetPreferencesFocus(open, cancel, choices);
        OpenPreferencesDialog(dialog, new Vector2I(450, 240), choices);
    }

    private VBoxContainer BeginInterface(LauncherProfile active, string name)
    {
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        ClearScreen();
        _back = () => ShowProfiles(active);
        _interfaceShortcut = true;
        _form.Hide();
        var browser = new VBoxContainer { Name = name };
        _interfaceBrowser = browser;
        AddChild(browser);
        RefreshFormSize();
        return browser;
    }

    private (HBoxContainer Tools, Button Library, Button Details) AddInterfaceToolbar(VBoxContainer browser, LauncherProfile active, LauncherInterface type)
    {
        var tools = new HBoxContainer();
        // The heading gives way first in narrow windows, so the toolbar never widens the interface.
        var heading = new Label { Text = InterfaceName(type), SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        tools.AddChild(heading);
        var library = new Button { Text = T("Biblioteca", "Library") };
        tools.AddChild(library);
        var menu = new Button { Text = T("Menú", "Menu") };
        menu.Pressed += () => ShowProfiles(active);
        tools.AddChild(menu);
        // Confirm launches the selected game, so its details have their own entry point.
        var details = new Button { Name = "InterfaceDetails", Text = T("Ficha", "Details") };
        tools.AddChild(details);
        // The music section is reachable from every interface, and from anywhere with the quick menu.
        // A compact symbol keeps the toolbar within small windows; the name is spoken and shown as a tooltip.
        var music = new Button { Name = "InterfaceMusic", Text = "♪", TooltipText = T($"Música ({ShortcutHint(ShortcutAction.Music)}: menú rápido)", $"Music ({ShortcutHint(ShortcutAction.Music)}: quick menu)"),
            AccessibilityName = T("Música", "Music") };
        music.Pressed += () => ShowMusic(active, () => ShowInterface(active, type));
        tools.AddChild(music);
        var universal = new Button { Name = "InterfaceUniversal", Text = "☰", TooltipText = T($"Menú universal ({ShortcutHint(ShortcutAction.Universal)})", $"Universal menu ({ShortcutHint(ShortcutAction.Universal)})"),
            AccessibilityName = T("Menú universal", "Universal menu") };
        universal.Pressed += () => ShowUniversalMenu(active, universal);
        tools.AddChild(universal);
        browser.AddChild(tools);
        return (tools, library, details);
    }

    private void ConnectInterfaceToolbar(HBoxContainer tools, Control surface)
    {
        var buttons = tools.GetChildren().OfType<Button>().ToArray();
        for (int index = 0; index < buttons.Length; index++)
        {
            var button = buttons[index];
            button.FocusNeighborBottom = button.GetPathTo(surface);
            button.FocusNeighborLeft = button.GetPathTo(buttons[Math.Max(0, index - 1)]);
            button.FocusNeighborRight = button.GetPathTo(buttons[Math.Min(buttons.Length - 1, index + 1)]);
        }
        surface.FocusPrevious = surface.GetPathTo(buttons[^1]);
        surface.FocusNext = surface.GetPathTo(buttons[0]);
        _viewOptions = _ =>
        {
            if (surface.HasFocus())
                buttons[0].GrabFocus();
            else
                surface.GrabFocus();
        };
    }

    private string ToolbarShortcut() => ShortcutHint(ShortcutAction.ViewOptions);

    private void ScheduleInterfaceTutorial(LauncherProfile active, LauncherInterface type, Control browser, Control opener, string name, string instructions)
    {
        if (_store.HasCompletedTutorial(active.Id, type))
            return;
        Callable.From(() =>
        {
            if (_interfaceBrowser == browser)
                ShowInterfaceTutorial(active, type, opener, name, instructions);
        }).CallDeferred();
    }

    private void ShowInterfaceTutorial(LauncherProfile active, LauncherInterface type, Control opener, string name, string instructions)
    {
        var (dialog, body, finish, later) = CreatePreferencesDialog(name,
            T($"Primer uso de {InterfaceName(type)}", $"Getting started with {InterfaceName(type)}"), opener);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = instructions
        });
        later.Text = T("Más tarde", "Later");
        finish.Text = T("Entendido", "Got it");
        finish.Pressed += () =>
        {
            _store.CompleteTutorial(active.Id, type);
            dialog.Hide();
        };
        SetPreferencesFocus(finish, later);
        OpenPreferencesDialog(dialog, new Vector2I(500, 270), finish);
    }

    private void ShowInterfacePreview(LauncherInterface type, LauncherProfile? profile, DisplayPreferences display, Button opener)
    {
        var (dialog, body, close, cancel) = CreatePreferencesDialog(type + "Preview",
            T($"Vista previa de {InterfaceName(type)}", $"{InterfaceName(type)} preview"), opener);
        dialog.Theme = AppearanceTheme(display);
        var browser = new VBoxContainer { CustomMinimumSize = new Vector2(0, Mathf.Clamp(GetWindow().Size.Y - 150, 174, 440)) };
        body.AddChild(browser);
        Control? firstFocus = type switch
        {
            LauncherInterface.Shelf => BuildShelf(browser, profile, display, preview: true),
            LauncherInterface.Xmb => BuildXmb(browser, profile, display, preview: true),
            _ => BuildGrid(browser, profile, preview: true)
        };
        cancel.Hide();
        close.Text = T("Cerrar", "Close");
        close.Pressed += dialog.Hide;
        OpenPreferencesDialog(dialog, new Vector2I(860, 570), firstFocus ?? close);
    }

    private int _previewWrites;

    private ImageTexture? LoadPresentationArt(long game, ResourceKind kind)
    {
        try
        {
            if (_database.Resources.FindPresentationSource(game, kind) is not { } source)
                return null;
            var cache = _database.Presentation;
            int limit = kind == ResourceKind.Icon ? 192 : 1920;
            int generation = cache.Generation;
            if (cache.Read(source, limit) is { } cached)
            {
                using var preview = DecodePresentationImage(new PresentationImage(".png", cached));
                if (preview is not null && Math.Max(preview.GetWidth(), preview.GetHeight()) == limit)
                    return ImageTexture.CreateFromImage(preview);
            }
            if (_database.Resources.ReadPresentationSource(source) is not { } stored)
                return null;
            using var image = DecodePresentationImage(stored);
            if (image is null)
                return null;
            int longest = Math.Max(image.GetWidth(), image.GetHeight());
            if (longest <= limit)
                return ImageTexture.CreateFromImage(image);
            image.Resize(Math.Max(1, image.GetWidth() * limit / longest), Math.Max(1, image.GetHeight() * limit / longest), Image.Interpolation.Bilinear);
            QueuePreviewWrite(cache, source, limit, generation, image);
            return ImageTexture.CreateFromImage(image);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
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
