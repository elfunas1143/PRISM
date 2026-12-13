using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private const int PlatformUnused = 0;
    private const int PlatformUsed = 1;
    private const int PlatformDefault = 2;

    private void ShowEmulators(LauncherProfile active, string? notice = null)
    {
        ClearScreen();
        _back = () => ReturnToLauncher(active);
        AddHeading(T("Emuladores", "Emulators"));
        _content.AddChild(new Label
        {
            Text = T("Añade emuladores ya instalados. Cada plataforma puede tener varios y uno predeterminado. La configuración interna de cada emulador se hace desde el propio emulador.",
                "Add emulators that are already installed. Each platform can have several and one default. Each emulator's own settings are changed in the emulator itself."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        IReadOnlyList<Emulator> emulators;
        try
        {
            emulators = _database.Emulators.List();
        }
        catch (Exception error)
        {
            GD.PushWarning($"Emulators unavailable ({error.GetType().Name}).");
            emulators = [];
            notice = T("No se pudieron leer los emuladores.", "Could not read the emulators.");
        }
        if (emulators.Count == 0)
            _content.AddChild(new Label { Text = T("Todavía no hay emuladores.", "There are no emulators yet.") });
        Button? first = null;
        foreach (var emulator in emulators)
        {
            string platforms = string.Join(", ", emulator.Platforms.Select(platform =>
                platform.IsDefault ? platform.Platform + " ★" : platform.Platform));
            var button = AddButton($"{emulator.Name} · {platforms}", () => ShowEmulatorEditor(active, emulator));
            button.Name = "Emulator" + emulator.Id;
            button.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            first ??= button;
        }
        if (emulators.Count > 0)
            _content.AddChild(new Label { Text = T("★ Predeterminado de la plataforma", "★ Platform default") });
        var add = AddButton(T("Añadir emulador", "Add emulator"), () => ShowEmulatorEditor(active, null));
        if (notice is not null)
            _content.AddChild(new Label { Name = "EmulatorNotice", Text = notice, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        AddButton(T("Volver", "Back"), () => ReturnToLauncher(active));
        (first ?? add).GrabFocus();
    }

    private void ShowEmulatorEditor(LauncherProfile active, Emulator? existing)
    {
        ClearScreen();
        _back = () => ShowEmulators(active);
        AddHeading(existing is null ? T("Añadir emulador", "Add emulator") : T("Editar emulador", "Edit emulator"));
        // Ready-made profiles for the main emulator of each console with a 3D case: they fill the name, the arguments
        // and the platforms, so only the executable is left to choose.
        _content.AddChild(new Label { Text = T("Perfil", "Profile") });
        var profile = new OptionButton { Name = "EmulatorProfile", AccessibilityName = T("Perfil del emulador", "Emulator profile") };
        profile.AddItem(T("Personalizado", "Custom"), 0);
        for (int index = 0; index < RomPlatforms.Presets.Count; index++)
        {
            var preset = RomPlatforms.Presets[index];
            profile.AddItem($"{preset.Name} · {string.Join(", ", preset.Platforms)}", index + 1);
        }
        _content.AddChild(profile);
        var hint = new Label { Name = "EmulatorProfileHint", AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _content.AddChild(hint);
        var name = AddTextField(T("Nombre", "Name"), existing?.Name ?? "", 80);
        name.Name = "EmulatorName";
        var executable = AddTextField(T("Ejecutable del emulador (.exe)", "Emulator executable (.exe)"), existing?.Executable ?? "");
        executable.Name = "EmulatorExecutable";
        AddButton(T("Explorar…", "Browse…"), () => SelectPath(executable, GameSource.Windows, folder: false));
        var arguments = AddTextField(T("Argumentos", "Arguments"), existing?.Arguments ?? EmulatorStore.DefaultArguments, 1000);
        arguments.Name = "EmulatorArguments";
        _content.AddChild(new Label
        {
            Text = T("{rom} es la ruta completa del juego, {romdir} su carpeta y {romname} su nombre sin extensión. Usa comillas para agrupar texto con espacios.",
                "{rom} is the game's full path, {romdir} its folder and {romname} its name without extension. Use quotes to group text with spaces."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        _content.AddChild(new Label { Text = T("Plataformas", "Platforms") });
        var known = _library.ListPlatforms().Where(platform => !platform.Equals("Windows", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var console in RomPlatforms.All)
        {
            if (!known.Any(item => LibraryStoreKey(item) == LibraryStoreKey(console.Name)))
                known.Add(console.Name);
        }
        foreach (var platform in existing?.Platforms ?? [])
        {
            if (!known.Any(item => LibraryStoreKey(item) == LibraryStoreKey(platform.Platform)))
                known.Add(platform.Platform);
        }
        var choices = new List<(string Platform, OptionButton Choice)>();
        foreach (string platform in known.OrderBy(item => item, StringComparer.CurrentCultureIgnoreCase))
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = platform, SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
            var choice = new OptionButton { Name = "EmulatorPlatform", AccessibilityName = platform, TooltipText = platform };
            choice.AddItem(T("No usar", "Not used"), PlatformUnused);
            choice.AddItem(T("Usar", "Use"), PlatformUsed);
            choice.AddItem(T("Predeterminado", "Default"), PlatformDefault);
            var current = existing?.Platforms.FirstOrDefault(item => LibraryStoreKey(item.Platform) == LibraryStoreKey(platform));
            choice.Select(current is null ? PlatformUnused : current.IsDefault ? PlatformDefault : PlatformUsed);
            row.AddChild(choice);
            _content.AddChild(row);
            choices.Add((platform, choice));
        }
        var extra = AddTextField(T("Otras plataformas, separadas por comas", "Other platforms, comma-separated"), "", 500);
        extra.Name = "EmulatorExtraPlatforms";
        profile.ItemSelected += _ => ApplyProfile();

        void ApplyProfile()
        {
            int selected = profile.GetSelectedId() - 1;
            hint.Visible = selected >= 0;
            if (selected < 0)
                return;
            var preset = RomPlatforms.Presets[selected];
            name.Text = preset.Name;
            arguments.Text = preset.Arguments;
            hint.Text = T($"Ahora elige su ejecutable ({preset.Executable}) con «Explorar…».",
                $"Now choose its executable ({preset.Executable}) with Browse….");
            // The profile's consoles become this emulator's; it is their default unless another emulator already is.
            var others = _database.Emulators.List().Where(item => item.Id != existing?.Id).ToArray();
            foreach (var (platform, choice) in choices)
            {
                bool used = preset.Platforms.Any(item => LibraryStoreKey(item) == LibraryStoreKey(platform));
                bool taken = others.Any(item => item.Platforms.Any(entry => entry.IsDefault && LibraryStoreKey(entry.Platform) == LibraryStoreKey(platform)));
                choice.Select(!used ? PlatformUnused : taken ? PlatformUsed : PlatformDefault);
            }
        }
        var status = new Label { Name = "EmulatorStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _content.AddChild(status);

        AddButton(T("Guardar", "Save"), () =>
        {
            var platforms = choices.Where(item => item.Choice.GetSelectedId() != PlatformUnused)
                .Select(item => new EmulatorPlatform(item.Platform, item.Choice.GetSelectedId() == PlatformDefault))
                .Concat(extra.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(platform => new EmulatorPlatform(platform, false)))
                .ToArray();
            try
            {
                _database.Emulators.Save(existing?.Id, new EmulatorDraft(name.Text, executable.Text, arguments.Text, platforms));
                ShowEmulators(active, T("Emulador guardado.", "Emulator saved."));
            }
            catch (Exception error)
            {
                if (error is not (FileNotFoundException or InvalidEmulatorException))
                    GD.PushWarning($"Emulator not saved ({error.GetType().Name}).");
                status.Text = error switch
                {
                    FileNotFoundException => T("No se encontró el ejecutable.", "The executable was not found."),
                    InvalidEmulatorException { ParamName: "name" } => T("Escribe un nombre que no use otro emulador.", "Enter a name that no other emulator uses."),
                    InvalidEmulatorException { ParamName: "executable" } => T("Elige un programa .exe de Windows con su ruta completa.", "Choose a Windows .exe program with its full path."),
                    InvalidEmulatorException { ParamName: "arguments" } => T("Revisa los argumentos: cierra todas las comillas.", "Check the arguments: close every quote."),
                    InvalidEmulatorException { ParamName: "platforms" } => T("Elige al menos una plataforma.", "Choose at least one platform."),
                    _ => T("No se pudo guardar el emulador.", "Could not save the emulator.")
                };
            }
        });
        if (existing is not null)
        {
            AddButton(T("Eliminar emulador", "Delete emulator"), () => ConfirmDataChange(
                T("¿Eliminar emulador?", "Delete emulator?"),
                T("Los juegos que lo usaban volverán al predeterminado de su plataforma. El programa instalado no se modifica.",
                    "Games that used it will return to their platform default. The installed program is not changed."),
                T("Eliminar", "Delete"), () =>
                {
                    try
                    {
                        _database.Emulators.Delete(existing.Id);
                        ShowEmulators(active, T("Emulador eliminado.", "Emulator deleted."));
                    }
                    catch (Exception error)
                    {
                        GD.PushWarning($"Emulator not deleted ({error.GetType().Name}).");
                        status.Text = T("No se pudo eliminar el emulador.", "Could not delete the emulator.");
                    }
                }));
        }
        AddButton(T("Cancelar", "Cancel"), () => ShowEmulators(active));
        if (existing is null)
            profile.GrabFocus();
        else
            name.GrabFocus();
    }

    private void ShowGameEmulator(GameEntry game, Button opener, Label summary)
    {
        var emulators = _database.Emulators.ForPlatform(game.Platform);
        var (dialog, body, save, cancel) = CreatePreferencesDialog("GameEmulator", T("Emulador del juego", "Game emulator"), opener);
        save.Text = T("Guardar", "Save");
        body.AddChild(new Label { Text = $"{game.Title} · {game.Platform}", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var choice = new OptionButton { Name = "GameEmulatorChoice", AccessibilityName = T("Emulador", "Emulator") };
        choice.AddItem(T("Predeterminado de la plataforma", "Platform default"), 0);
        foreach (var emulator in emulators)
            choice.AddItem(emulator.Name, (int)emulator.Id);
        long? chosen = _database.Emulators.GetGameEmulator(game.Id);
        choice.Select(chosen is null ? 0 : Math.Max(0, choice.GetItemIndex((int)chosen.Value)));
        body.AddChild(choice);
        body.AddChild(new Label { Text = T("Argumentos para este juego (vacío: los del emulador)", "Arguments for this game (empty: the emulator's)"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var arguments = new LineEdit { Name = "GameEmulatorArguments", MaxLength = 1000, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var row = new HBoxContainer();
        row.AddChild(arguments);
        row.AddChild(TextEntry.KeyboardButton(arguments, () => _language == LauncherLanguage.Spanish));
        body.AddChild(row);
        var notice = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(notice);
        if (emulators.Count == 0)
            notice.Text = T("No hay emuladores para esta plataforma. Añádelos en Menú → Usuario y configuración → Emuladores.",
                "There are no emulators for this platform. Add them in Menu → User and settings → Emulators.");
        choice.ItemSelected += _ => LoadArguments();
        LoadArguments();

        save.Pressed += () =>
        {
            if (Target() is not { } target)
            {
                dialog.Hide();
                return;
            }
            try
            {
                long? selected = choice.GetSelectedId() == 0 ? null : choice.GetSelectedId();
                _database.Emulators.SaveGameSettings(game.Id, selected, target.Id, arguments.Text);
                summary.Text = GameEmulatorSummary(game);
                dialog.Hide();
            }
            catch (Exception error)
            {
                if (error is not InvalidEmulatorException)
                    GD.PushWarning($"Game emulator not saved ({error.GetType().Name}).");
                notice.Text = T("Revisa los argumentos: cierra todas las comillas.", "Check the arguments: close every quote.");
            }
        };
        SetPreferencesFocus(save, cancel, choice);
        arguments.FocusNeighborTop = arguments.GetPathTo(choice);
        arguments.FocusNeighborBottom = arguments.GetPathTo(save);
        choice.FocusNeighborBottom = choice.FocusNext = choice.GetPathTo(arguments);
        save.FocusNeighborTop = save.FocusPrevious = save.GetPathTo(arguments);
        OpenPreferencesDialog(dialog, new Vector2I(560, 380), choice);

        Emulator? Target() => choice.GetSelectedId() == 0
            ? emulators.FirstOrDefault(item => item.Platforms.Any(platform => platform.IsDefault && LibraryStoreKey(platform.Platform) == LibraryStoreKey(game.Platform)))
            : emulators.FirstOrDefault(item => item.Id == choice.GetSelectedId());

        void LoadArguments()
        {
            var target = Target();
            arguments.Editable = target is not null;
            arguments.PlaceholderText = target?.Arguments ?? "";
            arguments.Text = target is null ? "" : _database.Emulators.GetGameArguments(game.Id, target.Id) ?? "";
        }
    }

    private string GameEmulatorSummary(GameEntry game) => _database.Emulators.Resolve(game) is { } launch
        ? T($"Emulador: {launch.Emulator.Name}", $"Emulator: {launch.Emulator.Name}")
        : T("Sin emulador para esta plataforma.", "No emulator for this platform.");

    private static string LibraryStoreKey(string platform) => platform.Trim().Normalize().ToUpperInvariant();
}
