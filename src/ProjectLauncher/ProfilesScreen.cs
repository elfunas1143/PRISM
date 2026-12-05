using Godot;
using ProjectLauncher.Core;
using System.Globalization;
using System.IO;

public partial class ProfilesScreen : CenterContainer
{
    private static readonly LauncherInterface[] Interfaces = [LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb];
    private static readonly LauncherLanguage[] Languages = [LauncherLanguage.Spanish, LauncherLanguage.English];

    private readonly VBoxContainer _content = new() { CustomMinimumSize = new Vector2(440, 0) };
    private ProfileStore _store = null!;
    private LibraryStore _library = null!;
    private LauncherLanguage _language = ProfileSettings.DetectLanguage(CultureInfo.CurrentUICulture);
    private Action? _back;

    public override void _UnhandledInput(InputEvent input)
    {
        if (_back is null || !input.IsActionPressed("ui_cancel"))
            return;
        GetViewport().SetInputAsHandled();
        _back();
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!DisplayServer.GetName().Equals("headless", StringComparison.Ordinal))
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);

        AddChild(_content);
        try
        {
            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")
                ?? Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "data");
            var database = new LauncherDatabase(Path.Combine(directory, "launcher.sqlite"));
            _store = database.Profiles;
            _library = database.Library;
            var active = _store.GetActiveProfile();
            if (active is null)
                ShowEditor();
            else
                ShowProfiles(active);

            if (OS.GetCmdlineUserArgs().Contains("--controller-smoke") && active is null
                && System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA") is not null
                && Path.GetFileName(directory).StartsWith("controller-test-", StringComparison.Ordinal))
                _ = RunControllerSmoke();

            if (OS.GetCmdlineUserArgs().Contains("--startup-smoke"))
            {
                GD.Print("PROJECT_LAUNCHER_STARTUP_OK");
                GetTree().Quit();
            }
        }
        catch (UnsupportedSchemaException)
        {
            _content.AddChild(new Label { Text = T("Estos datos requieren una versión más reciente.", "This data requires a newer version.") });
            AddExit();
        }
        catch (Exception error)
        {
            GD.PushError($"Profile initialization failed ({error.GetType().Name}).");
            _content.AddChild(new Label { Text = T("No se pudieron abrir los datos locales.", "Could not open local data.") });
            AddExit();
        }
    }

    private void ShowProfiles(LauncherProfile active)
    {
        _language = active.Settings.Language;
        _back = null;
        ClearScreen();
        var title = new Label { Text = T("Perfiles locales", "Local profiles") };
        title.AddThemeFontSizeOverride("font_size", 28);
        _content.AddChild(title);
        _content.AddChild(new Label { Text = T("Perfil activo", "Active profile") });
        var picker = new OptionButton();
        foreach (var profile in _store.ListProfiles())
        {
            picker.AddItem(profile.Name);
            int index = picker.ItemCount - 1;
            picker.SetItemMetadata(index, profile.Id);
            if (profile.Id == active.Id)
                picker.Select(index);
        }

        _content.AddChild(picker);
        _content.AddChild(new Label { Text = T("Interfaz de inicio guardada", "Saved startup interface") + " · " + InterfaceName(active.Settings.StartupInterface) });
        var errorLabel = new Label();
        picker.ItemSelected += index =>
        {
            try
            {
                _store.Activate(picker.GetItemMetadata((int)index).AsInt64());
                ShowProfiles(_store.GetActiveProfile()!);
            }
            catch (Exception error)
            {
                GD.PushError($"Profile activation failed ({error.GetType().Name}).");
                errorLabel.Text = T("No se pudo cambiar de perfil.", "Could not switch profiles.");
                picker.Select(Enumerable.Range(0, picker.ItemCount).First(i => picker.GetItemMetadata(i).AsInt64() == active.Id));
            }
        };
        AddButton(T("Biblioteca de juegos", "Game library"), () => ShowLibrary(active));
        AddButton(T("Nuevo perfil", "New profile"), () => ShowEditor(previous: active));
        AddButton(T("Ajustes del perfil", "Profile settings"), () => ShowEditor(editing: active, previous: active));
        _content.AddChild(errorLabel);
        AddExit();
        picker.GrabFocus();
    }

    private void ShowEditor(LauncherProfile? editing = null, LauncherProfile? previous = null)
    {
        ClearScreen();
        var settings = editing?.Settings ?? new ProfileSettings(_language, LauncherInterface.Grid, LauncherInterface.Grid);
        _language = settings.Language;
        var title = new Label();
        title.AddThemeFontSizeOverride("font_size", 28);
        var languageLabel = new Label();
        var languagePicker = new OptionButton();
        languagePicker.AddItem("Español");
        languagePicker.AddItem("English");
        languagePicker.Select(System.Array.IndexOf(Languages, _language));
        var name = new LineEdit { MaxLength = 64, Text = editing?.Name ?? "", Editable = editing is null };
        var keyboard = editing is null ? TextEntry.KeyboardButton(name, () => _language == LauncherLanguage.Spanish) : null;
        var interfaceLabel = new Label();
        var startupLabel = new Label();
        var startup = new OptionButton();
        var startupChoice = settings.StartupInterface;
        var checks = Interfaces.Select(value => new CheckBox { ButtonPressed = settings.Interfaces.HasFlag(value) }).ToArray();
        var status = new Label();
        var save = new Button();
        var back = new Button { Visible = previous is not null };

        _content.AddChild(title);
        _content.AddChild(languageLabel);
        _content.AddChild(languagePicker);
        _content.AddChild(name);
        if (keyboard is not null)
            _content.AddChild(keyboard);
        _content.AddChild(interfaceLabel);
        foreach (var check in checks)
            _content.AddChild(check);
        _content.AddChild(startupLabel);
        _content.AddChild(startup);
        _content.AddChild(status);
        _content.AddChild(save);
        _content.AddChild(back);
        var exit = AddExit();

        void RefreshText()
        {
            title.Text = editing is null ? T("Configura tu perfil", "Set up your profile") : T("Ajustes del perfil", "Profile settings");
            languageLabel.Text = T("Idioma", "Language");
            name.PlaceholderText = T("Nombre del perfil", "Profile name");
            if (keyboard is not null)
                TextEntry.UpdateLabel(keyboard, _language == LauncherLanguage.Spanish);
            interfaceLabel.Text = T("Interfaces habilitadas", "Enabled interfaces");
            startupLabel.Text = T("Interfaz de inicio", "Startup interface");
            save.Text = T("Guardar perfil", "Save profile");
            back.Text = T("Volver", "Back");
            exit.Text = T("Salir", "Exit");
            startup.Clear();
            for (int index = 0; index < Interfaces.Length; index++)
            {
                checks[index].Text = InterfaceName(Interfaces[index]);
                if (!checks[index].ButtonPressed)
                    continue;

                int id = (int)Interfaces[index];
                startup.AddItem(InterfaceName(Interfaces[index]), id);
                if (Interfaces[index] == startupChoice)
                    startup.Select(startup.ItemCount - 1);
            }

            if (startup.ItemCount > 0)
            {
                if (startup.Selected < 0)
                    startup.Select(0);
                startupChoice = (LauncherInterface)startup.GetSelectedId();
            }
            startup.Disabled = startup.ItemCount == 0;
            save.Disabled = startup.Disabled;
            status.Text = startup.Disabled ? T("Activa al menos una interfaz.", "Enable at least one interface.") : "";
        }

        languagePicker.ItemSelected += index =>
        {
            _language = Languages[index];
            RefreshText();
        };
        startup.ItemSelected += _ => startupChoice = (LauncherInterface)startup.GetSelectedId();
        foreach (var check in checks)
            check.Toggled += _ => RefreshText();
        _back = previous is null ? null : () => ShowProfiles(previous);
        back.Pressed += () => _back?.Invoke();
        save.Pressed += () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                status.Text = T("Escribe un nombre para el perfil.", "Enter a profile name.");
                name.GrabFocus();
                return;
            }

            LauncherInterface enabled = 0;
            for (int index = 0; index < Interfaces.Length; index++)
            {
                if (checks[index].ButtonPressed)
                    enabled |= Interfaces[index];
            }

            try
            {
                var updated = new ProfileSettings(_language, enabled, startupChoice);
                if (editing is null)
                    _store.CreateAndActivate(name.Text, updated);
                else
                    _store.UpdateSettings(editing.Id, updated);
                ShowProfiles(_store.GetActiveProfile()!);
            }
            catch (Exception error)
            {
                GD.PushError($"Profile save failed ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar el perfil.", "Could not save the profile.");
            }
        };

        RefreshText();
        languagePicker.GrabFocus();
    }

    private void ClearScreen()
    {
        foreach (Node child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }
    }

    private Button AddExit() => AddButton(T("Salir", "Exit"), () => GetTree().Quit());

    private Button AddButton(string title, Action click)
    {
        var button = new Button { Text = title };
        button.Pressed += click;
        _content.AddChild(button);
        return button;
    }

    private string T(string spanish, string english) => _language == LauncherLanguage.Spanish ? spanish : english;

    private string InterfaceName(LauncherInterface value) => value switch
    {
        LauncherInterface.Grid => T("Cuadrícula", "Grid"),
        LauncherInterface.Shelf => T("Librero", "Shelf"),
        LauncherInterface.Xmb => "XMB",
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };
}
