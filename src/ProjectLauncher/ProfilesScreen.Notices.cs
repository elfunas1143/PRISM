using Godot;

/// <summary>
/// The universal confirmations and notices (R2): small centred windows with a clear title and a brief explanation.
/// Destructive confirmations start on Cancel and ignore a press left over from the previous window; notices offer
/// the technical details on request instead of showing an exception as their content (the log keeps them).
/// </summary>
public partial class ProfilesScreen
{
    private enum NoticeKind { Information, Warning, Error }

    /// <param name="destructive">Removes or loses something: the action reads in red and Cancel is selected.</param>
    private void ShowConfirm(string name, string title, string message, string action, Action confirmed, Control? opener, bool destructive = true,
        CheckBox? choice = null)
    {
        // Over the Grid (2026-12-20): its light window with a large icon on top, centred text and a red action.
        bool grid = FrontInterface()?.Type == ProjectLauncher.Core.LauncherInterface.Grid && !_display.HighContrast;
        var window = grid ? CreateGridWindow(name, title, opener) : CreateUniversalWindow(name, title, opener);
        int unit = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        if (grid)
        {
            var danger = new Color("e5484d");
            var tint = destructive ? danger : GridKit.Accent;
            int side = unit * 4;
            var badge = new PanelContainer { Name = "ConfirmIcon", CustomMinimumSize = new Vector2(side, side), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            badge.AddThemeStyleboxOverride("panel", GridKit.Box(new Color(tint, 0.13f), side / 2, 0, null, 0));
            badge.AddChild(new TextureRect
            {
                Texture = UniversalIcons.Get(destructive ? "warning" : "info", side), Modulate = tint, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(side * 0.5f, side * 0.5f),
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter
            });
            window.Body.AddChild(badge);
            window.Title.HorizontalAlignment = HorizontalAlignment.Center;
            window.Title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            window.Body.AddChild(new Label
            {
                Name = "ConfirmMessage", Text = message, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center
            });
            window.Apply.Text = action;
            window.Cancel.Text = T("Cancelar", "Cancel");
            if (destructive)
            {
                PaintGridButton(window.Apply, danger, Colors.White, 22, unit);
                window.Apply.AddThemeStyleboxOverride("focus", GridKit.Focus(22, unit));
            }
        }
        else
        {
            window.Header.AddChild(new TextureRect
            {
                Texture = UniversalIcons.Get(destructive ? "warning" : "info", (int)(unit * 1.8f)),
                StretchMode = TextureRect.StretchModeEnum.KeepCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = destructive ? new Color("#ffb4a8") : Colors.White
            });
            window.Header.MoveChild(window.Header.GetChild(window.Header.GetChildCount() - 1), 0);
            window.Body.AddChild(new Label { Name = "ConfirmMessage", Text = message, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            window.Apply.Text = action;
            window.Cancel.Text = T("Cancelar", "Cancel");
            if (destructive)
                window.Apply.AddThemeColorOverride("font_color", new Color("#ff8a80"));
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
        if (choice is not null)
        {
            window.Body.AddChild(choice);
            SetFocusRows(window.Cancel, [choice], [window.Cancel, window.Apply]);
        }
        else
            SetPreferencesFocus(window.Apply, window.Cancel);
        OpenPreferencesDialog(window.Dialog, new Vector2I(520, grid ? 460 : 320), destructive ? window.Cancel : window.Apply);
    }

    /// <summary>A notice or an error: what happened, briefly, and how to go on; the technical details on request.</summary>
    private void ShowNotice(string name, NoticeKind kind, string title, string message, string? details, Control? opener)
    {
        var window = CreateUniversalWindow(name, title, opener);
        // R16: an important error comes in this window with a discreet sound of the active interface.
        if (kind == NoticeKind.Error)
            PlayInterfaceCue(InterfaceCue.Error);
        window.Header.AddChild(new TextureRect
        {
            Texture = UniversalIcons.Get(kind switch { NoticeKind.Error => "error", NoticeKind.Warning => "warning", _ => "info" },
                (int)((Theme?.DefaultFontSize ?? 16) * 1.8f)),
            StretchMode = TextureRect.StretchModeEnum.KeepCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Modulate = kind == NoticeKind.Error ? new Color("#ff8a80") : kind == NoticeKind.Warning ? new Color("#ffd180") : Colors.White
        });
        window.Header.MoveChild(window.Header.GetChild(window.Header.GetChildCount() - 1), 0);
        window.Body.AddChild(new Label { Name = "NoticeMessage", Text = message, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        window.Apply.Text = T("Aceptar", "OK");
        window.Apply.Pressed += window.Dialog.Hide;
        window.Cancel.Hide();
        if (!string.IsNullOrWhiteSpace(details))
        {
            var text = new Label
            {
                Name = "NoticeDetails", Text = details, Visible = false, AutowrapMode = TextServer.AutowrapMode.Arbitrary,
                ThemeTypeVariation = "UniversalCaption"
            };
            window.Body.AddChild(text);
            var toggle = new Button { Name = "NoticeShowDetails", Text = T("Ver detalles", "Show details") };
            window.Actions.AddChild(toggle);
            window.Actions.MoveChild(toggle, 0);
            toggle.Pressed += () =>
            {
                text.Visible = !text.Visible;
                toggle.Text = text.Visible ? T("Ocultar detalles", "Hide details") : T("Ver detalles", "Show details");
                Callable.From(() => FitWindow(window.Dialog)).CallDeferred();
            };
            SetPreferencesFocus(window.Apply, toggle);
        }
        else
            SetFocusCycle([window.Apply]);
        OpenPreferencesDialog(window.Dialog, new Vector2I(520, 420), window.Apply);
    }
}
