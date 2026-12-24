using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private const int PlatformUnused = 0;
    private const int PlatformUsed = 1;
    private const int PlatformDefault = 2;

    private void ShowGameEmulator(GameEntry game, Button opener, Label summary)
    {
        var emulators = _database.Emulators.ForPlatform(game.Platform);
        var (dialog, body, save, cancel) = CreateGameDialog("GameEmulator", T("Emulador del juego", "Game emulator"), opener);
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
