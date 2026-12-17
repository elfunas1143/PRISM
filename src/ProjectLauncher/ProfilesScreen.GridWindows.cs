using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Windows with the Grid's own look (instrucción del usuario, 2026-12-15): the edit panel, the edit-mode menu, the
/// colour window, folders, collections and the widget editor. They are universal windows (nesting, Back, focus) dressed
/// as the Grid: light rounded panel, the Grid's font and the cyan selection.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>A window over the Grid that previews on it: no dimming or blur underneath.</summary>
    private const string WindowLiveMeta = "universal_live";

    /// <summary>The hints a window shows instead of Select and Close.</summary>
    private readonly Dictionary<ulong, Func<List<ControlHint>>> _windowHints = [];

    private UniversalWindow CreateGridWindow(string name, string title, Control? opener, bool live = false, bool side = false)
    {
        var window = CreateUniversalWindow(name, title, opener);
        if (!_display.HighContrast)
            window.Dialog.Theme = GridKit.WindowTheme(Theme, GridFont(600), GridFont(800));
        if (live)
            window.Dialog.SetMeta(WindowLiveMeta, true);
        if (side)
            window.Dialog.SetMeta(WindowSideMeta, true);
        window.Dialog.PopupHide += () => _windowHints.Remove(window.Dialog.GetInstanceId());
        return window;
    }

    /// <summary>A title in bold with an optional line underneath that says what it does.</summary>
    private VBoxContainer GridOptionHeading(string title, string? description = null)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 2);
        box.AddChild(new Label { Text = title, ThemeTypeVariation = "GridSection", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        if (description is { Length: > 0 })
            box.AddChild(new Label { Text = description, ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        return box;
    }

    /// <summary>
    /// A short menu of actions in the Grid's look (the edit-mode menu, a folder's or a widget's options): one large
    /// rounded button per action, with a line that says what it does.
    /// </summary>
    private void ShowGridMenu(string name, string title, IReadOnlyList<(string Text, string? Description, Action Run)> actions, Control? opener,
        EditSkin skin = EditSkin.Grid)
    {
        if (actions.Count == 0)
            return;
        var window = CreateEditWindow(skin, name, title, opener);
        window.Apply.Visible = false;
        window.Cancel.Text = T("Cerrar", "Close");
        var buttons = new List<Control>();
        int index = 0;
        foreach (var (text, description, run) in actions)
        {
            var button = new Button
            {
                Name = $"{name}Action{index++}", Text = description is { Length: > 0 } ? $"{text}\n{description}" : text,
                Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = text,
                CustomMinimumSize = new Vector2(0, 56)
            };
            button.Pressed += () =>
            {
                window.Dialog.Hide();
                // The window has gone before the action opens its own.
                Callable.From(run).CallDeferred();
            };
            window.Body.AddChild(button);
            buttons.Add(button);
        }
        SetFocusRows(null, [.. buttons.Select(button => (IEnumerable<Control?>)[button]), [window.Cancel]]);
        OpenPreferencesDialog(window.Dialog, new Vector2I(560, 760), buttons[0]);
    }

    /// <summary>
    /// A colour for the Grid's background: HEX, a picker for any colour and suggested colours. Every change shows at
    /// once through <paramref name="changed"/>; closing without «Usar color» gives the first colour back.
    /// </summary>
    private void ShowGridColor(string title, string initial, Control? opener, Action<string> changed, EditSkin skin = EditSkin.Grid)
    {
        // The XMB's panel stands at the right edge, so its colour window opens at the left; the Shelf's panel stands at
        // the left, so its colour window opens at the top right, with the room still in view.
        // With the Shelf's panel on the right (its television), the colour window opens at the left instead.
        bool panelOnRight = _windowLayer.Active?.HasMeta(WindowSideRightMeta) == true;
        var window = CreateEditWindow(skin, "GridColor", title, opener, live: true, side: skin != EditSkin.Shelf || panelOnRight);
        if (skin == EditSkin.Shelf && !panelOnRight)
            window.Dialog.SetMeta(WindowTopRightMeta, true);
        window.Apply.Text = T("Usar color", "Use colour");
        string chosen = initial;
        bool applied = false;
        var sample = new Panel { Name = "GridColorSample", CustomMinimumSize = new Vector2(64, 64), MouseFilter = Control.MouseFilterEnum.Ignore };
        var hex = new LineEdit
        {
            Name = "GridColorHex", MaxLength = 7, SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "#A0C4FF",
            AccessibilityName = T("Color en hexadecimal", "Hexadecimal colour"), Text = "#" + initial.ToUpperInvariant()
        };
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 14);
        top.AddChild(sample);
        var hexColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hexColumn.AddChild(new Label { Text = T("Color HEX", "HEX colour"), ThemeTypeVariation = "GridSection" });
        hexColumn.AddChild(hex);
        top.AddChild(hexColumn);
        window.Body.AddChild(top);
        var status = new Label { Name = "GridColorStatus", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        window.Body.AddChild(status);
        var picker = new ColorPicker
        {
            Name = "GridColorPicker", EditAlpha = false, PresetsVisible = false, CanAddSwatches = false, ColorModesVisible = false,
            HexVisible = false, SamplerVisible = false, SlidersVisible = false, PickerShape = ColorPicker.PickerShapeType.HsvRectangle,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, Color = new Color("#" + initial)
        };
        window.Body.AddChild(picker);
        window.Body.AddChild(new Label { Text = T("Sugeridos", "Suggested"), ThemeTypeVariation = "GridSection" });
        var grid = new GridContainer { Name = "GridColorSwatches", Columns = 8 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        window.Body.AddChild(grid);
        string[] suggested = [.. GridThemes.All.SelectMany(theme => new[] { theme.First, theme.Second }).Distinct(),
            "ffffff", "000000", "5b6cf0", "38c8f0", "e25555", "41b07f", "f39745", "8366dd"];
        var swatches = new List<Control>();
        foreach (string colour in suggested.Distinct())
        {
            var swatch = new GridSwatch($"GridColorSwatch{swatches.Count}", new Color("#" + colour), new Color("#" + colour), "#" + colour.ToUpperInvariant())
            {
                CustomMinimumSize = new Vector2(46, 46)
            };
            swatch.Pressed += () =>
            {
                hex.Text = "#" + colour.ToUpperInvariant();
                Choose(colour);
            };
            grid.AddChild(swatch);
            swatches.Add(swatch);
        }
        picker.ColorChanged += colour =>
        {
            string value = colour.ToHtml(false).ToLowerInvariant();
            hex.Text = "#" + value.ToUpperInvariant();
            Choose(value, fromPicker: true);
        };
        hex.TextChanged += text =>
        {
            string value = GridColors.Valid(text, "");
            if (value.Length == 6)
                Choose(value);
            else
                status.Text = T("Escribe un color como #A0C4FF.", "Type a colour such as #A0C4FF.");
        };
        hex.TextSubmitted += _ => window.Apply.EmitSignal(BaseButton.SignalName.Pressed);
        window.Apply.Pressed += () =>
        {
            applied = true;
            window.Dialog.Hide();
        };
        window.Dialog.PopupHide += () =>
        {
            if (!applied && chosen != initial)
                changed(initial);
        };
        Paint(initial);

        void Choose(string value, bool fromPicker = false)
        {
            chosen = value;
            if (!fromPicker)
                picker.Color = new Color("#" + value);
            Paint(value);
            changed(value);
        }

        void Paint(string value)
        {
            sample.AddThemeStyleboxOverride("panel", GridKit.Box(new Color("#" + value), 18, 2, Colors.White, 0, 6));
            status.Text = "#" + value.ToUpperInvariant();
        }

        var rows = new List<IEnumerable<Control?>> { new Control[] { hex } };
        for (int start = 0; start < swatches.Count; start += grid.Columns)
            rows.Add(swatches.Skip(start).Take(grid.Columns));
        rows.Add([window.Cancel, window.Apply]);
        SetFocusRows(window.Apply, [.. rows]);
        OpenPreferencesDialog(window.Dialog, new Vector2I(520, 900), hex);
    }
}
