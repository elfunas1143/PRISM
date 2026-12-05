using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private async Task RunControllerSmoke()
    {
        const int device = 2;
        try
        {
            await Frame();
            var language = _content.GetChildren().OfType<OptionButton>().First();
            Require(language.HasFocus() && !language.GetPopup().Visible, "initial focus");
            await Tap(JoyButton.A);
            Require(language.GetPopup().Visible, "A opens the language menu");
            await Tap(JoyButton.B);
            Require(!language.GetPopup().Visible, "B closes the language menu");

            var name = _content.GetChildren().OfType<LineEdit>().Single();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.LeftY, AxisValue = 1 });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Device = device, Axis = JoyAxis.LeftY, AxisValue = 0 });
            Input.FlushBufferedEvents();
            await Frame();
            Require(name.HasFocus(), "left stick moves focus to the name");
            await Tap(JoyButton.A);
            var keyboard = name.GetChildren().OfType<PopupPanel>().Single();
            Require(keyboard.Visible, "A opens the keyboard from text field");
            await Tap(JoyButton.A);
            await Tap(JoyButton.B);
            Require(name.Text.Length == 0 && !name.GetChildren().OfType<PopupPanel>().Any(popup => popup.Visible),
                "B cancels the on-screen keyboard without saving");
            await Tap(JoyButton.A);
            keyboard = name.GetChildren().OfType<PopupPanel>().Single();
            var buttons = FindChildrenIn<Button>(keyboard).ToList();
            Require(buttons.First().HasFocus(), "keyboard receives focus");
            await Tap(JoyButton.A);
            buttons.Single(button => button.Text is "Aceptar" or "Apply").GrabFocus();
            await Tap(JoyButton.A);
            Require(name.Text == "a", "keyboard commits typed characters");

            var shelf = _content.GetChildren().OfType<CheckBox>().ElementAt(1);
            shelf.GrabFocus();
            await Tap(JoyButton.A);
            Require(shelf.ButtonPressed, "A toggles the check box");
            await FocusAndConfirm("Guardar perfil", "Save profile");
            LauncherProfile profile = _store.GetActiveProfile() ?? throw new InvalidOperationException("no saved profile");
            Require(profile.Name == "a" && profile.Settings.Interfaces.HasFlag(LauncherInterface.Shelf), "A saves profile choices");

            await FocusAndConfirm("Biblioteca de juegos", "Game library");
            await FocusAndConfirm("Añadir juego", "Add game");
            await FocusAndConfirm("Ejecutable o acceso directo", "Executable or shortcut");
            await Tap(JoyButton.B);
            Require(_content.GetChildren().OfType<Button>().Any(button => button.Text is "Enlace cloud" or "Cloud link"), "B returns to import menu");
            await FocusAndConfirm("Ejecutable o acceso directo", "Executable or shortcut");

            string directory = System.Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_DATA")!;
            string fixture = Path.Combine(directory, "ControllerFixture.exe");
            File.WriteAllText(fixture, "Synthetic file; never execute.");
            FindChildrenIn<LineEdit>(_content).First().Text = fixture;
            await FocusAndConfirm("Importar", "Import");

            for (int frame = 0; frame < 180 && _library.ListPage().Entries.Count == 0; frame++)
                await Frame();
            Require(_library.ListPage().Entries.Single().Title == "ControllerFixture", "controller confirms real library import");
            GD.Print("PROJECT_LAUNCHER_CONTROLLER_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }

        async Task FocusAndConfirm(string spanish, string english)
        {
            var button = _content.GetChildren().OfType<Button>().Single(button => button.Text == spanish || button.Text == english);
            button.GrabFocus();
            await Tap(JoyButton.A);
        }

        async Task Tap(JoyButton button)
        {
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = true });
            Input.FlushBufferedEvents();
            await Frame();
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = false });
            Input.FlushBufferedEvents();
            await Frame();
            await Frame();
        }
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private static IEnumerable<T> FindChildrenIn<T>(Node root) where T : Node
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is T match)
                yield return match;
            foreach (T descendant in FindChildrenIn<T>(child))
                yield return descendant;
        }
    }

    private static void Require(bool passed, string checkpoint)
    {
        if (!passed)
            throw new InvalidOperationException($"Controller smoke: {checkpoint}.");
    }
}
