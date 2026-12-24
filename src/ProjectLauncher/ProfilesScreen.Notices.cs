using Godot;

/// <summary>
/// The universal confirmations and notices (R2; look «Banda» of the canvas approved 2026-12-24): a band across the whole
/// screen with the faces of the prism, a hexagon that says what it is about, a clear title and a brief explanation.
/// Destructive confirmations start on Cancel and ignore a press left over from the previous window; notices offer
/// the technical details on request instead of showing an exception as their content (the log keeps them).
/// </summary>
public partial class ProfilesScreen
{
    private enum NoticeKind { Information, Warning, Error }

    /// <summary>The band: its texts go in the column, its buttons one under the other at the right.</summary>
    private (UniversalWindow Window, PrismUi Ui, VBoxContainer Texts, VBoxContainer Buttons) CreateBand(string name, string title, Control? opener, string icon, Color fill, Color ink)
    {
        var (window, ui, board) = CreatePrismWindow(name, title, opener, back: _display.HighContrast ? new Color(0, 0, 0, 0.8f) : new Color(13 / 255f, 9 / 255f, 26 / 255f, 0.6f));
        window.Dialog.SetMeta(PrismBlurMeta, true);
        var middle = ui.Column(0, "BandPlace");
        middle.Alignment = BoxContainer.AlignmentMode.Center;
        board.AddChild(middle);
        middle.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var band = ui.Panel(ui.Window);
        band.Name = "Box";
        band.MouseFilter = MouseFilterEnum.Stop;
        band.CustomMinimumSize = ui.V(0, 330);
        band.ClipContents = true;
        middle.AddChild(band);
        if (!ui.Contrast)
            band.AddChild(new PrismFacets(ui, 1680, 330).Face(ui.PanelMid, 0, 0, 420, 0, 300, 330, 0, 330).Face(ui.PanelTop, 0, 0, 210, 165, 0, 330));
        var lines = ui.Column();
        band.AddChild(lines);
        lines.AddChild(Line());
        lines.AddChild(PrismUi.Spring(vertical: true));
        lines.AddChild(Line());
        var row = ui.Row(110);
        band.AddChild(ui.Inset(row, 130, 28, 120, 28));
        row.AddChild(ui.Badged(icon, 170, fill, ink));
        var texts = ui.Column(14, "BandTexts");
        texts.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(texts);
        row.AddChild(texts);
        texts.AddChild(ui.Label(title, 42, 700, line: 52, wrap: true, name: "BandTitle"));
        var buttons = ui.Column(14, "BandButtons");
        buttons.Alignment = BoxContainer.AlignmentMode.Center;
        buttons.CustomMinimumSize = new Vector2(ui.Px(300) * Math.Max(1, ui.TextScale * 0.9f), 0);
        row.AddChild(buttons);
        FootHints(window, ui, board);
        return (window, ui, texts, buttons);

        ColorRect Line() => new() { Color = ui.Stroke, CustomMinimumSize = new Vector2(0, Math.Max(1, ui.Px(2))), MouseFilter = MouseFilterEnum.Ignore };
    }

    /// <param name="destructive">Removes or loses something: the action reads in red and Cancel is selected.</param>
    /// <param name="icon">What the confirmation is about; the bin when it removes something.</param>
    private void ShowConfirm(string name, string title, string message, string action, Action confirmed, Control? opener, bool destructive = true,
        PrismToggle? choice = null, string? icon = null)
    {
        icon ??= destructive ? "trash" : "info";
        var colors = NewPrism();
        // Red is for what is removed; leaving, restarting or changing something keeps the violet or the amber.
        var (fill, ink) = icon switch { "trash" => (colors.DangerFill, colors.DangerInk), "warning" => (colors.Amber, colors.AmberInk), _ => (colors.Badge, colors.Text) };
        var (window, ui, texts, buttons) = CreateBand(name, title, opener, icon, fill, ink);
        texts.AddChild(ui.Label(message, 22, 400, ui.Soft, 32, wrap: true, name: "ConfirmMessage"));
        if (choice is not null)
            texts.AddChild(choice);
        if (destructive)
        {
            AdoptAction(ui, window.Cancel, buttons, T("Cancelar", "Cancel"), "prism-close", PrismButton.Main);
            AdoptAction(ui, window.Apply, buttons, action, icon, PrismButton.Danger);
        }
        else
        {
            AdoptAction(ui, window.Apply, buttons, action, icon == "info" ? "check" : icon, PrismButton.Main);
            AdoptAction(ui, window.Cancel, buttons, T("Cancelar", "Cancel"), "prism-close", PrismButton.Plain);
        }
        // A confirm button still held from the previous window (or repeating) is not a decision: the action waits for
        // it to be released and pressed again.
        bool armed = !Input.IsActionPressed("ui_accept");
        window.Dialog.WindowInput += input =>
        {
            if (input.IsActionReleased("ui_accept"))
                armed = true;
        };
        window.Apply.Pressed += () =>
        {
            if (!armed)
                return;
            window.Dialog.Hide();
            confirmed();
        };
        Control[] order = destructive ? [window.Cancel, window.Apply] : [window.Apply, window.Cancel];
        if (choice is null)
            SetFocusRows(null, [order[0]], [order[1]]);
        else
            SetFocusRows(null, [choice], [order[0]], [order[1]]);
        OpenFullScreenWindow(window.Dialog, order[0]);
    }

    /// <summary>A notice or an error: what happened, briefly, and how to go on; the technical details on request.</summary>
    private void ShowNotice(string name, NoticeKind kind, string title, string message, string? details, Control? opener)
    {
        var colors = NewPrism();
        bool problem = kind != NoticeKind.Information;
        var (window, ui, texts, buttons) = CreateBand(name, title, opener, problem ? "warning" : "info", problem ? colors.Amber : colors.Badge, problem ? colors.AmberInk : colors.Text);
        // R16: an important error comes in this window with a discreet sound of the active interface.
        if (kind == NoticeKind.Error)
            PlayInterfaceCue(InterfaceCue.Error);
        texts.AddChild(ui.Label(message, 22, 400, ui.Soft, 32, wrap: true, name: "NoticeMessage"));
        window.Cancel.Name = "RetiredCancel";
        AdoptAction(ui, window.Apply, buttons, T("Aceptar", "OK"), "check", PrismButton.Main);
        window.Apply.Pressed += window.Dialog.Hide;
        if (!string.IsNullOrWhiteSpace(details))
        {
            var well = ui.Panel(ui.Well, 12, ui.Contrast ? 2 : 0, ui.Edge, 18, 14);
            well.Visible = false;
            var text = ui.Label(details, 17, 400, ui.Dim, 26, name: "NoticeDetails");
            text.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            // A very long one is cut: the log has it whole.
            text.MaxLinesVisible = 12;
            text.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            text.Visible = false;
            well.AddChild(text);
            texts.AddChild(well);
            var toggle = WideButton(ui, "NoticeShowDetails", T("Ver detalles", "Show details"), "document", height: 64);
            buttons.AddChild(toggle);
            toggle.Pressed += () =>
            {
                text.Visible = well.Visible = !text.Visible;
                toggle.Text = text.Visible ? T("Ocultar detalles", "Hide details") : T("Ver detalles", "Show details");
            };
            SetFocusRows(null, [window.Apply], [toggle]);
        }
        else
            SetFocusCycle([window.Apply]);
        OpenFullScreenWindow(window.Dialog, window.Apply);
    }
}
