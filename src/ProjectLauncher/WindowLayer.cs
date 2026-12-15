using Godot;

/// <summary>
/// The common layer of floating windows over the interfaces (R1). It keeps the open windows in order, each with the
/// control it was opened from, so the input of the interface underneath is held while any window is open and the
/// focus goes back to a valid control when one closes. Every window of the launcher goes through it: the dialogs of
/// <c>CreatePreferencesDialog</c> register their opener explicitly, and any other window (confirmations, file
/// dialogs, the on-screen keyboard) is registered with the control that had the focus when it appeared.
/// </summary>
public sealed class WindowLayer
{
    private readonly List<Entry> _open = [];
    private readonly Dictionary<ulong, Control?> _declaredOpeners = [];

    private sealed record Entry(Window Window, Control? Opener);

    /// <summary>How many windows are open, the innermost last.</summary>
    public int Count
    {
        get
        {
            Prune();
            return _open.Count;
        }
    }

    /// <summary>The innermost open window: the active one.</summary>
    public Window? Active
    {
        get
        {
            Prune();
            return _open.Count > 0 ? _open[^1].Window : null;
        }
    }

    /// <summary>The open windows, the outermost first and the active one last.</summary>
    public IReadOnlyList<Window> Windows
    {
        get
        {
            Prune();
            return _open.Select(entry => entry.Window).ToArray();
        }
    }

    /// <summary>Names the control a window is opened from, before it is shown.</summary>
    public void Declare(Window window, Control? opener) => _declaredOpeners[window.GetInstanceId()] = opener;

    /// <summary>
    /// The screen underneath was rebuilt while windows stayed open (a live preview): windows whose opener went with it
    /// return the focus to <paramref name="replacement"/> instead.
    /// </summary>
    public void Retarget(Control replacement)
    {
        Prune();
        for (int index = 0; index < _open.Count; index++)
            if (_open[index].Opener is not { } opener || !GodotObject.IsInstanceValid(opener) || opener.IsQueuedForDeletion() || !opener.IsInsideTree())
                _open[index] = _open[index] with { Opener = replacement };
    }

    /// <summary>A window became visible; <paramref name="focused"/> is used when no opener was declared.</summary>
    public void Opened(Window window, Control? focused)
    {
        Prune();
        if (_open.Any(entry => entry.Window == window))
            return;
        var opener = _declaredOpeners.Remove(window.GetInstanceId(), out var declared) ? declared : focused;
        _open.Add(new Entry(window, opener));
    }

    /// <summary>A window closed. Returns its opener, and the window that is now active, if any.</summary>
    public (Control? Opener, Window? Below) Closed(Window window)
    {
        int index = _open.FindIndex(entry => entry.Window == window);
        Control? opener = null;
        if (index >= 0)
        {
            opener = _open[index].Opener;
            _open.RemoveAt(index);
        }
        _declaredOpeners.Remove(window.GetInstanceId());
        Prune();
        return (opener, _open.Count > 0 ? _open[^1].Window : null);
    }

    /// <summary>Drops windows that were freed, hidden or taken out of the tree (with the screen they belonged to) without notice.</summary>
    private void Prune() => _open.RemoveAll(entry => !GodotObject.IsInstanceValid(entry.Window) || entry.Window.IsQueuedForDeletion()
        || !entry.Window.IsInsideTree() || !entry.Window.Visible);

    /// <summary>
    /// True when <paramref name="control"/> can take the focus now: it still exists, is in the tree, shown, enabled
    /// and focusable. Grabbing the focus of any other control makes the engine warn and leaves the controller lost.
    /// </summary>
    public static bool CanTakeFocus(Control? control) =>
        control is not null && GodotObject.IsInstanceValid(control) && !control.IsQueuedForDeletion() && control.IsInsideTree()
        && control.IsVisibleInTree() && control.FocusMode != Control.FocusModeEnum.None
        && control is not BaseButton { Disabled: true };

    /// <summary>
    /// The control to focus in place of <paramref name="wanted"/>: itself when it can take the focus, otherwise the
    /// nearest focusable control around it, then the first focusable control under <paramref name="fallbackRoot"/>.
    /// </summary>
    public static Control? FocusTarget(Control? wanted, Node? fallbackRoot)
    {
        if (CanTakeFocus(wanted))
            return wanted;
        // An opener that is a row or a panel hands the focus to a control inside it.
        if (wanted is not null && GodotObject.IsInstanceValid(wanted) && wanted.IsInsideTree() && wanted.IsVisibleInTree()
            && FirstFocusable(wanted) is { } inside)
            return inside;
        return fallbackRoot is not null && GodotObject.IsInstanceValid(fallbackRoot) ? FirstFocusable(fallbackRoot) : null;
    }

    public static Control? FirstFocusable(Node root)
    {
        if (root is Control control && CanTakeFocus(control))
            return control;
        if (root is Window { Visible: false })
            return null;
        foreach (Node child in root.GetChildren())
        {
            if (child is Window)
                continue;
            if (FirstFocusable(child) is { } found)
                return found;
        }
        return null;
    }
}
