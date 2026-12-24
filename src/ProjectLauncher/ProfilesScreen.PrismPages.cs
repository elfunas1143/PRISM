using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The two shapes most violet screens share (canvas approved 2026-12-24): a page with the violet panel at its left, and
/// a board of the whole width with its tools at the top and the way back at its foot. Both work as a screen or a window.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>A page with its violet panel: what goes in the panel, under its title, and what goes at the right.</summary>
    private sealed record PrismPage(PrismUi Ui, Control Board, VBoxContainer Side, VBoxContainer Main, Label Title, Label About);

    private static PrismPage LayPrismPage(PrismUi ui, Control board, string title, string about, string name)
    {
        var panel = new Control { Name = name + "Side", MouseFilter = MouseFilterEnum.Ignore };
        ui.Pin(board, panel, 0, 0, null, 0);
        panel.OffsetRight = ui.Px(ui.SideWidth);
        var facets = new PrismFacets(ui, 440, 1050).Face(ui.PanelMid, 0, 0, 440, 0, 440, 1050, 0, 1050).Face(ui.PanelTop, 0, 0, 440, 0, 440, 120, 220, 236, 0, 120)
            .Face(ui.PanelDark, 0, 1050, 0, 880, 220, 770, 440, 880, 440, 1050);
        panel.AddChild(facets);
        facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (ui.Contrast)
            ui.Pin(panel, new ColorRect { Color = ui.Edge, CustomMinimumSize = new Vector2(Math.Max(1, ui.Px(2)), 0), MouseFilter = MouseFilterEnum.Ignore }, null, 0, 0, 0);
        var side = ui.Column(12, name + "Panel");
        ui.Pin(panel, side, 28, 40, 28, 30);
        var head = ui.Column();
        var heading = ui.Label(title, 36, 700, line: 46, wrap: true, name: name + "Heading");
        head.AddChild(heading);
        var caption = ui.Label(about, 18, 400, ui.Soft, 26, wrap: true, name: name + "Caption");
        caption.Visible = about.Length > 0;
        head.AddChild(caption);
        side.AddChild(ui.Inset(head, 8, 0, 8, 6));
        var main = ui.Column(18, name + "Main");
        ui.Pin(board, main, ui.SideWidth + 40, 40, 56, 84);
        return new PrismPage(ui, board, side, main, heading, caption);
    }

    private (UniversalWindow Window, PrismPage Page) CreatePrismPage(string name, string title, string about, Control? opener, Func<string, string, List<ControlHint>>? hints = null)
    {
        var (window, ui, board) = CreatePrismWindow(name, title, opener);
        RetireActions(window);
        var page = LayPrismPage(ui, board, title, about, name);
        FootHints(window, ui, board, hints);
        return (window, page);
    }

    /// <summary>A board of the whole width: its title and tools, what it holds, and the foot with the way back.</summary>
    private sealed record PrismBoard(PrismUi Ui, Control Board, HBoxContainer Tools, VBoxContainer Main, HBoxContainer Foot, Label Title, Label About);

    private static PrismBoard LayPrismBoard(PrismUi ui, Control board, string title, string about, string name)
    {
        if (!ui.Contrast)
        {
            var facets = new PrismFacets(ui, 1680, 1050).Face(new Color("#1B1630"), 0, 0, 1680, 0, 840, 300);
            board.AddChild(facets);
            facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        var column = ui.Column(22, name + "Column");
        ui.Pin(board, column, 72, 30, 72, 100);
        var head = ui.Row(12, name + "Head");
        head.CustomMinimumSize = new Vector2(0, ui.Ph(58));
        column.AddChild(head);
        var texts = ui.Column();
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(texts);
        head.AddChild(texts);
        var heading = ui.Label(title, 38, 700, line: 48, cut: true, name: name + "Heading");
        texts.AddChild(heading);
        var caption = ui.Label(about, 18, 400, ui.Soft, 26, cut: true, name: name + "Caption");
        caption.Visible = about.Length > 0;
        texts.AddChild(caption);
        var tools = ui.Row(12, name + "Tools");
        head.AddChild(tools);
        var main = ui.Column(22, name + "Main");
        main.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(main);
        var foot = ui.Row(14, name + "Foot");
        ui.Pin(board, foot, 72, null, null, 24);
        return new PrismBoard(ui, board, tools, main, foot, heading, caption);
    }

    /// <summary>The keys of a violet window at the foot of its right side.</summary>
    private void FootHints(UniversalWindow window, PrismUi ui, Control board, Func<string, string, List<ControlHint>>? hints = null)
    {
        var row = PrismHintRow(ui, "WindowHints");
        ui.Pin(board, row, null, null, 56, 26);
        PrismWindowHints(window.Dialog, row, hints ?? ((confirm, back) => [new(confirm, T("Confirmar", "Confirm"), null), new(back, T("Volver", "Back"), window.Dialog.Hide)]));
    }

    /// <summary>A violet window has its own buttons: the common ones, hidden with the frame it replaces, leave their names free.</summary>
    private static void RetireActions(UniversalWindow window)
    {
        window.Apply.Name = "RetiredApply";
        window.Cancel.Name = "RetiredCancel";
    }

    /// <summary>One of the common buttons of a window (Apply, Cancel), in the look and the place of a violet one.</summary>
    private static Button AdoptAction(PrismUi ui, Button button, Container parent, string text, string? icon, PrismButton kind, float height = 64, float size = 20)
    {
        button.GetParent()?.RemoveChild(button);
        button.Text = text;
        button.Icon = icon is null ? null : UniversalIcons.Get(icon, ui.Pi(24));
        button.Alignment = HorizontalAlignment.Center;
        button.CustomMinimumSize = new Vector2(0, ui.Ph(height));
        button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        button.MouseDefaultCursorShape = CursorShape.PointingHand;
        button.AddThemeConstantOverride("h_separation", ui.Pi(12));
        ui.Dress(button, kind, size);
        parent.AddChild(button);
        return button;
    }

    /// <summary>A section of the violet panel of a page: its icon, its name and a line about it.</summary>
    private static PrismCard PanelTab(PrismUi ui, string name, string icon, string title, string about = "", bool on = false)
    {
        var tab = new PrismCard(name, ui.Ph(64)) { AccessibilityName = title, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tab.Pad(ui, 16, 8, 16, 8);
        var row = ui.Row(14);
        tab.Content.AddChild(row);
        row.AddChild(ui.Icon(icon, 26));
        row.AddChild(ui.Two(title, about));
        ui.MarkCard(tab, on, Colors.Transparent, radius: 14, border: false);
        return tab;
    }

    private static void MarkPanelTab(PrismUi ui, PrismCard tab, bool on) => ui.MarkCard(tab, on, Colors.Transparent, radius: 14, border: false);

    /// <summary>A button as wide as its column, with its icon and its text centred.</summary>
    private static Button WideButton(PrismUi ui, string name, string text, string icon, PrismButton kind = PrismButton.Plain, float height = 58)
    {
        // The text is centred in what its icon leaves free, so the two together are in the middle.
        float room = 24 + 24 + 12;
        var button = ui.Button(name, text.Length == 0 ? " " : text, null, kind, height, padLeft: 24 + 36);
        button.Alignment = HorizontalAlignment.Center;
        button.Draw += () =>
        {
            float wide = Math.Min(button.Size.X - ui.Px(room + 24), button.GetThemeFont("font").GetStringSize(button.Text, HorizontalAlignment.Left, -1, button.GetThemeFontSize("font_size")).X);
            float center = ui.Px(room) + (button.Size.X - ui.Px(room + 24)) / 2;
            var glyph = UniversalIcons.Get(icon, ui.Pi(24));
            button.DrawTexture(glyph, new Vector2(center - wide / 2 - ui.Px(12) - glyph.GetWidth(), (button.Size.Y - glyph.GetHeight()) / 2).Round(),
                button.GetThemeColor(button.Disabled ? "font_disabled_color" : "font_color"));
        };
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return button;
    }

    /// <summary>A chip with its icon.</summary>
    private static Button IconChip(PrismUi ui, string name, string text, string icon, bool on, float height = 44)
    {
        var chip = ui.Chip(name, text, on, height);
        chip.Icon = UniversalIcons.Get(icon, ui.Pi(18));
        chip.AddThemeConstantOverride("h_separation", ui.Pi(8));
        return chip;
    }

    private static HFlowContainer ChipFlow(PrismUi ui, string name, float gap = 8)
    {
        var flow = new HFlowContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        flow.AddThemeConstantOverride("h_separation", ui.Pi(gap));
        flow.AddThemeConstantOverride("v_separation", ui.Pi(gap));
        return flow;
    }

    private static GridContainer PrismGrid(PrismUi ui, string name, int columns, float gap = 12)
    {
        var grid = new GridContainer { Name = name, Columns = columns, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", ui.Pi(gap));
        grid.AddThemeConstantOverride("v_separation", ui.Pi(gap));
        SetWide(grid);
        return grid;
    }

    private static void Empty(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>The rows of a page beside its panel: left from the first control of a row goes to the panel, and right from the panel comes back.</summary>
    private static void LinkPanel(IReadOnlyList<Control> panel, Func<Control?> selected, IReadOnlyList<IReadOnlyList<Control>> rows)
    {
        LinkFocus(panel, vertical: true, around: true);
        var first = rows.FirstOrDefault(row => row.Count > 0)?[0];
        foreach (var tab in panel)
        {
            tab.FocusNeighborLeft = tab.GetPathTo(tab);
            tab.FocusNeighborRight = tab.GetPathTo(first ?? tab);
        }
        if (selected() is { } home)
            foreach (var row in rows.Where(row => row.Count > 0))
                row[0].FocusNeighborLeft = row[0].GetPathTo(home);
    }
}
