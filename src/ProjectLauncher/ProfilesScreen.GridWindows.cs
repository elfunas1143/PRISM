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
        EditSkin skin = EditSkin.Grid, string? subtitle = null)
    {
        if (actions.Count == 0)
            return;
        if (skin == EditSkin.Grid && !_display.HighContrast)
        {
            ShowGridCardMenu(name, title, subtitle, actions, opener);
            return;
        }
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
    /// The Grid's menus redesigned (2026-12-20): a heading that says what is selected, «Añadir widget», «Nueva carpeta»
    /// and «Nueva colección» as three large cards, the actions on this cell apart from those on the whole Grid, and
    /// «Terminar edición» as a green button. Every button keeps the action's text as its accessible name.
    /// </summary>
    private void ShowGridCardMenu(string name, string title, string? subtitle, IReadOnlyList<(string Text, string? Description, Action Run)> actions, Control? opener)
    {
        var window = CreateGridWindow(name, title, opener);
        window.Apply.Visible = false;
        window.Cancel.Text = T("Cerrar", "Close");
        int unit = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        int Px(float value) => (int)Math.Round(value * unit / 16f);
        if (subtitle is { Length: > 0 })
        {
            var under = new Label { Name = $"{name}Selection", Text = subtitle, ThemeTypeVariation = "UniversalCaption", ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
            // The title and, under it, what is selected.
            var words = (Control)window.Title.GetParent();
            int at = window.Title.GetIndex();
            var stack = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            stack.AddThemeConstantOverride("separation", 0);
            words.RemoveChild(window.Title);
            stack.AddChild(window.Title);
            stack.AddChild(under);
            words.AddChild(stack);
            words.MoveChild(stack, at);
        }
        window.Body.AddThemeConstantOverride("separation", Px(8));
        string widget = T("Añadir widget", "Add widget"), folder = T("Nueva carpeta", "New folder"), collection = T("Nueva colección", "New collection");
        string finish = T("Terminar edición", "Finish editing");
        string[] whole = [T("Restablecer diseño", "Reset layout"), T("Personalizar Cuadrícula", "Customise Grid"), T("Editar diseño", "Edit layout"),
            T("Volver a la cuadrícula", "Back to the grid")];
        var rows = new List<IEnumerable<Control?>>();
        int index = 0;
        Button Make((string Text, string? Description, Action Run) action)
        {
            var button = new Button { Name = $"{name}Action{index++}", AccessibilityName = action.Text, TooltipText = action.Description ?? "",
                SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.All };
            button.Pressed += () =>
            {
                window.Dialog.Hide();
                Callable.From(action.Run).CallDeferred();
            };
            return button;
        }
        string IconOf(string text) =>
            text == widget ? "layers" : text == folder ? "folder" : text == collection ? "collection" : text == finish ? "check"
            : text.Contains(T("hueco", "gap"), StringComparison.OrdinalIgnoreCase) ? "gap"
            : text.Contains(T("Eliminar", "Delete"), StringComparison.Ordinal) || text.Contains(T("Quitar", "Remove"), StringComparison.Ordinal) ? "trash"
            : text.Contains(T("Restablecer", "Reset"), StringComparison.Ordinal) ? "refresh"
            : text.Contains(T("Personalizar", "Customise"), StringComparison.Ordinal) ? "palette"
            : text.Contains(T("Abrir", "Open"), StringComparison.Ordinal) ? "folder"
            : text.Contains(T("Sacar", "Take"), StringComparison.Ordinal) ? "move"
            : text.Contains(T("Volver", "Back"), StringComparison.Ordinal) ? "back" : "edit";

        // The three big cards.
        var big = actions.Where(action => action.Text == widget || action.Text == folder || action.Text == collection).ToList();
        if (big.Count > 0)
        {
            var line = new HBoxContainer { Name = $"{name}Cards" };
            line.AddThemeConstantOverride("separation", Px(8));
            var cards = new List<Control>();
            foreach (var action in big)
            {
                var card = Make(action);
                card.CustomMinimumSize = new Vector2(0, Px(118));
                PaintGridCard(card, Px(18));
                var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
                column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                column.OffsetLeft = Px(8);
                column.OffsetRight = -Px(8);
                column.AddThemeConstantOverride("separation", Px(6));
                var glyph = GridGlyph(IconOf(action.Text), GridKit.IconTint(IconOf(action.Text)), Px(42));
                glyph.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
                column.AddChild(glyph);
                column.AddChild(GridCardText(action.Text, Px(14), 800, GridKit.Ink, center: true));
                if (action.Description is { Length: > 0 } description)
                    column.AddChild(GridCardText(description, Px(11), 600, GridKit.InkSoft, center: true, wrap: true));
                card.AddChild(column);
                line.AddChild(card);
                cards.Add(card);
            }
            window.Body.AddChild(line);
            rows.Add(cards);
        }

        void Section(string text, IEnumerable<(string Text, string? Description, Action Run)> items)
        {
            var list = items.ToList();
            if (list.Count == 0)
                return;
            // Only the Grid's own menu groups its actions; a short question (save the changes?) is just its answers.
            var label = new Label { Text = text, Visible = name == "GridContextMenu" };
            label.AddThemeFontOverride("font", GridFont(800));
            label.AddThemeFontSizeOverride("font_size", Px(11));
            label.AddThemeColorOverride("font_color", new Color(GridKit.Ink, 0.55f));
            window.Body.AddChild(label);
            foreach (var action in list)
            {
                var row = Make(action);
                row.CustomMinimumSize = new Vector2(0, Px(action.Description is { Length: > 0 } ? 58 : 48));
                PaintGridCard(row, Px(14));
                var holder = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                holder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                holder.OffsetLeft = Px(10);
                holder.OffsetRight = -Px(10);
                holder.AddThemeConstantOverride("separation", Px(10));
                string icon = IconOf(action.Text);
                bool danger = icon == "trash";
                holder.AddChild(GridGlyph(icon, danger ? new Color("e5484d") : GridKit.IconTint(icon), Px(30)));
                var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
                words.AddThemeConstantOverride("separation", 0);
                words.AddChild(GridCardText(action.Text, Px(14), 800, danger ? GridKit.Danger : GridKit.Ink));
                if (action.Description is { Length: > 0 } description)
                    words.AddChild(GridCardText(description, Px(12), 600, GridKit.InkSoft));
                holder.AddChild(words);
                row.AddChild(holder);
                window.Body.AddChild(row);
                rows.Add([row]);
            }
        }
        var rest = actions.Where(action => !big.Contains(action) && action.Text != finish).ToList();
        bool editing = actions.Any(action => action.Text == finish);
        bool grouped = name == "GridContextMenu";
        Section(editing ? T("ESTA CASILLA", "THIS CELL") : T("SELECCIÓN", "SELECTION"), rest.Where(action => !grouped || !whole.Contains(action.Text)));
        if (grouped)
            Section(T("TODA LA CUADRÍCULA", "THE WHOLE GRID"), rest.Where(action => whole.Contains(action.Text)));
        if (actions.FirstOrDefault(action => action.Text == finish) is { Text: not null } done)
        {
            var button = Make(done);
            button.Text = "✓  " + finish;
            button.CustomMinimumSize = new Vector2(0, Px(52));
            PaintGridButton(button, new Color("2fb36d"), Colors.White, Px(16), Px(10));
            button.AddThemeStyleboxOverride("focus", GridKit.Focus(Px(16), Px(10)));
            button.AddThemeFontOverride("font", GridFont(800));
            button.AddThemeFontSizeOverride("font_size", Px(16));
            window.Body.AddChild(button);
            rows.Add([button]);
        }
        rows.Add([window.Cancel]);
        SetFocusRows(null, [.. rows]);
        var first = rows.SelectMany(row => row).OfType<Control>().First();
        OpenPreferencesDialog(window.Dialog, new Vector2I(Px(600), Px(900)), first);
    }

    /// <summary>
    /// The three steps of the widget editor under its title (2026-12-20): Tipo, Estilo and Contenido. The step of the
    /// selected option lights up as you move, and choosing a step goes to its first option.
    /// </summary>
    private void AddWidgetSteps(UniversalWindow window, VBoxContainer settings)
    {
        if (_display.HighContrast)
            return;
        var steps = new HBoxContainer { Name = "GridWidgetSteps", MouseFilter = MouseFilterEnum.Pass };
        steps.AddThemeConstantOverride("separation", 6);
        var words = (Control)window.Title.GetParent();
        int at = window.Title.GetIndex();
        var stack = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        stack.AddThemeConstantOverride("separation", 6);
        words.RemoveChild(window.Title);
        stack.AddChild(window.Title);
        stack.AddChild(steps);
        words.AddChild(stack);
        words.MoveChild(stack, at);
        string[] names = [T("Tipo", "Type"), T("Estilo", "Style"), T("Contenido", "Content")];
        var pills = new List<Button>();
        for (int index = 0; index < names.Length; index++)
        {
            int step = index;
            var pill = new Button { Name = $"GridWidgetStep{index}", Text = $"{index + 1}  {names[index]}", FocusMode = FocusModeEnum.None,
                AccessibilityName = names[index] };
            pill.AddThemeFontOverride("font", GridFont(800));
            pill.AddThemeFontSizeOverride("font_size", 13);
            pill.Pressed += () => StepControls(step).FirstOrDefault()?.GrabFocus();
            steps.AddChild(pill);
            pills.Add(pill);
            if (index < names.Length - 1)
                steps.AddChild(new Label { Text = "›", VerticalAlignment = VerticalAlignment.Center, Modulate = new Color(GridKit.InkSoft, 0.7f) });
        }
        // The kind cards are step 1; the style of the chosen kind is step 2; the rest is what it shows (step 3).
        static bool IsStyle(Control control) => control.Name.ToString() is var name
            && (name.Contains("Style", StringComparison.Ordinal) || name.Contains("Design", StringComparison.Ordinal) || name.Contains("Theme", StringComparison.Ordinal)
                || name.Contains("Variant", StringComparison.Ordinal) || name.Contains("Look", StringComparison.Ordinal));
        int StepOf(Control control)
        {
            if (!settings.IsAncestorOf(control))
                return -1;
            if (settings.FindChild("GridWidgetKindCard", true, false) is Control kinds && kinds.IsAncestorOf(control))
                return 0;
            return IsStyle(control) ? 1 : 2;
        }
        IEnumerable<Control> StepControls(int step) => settings.FindChildren("*", "Control", true, false).OfType<Control>()
            .Where(control => control.FocusMode == FocusModeEnum.All && control.IsVisibleInTree() && StepOf(control) == step);
        void Light(int current)
        {
            for (int index = 0; index < pills.Count; index++)
            {
                bool on = index == current;
                var fill = on ? GridKit.Accent : GridKit.Track;
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
                    pills[index].AddThemeStyleboxOverride(state, GridKit.Box(fill, 40, 0, null, 6, 2));
                foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
                    pills[index].AddThemeColorOverride(colour, on ? GridKit.OnAccent : GridKit.InkSoft);
            }
        }
        Light(0);
        window.Dialog.GuiFocusChanged += control =>
        {
            int step = StepOf(control);
            if (step >= 0)
                Light(step);
        };
    }

    /// <summary>A white card of the Grid's menus, with the Grid's glowing outline when selected.</summary>
    private static void PaintGridCard(Button button, int radius)
    {
        button.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Card, radius, 1, GridKit.Line, 8, 2));
        button.AddThemeStyleboxOverride("hover", GridKit.Box(GridKit.Hover, radius, 1, GridKit.Line, 8, 2));
        button.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Pressed, radius, 1, GridKit.Line, 8, 2));
        button.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Pressed, radius, 1, GridKit.Line, 8, 2));
        button.AddThemeStyleboxOverride("focus", GridKit.Focus(radius, 8));
    }

    /// <summary>An icon in a soft square of its colour.</summary>
    private static Control GridGlyph(string icon, Color tint, int side)
    {
        if (tint != new Color("e5484d"))
            tint = GridKit.Tone(tint);
        var square = new PanelContainer { CustomMinimumSize = new Vector2(side, side), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        square.AddThemeStyleboxOverride("panel", GridKit.Box(new Color(tint, 0.14f), side / 3, 0, null, 0));
        square.AddChild(new TextureRect
        {
            Texture = UniversalIcons.Get(icon, side), Modulate = tint, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(side * 0.56f, side * 0.56f),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore
        });
        return square;
    }

    private Label GridCardText(string text, int size, int weight, Color colour, bool center = false, bool wrap = false)
    {
        var label = new Label
        {
            Text = text, MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            ClipText = !wrap, TextOverrunBehavior = wrap ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis
        };
        label.AddThemeFontOverride("font", GridFont(weight));
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        return label;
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
            sample.AddThemeStyleboxOverride("panel", GridKit.Box(new Color("#" + value), 18, 2, GridKit.Raised, 0, 6));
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
