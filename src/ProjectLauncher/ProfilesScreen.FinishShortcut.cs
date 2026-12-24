using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The way to the end of the windows where several things are marked (user's instruction, 2026-12-24): the button of the
/// universal menu, free inside a window, or Ctrl+Enter takes the selection to the main button from anywhere in it. It never
/// presses it, and Back returns to the item left.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record WindowFinish(Func<(Button? Button, string Text)> Target)
    {
        /// <summary>Where the selection was before going to the button.</summary>
        public Control? From { get; set; }
    }

    private readonly Dictionary<ulong, WindowFinish> _windowFinish = [];

    /// <summary>Adds the shortcut to a window; <paramref name="target"/> gives its main button now and what it does, in a word.</summary>
    private void AddFinish(UniversalWindow window, PrismUi ui, Func<(Button? Button, string Text)> target)
    {
        var dialog = window.Dialog;
        ulong id = dialog.GetInstanceId();
        _windowFinish[id] = new(target);
        dialog.TreeExiting += () => _windowFinish.Remove(id);
        dialog.WindowInput += input =>
        {
            bool asked = input is InputEventJoypadButton { Pressed: true } && input.IsActionPressed(LauncherInput.ActionName(ShortcutAction.Universal))
                || input is InputEventKey { Pressed: true, CtrlPressed: true, AltPressed: false, Keycode: Key.Enter or Key.KpEnter };
            if (!asked || _windowLayer.Active != dialog)
                return;
            dialog.SetInputAsHandled();
            if (!input.IsEcho())
                GoToFinish(dialog);
        };
        // The boxes had no hints of their own: the shortcut is announced at their foot.
        if (!_windowHintRows.ContainsKey(id) && dialog.FindChild("Box", true, false)?.GetParent()?.GetParent() is Control board)
        {
            var row = PrismHintRow(ui, "FinishHints");
            ui.Pin(board, row, 72, null, 72, 32);
            PrismWindowHints(dialog, row, (confirm, back) => [new(confirm, T("Seleccionar", "Select"), null), new(back, T("Cerrar", "Close"), dialog.Hide)]);
        }
    }

    private static Button? Ready(Button? button) =>
        button is not null && IsInstanceValid(button) && button.IsVisibleInTree() && !button.Disabled ? button : null;

    private void GoToFinish(PopupPanel dialog)
    {
        if (!_windowFinish.TryGetValue(dialog.GetInstanceId(), out var finish) || Ready(finish.Target().Button) is not { } button || button.HasFocus())
            return;
        var from = dialog.GuiGetFocusOwner();
        button.GrabFocus();
        finish.From = from;
        button.Connect(Control.SignalName.FocusExited, Callable.From(() => finish.From = null), (uint)GodotObject.ConnectFlags.OneShot);
        RefreshInputHints();
    }

    /// <summary>Back on the button reached with the shortcut returns to what was being marked. Returns whether it did.</summary>
    private bool LeaveFinish(PopupPanel dialog)
    {
        if (!_windowFinish.TryGetValue(dialog.GetInstanceId(), out var finish) || finish.From is not { } from || !IsInstanceValid(from) || !from.IsVisibleInTree())
            return false;
        from.GrabFocus();
        RefreshInputHints();
        return true;
    }

    private List<ControlHint> WithFinish(Window window, List<ControlHint> hints)
    {
        if (window is not PopupPanel dialog || !_windowFinish.TryGetValue(window.GetInstanceId(), out var finish))
            return hints;
        var (target, text) = finish.Target();
        if (Ready(target) is not { } button)
            return hints;
        if (!button.HasFocus())
            hints.Insert(0, new(_lastInput == InputKind.Controller ? HintKey(ShortcutAction.Universal) : "Ctrl+Enter", T($"Ir a {text}", $"Go to {text}"), () => GoToFinish(dialog)));
        else if (finish.From is { } from && IsInstanceValid(from) && from.IsVisibleInTree() && hints.Count > 0)
            hints[^1] = new(hints[^1].Key, T("Seguir eligiendo", "Keep choosing"), () => LeaveFinish(dialog));
        return hints;
    }
}
