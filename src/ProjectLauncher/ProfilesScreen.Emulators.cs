using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private const int PlatformUnused = 0;
    private const int PlatformUsed = 1;
    private const int PlatformDefault = 2;

    /// <summary>The emulator of one game, in a box over the screen on show: the same as the tab «Emulador» of its details.</summary>
    private void ShowGameEmulator(GameEntry game, Button opener, Label summary)
    {
        var (window, ui, column) = CreatePrismBox("GameEmulator", T("Emulador del juego", "Game emulator"), opener, 1140, 0, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Emulador del juego", "Game emulator"), window.Dialog);
        Action link = () => { };
        var (rows, first) = BuildGameEmulator(ui, column, game, "Apply", window.Dialog.Hide, () =>
        {
            summary.Text = GameEmulatorSummary(game);
            link();
        });
        link = () => SetFocusRows(null, [[close], .. rows()]);
        link();
        OpenFullScreenWindow(window.Dialog, first());
    }

    /// <summary>
    /// What opens a game (look «Portada» of the canvas approved 2026-12-24): the default of its console, one of its
    /// emulators or a new one, set up right there; and the arguments of this game alone.
    /// </summary>
    private (Func<IEnumerable<IEnumerable<Control?>>> Rows, Func<Control> First) BuildGameEmulator(PrismUi ui, Container parent, GameEntry game, string saveName, Action? done, Action changed)
    {
        var sides = ui.Row(32);
        parent.AddChild(sides);
        var left = ui.Column(12);
        SetWide(left);
        left.SizeFlagsStretchRatio = 1.15f;
        sides.AddChild(left);
        left.AddChild(ui.Caption(T("Con qué se abre", "What opens it")));
        var list = ui.Column(10, "GameEmulatorChoice");
        left.AddChild(list);
        var right = ui.Column(14);
        SetWide(right);
        sides.AddChild(right);
        var arguments = ui.Input("GameEmulatorArguments");
        arguments.MaxLength = 1000;
        right.AddChild(ui.Field(T("Argumentos para este juego", "Arguments for this game"), arguments));
        right.AddChild(ui.Label(T("Déjalo vacío para usar los argumentos del emulador.", "Leave it empty to use the emulator's arguments."), 18, 400, ui.Soft, 26, wrap: true));
        right.AddChild(FileCard(ui, game));
        var saveRow = ui.Row(16);
        right.AddChild(saveRow);
        var save = ui.Button(saveName, T("Guardar", "Save"), "check", PrismButton.Main);
        saveRow.AddChild(save);
        var notice = ui.Label("", 18, 500, ui.Soft, 26, wrap: true, name: "GameEmulatorNotice");
        saveRow.AddChild(notice);

        IReadOnlyList<Emulator> emulators = [];
        long? chosen = _database.Emulators.GetGameEmulator(game.Id);
        var lines = new List<PrismLine>();
        PrismLine create = null!;
        Fill();
        save.Pressed += () =>
        {
            if (Target() is not { } target)
            {
                notice.Text = T("Configura un emulador para esta consola.", "Set up an emulator for this console.");
                return;
            }
            try
            {
                _database.Emulators.SaveGameSettings(game.Id, chosen, target.Id, arguments.Text);
                notice.Text = T("Guardado.", "Saved.");
                changed();
                done?.Invoke();
            }
            catch (Exception error)
            {
                if (error is not InvalidEmulatorException)
                    GD.PushWarning($"Game emulator not saved ({error.GetType().Name}).");
                notice.Text = T("Revisa los argumentos: cierra todas las comillas.", "Check the arguments: close every quote.");
            }
        };
        return (() => [.. lines.Select((line, index) => index == 0 ? new Control?[] { line, arguments } : index == 1 ? [line, save] : [line]), lines.Count < 2 ? [save] : []],
            () => lines.FirstOrDefault(line => line.Chosen) ?? lines[0]);

        void Fill()
        {
            Empty(list);
            lines.Clear();
            emulators = _database.Emulators.ForPlatform(game.Platform);
            if (chosen is { } old && emulators.All(item => item.Id != old))
                chosen = null;
            Line("GameEmulatorDefault", T($"El predeterminado de {game.Platform}", $"The default of {game.Platform}"),
                Usual() is { } usual ? T($"Ahora es {usual.Name}", $"Now it is {usual.Name}") : T("Todavía no hay ninguno", "There is none yet"), null);
            foreach (var emulator in emulators)
                Line("GameEmulator" + emulator.Id, emulator.Name, T("Perfil disponible", "Available profile"), emulator.Id);
            create = new PrismLine(ui, "GameEmulatorNew", null, T("Configurar uno nuevo", "Set up a new one"), T("Elige el programa y sus argumentos", "Choose the program and its arguments"), 78);
            Mark(create, false);
            create.Pressed += () => ShowEmulatorSetup(game.Platform, null, create, id =>
            {
                chosen = id;
                Fill();
                changed();
                lines.First(line => line.Chosen).GrabFocus();
            });
            list.AddChild(create);
            lines.Add(create);
            LoadArguments();
        }

        void Line(string name, string title, string about, long? id)
        {
            var line = new PrismLine(ui, name, null, title, about, 78);
            Mark(line, chosen == id);
            line.Mark(chosen == id);
            line.Pressed += () =>
            {
                chosen = id;
                for (int index = 0; index < lines.Count - 1; index++)
                    lines[index].Mark(lines[index] == line);
                foreach (var each in lines)
                    Mark(each, each == line);
                notice.Text = "";
                LoadArguments();
            };
            list.AddChild(line);
            lines.Add(line);
        }

        // The hexagon of the canvas: lit in the one chosen.
        void Mark(PrismLine line, bool on)
        {
            if (line.Line.GetNodeOrNull<PrismHex>("Mark") is { } old)
            {
                line.Line.RemoveChild(old);
                old.QueueFree();
            }
            var hex = new PrismHex(ui, 28, 32) { Name = "Mark", Whole = true, Fill = on ? ui.Main : ui.Badge, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            line.Line.AddChild(hex);
            line.Line.MoveChild(hex, 0);
        }

        Emulator? Usual() => emulators.FirstOrDefault(item => item.Platforms.Any(platform => platform.IsDefault && LibraryStoreKey(platform.Platform) == LibraryStoreKey(game.Platform)));

        Emulator? Target() => chosen is null ? Usual() : emulators.FirstOrDefault(item => item.Id == chosen);

        void LoadArguments()
        {
            var target = Target();
            arguments.Editable = target is not null;
            arguments.PlaceholderText = T("Los del emulador", "The emulator's");
            arguments.TooltipText = target?.Arguments ?? "";
            arguments.Text = target is null ? "" : _database.Emulators.GetGameArguments(game.Id, target.Id) ?? "";
        }
    }

    /// <summary>Where the file of a game is.</summary>
    private Control FileCard(PrismUi ui, GameEntry game)
    {
        var card = ui.Panel(ui.Card, 14, 2, ui.EdgeLow, 22, 14);
        var texts = ui.Column(2);
        card.AddChild(texts);
        texts.AddChild(ui.Label(T("Archivo del juego", "Game file"), 19, 700, ui.Soft, 27));
        var path = ui.Label(game.Location, 18, 500, line: 25, wrap: true);
        path.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        path.MaxLinesVisible = 3;
        texts.AddChild(path);
        return card;
    }

    private string GameEmulatorSummary(GameEntry game) => _database.Emulators.Resolve(game) is { } launch
        ? T($"Emulador: {launch.Emulator.Name}", $"Emulator: {launch.Emulator.Name}")
        : T("Sin emulador para esta plataforma.", "No emulator for this platform.");

    private static string LibraryStoreKey(string platform) => platform.Trim().Normalize().ToUpperInvariant();
}
