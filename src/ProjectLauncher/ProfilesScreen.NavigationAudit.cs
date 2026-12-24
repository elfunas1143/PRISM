using Godot;

/// <summary>
/// The regression's check of the controller navigation: every control that takes the focus during the run is asked
/// where each direction leads (its explicit neighbours, or the engine's own search). Up and down must change row, and
/// left and right must keep to the row or move that way (a row of buttons may go round; a grid goes on in reading
/// order; a column beside a list is reached by moving towards it).
/// </summary>
public partial class ProfilesScreen
{
    private Control? _auditedFocus;
    private readonly SortedSet<string> _navigationIssues = new(StringComparer.Ordinal);
    private readonly List<(Control Control, string Place, ulong Due)> _pendingAudits = [];

    /// <summary>A newly focused control is measured once its window has been laid out and sized (windows fit their content just after opening).</summary>
    private void AuditFocusNavigation()
    {
        Viewport viewport = _windowLayer.Active is { } window && IsInstanceValid(window) && window.Visible ? window : GetViewport();
        var focus = viewport.GuiGetFocusOwner();
        ulong now = Time.GetTicksMsec();
        if (focus != _auditedFocus && focus is not null && IsInstanceValid(focus))
        {
            _auditedFocus = focus;
            string place = viewport == GetViewport() ? (_interfaceBrowser?.Name ?? _content?.Name ?? "Screen").ToString() : ((Node)viewport).Name;
            _pendingAudits.Add((focus, place, now + 150));
        }
        for (int index = _pendingAudits.Count - 1; index >= 0; index--)
        {
            var (control, place, due) = _pendingAudits[index];
            if (due > now)
                continue;
            _pendingAudits.RemoveAt(index);
            if (!IsInstanceValid(control) || !control.IsVisibleInTree())
                continue;
            foreach (var issue in NavigationIssues(control))
                _navigationIssues.Add($"{place}/{control.Name} [{control.GetClass()}]: {issue}");
        }
    }

    /// <summary>The part of a control its scroll areas show, or null when none of it is shown.</summary>
    private static Rect2? VisibleRect(Control control)
    {
        var rect = control.GetGlobalRect();
        for (var parent = control.GetParent(); parent is not null and not Window; parent = parent.GetParent())
            if (parent is ScrollContainer scroll)
            {
                rect = rect.Intersection(scroll.GetGlobalRect());
                if (rect.Size.X <= 0 || rect.Size.Y <= 0)
                    return null;
            }
        return rect;
    }

    private static IEnumerable<string> NavigationIssues(Control control)
    {
        if (VisibleRect(control) is not { } own)
            yield break;
        foreach (var side in new[] { Godot.Side.Left, Godot.Side.Top, Godot.Side.Right, Godot.Side.Bottom })
        {
            var neighbour = control.FindValidFocusNeighbor(side);
            if (neighbour is null || neighbour == control)
                continue;
            if (neighbour.GetViewport() != control.GetViewport())
            {
                yield return $"{side} leaves the window for {neighbour.Name}";
                continue;
            }
            // A neighbour hidden by its scroll area, or one that holds the control (a 3D view behind its buttons), is no row.
            if (VisibleRect(neighbour) is not { } other || other.Encloses(own))
                continue;
            // A large area (a 3D view) that spans the control's height is above or around it, not beside it.
            if (other.Size.Y >= 3 * own.Size.Y && other.Position.Y <= own.Position.Y && other.End.Y >= own.End.Y - own.Size.Y * 0.5f)
                continue;
            float overlap = Math.Min(own.End.Y, other.End.Y) - Math.Max(own.Position.Y, other.Position.Y);
            bool sameRow = overlap >= 0.5f * Math.Min(own.Size.Y, other.Size.Y);
            if (side is Godot.Side.Top or Godot.Side.Bottom)
            {
                // Left and right change a slider's value, so up and down are the only way to the one beside it.
                if (sameRow && !(control is Slider && neighbour is Slider))
                    yield return $"{side} moves sideways to {neighbour.Name}";
                continue;
            }
            if (sameRow)
                continue;
            var grid = FocusRowOf(control).Grid;
            if (grid is not null && grid == FocusRowOf(neighbour).Grid)
                continue;
            // A flow of buttons goes on to its next line in reading order, as a grid does.
            if (control.GetParent() is HFlowContainer flow && neighbour.GetParent() == flow)
                continue;
            float towards = (other.GetCenter().X - own.GetCenter().X) * (side == Godot.Side.Right ? 1 : -1);
            if (towards <= 0)
                yield return $"{side} goes to another row the other way, to {neighbour.Name}";
        }
    }
}
