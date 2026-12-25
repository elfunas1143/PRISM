using Godot;

/// <summary>
/// «Editar interfaz» of the Shelf and the XMB (instrucción del usuario, 2026-12-16): one window by categories, as the
/// Grid's panel, changed with LB and RB or Q and E. Every change shows on the interface at once; Guardar keeps it,
/// Descartar puts everything back as it was when the panel opened, and Back with changes asks which. Each interface
/// dresses the panel in its own look (<see cref="EditKit"/>) and fills its categories.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record EditCategory(string Key, string Title, string Short);

    private enum EditCue { Move, Page }

    /// <summary>What an interface gives its panel.</summary>
    private sealed record EditPanelSpec(string Name, EditSkin Skin, IReadOnlyList<EditCategory> Categories, Action<EditPanel> Build,
        Func<bool> Dirty, Action Discard)
    {
        /// <summary>A category was entered (the Shelf aims its camera at what it edits).</summary>
        public Action<string>? Entered { get; init; }
        /// <summary>The panel closed in any way, after the changes were kept or put back.</summary>
        public Action? Closed { get; init; }
        public Action<EditCue>? Sound { get; init; }
        /// <summary>The categories that stand the panel on the right, so what they edit stays in view (the Shelf's television).</summary>
        public Func<string, bool>? OnRight { get; init; }
        public string SavedText { get; init; } = "";
        public string DiscardedText { get; init; } = "";
    }

    /// <summary>
    /// Opens the interface's panel again at <paramref name="category"/> once nothing else is open over it: Back, or
    /// finishing, in one of the panel's modes or windows returns to the panel instead of the interface (2026-12-17).
    /// </summary>
    private void ReturnToEdit(string category) => Callable.From(() =>
    {
        if (_windowLayer.Count > 0 || UniversalMenuOpen || _interface is not { EditInterfaceAt: { } open } context
            || !IsInstanceValid(context.Surface) || !context.Surface.IsInsideTree())
            return;
        open(category);
    }).CallDeferred();

    /// <summary>A window with the look of an interface; the Grid's are made by <see cref="CreateGridWindow"/>.</summary>
    private UniversalWindow CreateEditWindow(EditSkin skin, string name, string title, Control? opener, bool live = false, bool side = false)
    {
        if (skin is EditSkin.Grid or EditSkin.Wii or EditSkin.Spiral or EditSkin.Console)
            return CreateGridWindow(name, title, opener, live, side);
        var window = CreateUniversalWindow(name, title, opener);
        if (!_display.HighContrast)
            window.Dialog.Theme = EditKit.WindowTheme(skin, Theme);
        if (live)
            window.Dialog.SetMeta(WindowLiveMeta, true);
        if (side)
            window.Dialog.SetMeta(WindowSideMeta, true);
        window.Dialog.PopupHide += () => _windowHints.Remove(window.Dialog.GetInstanceId());
        return window;
    }

    /// <summary>The look of the windows opened over an interface; none in high contrast, which keeps the universal one.</summary>
    private EditSkin? SkinOver(ProjectLauncher.Core.LauncherInterface? type) => _display.HighContrast ? null : type switch
    {
        ProjectLauncher.Core.LauncherInterface.Grid => EditSkin.Grid,
        ProjectLauncher.Core.LauncherInterface.Shelf => EditSkin.Shelf,
        ProjectLauncher.Core.LauncherInterface.Xmb => EditSkin.Xmb,
        ProjectLauncher.Core.LauncherInterface.Panel => EditSkin.Panel,
        ProjectLauncher.Core.LauncherInterface.Wii => EditSkin.Wii,
        ProjectLauncher.Core.LauncherInterface.Spiral => EditSkin.Spiral,
        { } console when ProjectLauncher.Core.LauncherInterfaces.IsConsole(console) => EditSkin.Console,
        _ => null
    };

    /// <summary>
    /// The options and the search over the Shelf and the XMB (instrucción del usuario, 2026-12-24), in their own look as
    /// the side menu: rows as book spines with an amber lamp, or plain lines with the white light of the console.
    /// </summary>
    private UniversalWindow CreateOwnWindow(EditSkin? skin, string name, string title, Control? opener)
    {
        // White plastic over the Wii menu and Espiral, as the light windows of the Grid with the console's blue.
        if (skin is EditSkin.Wii or EditSkin.Spiral or EditSkin.Console)
            return CreateGridWindow(name, title, opener);
        if (skin is not (EditSkin.Shelf or EditSkin.Xmb or EditSkin.Panel))
            return CreateUniversalWindow(name, title, opener);
        var window = CreateEditWindow(skin.Value, name, title, opener);
        window.Dialog.Theme = EditKit.MenuTheme(skin.Value, Theme);
        window.Body.AddThemeConstantOverride("separation", skin == EditSkin.Shelf ? 6 : 0);
        // The bookcase stays in view at the left of its options.
        if (skin == EditSkin.Shelf)
            window.Dialog.SetMeta(WindowSideRightMeta, true);
        return window;
    }

    /// <summary>The heading of a group of rows, in the look of the interface.</summary>
    private Control OwnHeading(EditSkin? skin, string name, string text)
    {
        int unit = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        int Px(float value) => (int)Math.Round(value * unit / 16f);
        var label = new Label { Name = name, Text = skin == EditSkin.Shelf ? text.ToUpper(System.Globalization.CultureInfo.CurrentCulture) : text, ThemeTypeVariation = "UniversalCaption" };
        if (skin is not (EditSkin.Shelf or EditSkin.Xmb or EditSkin.Panel))
            return label;
        label.AddThemeFontSizeOverride("font_size", Px(skin == EditSkin.Shelf ? 13 : 15));
        return EditKit.MenuHeading(skin.Value, label, Px(34), Px);
    }

    private EditPanel ShowEditPanel(EditPanelSpec spec, Control? opener, string? start = null)
    {
        var panel = new EditPanel(this, spec);
        panel.Open(opener, start ?? spec.Categories[0].Key);
        return panel;
    }

    /// <summary>The open panel: its categories, its controls and the way changes are kept or put back.</summary>
    private sealed class EditPanel
    {
        private readonly ProfilesScreen _screen;
        private readonly List<IEnumerable<Control?>> _rows = [];
        private readonly List<Button> _tabs = [];
        private Label _previous = null!, _next = null!;
        private bool _closing;

        public EditPanel(ProfilesScreen screen, EditPanelSpec spec)
        {
            _screen = screen;
            Spec = spec;
        }

        public EditPanelSpec Spec { get; }
        public UniversalWindow Window { get; private set; } = null!;
        public PopupPanel Dialog => Window.Dialog;
        public VBoxContainer Body => Window.Body;
        public string Category { get; private set; } = "";
        public bool IsOpen => IsInstanceValid(Window.Dialog) && Window.Dialog.Visible && !_closing;
        private EditSkin Skin => Spec.Skin;
        private string Prefix => Spec.Name.Replace("Interface", "", StringComparison.Ordinal);

        private string T(string spanish, string english) => _screen.T(spanish, english);

        public void Open(Control? opener, string start)
        {
            bool xmb = Skin == EditSkin.Xmb;
            Window = _screen.CreateEditWindow(Skin, Spec.Name, T("Editar interfaz", "Edit interface"), opener, live: true, side: !xmb);
            if (xmb)
                Dialog.SetMeta(WindowBandMeta, true);
            Window.Apply.Text = T("Guardar", "Save");
            Window.Cancel.Text = T("Descartar", "Discard");
            Category = Spec.Categories.Any(item => item.Key == start) ? start : Spec.Categories[0].Key;

            // Category tabs under the title, with the shoulder buttons that change them at both ends.
            var tabsRow = new HBoxContainer { Name = Prefix + "Tabs" };
            tabsRow.AddThemeConstantOverride("separation", xmb ? 2 : 6);
            Window.Frame.AddChild(tabsRow);
            Window.Frame.MoveChild(tabsRow, Window.Header.GetIndex() + 1);
            _previous = EditKit.Badge(Skin, Prefix + "TabsPrevious");
            _next = EditKit.Badge(Skin, Prefix + "TabsNext");
            tabsRow.AddChild(_previous);
            foreach (var value in Spec.Categories)
            {
                var tab = new Button
                {
                    Name = $"{Prefix}Tab{value.Key}", Text = value.Short, TooltipText = value.Title, AccessibilityName = value.Title,
                    FocusMode = Control.FocusModeEnum.None, ToggleMode = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                };
                string key = value.Key;
                tab.Pressed += () => Select(key);
                tabsRow.AddChild(tab);
                _tabs.Add(tab);
            }
            tabsRow.AddChild(_next);
            _screen.InputKindChanged += PaintTabs;
            Dialog.TreeExiting += () => _screen.InputKindChanged -= PaintTabs;

            _screen._windowHints[Dialog.GetInstanceId()] = () =>
            {
                bool controller = _screen._lastInput == InputKind.Controller;
                var symbols = _screen.CurrentSymbols();
                return
                [
                    new(controller ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols)} {LauncherInput.ButtonName(JoyButton.RightShoulder, symbols)}" : "Q E",
                        T("Categoría", "Category"), () => Step(1)),
                    new(controller ? "◀ ▶" : "← →", T("Cambiar", "Change"), null),
                    new(controller ? LauncherInput.ButtonLabel(symbols, _screen._controls.Confirm) : "Enter", T("Elegir", "Choose"), null),
                    new(controller ? LauncherInput.ButtonLabel(symbols, _screen._controls.Back) : "Esc", T("Cerrar", "Close"), () => Leave(Window.Apply))
                ];
            };
            Dialog.WindowInput += input =>
            {
                int step = input switch
                {
                    InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
                    InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
                    InputEventKey { Pressed: true, Echo: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.Q } => -1,
                    InputEventKey { Pressed: true, Echo: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.E } => 1,
                    _ => 0
                };
                if (step == 0 || Dialog.GuiGetFocusOwner() is LineEdit)
                    return;
                Dialog.SetInputAsHandled();
                Step(step);
            };

            // Back asks what to do with the changes; with none it just closes. A popup closes itself on Back before
            // its input reaches the window, so the panel is not a popup (as the Grid's).
            Dialog.PopupWindow = false;
            _screen._windowBack[Dialog.GetInstanceId()] = () =>
            {
                // Opened after Back has been handled, so the question does not receive the same Back.
                var from = Dialog.GuiGetFocusOwner();
                Callable.From(() =>
                {
                    if (IsInstanceValid(Dialog) && Dialog.Visible)
                        Leave(from);
                }).CallDeferred();
                return true;
            };
            Window.Apply.Pressed += () => Finish(save: true);
            // Without this, Cancel's own handler would close the window before Descartar puts things back.
            foreach (var connection in Window.Cancel.GetSignalConnectionList(BaseButton.SignalName.Pressed))
                Window.Cancel.Disconnect(BaseButton.SignalName.Pressed, connection["callable"].AsCallable());
            Window.Cancel.Pressed += () => Finish(save: false);
            Dialog.PopupHide += () =>
            {
                // Closed in any other way (the screen changed): unsaved changes are put back.
                if (!_closing && Spec.Dirty())
                    Spec.Discard();
                _closing = true;
                Spec.Closed?.Invoke();
            };

            Build(null);
            PaintTabs();
            Side();
            _screen.OpenPreferencesDialog(Dialog, xmb ? new Vector2I(600, 2000) : new Vector2I(660, 1000), FirstFocus() ?? Window.Apply);
            Spec.Entered?.Invoke(Category);
        }

        private void PaintTabs()
        {
            if (!IsInstanceValid(Dialog))
                return;
            bool controller = _screen._lastInput == InputKind.Controller;
            _previous.Text = controller ? LauncherInput.ButtonName(JoyButton.LeftShoulder, _screen.CurrentSymbols()) : "Q";
            _next.Text = controller ? LauncherInput.ButtonName(JoyButton.RightShoulder, _screen.CurrentSymbols()) : "E";
            for (int index = 0; index < _tabs.Count; index++)
            {
                bool on = Spec.Categories[index].Key == Category;
                _tabs[index].SetPressedNoSignal(on);
                if (!_screen._display.HighContrast)
                    EditKit.PaintTab(_tabs[index], Skin, on);
            }
        }

        private void Step(int step)
        {
            int at = Spec.Categories.ToList().FindIndex(item => item.Key == Category);
            Select(Spec.Categories[(at + step + Spec.Categories.Count) % Spec.Categories.Count].Key);
        }

        public void Select(string key)
        {
            if (key == Category || !IsOpen)
                return;
            Category = key;
            Spec.Sound?.Invoke(EditCue.Page);
            PaintTabs();
            Side();
            _screen.FitWindow(Dialog);
            Build(null);
            (FirstFocus() ?? Window.Apply).GrabFocus();
            Window.Scroll.ScrollVertical = 0;
            Spec.Entered?.Invoke(Category);
        }

        private Control? FirstFocus() => FirstOption(Body);

        /// <summary>
        /// Applies a change to the interface underneath, which may rebuild itself: the panel (or the window opened from
        /// it, such as the colour window) keeps the focus and the controller with it.
        /// </summary>
        public void Live(Action apply, string? focusName = null, bool rebuild = false)
        {
            if (!IsOpen)
                return;
            var front = _screen._windowLayer.Active ?? Dialog;
            var kept = front.GuiGetFocusOwner();
            apply();
            Spec.Sound?.Invoke(EditCue.Move);
            KeepFocus(front, kept, onlyIfLost: false);
            // Once the interface has finished rebuilding, only if it took the focus away: the user may have moved on,
            // even to a window opened meanwhile (a colour), which would close if the focus were taken from it.
            Callable.From(() =>
            {
                if (_screen._windowLayer.Active is { } top && top != front)
                    return;
                KeepFocus(front, kept, onlyIfLost: true);
            }).CallDeferred();
            if (rebuild)
                Build(focusName);
        }

        private static void KeepFocus(Window front, Control? kept, bool onlyIfLost)
        {
            if (!IsInstanceValid(front) || !front.Visible)
                return;
            if (onlyIfLost && front.HasFocus() && front.GuiGetFocusOwner() is not null)
                return;
            front.GrabFocus();
            if (kept is not null && IsInstanceValid(kept) && kept.IsInsideTree() && kept.IsVisibleInTree())
                kept.GrabFocus();
        }

        public void Rebuild(string? focusName = null)
        {
            if (IsOpen)
                Build(focusName);
        }

        private void Finish(bool save)
        {
            bool changed = Spec.Dirty();
            _closing = true;
            if (!save && changed)
                Spec.Discard();
            _screen._database.GridMedia.PruneUnused();
            Dialog.Hide();
        }

        // Back with unsaved changes: Guardar, Descartar or keep editing.
        private void Leave(Control? from)
        {
            if (!Spec.Dirty())
            {
                Finish(save: true);
                return;
            }
            _screen.ShowGridMenu(Prefix + "Leave", T("¿Guardar los cambios?", "Save the changes?"),
            [
                (T("Guardar", "Save"), Spec.SavedText, () => Finish(save: true)),
                (T("Descartar", "Discard"), Spec.DiscardedText, () => Finish(save: false)),
                (T("Seguir editando", "Keep editing"), null, () => (from is not null && IsInstanceValid(from) ? from : Window.Apply).GrabFocus())
            ], from ?? Window.Apply, Skin);
        }

        private void Side()
        {
            if (Skin == EditSkin.Xmb)
                return;
            if (Spec.OnRight?.Invoke(Category) == true)
            {
                Dialog.RemoveMeta(WindowSideMeta);
                Dialog.SetMeta(WindowSideRightMeta, true);
            }
            else
            {
                Dialog.RemoveMeta(WindowSideRightMeta);
                Dialog.SetMeta(WindowSideMeta, true);
            }
        }

        /// <summary>
        /// Leaves the panel for a mode or a window of the interface; what was changed is kept. A window it opens returns
        /// to the panel, at the same category, when it closes in any way (2026-12-17); a mode does so when it ends
        /// (<see cref="ReturnToEdit"/>).
        /// </summary>
        public void Away(Action run)
        {
            _closing = true;
            _screen._database.GridMedia.PruneUnused();
            Dialog.Hide();
            string category = Category;
            var screen = _screen;
            Callable.From(() =>
            {
                var before = screen._windowLayer.Active;
                run();
                if (screen._windowLayer.Active is { } opened && opened != before)
                    opened.Connect(Godot.Window.SignalName.VisibilityChanged, Callable.From(() => screen.ReturnToEdit(category)),
                        (uint)GodotObject.ConnectFlags.OneShot);
            }).CallDeferred();
        }

        private void Build(string? focusName)
        {
            foreach (var child in Body.GetChildren())
            {
                Body.RemoveChild(child);
                child.QueueFree();
            }
            Body.AddThemeConstantOverride("separation", Skin == EditSkin.Xmb ? 6 : 12);
            _rows.Clear();
            Spec.Build(this);
            _rows.Add([Window.Cancel, Window.Apply]);
            SetFocusRows(Window.Apply, [.. _rows]);
            if (focusName is null)
                return;
            // At once, the new controls are already in place; a frame later only if the focus is still nowhere, so it
            // never takes it back from what the user has done meanwhile.
            void Focus()
            {
                if (IsInstanceValid(Body) && Body.FindChild(focusName, true, false) is Control again && again.IsVisibleInTree())
                    again.GrabFocus();
            }
            Focus();
            Callable.From(() =>
            {
                if (IsInstanceValid(Dialog) && Dialog.Visible && Dialog.GuiGetFocusOwner() is null)
                    Focus();
            }).CallDeferred();
        }

        /// <summary>A row of the controller's route, from left to right.</summary>
        public void Row(params Control?[] controls) => _rows.Add(controls);

        public VBoxContainer Card(string name)
        {
            var card = _screen._display.HighContrast ? GridKit.CardBox(name) : EditKit.CardBox(Skin, name);
            var inside = new VBoxContainer { Name = "Inside" };
            inside.AddThemeConstantOverride("separation", 10);
            card.AddChild(inside);
            Body.AddChild(card);
            return inside;
        }

        public void Heading(VBoxContainer card, string title, string? description = null) => card.AddChild(_screen.GridOptionHeading(title, description));

        public Label Note(VBoxContainer card, string name, string text)
        {
            var label = new Label { Name = name, Text = text, ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            card.AddChild(label);
            return label;
        }

        public GridStepper Stepper(VBoxContainer card, string name, string title, string? description, string[] values, int index, Action<int> changed)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(_screen.GridOptionHeading(title, description));
            var stepper = new GridStepper(name, values, index)
            {
                AccessibilityName = title, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, ArrowColor = EditKit.Arrow(Skin)
            };
            stepper.Changed += changed;
            row.AddChild(stepper);
            card.AddChild(row);
            Row(stepper);
            return stepper;
        }

        public GridStepper Stepper(string name, string title, string? description, string[] values, int index, Action<int> changed) =>
            Stepper(Card(name + "Card"), name, title, description, values, index, changed);

        public CheckButton Toggle(VBoxContainer card, string name, string title, string? description, bool on, Action<bool> changed)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(_screen.GridOptionHeading(title, description));
            var toggle = new CheckButton
            {
                Name = name, ButtonPressed = on, AccessibilityName = title, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                Text = on ? T("Sí", "On") : T("No", "Off")
            };
            toggle.Toggled += value =>
            {
                toggle.Text = value ? T("Sí", "On") : T("No", "Off");
                changed(value);
            };
            row.AddChild(toggle);
            card.AddChild(row);
            Row(toggle);
            return toggle;
        }

        public Button Action(VBoxContainer card, string name, string title, string? description, Action<Control> run, string? text = null)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(_screen.GridOptionHeading(title, description));
            var button = new Button
            {
                Name = name, Text = text ?? title, AccessibilityName = title, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                CustomMinimumSize = new Vector2(150, 0)
            };
            button.Pressed += () => run(button);
            row.AddChild(button);
            card.AddChild(row);
            Row(button);
            return button;
        }

        /// <summary>A small button for a row of buttons the caller lays out itself (the texture of a surface).</summary>
        public Button Small(HBoxContainer row, string name, string text, Action<Control> run)
        {
            var button = new Button { Name = name, Text = text, AccessibilityName = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            button.Pressed += () => run(button);
            row.AddChild(button);
            return button;
        }

        /// <summary>A colour with its HEX underneath; it opens the colour window in the interface's look, live.</summary>
        public Control Colour(HBoxContainer row, string name, string caption, string colour, Action<string> changed)
        {
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", 4);
            var swatch = new GridSwatch(name, new Color("#" + colour), new Color("#" + colour), caption + " #" + colour.ToUpperInvariant())
            {
                CustomMinimumSize = new Vector2(64, 64)
            };
            if (!_screen._display.HighContrast && Skin != EditSkin.Grid)
                swatch.AddThemeStyleboxOverride("focus", Skin == EditSkin.Xmb
                    ? EditKit.Box(Colors.Transparent, 4, 2, Colors.White, 0)
                    : EditKit.Box(Colors.Transparent, 10, 3, EditKit.ShelfAmber, 0));
            var label = new Label { Text = $"{caption}\n#{colour.ToUpperInvariant()}", ThemeTypeVariation = "UniversalCaption", HorizontalAlignment = HorizontalAlignment.Center };
            string current = colour;
            swatch.Pressed += () => _screen.ShowGridColor(caption, current, swatch, value =>
            {
                current = value;
                swatch.SetColours(new Color("#" + value), new Color("#" + value));
                label.Text = $"{caption}\n#{value.ToUpperInvariant()}";
                changed(value);
            }, Skin);
            column.AddChild(swatch);
            column.AddChild(label);
            row.AddChild(column);
            return swatch;
        }

        /// <summary>A row for colour chips and small buttons inside a card.</summary>
        public HBoxContainer Line(VBoxContainer card, string name)
        {
            var row = new HBoxContainer { Name = name };
            row.AddThemeConstantOverride("separation", 14);
            card.AddChild(row);
            return row;
        }

        /// <summary>An image chosen in the launcher's file browser; the panel stays open underneath.</summary>
        public void BrowseImage(string name, string title, bool gif, Action<string> chosen)
        {
            string[] extensions = gif ? [".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif"] : [".png", ".jpg", ".jpeg", ".webp", ".bmp"];
            _screen.ShowFileBrowser(name, title, Dialog.GuiGetFocusOwner(), FileBrowserMode.OpenFile, extensions, null, null, path =>
            {
                try
                {
                    chosen(path);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                {
                    GD.Print($"Edit panel image rejected: {error.GetType().Name}");
                    _screen.ShowNotice(Prefix + "ImageProblem", NoticeKind.Error, T("No se pudo usar la imagen", "The image could not be used"),
                        gif ? T("Elige una imagen PNG, JPEG, WebP, BMP o GIF válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP, BMP or GIF image up to 20 MB.")
                            : T("Elige una imagen PNG, JPEG, WebP o BMP válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP or BMP image up to 20 MB."),
                        null, Dialog.GuiGetFocusOwner());
                }
            });
        }
    }
}
