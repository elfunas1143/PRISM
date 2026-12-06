using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private VBoxContainer? _interfaceBrowser;
    private bool _interfaceShortcut;

    private static bool InterfaceAvailable(LauncherInterface type) => type is LauncherInterface.Grid or LauncherInterface.Xmb;

    private void ShowStartupInterface(LauncherProfile profile)
    {
        if (InterfaceAvailable(profile.Settings.StartupInterface))
            ShowInterface(profile, profile.Settings.StartupInterface);
        else
            ShowProfiles(profile);
    }

    private void ShowInterface(LauncherProfile profile, LauncherInterface type)
    {
        if (type == LauncherInterface.Xmb)
            ShowXmb(profile);
        else
            ShowGrid(profile);
    }

    private void ShowInterfaceSelector(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, open, cancel) = CreatePreferencesDialog("InterfaceSelector",
            T("Cambiar de interfaz", "Switch interface"), opener);
        open.Text = T("Abrir", "Open");
        var choices = new OptionButton();
        foreach (var choice in Interfaces.Where(choice => profile.Settings.Interfaces.HasFlag(choice)))
        {
            bool available = InterfaceAvailable(choice);
            choices.AddItem(InterfaceName(choice) + (available ? "" : T(" · Pendiente", " · Pending")), (int)choice);
            choices.SetItemDisabled(choices.ItemCount - 1, !available);
            if (available && (choices.Selected < 0 || choices.IsItemDisabled(choices.Selected)))
                choices.Select(choices.ItemCount - 1);
        }
        bool canOpen = Interfaces.Any(type => InterfaceAvailable(type) && profile.Settings.Interfaces.HasFlag(type));
        open.Disabled = choices.Disabled = !canOpen;
        body.AddChild(choices);
        open.Pressed += () =>
        {
            var selected = (LauncherInterface)choices.GetSelectedId();
            dialog.Hide();
            ShowInterface(profile, selected);
        };
        SetPreferencesFocus(open, cancel, choices);
        OpenPreferencesDialog(dialog, new Vector2I(450, 240), canOpen ? choices : cancel);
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

    private (HBoxContainer Tools, Button Library) AddInterfaceToolbar(VBoxContainer browser, LauncherProfile active, LauncherInterface type)
    {
        var tools = new HBoxContainer();
        var heading = new Label { Text = InterfaceName(type), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        tools.AddChild(heading);
        var library = new Button { Text = T("Biblioteca", "Library") };
        library.Pressed += () => ShowLibrary(active);
        tools.AddChild(library);
        var menu = new Button { Text = T("Menú", "Menu") };
        menu.Pressed += () => ShowProfiles(active);
        tools.AddChild(menu);
        browser.AddChild(tools);
        return (tools, library);
    }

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
        Control? firstFocus = type == LauncherInterface.Xmb
            ? BuildXmb(browser, profile, display, preview: true)
            : BuildGrid(browser, profile, preview: true);
        cancel.Hide();
        close.Text = T("Cerrar", "Close");
        close.Pressed += dialog.Hide;
        OpenPreferencesDialog(dialog, new Vector2I(860, 570), firstFocus ?? close);
    }

    private ImageTexture? LoadPresentationArt(long game, ResourceKind kind)
    {
        try
        {
            if (_database.Resources.ReadPresentationImage(game, kind) is not { } stored)
                return null;
            using var image = new Image();
            Error decoded = stored.Extension switch
            {
                ".png" => image.LoadPngFromBuffer(stored.Bytes),
                ".webp" => image.LoadWebpFromBuffer(stored.Bytes),
                ".bmp" => image.LoadBmpFromBuffer(stored.Bytes),
                _ => image.LoadJpgFromBuffer(stored.Bytes)
            };
            if (decoded != Error.Ok || image.IsEmpty())
                return null;
            int limit = kind == ResourceKind.Icon ? 192 : 1920;
            int longest = Math.Max(image.GetWidth(), image.GetHeight());
            if (longest > limit)
                image.Resize(Math.Max(1, image.GetWidth() * limit / longest), Math.Max(1, image.GetHeight() * limit / longest), Image.Interpolation.Bilinear);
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
}
