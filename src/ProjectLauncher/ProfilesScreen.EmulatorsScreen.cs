using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Settings › Emulators (look «Consolas» of the canvas approved 2026-12-24): every console with the emulator that opens
/// its games. A console is pressed to choose another one or to set up a new one; the editor of an emulator (its program,
/// its arguments and all its consoles) opens from there and from «Add emulator».
/// </summary>
public partial class ProfilesScreen
{
    private void ShowEmulators(LauncherProfile active, string? notice = null) => ShowEmulators(active, notice, null);

    private void ShowEmulators(LauncherProfile active, string? notice, string? select)
    {
        var (ui, board) = BeginPrism("EmulatorsScreen", () => ReturnToLauncher(active), active: active, hintBottom: 26);
        var page = LayPrismBoard(ui, board, T("Emuladores", "Emulators"), " ", "Emulators");
        IReadOnlyList<Emulator> emulators = [];
        try
        {
            emulators = _database.Emulators.List();
        }
        catch (Exception error)
        {
            GD.PushWarning($"Emulators unavailable ({error.GetType().Name}).");
            notice = T("No se pudieron leer los emuladores.", "Could not read the emulators.");
        }
        var known = KnownConsoles(emulators.SelectMany(item => item.Platforms).Select(item => item.Platform));
        Emulator? Of(string console) => emulators.FirstOrDefault(item => item.Platforms.Any(entry => entry.IsDefault && LibraryStoreKey(entry.Platform) == LibraryStoreKey(console)));
        // The ones ready first, then the rest by name.
        var consoles = known.Select(console => (Name: console, Emulator: Of(console))).OrderBy(item => item.Emulator is null).ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        int ready = consoles.Count(item => item.Emulator is not null);
        page.About.Text = T($"{ready} de {consoles.Count} consolas listas", $"{ready} of {consoles.Count} consoles ready");
        if (notice is not null)
            page.Tools.AddChild(ui.Label(notice, 18, 500, ui.Soft, name: "EmulatorNotice"));
        var add = ui.Button("EmulatorAdd", T("Añadir emulador", "Add emulator"), "plus", height: 54);
        add.Pressed += () => ShowEmulatorPresets(active, add);
        page.Tools.AddChild(add);

        var scroll = ui.Scroll("EmulatorsScroll");
        page.Main.AddChild(ScrollRoom(ui, scroll));
        var grid = PrismGrid(ui, "EmulatorConsoles", 6, 14);
        var inset = ui.Inset(grid, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        var tiles = new List<Control>();
        Control? first = null;
        foreach (var (console, emulator) in consoles)
        {
            var tile = new PrismCard("EmulatorConsole" + tiles.Count, ui.Px(128)) { AccessibilityName = $"{console}, {emulator?.Name ?? T("Sin emulador", "No emulator")}", TooltipText = console };
            SetWide(tile);
            tile.CustomMinimumSize = ui.V(100, 128);
            ui.Paint(tile, emulator is null ? ui.Card : ui.Picked, ui.EdgeLow, ui.Text, 18);
            tile.Pad(ui, 18, 16, 18, 16);
            var stack = ui.Column();
            tile.Content.AddChild(stack);
            stack.AddChild(ui.Label(console, 20, 700, line: 26, cut: true));
            stack.AddChild(PrismUi.Spring(vertical: true));
            var state = ui.Row(8);
            var ink = emulator is null ? ui.Fainter : ui.Soft;
            state.AddChild(ui.Icon(emulator is null ? "plus" : "star", 18, ink));
            state.AddChild(ui.Label(emulator?.Name ?? T("Sin emulador", "No emulator"), 17, 400, ink, 24, cut: true));
            stack.AddChild(state);
            tile.Pressed += () => ShowConsoleEmulator(active, console, tile);
            grid.AddChild(tile);
            tiles.Add(tile);
            if (select is not null && LibraryStoreKey(select) == LibraryStoreKey(console))
                first = tile;
        }
        var leave = ui.Back_("EmulatorsBack", T("Volver", "Back"));
        leave.Pressed += () => ReturnToLauncher(active);
        page.Foot.AddChild(leave);
        SetFocusRows(null, [[add], .. tiles.Chunk(6), [leave]]);
        (first ?? tiles[0]).GrabFocus();
        RefreshInputHints();
    }

    /// <summary>Every console that can have an emulator: the ones with a case, the ones of the library and the ones given.</summary>
    private List<string> KnownConsoles(IEnumerable<string> more)
    {
        var known = _library.ListPlatforms().Where(platform => !platform.Equals("Windows", StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (string console in RomPlatforms.All.Select(console => console.Name).Concat(more))
            if (!known.Any(item => LibraryStoreKey(item) == LibraryStoreKey(console)))
                known.Add(console);
        return known;
    }

    /// <summary>What opens the games of a console: one of the emulators set up, a new one, or none.</summary>
    private void ShowConsoleEmulator(LauncherProfile active, string console, Control opener)
    {
        var (window, ui, column) = CreatePrismBox("ConsoleEmulator", console, opener, 860, 0, heading: false);
        RetireActions(window);
        column.AddThemeConstantOverride("separation", ui.Pi(20));
        var close = BoxHeading(ui, column, console, window.Dialog);
        column.AddChild(ui.Caption(T("Se abre con", "Opens with")));
        bool Serves(Emulator item) => item.Platforms.Any(entry => LibraryStoreKey(entry.Platform) == LibraryStoreKey(console));
        bool IsDefault(Emulator item) => item.Platforms.Any(entry => entry.IsDefault && LibraryStoreKey(entry.Platform) == LibraryStoreKey(console));
        var emulators = _database.Emulators.List().OrderByDescending(IsDefault).ThenByDescending(Serves).ToList();
        long? chosen = emulators.FirstOrDefault(IsDefault)?.Id;
        var list = ui.Column(10, "ConsoleEmulatorList");
        column.AddChild(FitScroll(ui, ui.Scroll("ConsoleEmulatorScroll"), list, 520));
        var lines = new List<(PrismLine Line, long? Id)>();
        var rows = new List<IReadOnlyList<Control>> { new Control[] { close } };
        foreach (var emulator in emulators)
        {
            var row = ui.Row(12);
            list.AddChild(row);
            var line = new PrismLine(ui, "ConsoleEmulator" + emulator.Id, "star", emulator.Name, IsDefault(emulator) ? T("Predeterminado", "Default")
                : Serves(emulator) ? T("También abre esta consola", "It also opens this console") : string.Join(", ", emulator.Platforms.Select(item => item.Platform)));
            row.AddChild(line);
            Pickable(line, emulator.Id);
            var edit = ui.Button("ConsoleEmulatorEdit" + emulator.Id, T("Editar", "Edit"), "edit", height: 74, size: 19);
            edit.Pressed += () => ShowEmulatorEditor(active, emulator, console, edit);
            row.AddChild(edit);
            rows.Add([line, edit]);
        }
        string? advised = RomPlatforms.Presets.FirstOrDefault(preset => preset.Platforms.Any(item => LibraryStoreKey(item) == LibraryStoreKey(console)))?.Name;
        var create = new PrismLine(ui, "ConsoleEmulatorNew", "plus", T("Configurar uno nuevo", "Set up a new one"),
            advised is null ? T("Elige su programa y sus argumentos", "Choose its program and its arguments") : T($"{advised} es el recomendado para esta consola", $"{advised} is the recommended one for this console"));
        create.Line.AddChild(ui.Icon("chevron", 24));
        create.Pressed += () => ShowEmulatorSetup(console, null, create, _ =>
        {
            window.Dialog.Hide();
            ShowEmulators(active, T("Emulador guardado.", "Emulator saved."), console);
        });
        list.AddChild(create);
        rows.Add([create]);
        var none = new PrismLine(ui, "ConsoleEmulatorNone", "prism-close", T("Sin emulador", "No emulator"), T("Los juegos no se podrán abrir", "Its games will not open"), fill: ui.Muted);
        Pickable(none, null);
        list.AddChild(none);
        rows.Add([none]);
        var foot = ui.Row(16);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("ConsoleEmulatorSave", T("Guardar", "Save"), "check", PrismButton.Main, 58);
        foot.AddChild(save);
        rows.Add([save]);
        save.Pressed += () =>
        {
            try
            {
                if (chosen is not { } id)
                    _database.Emulators.ClearPlatform(console);
                else if (emulators.First(item => item.Id == id) is var emulator)
                    _database.Emulators.Save(id, new EmulatorDraft(emulator.Name, emulator.Executable, emulator.Arguments,
                        [.. emulator.Platforms.Where(item => LibraryStoreKey(item.Platform) != LibraryStoreKey(console)), new EmulatorPlatform(console, true)]));
                window.Dialog.Hide();
                ShowEmulators(active, null, console);
            }
            catch (Exception error)
            {
                ShowNotice("EmulatorProblem", NoticeKind.Error, T("No se pudo guardar", "Could not save"), EmulatorProblem(error), null, save);
            }
        };
        Mark();
        SetFocusRows(null, [.. rows]);
        OpenFullScreenWindow(window.Dialog, lines.First(item => item.Id == chosen).Line);

        void Pickable(PrismLine line, long? id)
        {
            lines.Add((line, id));
            line.Pressed += () =>
            {
                chosen = id;
                Mark();
            };
        }

        void Mark()
        {
            foreach (var (line, id) in lines)
            {
                line.Mark(id == chosen);
                if (line.Hex is { } hex && id is not null)
                {
                    (hex.Fill, hex.Icon, hex.IconColor) = id == chosen ? (ui.Main, "star", ui.Ink) : (ui.Badge, "chip", ui.Text);
                    hex.QueueRedraw();
                }
            }
        }
    }

    /// <summary>A new emulator from one of the ready-made profiles: only its program is left to choose.</summary>
    private void ShowEmulatorPresets(LauncherProfile active, Control opener)
    {
        var (window, ui, column) = CreatePrismBox("EmulatorPresets", T("Añadir emulador", "Add emulator"), opener, 1180, 0, heading: false);
        RetireActions(window);
        column.AddThemeConstantOverride("separation", ui.Pi(20));
        var close = BoxHeading(ui, column, T("Añadir emulador", "Add emulator"), window.Dialog);
        column.AddChild(ui.Label(T("Elige el que tengas instalado. Los argumentos y las consolas se rellenan solos.",
            "Choose the one you have installed. Its arguments and its consoles are filled in for you."), 18, 400, ui.Dim, 26, wrap: true));
        var grid = PrismGrid(ui, "EmulatorPresetList", 3);
        column.AddChild(FitScroll(ui, ui.Scroll("EmulatorPresetScroll"), grid, 440));
        var lines = new List<PrismLine>();
        EmulatorPreset chosen = RomPlatforms.Presets[0];
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "EmulatorStatus");
        status.Visible = false;
        var executable = ui.Input("EmulatorExecutable", height: 54);
        var field = ui.Field("", executable, name: "EmulatorExecutableCaption");
        SetWide(field);
        foreach (var preset in RomPlatforms.Presets)
        {
            var line = new PrismLine(ui, "EmulatorProfile" + preset.Key, "chip", preset.Name, string.Join(", ", preset.Platforms));
            line.CustomMinimumSize = ui.V(100, 74);
            line.TooltipText = string.Join(", ", preset.Platforms);
            line.Pressed += () => Pick(preset);
            grid.AddChild(line);
            lines.Add(line);
        }
        var place = ui.Row(16);
        column.AddChild(place);
        place.AddChild(field);
        var browse = ui.Button("EmulatorBrowse", T("Explorar", "Browse"), "folder", height: 54);
        browse.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        browse.Pressed += () => SelectPath(executable, GameSource.Windows, folder: false);
        place.AddChild(browse);
        column.AddChild(status);
        var foot = ui.Row(16);
        column.AddChild(foot);
        var custom = ui.Button("EmulatorProfileCustom", T("Personalizado", "Custom"), "edit", height: 58);
        custom.Pressed += () => ShowEmulatorEditor(active, null, null, custom);
        foot.AddChild(custom);
        foot.AddChild(PrismUi.Spring());
        var add = ui.Button("EmulatorPresetAdd", T("Añadir", "Add"), "check", PrismButton.Main, 58);
        foot.AddChild(add);
        add.Pressed += () =>
        {
            // The profile's consoles become this emulator's; it is their default unless another emulator already is.
            var others = _database.Emulators.List();
            bool Taken(string platform) => others.Any(item => item.Platforms.Any(entry => entry.IsDefault && LibraryStoreKey(entry.Platform) == LibraryStoreKey(platform)));
            try
            {
                _database.Emulators.Save(null, new EmulatorDraft(FreeEmulatorName(chosen.Name), executable.Text, chosen.Arguments,
                    [.. chosen.Platforms.Select(platform => new EmulatorPlatform(platform, !Taken(platform)))]));
                window.Dialog.Hide();
                ShowEmulators(active, T("Emulador guardado.", "Emulator saved."), chosen.Platforms[0]);
            }
            catch (Exception error)
            {
                (status.Text, status.Visible) = (EmulatorProblem(error), true);
            }
        };
        Pick(chosen);
        SetFocusRows(null, [[close], .. lines.Chunk(3), [executable, browse], [custom, add]]);
        OpenFullScreenWindow(window.Dialog, lines[0]);

        void Pick(EmulatorPreset preset)
        {
            chosen = preset;
            for (int index = 0; index < lines.Count; index++)
                lines[index].Mark(RomPlatforms.Presets[index] == preset);
            ((Label)field.GetChild(0)).Text = T($"Ejecutable de {preset.Name}", $"{preset.Name} program");
            executable.PlaceholderText = T($"Busca {preset.Executable}", $"Look for {preset.Executable}");
            status.Visible = false;
        }
    }

    /// <summary>Two builds of the same emulator can live side by side: the second one gets a number.</summary>
    private string FreeEmulatorName(string wanted)
    {
        var used = _database.Emulators.List().Select(item => LibraryStoreKey(item.Name)).ToHashSet();
        string free = wanted;
        for (int number = 2; used.Contains(LibraryStoreKey(free)); number++)
            free = $"{wanted} {number}";
        return free;
    }

    /// <summary>Everything about an emulator: its name, its program, its arguments and the consoles it opens.</summary>
    /// <param name="console">The console it was opened from, selected again when it closes.</param>
    private void ShowEmulatorEditor(LauncherProfile active, Emulator? existing, string? console, Control opener)
    {
        string title = existing is null ? T("Emulador personalizado", "Custom emulator") : existing.Name;
        var (window, ui, column) = CreatePrismBox("EmulatorEditor", title, opener, 1240, 0, heading: false);
        RetireActions(window);
        column.AddThemeConstantOverride("separation", ui.Pi(18));
        var close = BoxHeading(ui, column, title, window.Dialog);
        var name = ui.Input("EmulatorName", existing?.Name ?? "", height: 54);
        name.MaxLength = 80;
        var executable = ui.Input("EmulatorExecutable", existing?.Executable ?? "", T("Ruta del programa .exe", "Path of the .exe program"), 54);
        var arguments = ui.Input("EmulatorArguments", existing?.Arguments ?? EmulatorStore.DefaultArguments, height: 54);
        arguments.MaxLength = 1000;
        var top = ui.Row(16);
        column.AddChild(top);
        var nameField = ui.Field(T("Nombre", "Name"), name);
        nameField.CustomMinimumSize = ui.V(320, 0);
        top.AddChild(nameField);
        var executableField = ui.Field(T("Ejecutable", "Program"), executable);
        SetWide(executableField);
        top.AddChild(executableField);
        var browse = ui.Button("EmulatorBrowse", T("Explorar", "Browse"), "folder", height: 54);
        browse.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        browse.Pressed += () => SelectPath(executable, GameSource.Windows, folder: false);
        top.AddChild(browse);
        column.AddChild(ui.Field(T("Argumentos", "Arguments"), arguments));
        var help = ChipFlow(ui, "EmulatorArgumentHelp", 28);
        foreach (var (word, meaning) in new[] { ("{rom}", T("ruta del juego", "the game's path")), ("{romdir}", T("su carpeta", "its folder")), ("{romname}", T("su nombre", "its name")) })
        {
            var pair = ui.Row(6);
            pair.AddChild(ui.Label(word, 17, 700));
            pair.AddChild(ui.Label(meaning, 17, 400, ui.Dim));
            help.AddChild(pair);
        }
        column.AddChild(help);

        var caption = ui.Row(16);
        column.AddChild(caption);
        caption.AddChild(ui.Caption(T("Consolas", "Consoles")));
        caption.AddChild(ui.Label(T("Pulsa para usarla; otra vez para hacerla predeterminada.", "Press to use it; press again to make it the default."), 17, 400, ui.Dim, cut: true));
        var flow = ChipFlow(ui, "EmulatorPlatforms");
        column.AddChild(FitScroll(ui, ui.Scroll("EmulatorPlatformScroll"), flow, 300));
        var states = new Dictionary<string, int>();
        var chips = new List<Control>();
        foreach (string platform in KnownConsoles((existing?.Platforms ?? []).Select(item => item.Platform)).OrderBy(item => item, StringComparer.CurrentCultureIgnoreCase))
        {
            var current = existing?.Platforms.FirstOrDefault(item => LibraryStoreKey(item.Platform) == LibraryStoreKey(platform));
            Add(platform, current is null ? PlatformUnused : current.IsDefault ? PlatformDefault : PlatformUsed);
        }
        var extra = ui.Input("EmulatorExtraPlatforms", placeholder: T("Otra consola, separada por comas", "Another console, separated by commas"), height: 48, size: 18);
        extra.MaxLength = 500;
        column.AddChild(extra);
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "EmulatorStatus");
        status.Visible = false;
        column.AddChild(status);
        var foot = ui.Row(16);
        column.AddChild(foot);
        var remove = ui.Button("EmulatorDelete", T("Eliminar", "Delete"), "trash", PrismButton.Danger, 58);
        remove.Visible = existing is not null;
        foot.AddChild(remove);
        foot.AddChild(PrismUi.Spring());
        var save = ui.Button("EmulatorSave", T("Guardar", "Save"), "check", PrismButton.Main, 58);
        foot.AddChild(save);
        remove.Pressed += () => ShowConfirm("DataConfirm", T("¿Eliminar emulador?", "Delete emulator?"),
            T("Los juegos que lo usaban volverán al predeterminado de su plataforma. El programa instalado no se modifica.",
                "Games that used it will return to their platform default. The installed program is not changed."),
            T("Eliminar", "Delete"), () =>
            {
                try
                {
                    _database.Emulators.Delete(existing!.Id);
                    Finish(T("Emulador eliminado.", "Emulator deleted."));
                }
                catch (Exception error)
                {
                    GD.PushWarning($"Emulator not deleted ({error.GetType().Name}).");
                    (status.Text, status.Visible) = (T("No se pudo eliminar el emulador.", "Could not delete the emulator."), true);
                }
            }, remove);
        save.Pressed += () =>
        {
            var platforms = states.Where(item => item.Value != PlatformUnused).Select(item => new EmulatorPlatform(item.Key, item.Value == PlatformDefault))
                .Concat(extra.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(platform => new EmulatorPlatform(platform, false))).ToArray();
            try
            {
                _database.Emulators.Save(existing?.Id, new EmulatorDraft(name.Text, executable.Text, arguments.Text, platforms));
                console ??= platforms[0].Platform;
                Finish(T("Emulador guardado.", "Emulator saved."));
            }
            catch (Exception error)
            {
                (status.Text, status.Visible) = (EmulatorProblem(error), true);
            }
        };
        SetFocusRows(null, [close], [name, executable, browse], [arguments], chips, [extra], existing is null ? [save] : [remove, save]);
        OpenFullScreenWindow(window.Dialog, name);

        void Add(string platform, int state)
        {
            var chip = ui.Chip("EmulatorPlatform" + chips.Count, platform, false, 44);
            chip.TooltipText = platform;
            flow.AddChild(chip);
            chips.Add(chip);
            chip.Pressed += () => Set((states[platform] + 1) % 3);
            Set(state);

            void Set(int next)
            {
                states[platform] = next;
                ui.MarkChip(chip, next != PlatformUnused);
                chip.Icon = next == PlatformDefault ? UniversalIcons.Get("star", ui.Pi(18)) : null;
                chip.SetMeta("platform_state", next);
                chip.AccessibilityName = $"{platform}, " + (next == PlatformDefault ? T("predeterminado", "default") : next == PlatformUsed ? T("se usa", "used") : T("sin usar", "not used"));
            }
        }

        void Finish(string notice)
        {
            foreach (string each in new[] { "EmulatorEditor", "ConsoleEmulator", "EmulatorPresets" })
                foreach (var popup in AllPopups().Where(panel => panel.Name == each && panel.Visible))
                    popup.Hide();
            ShowEmulators(active, notice, console);
        }
    }
}
