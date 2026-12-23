using Godot;
using ProjectLauncher.Core;

/// <summary>
/// «Personalizar Cuadrícula» (2026-12-20, before «Editar interfaz»): a band along the left edge from top to bottom, with
/// ten categories in a column changed using LB and RB or Q and E, and the Grid in view at its right. Every change shows on
/// the Grid at once; Guardar keeps it and Descartar puts everything back as it was when the panel opened.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What the panel can ask of the Grid underneath.</summary>
    private sealed record GridEditHooks(Action Reopen, Action<Control> NewFolder, Action<Control> Collection, Action EditLayout,
        Action AddWidget, Action<Control> ResetLayout, Func<string> CollectionName);

    private enum GridEditCategory { Layout, Background, Icons, Selection, Bar, Text, Sound, Folders, Design, Themes }

    private void ShowGridEditPanel(LauncherProfile profile, Control? opener, GridEditHooks hooks, GridEditCategory start = GridEditCategory.Layout)
    {
        var collections = _database.Collections;
        var original = collections.GetGridPreferences(profile.Id);
        var draft = original;
        string? customBackground = original.Appearance.BackgroundImage;
        bool waitingForBackgroundImage = false;
        var window = CreateGridWindow("GridEditInterface", T("Personalizar Cuadrícula", "Customise Grid"), opener, live: true);
        var dialog = window.Dialog;
        dialog.SetMeta(WindowBandLeftMeta, true);
        var body = window.Body;
        window.Apply.Text = T("Guardar", "Save");
        window.Cancel.Text = T("Descartar", "Discard");
        var category = start;
        bool closing = false;

        GridEditCategory[] categories = Enum.GetValues<GridEditCategory>();
        string Title(GridEditCategory value) => value switch
        {
            GridEditCategory.Layout => T("Distribución", "Layout"),
            GridEditCategory.Background => T("Fondo", "Background"),
            GridEditCategory.Icons => T("Iconos", "Icons"),
            GridEditCategory.Selection => T("Selección", "Selection"),
            GridEditCategory.Bar => T("Barra y botones", "Bar and buttons"),
            GridEditCategory.Text => T("Texto", "Text"),
            GridEditCategory.Sound => T("Sonido", "Sound"),
            GridEditCategory.Folders => T("Carpetas", "Folders"),
            GridEditCategory.Design => T("Widgets", "Widgets"),
            _ => T("Temas", "Themes")
        };
        string Glyph(GridEditCategory value) => value switch
        {
            GridEditCategory.Layout => "▦",
            GridEditCategory.Background => "◩",
            GridEditCategory.Icons => "▣",
            GridEditCategory.Selection => "◎",
            GridEditCategory.Bar => "▭",
            GridEditCategory.Text => "Aa",
            GridEditCategory.Sound => "♪",
            GridEditCategory.Folders => "▤",
            GridEditCategory.Design => "✚",
            _ => "◆"
        };

        // The panel: a dark column of categories at the left, the options of the chosen one at the right.
        var split = new HBoxContainer { Name = "GridEditSplit", SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 14);
        int scrollAt = window.Scroll.GetIndex();
        window.Frame.RemoveChild(window.Scroll);
        window.Frame.AddChild(split);
        window.Frame.MoveChild(split, scrollAt);
        var rail = new PanelContainer { Name = "GridEditTabs", CustomMinimumSize = new Vector2(212, 0) };
        if (!_display.HighContrast)
            rail.AddThemeStyleboxOverride("panel", GridKit.Box(new Color("1f2434"), 20, 0, null, 8, 0));
        split.AddChild(rail);
        var railColumn = new VBoxContainer();
        railColumn.AddThemeConstantOverride("separation", 4);
        rail.AddChild(railColumn);
        window.Scroll.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        window.Scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        split.AddChild(window.Scroll);
        // The shoulder buttons that change the category, at the top of the column.
        var shoulders = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        shoulders.AddThemeConstantOverride("separation", 6);
        var leftBadge = Badge("GridEditTabsPrevious");
        var rightBadge = Badge("GridEditTabsNext");
        shoulders.AddChild(leftBadge);
        shoulders.AddChild(new Label { Text = "▲▼", Modulate = new Color(1, 1, 1, 0.6f), VerticalAlignment = VerticalAlignment.Center });
        shoulders.AddChild(rightBadge);
        railColumn.AddChild(shoulders);
        railColumn.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        var tabs = new List<Button>();
        foreach (var value in categories)
        {
            var tab = new Button
            {
                Name = $"GridEditTab{value}", Text = $"{Glyph(value)}  {Title(value)}", TooltipText = Title(value), AccessibilityName = Title(value),
                FocusMode = Control.FocusModeEnum.None, ToggleMode = true, Alignment = HorizontalAlignment.Left,
                ClipText = true, CustomMinimumSize = new Vector2(0, 42)
            };
            tab.AddThemeFontSizeOverride("font_size", 14);
            var chosen = value;
            tab.Pressed += () => Select(chosen);
            railColumn.AddChild(tab);
            tabs.Add(tab);
        }

        Label Badge(string name)
        {
            var badge = new Label { Name = name, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            badge.AddThemeStyleboxOverride("normal", GridKit.Box(new Color(1, 1, 1, 0.16f), 8, 0, null, 6, 2));
            badge.AddThemeFontSizeOverride("font_size", 13);
            badge.AddThemeColorOverride("font_color", Colors.White);
            badge.AddThemeFontOverride("font", GridFont(800));
            return badge;
        }

        void PaintTabs()
        {
            bool controller = _lastInput == InputKind.Controller;
            leftBadge.Text = controller ? LauncherInput.ButtonName(JoyButton.LeftShoulder, CurrentSymbols()) : "Q";
            rightBadge.Text = controller ? LauncherInput.ButtonName(JoyButton.RightShoulder, CurrentSymbols()) : "E";
            for (int index = 0; index < tabs.Count; index++)
            {
                bool on = categories[index] == category;
                tabs[index].SetPressedNoSignal(on);
                if (_display.HighContrast)
                    continue;
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                    tabs[index].AddThemeStyleboxOverride(state, GridKit.Box(on ? GridKit.Accent : new Color(1, 1, 1, state.Contains("hover") ? 0.1f : 0f), 12, 0, null, 12, on ? 6 : 4));
                var soft = new Color(1, 1, 1, 0.78f);
                tabs[index].AddThemeColorOverride("font_color", on ? Colors.White : soft);
                tabs[index].AddThemeColorOverride("font_pressed_color", Colors.White);
                tabs[index].AddThemeColorOverride("font_hover_pressed_color", Colors.White);
                tabs[index].AddThemeColorOverride("font_hover_color", Colors.White);
                tabs[index].AddThemeFontOverride("font", GridFont(on ? 800 : 700));
            }
        }

        InputKindChanged += PaintTabs;
        dialog.TreeExiting += () => InputKindChanged -= PaintTabs;

        _windowHints[dialog.GetInstanceId()] = () =>
        {
            bool controller = _lastInput == InputKind.Controller;
            var symbols = CurrentSymbols();
            return
            [
                new(controller ? $"{LauncherInput.ButtonName(JoyButton.LeftShoulder, symbols)} {LauncherInput.ButtonName(JoyButton.RightShoulder, symbols)}" : "Q E",
                    T("Categoría", "Category"), () => Select(categories[((int)category + 1) % categories.Length])),
                new(controller ? "◀ ▶" : "← →", T("Cambiar", "Change"), null),
                new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter", T("Elegir", "Choose"), null),
                new(controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc", T("Cerrar", "Close"), () => Leave(window.Apply))
            ];
        };

        dialog.WindowInput += input =>
        {
            int step = input switch
            {
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } => -1,
                InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
                InputEventKey { Pressed: true, Echo: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.Q } => -1,
                InputEventKey { Pressed: true, Echo: false, CtrlPressed: false, AltPressed: false, MetaPressed: false, Keycode: Key.E } => 1,
                _ => 0
            };
            if (step == 0 || dialog.GuiGetFocusOwner() is LineEdit)
                return;
            dialog.SetInputAsHandled();
            Select(categories[((int)category + step + categories.Length) % categories.Length]);
        };

        // Back asks what to do with the changes; with none it just closes. A popup closes itself on Back before its
        // input reaches the window, so the panel is not a popup (as the file browser).
        dialog.PopupWindow = false;
        _windowBack[dialog.GetInstanceId()] = () =>
        {
            // Opened after Back has been handled, so the question does not receive the same Back.
            var from = dialog.GuiGetFocusOwner();
            Callable.From(() =>
            {
                if (IsInstanceValid(dialog) && dialog.Visible)
                    Leave(from);
            }).CallDeferred();
            return true;
        };
        window.Apply.Pressed += () => Finish(save: true);
        // Without this, Cancel's own handler would close the window before Descartar puts things back.
        foreach (var connection in window.Cancel.GetSignalConnectionList(BaseButton.SignalName.Pressed))
            window.Cancel.Disconnect(BaseButton.SignalName.Pressed, connection["callable"].AsCallable());
        window.Cancel.Pressed += () => Finish(save: false);
        dialog.PopupHide += () =>
        {
            // Closed in any other way (the screen changed): unsaved changes are discarded.
            if (!closing && !Same(draft, original))
            {
                collections.SaveGridPreferences(profile.Id, original);
                _database.GridMedia.PruneUnused();
            }
        };

        // A line under the title: the Grid at the right is the preview.
        var subtitle = new Label { Name = "GridEditSubtitle", Text = T("Los cambios se ven al momento detrás", "Changes show at once behind"),
            ThemeTypeVariation = "UniversalCaption" };
        window.Frame.AddChild(subtitle);
        window.Frame.MoveChild(subtitle, window.Header.GetIndex() + 1);
        Build(focusName: null);
        PaintTabs();
        OpenPreferencesDialog(dialog, new Vector2I(760, 4000), FirstFocus() ?? window.Apply);

        void Select(GridEditCategory value)
        {
            if (value == category)
                return;
            category = value;
            _gridSounds?.Play(GridSounds.Cue.Page);
            PaintTabs();
            Build(focusName: null);
            (FirstFocus() ?? window.Apply).GrabFocus();
            window.Scroll.ScrollVertical = 0;
        }

        Control? FirstFocus() => body.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>()
            .FirstOrDefault(button => button.IsVisibleInTree() && button.FocusMode != Control.FocusModeEnum.None);

        static bool Same(GridPreferences first, GridPreferences second) =>
            first.Navigation == second.Navigation && first.TileSize == second.TileSize && first.Appearance == second.Appearance;

        void Change(GridPreferences changed, string? focusName, bool rebuild = false)
        {
            draft = changed;
            collections.SaveGridPreferences(profile.Id, draft);
            _gridSounds?.Play(GridSounds.Cue.Move);
            // The Grid rebuilt underneath must not take the focus: the window in front (the panel, or the colour window
            // opened from it) keeps it, and the controller with it.
            var front = _windowLayer.Active ?? dialog;
            var kept = front.GuiGetFocusOwner();
            hooks.Reopen();
            KeepFocus(front, kept);
            Callable.From(() => KeepFocus(front, kept)).CallDeferred();
            if (rebuild)
                Build(focusName);
        }

        void KeepFocus(Window front, Control? kept)
        {
            if (!IsInstanceValid(front) || !front.Visible)
                return;
            front.GrabFocus();
            if (kept is not null && IsInstanceValid(kept) && kept.IsInsideTree() && kept.IsVisibleInTree())
                kept.GrabFocus();
        }

        void Appearance(Func<GridAppearance, GridAppearance> change, string? focusName = null, bool rebuild = false) =>
            Change(draft with { Appearance = change(draft.Appearance).Validated() }, focusName, rebuild);

        void Finish(bool save)
        {
            closing = true;
            if (!save)
                collections.SaveGridPreferences(profile.Id, original);
            _database.GridMedia.PruneUnused();
            dialog.Hide();
            if (!save && !Same(draft, original))
                hooks.Reopen();
        }

        // Back with unsaved changes: Guardar, Descartar or keep editing.
        void Leave(Control? from)
        {
            if (Same(draft, original))
            {
                Finish(save: true);
                return;
            }
            ShowGridMenu("GridEditLeave", T("¿Guardar los cambios?", "Save the changes?"),
            [
                (T("Guardar", "Save"), T("Conserva la nueva apariencia de la Cuadrícula.", "Keeps the Grid's new look."), () => Finish(save: true)),
                (T("Descartar", "Discard"), T("Deja la Cuadrícula como estaba al abrir el panel.", "Leaves the Grid as it was when the panel opened."), () => Finish(save: false)),
                (T("Seguir editando", "Keep editing"), null, () => (from is not null && IsInstanceValid(from) ? from : window.Apply).GrabFocus())
            ], from ?? window.Apply);
        }

        // Leaving the panel for the layout or a widget keeps what was changed.
        void Away(Action run)
        {
            closing = true;
            _database.GridMedia.PruneUnused();
            dialog.Hide();
            Callable.From(run).CallDeferred();
        }

        void Build(string? focusName)
        {
            foreach (var child in body.GetChildren())
            {
                body.RemoveChild(child);
                child.QueueFree();
            }
            body.AddThemeConstantOverride("separation", 12);
            var rows = new List<IEnumerable<Control?>>();
            var a = draft.Appearance;
            switch (category)
            {
                case GridEditCategory.Layout:
                {
                    var cards = Cards("GridEditDistribution", T("Distribución", "Layout"), null,
                    [
                        (GridPreviewCard.Picture.Presentation, T("A · Escaparate", "A · Showcase"), a.Distribution == GridDistribution.Presentation,
                            () => Appearance(look => look with { Distribution = GridDistribution.Presentation }, "GridEditDistribution0", rebuild: true)),
                        (GridPreviewCard.Picture.Full, T("B · Barra flotante", "B · Floating bar"), a.Distribution == GridDistribution.Full,
                            () => Appearance(look => look with { Distribution = GridDistribution.Full }, "GridEditDistribution1", rebuild: true)),
                        (GridPreviewCard.Picture.Panel, T("C · Panel lateral", "C · Side panel"), a.Distribution == GridDistribution.Panel,
                            () => Appearance(look => look with { Distribution = GridDistribution.Panel }, "GridEditDistribution2", rebuild: true)),
                        (GridPreviewCard.Picture.Handheld, T("D · Consola portátil", "D · Handheld"), a.Distribution == GridDistribution.Handheld,
                            () => Appearance(look => look with { Distribution = GridDistribution.Handheld }, "GridEditDistribution3", rebuild: true))
                    ]);
                    rows.Add(cards.Take(2));
                    rows.Add(cards.Skip(2));
                    if (a.Distribution != GridDistribution.Full)
                    {
                        int[] heights = [.. Enumerable.Range(0, 9).Select(step => GridAppearance.MinimumPresentation + step * 5)];
                        int at = Array.IndexOf(heights, a.PresentationHeight / 5 * 5);
                        rows.Add([Stepper("GridEditHeight", T("Altura de la presentación", "Presentation height"), null,
                            heights.Select(value => $"{value} %").ToArray(), Math.Max(0, at),
                            index => Appearance(look => look with { PresentationHeight = heights[index] }))]);
                        rows.Add([Toggle(Card("GridEditShowCasesCard"), "GridEditShowCases", T("Cajas 3D", "3D cases"),
                            T("Muestra el modelo del juego junto a su presentación.", "Show the game's model beside its presentation."),
                            a.ShowCases, on => Appearance(look => look with { ShowCases = on }))]);
                    }
                    var sizes = GridTileSizes.Ordered;
                    rows.Add([Segment("GridEditTileSize", T("Tamaño de los iconos", "Icon size"), null, ["XS", "S", "M", "L", "XL"],
                        Array.IndexOf(sizes, draft.TileSize), index => Change(draft with { TileSize = sizes[index] }, null))]);
                    GridNavigation[] scrolling = [GridNavigation.Pages, GridNavigation.Horizontal, GridNavigation.Vertical];
                    rows.Add([Segment("GridEditNavigation", T("Desplazamiento", "Scrolling"), null,
                        [T("Páginas", "Pages"), T("Horizontal", "Horizontal"), T("Vertical", "Vertical")],
                        Array.IndexOf(scrolling, draft.Navigation), index => Change(draft with { Navigation = scrolling[index] }, null))]);
                    rows.Add([Slider("GridEditSpacing", T("Separación entre iconos", "Space between icons"), 50, 200, 10, a.Spacing, value => $"{value} %",
                        value => Appearance(look => look with { Spacing = value }))]);
                    break;
                }
                case GridEditCategory.Background:
                {
                    GridBackgroundKind[] kinds = [GridBackgroundKind.Theme, GridBackgroundKind.Gradient, GridBackgroundKind.Solid];
                    var card = Card("GridEditBackgroundCard");
                    var kind = SegmentRow(card, "GridEditBackground", T("Tipo", "Type"), null,
                        [T("Tema", "Theme"), T("Degradado", "Gradient"), T("Color", "Colour")], Math.Max(0, Array.IndexOf(kinds, a.Background)),
                        index => Appearance(look => look with
                        {
                            Background = kinds[index],
                            // A theme starts from the first one unless the colours are already a theme.
                            Color = kinds[index] == GridBackgroundKind.Theme && GridThemes.IndexOf(look.Color, look.Color2) < 0 ? GridThemes.All[0].First : look.Color,
                            Color2 = kinds[index] == GridBackgroundKind.Theme && GridThemes.IndexOf(look.Color, look.Color2) < 0 ? GridThemes.All[0].Second : look.Color2
                        }, "GridEditBackground", rebuild: true));
                    rows.Add([kind]);
                    if (a.Background == GridBackgroundKind.Theme)
                    {
                        var grid = new GridContainer { Name = "GridEditThemes", Columns = 4 };
                        grid.AddThemeConstantOverride("h_separation", 10);
                        grid.AddThemeConstantOverride("v_separation", 10);
                        card.AddChild(grid);
                        var swatches = new List<Control>();
                        for (int index = 0; index < GridThemes.All.Length; index++)
                        {
                            var theme = GridThemes.All[index];
                            var swatch = new GridSwatch($"GridEditTheme{index}", new Color("#" + theme.First), new Color("#" + theme.Second), T(theme.Spanish, theme.English))
                            {
                                Chosen = theme.First == a.Color && theme.Second == a.Color2, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                                CustomMinimumSize = new Vector2(0, 56)
                            };
                            string name = swatch.Name;
                            swatch.Pressed += () => Appearance(look => look with { Color = theme.First, Color2 = theme.Second }, name, rebuild: true);
                            grid.AddChild(swatch);
                            swatches.Add(swatch);
                        }
                        rows.Add(swatches.Take(4));
                        rows.Add(swatches.Skip(4));
                    }
                    else
                    {
                        var colours = new HBoxContainer { Name = "GridEditColours" };
                        colours.AddThemeConstantOverride("separation", 14);
                        card.AddChild(colours);
                        var chips = new List<Control> { ColourChip(colours, "GridEditColour1", a.Background == GridBackgroundKind.Solid ? T("Color", "Colour") : T("Arriba", "Top"),
                            a.Color, value => Appearance(look => look with { Color = value })) };
                        if (a.Background == GridBackgroundKind.Gradient)
                            chips.Add(ColourChip(colours, "GridEditColour2", T("Abajo", "Bottom"), a.Color2, value => Appearance(look => look with { Color2 = value })));
                        rows.Add(chips);
                    }

                    GridBackgroundImage[] images = [GridBackgroundImage.None, GridBackgroundImage.Custom, GridBackgroundImage.Game];
                    var imageCard = Card("GridEditImageCard");
                    var image = SegmentRow(imageCard, "GridEditImage", T("Imagen de fondo", "Background image"),
                        T("La imagen se tiñe con los colores del fondo elegido arriba.", "The image is tinted with the background colours chosen above."),
                        [T("Ninguna", "None"), T("Propia", "Own"), T("Del juego", "The game's")],
                        Array.IndexOf(images, waitingForBackgroundImage ? GridBackgroundImage.Custom : a.ImageMode), index =>
                        {
                            var mode = images[index];
                            waitingForBackgroundImage = mode == GridBackgroundImage.Custom &&
                                (customBackground is null || _database.GridMedia.PathOf(customBackground) is null);
                            if (waitingForBackgroundImage)
                            {
                                Build("GridEditImage");
                                return;
                            }
                            Appearance(look => look with { ImageMode = mode, BackgroundImage = mode == GridBackgroundImage.Custom ? customBackground : null },
                                "GridEditImage", rebuild: true);
                        });
                    rows.Add([image]);
                    if (waitingForBackgroundImage || a.ImageMode == GridBackgroundImage.Custom)
                    {
                        var browse = new Button { Name = "GridEditImageBrowse", Text = T("Explorar…", "Browse…"), SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
                        browse.Pressed += BrowseImage;
                        imageCard.AddChild(browse);
                        rows.Add([browse]);
                    }
                    if (a.ImageMode != GridBackgroundImage.None)
                        rows.Add([SliderRow(imageCard, "GridEditBlur", T("Desenfoque de la imagen", "Image blur"), 0, 100, 5, a.BackgroundBlur, value => $"{value} %",
                            value => Appearance(look => look with { BackgroundBlur = value }))]);
                    rows.Add([Slider("GridEditShade", T("Oscurecer / aclarar", "Darken / lighten"), -50, 50, 5, a.BackgroundShade,
                        value => value > 0 ? $"+{value}" : $"{value}", value => Appearance(look => look with { BackgroundShade = value }))]);
                    var effects = Card("GridEditEffectsCard");
                    rows.Add([Toggle(effects, "GridEditDots", T("Trama de puntos", "Dot pattern"),
                        T("Puntitos suaves sobre el color del fondo. No se ven con una imagen de fondo.",
                            "Soft little dots over the background colour. They do not show with a background image."),
                        a.Dots, on => Appearance(look => look with { Dots = on }))]);
                    rows.Add([Toggle(effects, "GridEditParticles", T("Partículas suaves", "Soft particles"),
                        T("Motas de luz que suben despacio.", "Specks of light that rise slowly."),
                        a.Particles, on => Appearance(look => look with { Particles = on }))]);
                    rows.Add([Toggle(effects, "GridEditAnimated", T("Animación lenta del fondo", "Slow background animation"),
                        T("Los colores del fondo se mezclan poco a poco. Se detiene con «Reducir movimiento».",
                            "The background's colours blend little by little. It stops with «Reduce motion»."),
                        a.AnimatedBackground, on => Appearance(look => look with { AnimatedBackground = on }))]);
                    break;
                }
                case GridEditCategory.Icons:
                {
                    var corners = Card("GridEditCornersCard");
                    rows.Add([SegmentRow(corners, "GridEditCorners", T("Redondez de las esquinas", "Corner roundness"), null,
                        [T("Recto", "Square"), T("Suave", "Soft"), T("Normal", "Normal"), T("Redondo", "Round"), T("Círculo", "Circle")],
                        a.IconCorners, index => Appearance(look => look with { IconCorners = index }))]);
                    GridIconFrame[] frames = [GridIconFrame.White, GridIconFrame.Colour, GridIconFrame.None];
                    rows.Add([Segment("GridEditFrame", T("Marco", "Frame"), T("El color sigue al de la selección.", "The colour follows the selection's."),
                        [T("Blanco", "White"), T("Color", "Colour"), T("Sin marco", "None")], Array.IndexOf(frames, a.IconFrame),
                        index => Appearance(look => look with { IconFrame = frames[index] }))]);
                    GridNameMode[] names = [GridNameMode.Never, GridNameMode.OnSelect, GridNameMode.Always];
                    rows.Add([Segment("GridEditNames", T("Nombre del juego", "Game name"), null,
                        [T("Nunca", "Never"), T("Al seleccionar", "When selected"), T("Siempre", "Always")], Array.IndexOf(names, a.Names),
                        index => Appearance(look => look with { Names = names[index] }))]);
                    GridIconStyle[] styles = [GridIconStyle.Auto, GridIconStyle.Image, GridIconStyle.Logo];
                    string Describe(GridIconStyle style) => style switch
                    {
                        GridIconStyle.Image => T("La imagen del juego ocupa todo el icono.", "The game's image fills the whole icon."),
                        GridIconStyle.Logo => T("El logotipo del juego sobre una captura de pantalla del juego.", "The game's logo over a screenshot of the game."),
                        _ => T("El icono del juego; si no tiene, su logotipo o su carátula.", "The game's icon; without one, its logo or cover.")
                    };
                    rows.Add([Segment("GridEditIconStyle", T("Formato", "Format"), Describe(a.IconStyle),
                        [T("Automático", "Automatic"), T("Imagen", "Image"), T("Logotipo", "Logo")],
                        Math.Max(0, Array.IndexOf(styles, a.IconStyle)), index => Appearance(look => look with { IconStyle = styles[index] }, "GridEditIconStyle", rebuild: true))]);
                    var marks = Card("GridEditMarksCard");
                    rows.Add([Toggle(marks, "GridEditShadow", T("Sombra", "Shadow"), T("Una sombra suave bajo cada icono.", "A soft shadow under each icon."),
                        a.IconShadow, on => Appearance(look => look with { IconShadow = on }))]);
                    rows.Add([Toggle(marks, "GridEditIndicators", T("Indicadores", "Indicators"),
                        T("Marcas en cada icono: favorito, sin instalar y progreso.", "Marks on each icon: favourite, not installed and progress."),
                        a.Indicators, on => Appearance(look => look with { Indicators = on }))]);
                    break;
                }
                case GridEditCategory.Selection:
                {
                    GridSelectionStyle[] styles = [GridSelectionStyle.Glow, GridSelectionStyle.Ring, GridSelectionStyle.Lift, GridSelectionStyle.Pulse];
                    var cards = Cards("GridEditSelection", T("Estilo", "Style"), T("Cómo se marca el juego elegido.", "How the chosen game is marked."),
                    [
                        (GridPreviewCard.Picture.Glow, T("Contorno luminoso", "Glowing outline"), a.Selection == GridSelectionStyle.Glow,
                            () => Appearance(look => look with { Selection = GridSelectionStyle.Glow }, "GridEditSelection0", rebuild: true)),
                        (GridPreviewCard.Picture.Ring, T("Anillo", "Ring"), a.Selection == GridSelectionStyle.Ring,
                            () => Appearance(look => look with { Selection = GridSelectionStyle.Ring }, "GridEditSelection1", rebuild: true)),
                        (GridPreviewCard.Picture.Lift, T("Elevar", "Lift"), a.Selection == GridSelectionStyle.Lift,
                            () => Appearance(look => look with { Selection = GridSelectionStyle.Lift }, "GridEditSelection2", rebuild: true)),
                        (GridPreviewCard.Picture.Pulse, T("Pulso", "Pulse"), a.Selection == GridSelectionStyle.Pulse,
                            () => Appearance(look => look with { Selection = GridSelectionStyle.Pulse }, "GridEditSelection3", rebuild: true))
                    ]);
                    rows.Add(cards.Take(2));
                    rows.Add(cards.Skip(2));
                    var colourCard = Card("GridEditSelectionColourCard");
                    bool own = a.SelectionColor.Length > 0;
                    rows.Add([SegmentRow(colourCard, "GridEditSelectionColour", T("Color", "Colour"), null,
                        [T("Habitual", "Usual"), T("Elegir", "Choose")], own ? 1 : 0,
                        index => Appearance(look => look with { SelectionColor = index == 0 ? "" : look.SelectionColor.Length > 0 ? look.SelectionColor : "5b6cf0" },
                            "GridEditSelectionColour", rebuild: true))]);
                    if (own)
                    {
                        var colours = new HBoxContainer();
                        colourCard.AddChild(colours);
                        rows.Add([ColourChip(colours, "GridEditSelectionPick", T("Color", "Colour"), a.SelectionColor,
                            value => Appearance(look => look with { SelectionColor = value }))]);
                    }
                    rows.Add([Slider("GridEditSelectionScale", T("Tamaño al seleccionar", "Size when selected"), 100, 115, 1, a.SelectionScale,
                        value => $"{value} %", value => Appearance(look => look with { SelectionScale = value }))]);
                    break;
                }
                case GridEditCategory.Bar:
                {
                    GridJumpButton[] jumps = [GridJumpButton.L3, GridJumpButton.R3, GridJumpButton.None];
                    rows.Add([Segment("GridEditJump", T("Botón de salto rápido", "Quick jump button"),
                        T("Desde los juegos lleva a los botones de la distribución; F6 en el teclado. En Escaparate se llega con arriba.", "From the games it takes you to the layout's buttons; F6 on the keyboard. In Showcase, press up."),
                        ["L3", "R3", T("Ninguno", "None")], Array.IndexOf(jumps, a.Jump), index => Appearance(look => look with { Jump = jumps[index] }))]);
                    var shown = Card("GridEditButtonsCard");
                    shown.AddChild(GridOptionHeading(T("Botones visibles", "Visible buttons"),
                        T("Los botones apagados no aparecen en la barra, el carril ni la fila de accesos.", "Buttons turned off do not show in the bar, the rail or the shortcut row.")));
                    (string Name, GridChrome Item, string Text)[] items =
                    [
                        ("GridEditShowProfile", GridChrome.Profile, T("Perfil", "Profile")),
                        ("GridEditShowCollection", GridChrome.Collection, T("Colección", "Collection")),
                        ("GridEditShowSearch", GridChrome.Search, T("Buscar", "Search")),
                        ("GridEditShowMusic", GridChrome.Music, T("Reproductor de música", "Music player")),
                        ("GridEditShowVideos", GridChrome.Videos, T("Vídeos y tráileres", "Videos and trailers")),
                        ("GridEditShowClock", GridChrome.Clock, T("Reloj", "Clock")),
                        ("GridEditShowSong", GridChrome.Song, T("Mostrar la canción que suena", "Show the song playing"))
                    ];
                    foreach (var item in items)
                    {
                        var flag = item.Item;
                        rows.Add([Toggle(shown, item.Name, item.Text, null, a.Shows(flag),
                            on => Appearance(look => look with { Hidden = on ? look.Hidden & ~flag : look.Hidden | flag }))]);
                    }
                    break;
                }
                case GridEditCategory.Text:
                {
                    GridTypography[] fonts = [GridTypography.Rounded, GridTypography.Classic, GridTypography.Condensed];
                    rows.Add([Segment("GridEditTypography", T("Tipografía", "Typography"), null,
                        [T("Redonda", "Rounded"), T("Clásica", "Classic"), T("Condensada", "Condensed")], Array.IndexOf(fonts, a.Typography),
                        index => Appearance(look => look with { Typography = fonts[index] }))]);
                    rows.Add([Segment("GridEditTitle", T("Título del juego", "Game title"), T("Si el juego no tiene logotipo se muestra su nombre.", "A game without a logo shows its name."),
                        [T("Logotipo", "Logo"), T("Nombre", "Name")], a.TitleLogo ? 0 : 1, index => Appearance(look => look with { TitleLogo = index == 0 }))]);
                    var data = Card("GridEditDetailsCard");
                    data.AddChild(GridOptionHeading(T("Datos que se muestran", "Data shown"), null));
                    var flow = new HFlowContainer { Name = "GridEditDetails" };
                    flow.AddThemeConstantOverride("h_separation", 8);
                    flow.AddThemeConstantOverride("v_separation", 8);
                    data.AddChild(flow);
                    (GridDetails Flag, string Text)[] details =
                    [
                        (GridDetails.Platform, T("Plataforma", "Platform")), (GridDetails.PlayTime, T("Tiempo jugado", "Play time")),
                        (GridDetails.LastPlayed, T("Última vez", "Last played")), (GridDetails.Year, T("Año", "Year")),
                        (GridDetails.Genre, T("Género", "Genre")), (GridDetails.Installed, T("Instalado", "Installed")),
                        (GridDetails.Rating, T("Valoración", "Rating"))
                    ];
                    var chips = new List<Control>();
                    foreach (var detail in details)
                    {
                        var flag = detail.Flag;
                        bool on = a.Details.HasFlag(flag);
                        var chip = new Button
                        {
                            Name = $"GridEditDetail{flag}", Text = detail.Text, ToggleMode = true, ButtonPressed = on, AccessibilityName = detail.Text
                        };
                        if (!_display.HighContrast)
                        {
                            chip.AddThemeStyleboxOverride("normal", GridKit.Box(new Color("eef1f7"), 40, 0, null, 14, 6));
                            chip.AddThemeStyleboxOverride("hover", GridKit.Box(new Color("e3e8f2"), 40, 0, null, 14, 6));
                            chip.AddThemeStyleboxOverride("pressed", GridKit.Box(GridKit.Accent, 40, 0, null, 14, 6));
                            chip.AddThemeStyleboxOverride("hover_pressed", GridKit.Box(GridKit.Accent.Lightened(0.1f), 40, 0, null, 14, 6));
                            chip.AddThemeColorOverride("font_pressed_color", Colors.White);
                            chip.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
                        }
                        string name = chip.Name;
                        chip.Toggled += value => Appearance(look => look with { Details = value ? look.Details | flag : look.Details & ~flag });
                        flow.AddChild(chip);
                        chips.Add(chip);
                    }
                    rows.Add(chips.Take(4));
                    rows.Add(chips.Skip(4));
                    var more = Card("GridEditTextCard");
                    rows.Add([Toggle(more, "GridEditTabsShown", T("Pestañas Recientes, Favoritos…", "Recent, Favourites… tabs"),
                        T("Solo en la distribución A.", "Only in layout A."), a.Shows(GridChrome.Tabs),
                        on => Appearance(look => look with { Hidden = on ? look.Hidden & ~GridChrome.Tabs : look.Hidden | GridChrome.Tabs }))]);
                    rows.Add([Toggle(more, "GridEditHintsShown", T("Ayuda de botones abajo", "Button help at the foot"),
                        T("Las ventanas siempre muestran la suya.", "Windows always show theirs."), a.Shows(GridChrome.Hints),
                        on => Appearance(look => look with { Hidden = on ? look.Hidden & ~GridChrome.Hints : look.Hidden | GridChrome.Hints }))]);
                    break;
                }
                case GridEditCategory.Sound:
                {
                    var card = Card("GridEditSoundsCard");
                    rows.Add([Toggle(card, "GridEditSounds", T("Sonidos de navegación", "Navigation sounds"),
                        T("Sonidos suaves al moverte, abrir y volver en la Cuadrícula.", "Soft sounds when moving, opening and going back in the Grid."),
                        a.Sounds, on => Appearance(look => look with { Sounds = on }, "GridEditSounds", rebuild: true))]);
                    if (a.Sounds)
                        rows.Add([SliderRow(card, "GridEditSoundVolume", T("Volumen de los sonidos", "Sound volume"), 0, 100, 5, a.SoundVolume, value => $"{value} %",
                            value => Appearance(look => look with { SoundVolume = value }))]);
                    break;
                }
                case GridEditCategory.Folders:
                {
                    rows.Add(Cards("GridEditFolderOpen", T("Apertura de carpetas", "Opening folders"),
                        T("Cómo se abren todas las carpetas de la Cuadrícula.", "How every folder of the Grid opens."),
                    [
                        (GridPreviewCard.Picture.FolderInline, T("Dentro", "Inside"), a.FolderOpen == GridFolderOpen.Inline,
                            () => Appearance(look => look with { FolderOpen = GridFolderOpen.Inline }, "GridEditFolderOpen0", rebuild: true)),
                        (GridPreviewCard.Picture.FolderWindow, T("Ventana", "Window"), a.FolderOpen == GridFolderOpen.Window,
                            () => Appearance(look => look with { FolderOpen = GridFolderOpen.Window }, "GridEditFolderOpen1", rebuild: true)),
                        (GridPreviewCard.Picture.FolderFullScreen, T("Pantalla completa", "Full screen"), a.FolderOpen == GridFolderOpen.FullScreen,
                            () => Appearance(look => look with { FolderOpen = GridFolderOpen.FullScreen }, "GridEditFolderOpen2", rebuild: true))
                    ]));
                    rows.Add([Action(Card("GridEditNewFolderCard"), "GridEditNewFolder", T("Nueva carpeta", "New folder"),
                        T("Mete juegos en ella desde el modo edición o con Mover a carpeta.", "Put games in it from edit mode or with Move to folder."),
                        button => hooks.NewFolder(button))]);
                    rows.Add([Action(Card("GridEditCollectionCard"), "GridEditCollection", T("Colección", "Collection"),
                        T("Ahora: ", "Now: ") + hooks.CollectionName(), button => hooks.Collection(button))]);
                    break;
                }
                case GridEditCategory.Design:
                {
                    var key = HintKey(ShortcutAction.Universal);
                    rows.Add([Action(Card("GridEditLayoutCard"), "GridEditLayout", T("Editar diseño", "Edit layout"),
                        T($"Mueve juegos, carpetas y widgets. Pulsa F4 o mantén {key} sobre la Cuadrícula.",
                            $"Move games, folders and widgets. Press F4 or hold {key} over the Grid."), _ => Away(hooks.EditLayout))]);
                    rows.Add([Action(Card("GridEditWidgetCard"), "GridEditWidget", T("Añadir widget", "Add widget"),
                        T("Elige un widget, ajústalo con su vista previa y colócalo en la Cuadrícula.", "Choose a widget, adjust it with its preview and place it on the Grid."),
                        _ => Away(hooks.AddWidget))]);
                    rows.Add([Action(Card("GridEditResetCard"), "GridEditReset", T("Restablecer diseño", "Reset layout"),
                        T("Los juegos vuelven al orden alfabético y se quitan los huecos.", "Games return to alphabetical order and gaps are removed."),
                        button => hooks.ResetLayout(button))]);
                    break;
                }
                default:
                {
                    BuildThemes(a, rows);
                    break;
                }
            }
            rows.Add([window.Cancel, window.Apply]);
            SetFocusRows(window.Apply, [.. rows]);
            if (focusName is not null)
                Callable.From(() =>
                {
                    if (IsInstanceValid(body) && body.FindChild(focusName, true, false) is Control again && again.IsVisibleInTree())
                        again.GrabFocus();
                }).CallDeferred();
        }

        void BrowseImage()
        {
            ShowFileBrowser("GridEditImageBrowser", T("Elegir una imagen de fondo", "Choose a background image"), dialog.GuiGetFocusOwner(),
                FileBrowserMode.OpenFile, [".png", ".jpg", ".jpeg", ".webp", ".bmp"], null, null, path =>
                {
                    try
                    {
                        if (new FileInfo(path).Length is 0 or > GridMedia.SizeLimit)
                            throw new InvalidDataException("Unsupported background image size.");
                        string extension = Path.GetExtension(path).ToLowerInvariant();
                        byte[] bytes = File.ReadAllBytes(path);
                        using var decoded = DecodePresentationImage(new PresentationImage(extension, bytes));
                        if (decoded is null)
                            throw new InvalidDataException("The background image could not be decoded.");
                        customBackground = _database.GridMedia.ImportBytes(bytes, extension);
                        waitingForBackgroundImage = false;
                        _gridArt?.Forget("grid-background:" + customBackground);
                        Appearance(look => look with { ImageMode = GridBackgroundImage.Custom, BackgroundImage = customBackground }, "GridEditImage", rebuild: true);
                    }
                    catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                    {
                        ShowNotice("GridEditImageProblem", NoticeKind.Error, T("No se pudo usar la imagen", "The image could not be used"),
                            T("Elige una imagen PNG, JPEG, WebP o BMP válida de hasta 20 MB.", "Choose a valid PNG, JPEG, WebP or BMP image up to 20 MB."), null, dialog.GuiGetFocusOwner());
                    }
                });
        }

        VBoxContainer Card(string name)
        {
            var card = GridKit.CardBox(name);
            var inside = new VBoxContainer { Name = "Inside" };
            inside.AddThemeConstantOverride("separation", 10);
            card.AddChild(inside);
            body.AddChild(card);
            return inside;
        }

        GridStepper StepperRow(VBoxContainer card, string name, string title, string? description, string[] values, int index, Action<int> changed)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(GridOptionHeading(title, description));
            var stepper = new GridStepper(name, values, index) { AccessibilityName = title, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            stepper.Changed += changed;
            row.AddChild(stepper);
            card.AddChild(row);
            return stepper;
        }

        GridStepper Stepper(string name, string title, string? description, string[] values, int index, Action<int> changed) =>
            StepperRow(Card(name + "Card"), name, title, description, values, index, changed);

        // A row of choices side by side, the chosen one raised: the title above it, the choices across the card.
        GridStepper SegmentRow(VBoxContainer card, string name, string title, string? description, string[] values, int index, Action<int> changed)
        {
            card.AddChild(GridOptionHeading(title, description));
            var segments = new GridStepper(name, values, Math.Max(0, index))
            {
                AccessibilityName = title, Segmented = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            if (!_display.HighContrast)
            {
                var none = new StyleBoxEmpty();
                foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                    segments.AddThemeStyleboxOverride(state, none);
                segments.AddThemeStyleboxOverride("focus", GridKit.Focus(16, 2));
            }
            segments.AddThemeFontOverride("font", GridFont(700));
            segments.AddThemeFontSizeOverride("font_size", 14);
            segments.Changed += changed;
            card.AddChild(segments);
            return segments;
        }

        GridStepper Segment(string name, string title, string? description, string[] values, int index, Action<int> changed) =>
            SegmentRow(Card(name + "Card"), name, title, description, values, index, changed);

        // A value along a line: left and right (or the mouse) move it; the number shows at its right.
        HSlider SliderRow(VBoxContainer card, string name, string title, int minimum, int maximum, int step, int value, Func<int, string> show, Action<int> changed)
        {
            card.AddChild(GridOptionHeading(title, null));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            var slider = new HSlider
            {
                Name = name, MinValue = minimum, MaxValue = maximum, Step = step, Value = value, AccessibilityName = title,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 28),
                FocusMode = Control.FocusModeEnum.All
            };
            if (!_display.HighContrast)
            {
                var track = GridKit.Box(new Color("dfe4ee"), 6, 0, null, 0);
                track.ContentMarginTop = track.ContentMarginBottom = 3;
                var filled = GridKit.Box(GridKit.Accent, 6, 0, null, 0);
                filled.ContentMarginTop = filled.ContentMarginBottom = 3;
                slider.AddThemeStyleboxOverride("slider", track);
                slider.AddThemeStyleboxOverride("grabber_area", filled);
                slider.AddThemeStyleboxOverride("grabber_area_highlight", filled);
                slider.AddThemeStyleboxOverride("focus", GridKit.Focus(14, 4));
                slider.AddThemeIconOverride("grabber", SliderKnob(false));
                slider.AddThemeIconOverride("grabber_highlight", SliderKnob(true));
            }
            var number = new Label { Text = show(value), CustomMinimumSize = new Vector2(64, 0), HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center };
            number.AddThemeFontOverride("font", GridFont(800));
            // The Grid follows once the value settles, so a held direction does not rebuild it at every step.
            var settle = new Godot.Timer { OneShot = true, WaitTime = 0.12 };
            slider.AddChild(settle);
            settle.Timeout += () => changed((int)slider.Value);
            slider.ValueChanged += next =>
            {
                number.Text = show((int)next);
                settle.Start();
            };
            row.AddChild(slider);
            row.AddChild(number);
            card.AddChild(row);
            return slider;
        }

        HSlider Slider(string name, string title, int minimum, int maximum, int step, int value, Func<int, string> show, Action<int> changed) =>
            SliderRow(Card(name + "Card"), name, title, minimum, maximum, step, value, show, changed);

        // Themes: four ready looks, the saved ones, and when each is used.
        void BuildThemes(GridAppearance a, List<IEnumerable<Control?>> rows)
        {
            var presets = Card("GridEditPresetsCard");
            presets.AddChild(GridOptionHeading(T("Temas listos", "Ready themes"), T("Cambian el fondo, los iconos y la selección de una vez.", "They change the background, icons and selection at once.")));
            var grid = new GridContainer { Name = "GridEditPresets", Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 10);
            presets.AddChild(grid);
            var made = new List<Control>();
            foreach (var (preset, index) in GridLooks.Presets.Select((preset, index) => (preset, index)))
            {
                var look = preset.Look;
                var swatch = new GridSwatch($"GridEditPreset{index}", new Color("#" + look.Color), new Color("#" + look.Color2), T(preset.Spanish, preset.English))
                {
                    Chosen = a.Color == look.Color && a.Color2 == look.Color2 && a.Selection == look.Selection && a.IconFrame == look.IconFrame,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 64)
                };
                string name = swatch.Name;
                swatch.Pressed += () => Appearance(current => look with
                {
                    Distribution = current.Distribution, PresentationHeight = current.PresentationHeight, ShowCases = current.ShowCases,
                    Themes = current.Themes, DayTheme = current.DayTheme, NightTheme = current.NightTheme, CollectionThemes = current.CollectionThemes, RecentSearches = current.RecentSearches,
                    Hidden = current.Hidden, Jump = current.Jump, Details = current.Details, FolderOpen = current.FolderOpen
                }, name, rebuild: true);
                var named = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                named.AddThemeConstantOverride("separation", 4);
                named.AddChild(swatch);
                named.AddChild(new Label { Text = T(preset.Spanish, preset.English), ThemeTypeVariation = "UniversalCaption" });
                grid.AddChild(named);
                made.Add(swatch);
            }
            rows.Add(made.Take(2));
            rows.Add(made.Skip(2));

            var saved = Card("GridEditSavedCard");
            saved.AddChild(GridOptionHeading(T("Mis temas", "My themes"),
                a.Themes.Count == 0 ? T("Guarda toda la personalización con un nombre y cambia de una a otra.", "Save the whole customisation with a name and switch between them.") : null));
            foreach (var (theme, index) in a.Themes.Select((theme, index) => (theme, index)))
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", 8);
                var title = new Label { Text = theme.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
                title.AddThemeFontOverride("font", GridFont(800));
                var use = new Button { Name = $"GridEditUseTheme{index}", Text = T("Usar", "Use"), AccessibilityName = T("Usar ", "Use ") + theme.Name };
                var remove = new Button { Name = $"GridEditDeleteTheme{index}", Text = T("Eliminar", "Delete"), AccessibilityName = T("Eliminar ", "Delete ") + theme.Name };
                string chosen = theme.Name;
                use.Pressed += () => Appearance(look => look.UseTheme(chosen), use.Name, rebuild: true);
                remove.Pressed += () => Appearance(look => look.DeleteTheme(chosen), "GridEditSaveTheme", rebuild: true);
                line.AddChild(title);
                line.AddChild(use);
                line.AddChild(remove);
                saved.AddChild(line);
                rows.Add([use, remove]);
            }
            var buttons = new HBoxContainer();
            buttons.AddThemeConstantOverride("separation", 10);
            var save = new Button { Name = "GridEditSaveTheme", Text = "＋ " + T("Guardar el actual", "Save current") };
            save.Pressed += () => AskThemeName(save);
            var reset = new Button { Name = "GridEditResetLook", Text = T("Restablecer", "Reset") };
            reset.Pressed += () => Appearance(look => GridAppearance.Default with
            {
                Themes = look.Themes, DayTheme = look.DayTheme, NightTheme = look.NightTheme, CollectionThemes = look.CollectionThemes, RecentSearches = look.RecentSearches
            }, "GridEditResetLook", rebuild: true);
            buttons.AddChild(save);
            buttons.AddChild(reset);
            saved.AddChild(buttons);
            rows.Add([save, reset]);

            // When each saved theme is used.
            string[] names = [T("Ninguno", "None"), .. a.Themes.Select(theme => theme.Name)];
            int IndexOf(string name) => Math.Max(0, Array.IndexOf(names, name));
            var rules = Card("GridEditThemeRulesCard");
            bool byHour = a.DayTheme.Length > 0 && a.NightTheme.Length > 0;
            rows.Add([Toggle(rules, "GridEditByHour", T("Cambiar según la hora (día / noche)", "Change with the hour (day / night)"),
                a.Themes.Count == 0 ? T("Guarda antes un tema.", "Save a theme first.") : T("De 7:00 a 20:00 se usa el de día.", "The day theme from 7:00 to 20:00."), byHour, on =>
                {
                    string first = a.Themes.FirstOrDefault()?.Name ?? "";
                    Appearance(look => look with { DayTheme = on ? first : "", NightTheme = on ? a.Themes.LastOrDefault()?.Name ?? "" : "" },
                        "GridEditByHour", rebuild: true);
                })]);
            if (rules.FindChild("GridEditByHour", true, false) is CheckButton hourToggle)
                hourToggle.Disabled = a.Themes.Count == 0;
            if (byHour)
            {
                rows.Add([StepperRow(rules, "GridEditDayTheme", T("De día", "By day"), null, names[1..], IndexOf(a.DayTheme) - 1,
                    index => Appearance(look => look with { DayTheme = names[index + 1] }))]);
                rows.Add([StepperRow(rules, "GridEditNightTheme", T("De noche", "By night"), null, names[1..], IndexOf(a.NightTheme) - 1,
                    index => Appearance(look => look with { NightTheme = names[index + 1] }))]);
            }
            if (draft.CollectionId is long collectionId)
            {
                string key = collectionId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string current = a.CollectionThemes.TryGetValue(key, out var chosenTheme) ? chosenTheme : "";
                rows.Add([StepperRow(rules, "GridEditCollectionTheme", T("Tema de esta colección", "This collection's theme"), hooks.CollectionName(), names,
                    IndexOf(current), index => Appearance(look =>
                    {
                        var map = look.CollectionThemes.ToDictionary(pair => pair.Key, pair => pair.Value);
                        if (index == 0)
                            map.Remove(key);
                        else
                            map[key] = names[index];
                        return look with { CollectionThemes = map };
                    }))]);
            }
            else
                rules.AddChild(new Label { Text = T("Elige una colección en Carpetas para darle un tema propio.", "Choose a collection in Folders to give it its own theme."),
                    ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }

        static ImageTexture SliderKnob(bool hover)
        {
            // A white knob with an accent ring.
            int size = 22;
            var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            var ring = hover ? GridKit.Accent.Lightened(0.15f) : GridKit.Accent;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).Length();
                    var colour = d < size / 2f - 4 ? Colors.White : ring;
                    image.SetPixel(x, y, new Color(colour, Mathf.Clamp(size / 2f - d, 0, 1)));
                }
            return ImageTexture.CreateFromImage(image);
        }

        void AskThemeName(Control from)
        {
            var ask = CreateGridWindow("GridEditThemeName", T("Guardar tema", "Save theme"), from);
            ask.Apply.Text = T("Guardar", "Save");
            var field = new LineEdit { Name = "GridEditThemeNameField", MaxLength = 40, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                PlaceholderText = T("Nombre del tema", "Theme name"), Text = T("Tema ", "Theme ") + (draft.Appearance.Themes.Count + 1) };
            ask.Body.AddChild(field);
            ask.Apply.Pressed += () =>
            {
                if (field.Text.Trim().Length == 0)
                    return;
                string name = field.Text.Trim();
                ask.Dialog.Hide();
                Appearance(look => look.SaveTheme(name), "GridEditSaveTheme", rebuild: true);
            };
            SetPreferencesFocus(ask.Apply, ask.Cancel, field);
            OpenPreferencesDialog(ask.Dialog, new Vector2I(460, 240), field);
        }

        List<Control> Cards(string name, string title, string? description, (GridPreviewCard.Picture Picture, string Caption, bool Chosen, Action Run)[] options)
        {
            var card = Card(name + "Card");
            card.AddChild(GridOptionHeading(title, description));
            // Four cards go in two rows of two, so they keep their drawing readable in the band.
            var row = new GridContainer { Name = name, Columns = options.Length == 4 ? 2 : options.Length };
            row.AddThemeConstantOverride("h_separation", 12);
            row.AddThemeConstantOverride("v_separation", 12);
            card.AddChild(row);
            var made = new List<Control>();
            for (int index = 0; index < options.Length; index++)
            {
                var option = options[index];
                var preview = new GridPreviewCard($"{name}{index}", option.Picture, option.Caption, GridFont(700))
                {
                    Chosen = option.Chosen, CustomMinimumSize = new Vector2(0, options.Length == 4 ? 140 : options.Length > 2 ? 150 : 170)
                };
                preview.Pressed += () =>
                {
                    if (!preview.Chosen)
                        option.Run();
                };
                row.AddChild(preview);
                made.Add(preview);
            }
            return made;
        }

        Control ColourChip(HBoxContainer row, string name, string caption, string colour, Action<string> changed)
        {
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", 4);
            var swatch = new GridSwatch(name, new Color("#" + colour), new Color("#" + colour), caption + " #" + colour.ToUpperInvariant())
            {
                CustomMinimumSize = new Vector2(68, 68)
            };
            var label = new Label { Text = $"{caption}\n#{colour.ToUpperInvariant()}", ThemeTypeVariation = "UniversalCaption", HorizontalAlignment = HorizontalAlignment.Center };
            string current = colour;
            swatch.Pressed += () => ShowGridColor(caption, current, swatch, value =>
            {
                current = value;
                swatch.SetColours(new Color("#" + value), new Color("#" + value));
                label.Text = $"{caption}\n#{value.ToUpperInvariant()}";
                changed(value);
            });
            column.AddChild(swatch);
            column.AddChild(label);
            row.AddChild(column);
            return swatch;
        }

        Control Toggle(VBoxContainer card, string name, string title, string? description, bool on, Action<bool> changed)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(GridOptionHeading(title, description));
            var toggle = new CheckButton { Name = name, ButtonPressed = on, AccessibilityName = title, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Text = on ? T("Sí", "On") : T("No", "Off") };
            toggle.Toggled += value =>
            {
                toggle.Text = value ? T("Sí", "On") : T("No", "Off");
                changed(value);
            };
            row.AddChild(toggle);
            card.AddChild(row);
            return toggle;
        }

        Control Action(VBoxContainer card, string name, string title, string description, Action<Control> run)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(GridOptionHeading(title, description));
            var button = new Button { Name = name, Text = title, AccessibilityName = title, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(170, 0) };
            button.Pressed += () => run(button);
            row.AddChild(button);
            card.AddChild(row);
            return button;
        }
    }
}
