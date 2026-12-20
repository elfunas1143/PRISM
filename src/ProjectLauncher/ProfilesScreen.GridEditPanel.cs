using Godot;
using ProjectLauncher.Core;

/// <summary>
/// «Editar interfaz» of the Grid: a panel at the top right with categories selected using LB and RB or Q and E. Every change
/// shows on the Grid at once; Guardar keeps it and Descartar puts everything back as it was when the panel opened.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>What the panel can ask of the Grid underneath.</summary>
    private sealed record GridEditHooks(Action Reopen, Action<Control> NewFolder, Action<Control> Collection, Action EditLayout,
        Action AddWidget, Action<Control> ResetLayout, Func<string> CollectionName);

    private enum GridEditCategory { Layout, Background, Icons, Folders, Design }

    private void ShowGridEditPanel(LauncherProfile profile, Control? opener, GridEditHooks hooks, GridEditCategory start = GridEditCategory.Layout)
    {
        var collections = _database.Collections;
        var original = collections.GetGridPreferences(profile.Id);
        var draft = original;
        string? customBackground = original.Appearance.BackgroundImage;
        bool waitingForBackgroundImage = false;
        var window = CreateGridWindow("GridEditInterface", T("Editar interfaz", "Edit interface"), opener, live: true);
        var dialog = window.Dialog;
        dialog.SetMeta(WindowTopRightMeta, true);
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
            GridEditCategory.Folders => T("Carpetas y colecciones", "Folders and collections"),
            _ => T("Diseño y widgets", "Layout and widgets")
        };
        // The tab shows one word, so all five fit whole beside the shoulder buttons; the full name is its tooltip
        // and what a screen reader says.
        string Short(GridEditCategory value) => value switch
        {
            GridEditCategory.Folders => T("Carpetas", "Folders"),
            GridEditCategory.Design => T("Diseño", "Design"),
            _ => Title(value)
        };

        // Category tabs under the title, with the shoulder buttons that change them at both ends.
        var tabsRow = new HBoxContainer { Name = "GridEditTabs" };
        tabsRow.AddThemeConstantOverride("separation", 6);
        window.Frame.AddChild(tabsRow);
        window.Frame.MoveChild(tabsRow, window.Header.GetIndex() + 1);
        var tabs = new List<Button>();
        var leftBadge = Badge("GridEditTabsPrevious");
        var rightBadge = Badge("GridEditTabsNext");
        tabsRow.AddChild(leftBadge);
        foreach (var value in categories)
        {
            var tab = new Button
            {
                Name = $"GridEditTab{value}", Text = Short(value), TooltipText = Title(value), AccessibilityName = Title(value),
                FocusMode = Control.FocusModeEnum.None, ToggleMode = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            var chosen = value;
            tab.Pressed += () => Select(chosen);
            tabsRow.AddChild(tab);
            tabs.Add(tab);
        }
        tabsRow.AddChild(rightBadge);

        Label Badge(string name)
        {
            var badge = new Label { Name = name, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            badge.AddThemeStyleboxOverride("normal", GridKit.Box(GridKit.Ink, 10, 0, null, 4));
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
                    tabs[index].AddThemeStyleboxOverride(state, GridKit.Box(on ? GridKit.Accent : new Color(1, 1, 1, state.Contains("hover") ? 0.9f : 0.6f), 18, 0, null, 6, on ? 4 : 0));
                tabs[index].AddThemeColorOverride("font_color", on ? Colors.White : GridKit.Ink);
                tabs[index].AddThemeColorOverride("font_pressed_color", Colors.White);
                tabs[index].AddThemeColorOverride("font_hover_pressed_color", Colors.White);
                tabs[index].AddThemeColorOverride("font_hover_color", on ? Colors.White : GridKit.Ink);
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

        Build(focusName: null);
        PaintTabs();
        OpenPreferencesDialog(dialog, new Vector2I(720, 1000), FirstFocus() ?? window.Apply);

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
                    rows.Add(cards);
                    if (a.Distribution != GridDistribution.Full)
                    {
                        int[] heights = [.. Enumerable.Range(0, 9).Select(step => GridAppearance.MinimumPresentation + step * 5)];
                        int at = Array.IndexOf(heights, a.PresentationHeight / 5 * 5);
                        rows.Add([Stepper("GridEditHeight", T("Altura de la presentación", "Presentation height"), null,
                            heights.Select(value => $"{value} %").ToArray(), Math.Max(0, at),
                            index => Appearance(look => look with { PresentationHeight = heights[index] }))]);
                        rows.Add([Toggle(Card("GridEditShowCasesCard"), "GridEditShowCases", T("Cajas 3D", "3D cases"),
                            T("Muestra el modelo del juego debajo del reloj.", "Show the game's model below the clock."),
                            a.ShowCases, on => Appearance(look => look with { ShowCases = on }))]);
                    }
                    var sizes = GridTileSizes.Ordered;
                    rows.Add([Stepper("GridEditTileSize", T("Tamaño de los iconos", "Icon size"), null, ["XS", "S", "M", "L", "XL"],
                        Array.IndexOf(sizes, draft.TileSize), index => Change(draft with { TileSize = sizes[index] }, null))]);
                    GridNavigation[] scrolling = [GridNavigation.Pages, GridNavigation.Horizontal, GridNavigation.Vertical];
                    rows.Add([Stepper("GridEditNavigation", T("Desplazamiento", "Scrolling"), null,
                        [T("Por páginas", "By pages"), T("Horizontal", "Horizontal"), T("Vertical", "Vertical")],
                        Array.IndexOf(scrolling, draft.Navigation), index => Change(draft with { Navigation = scrolling[index] }, null))]);
                    break;
                }
                case GridEditCategory.Background:
                {
                    GridBackgroundKind[] kinds = [GridBackgroundKind.Theme, GridBackgroundKind.Gradient, GridBackgroundKind.Solid];
                    var card = Card("GridEditBackgroundCard");
                    var kind = StepperRow(card, "GridEditBackground", T("Fondo", "Background"), null,
                        [T("Tema", "Theme"), T("Degradado", "Gradient"), T("Color sólido", "Solid colour")], Math.Max(0, Array.IndexOf(kinds, a.Background)),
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
                                CustomMinimumSize = new Vector2(0, 64)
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
                    var image = StepperRow(imageCard, "GridEditImage", T("Usar imagen como fondo", "Use an image as background"),
                        T("La imagen se tiñe con los colores del fondo elegido arriba.", "The image is tinted with the background colours chosen above."),
                        [T("Ninguna", "None"), T("Imagen personalizada", "Custom image"), T("Imagen del juego seleccionado", "Selected game's image")],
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

                    var dotsCard = Card("GridEditDotsCard");
                    rows.Add([Toggle(dotsCard, "GridEditDots", T("Trama de puntos", "Dot pattern"),
                        T("Puntitos suaves sobre el color del fondo, como en los menús de las consolas portátiles. No se ven con una imagen de fondo.",
                            "Soft little dots over the background colour, as in handheld console menus. They do not show with a background image."),
                        a.Dots, on => Appearance(look => look with { Dots = on }))]);
                    break;
                }
                case GridEditCategory.Icons:
                {
                    GridIconStyle[] styles = [GridIconStyle.Auto, GridIconStyle.Image, GridIconStyle.Logo];
                    string Describe(GridIconStyle style) => style switch
                    {
                        GridIconStyle.Image => T("La imagen del juego ocupa todo el icono.", "The game's image fills the whole icon."),
                        GridIconStyle.Logo => T("El logotipo del juego sobre una captura de pantalla del juego.", "The game's logo over a screenshot of the game."),
                        _ => T("El icono del juego; si no tiene, su logotipo o su carátula. Un icono con transparencia toma el fondo de la Cuadrícula.",
                            "The game's icon; without one, its logo or cover. An icon with transparency takes the Grid's background.")
                    };
                    var card = Card("GridEditIconCard");
                    rows.Add([StepperRow(card, "GridEditIconStyle", T("Formato de los iconos", "Icon format"), Describe(a.IconStyle),
                        [T("Automático", "Automatic"), T("Imagen completa", "Full image"), T("Logotipo", "Logo")],
                        Math.Max(0, Array.IndexOf(styles, a.IconStyle)), index => Appearance(look => look with { IconStyle = styles[index] }, "GridEditIconStyle", rebuild: true))]);
                    rows.Add([Toggle(Card("GridEditIndicatorsCard"), "GridEditIndicators", T("Indicadores", "Indicators"),
                        T("Marcas en cada icono: favorito, sin instalar y progreso.", "Marks on each icon: favourite, not installed and progress."),
                        a.Indicators, on => Appearance(look => look with { Indicators = on }))]);
                    rows.Add([Toggle(Card("GridEditSoundsCard"), "GridEditSounds", T("Sonidos de navegación", "Navigation sounds"),
                        T("Sonidos suaves al moverte, abrir y volver en la Cuadrícula.", "Soft sounds when moving, opening and going back in the Grid."),
                        a.Sounds, on => Appearance(look => look with { Sounds = on }))]);
                    break;
                }
                case GridEditCategory.Folders:
                {
                    rows.Add(Cards("GridEditFolderOpen", T("Apertura de carpetas", "Opening folders"),
                        T("Cómo se abren todas las carpetas de la Cuadrícula.", "How every folder of the Grid opens."),
                    [
                        (GridPreviewCard.Picture.FolderInline, T("Dentro de la cuadrícula", "Inside the grid"), a.FolderOpen == GridFolderOpen.Inline,
                            () => Appearance(look => look with { FolderOpen = GridFolderOpen.Inline }, "GridEditFolderOpen0", rebuild: true)),
                        (GridPreviewCard.Picture.FolderWindow, T("En una ventana", "In a window"), a.FolderOpen == GridFolderOpen.Window,
                            () => Appearance(look => look with { FolderOpen = GridFolderOpen.Window }, "GridEditFolderOpen1", rebuild: true)),
                        (GridPreviewCard.Picture.FolderFullScreen, T("Pantalla completa", "Full screen"), a.FolderOpen == GridFolderOpen.FullScreen,
                            () => Appearance(look => look with { FolderOpen = GridFolderOpen.FullScreen }, "GridEditFolderOpen2", rebuild: true))
                    ]));
                    rows.Add([Action(Card("GridEditNewFolderCard"), "GridEditNewFolder", T("Nueva carpeta", "New folder"),
                        T("Crea una carpeta; mete juegos en ella desde el modo edición o con Mover a carpeta.", "Creates a folder; put games in it from edit mode or with Move to folder."),
                        button => hooks.NewFolder(button))]);
                    rows.Add([Action(Card("GridEditCollectionCard"), "GridEditCollection", T("Colección", "Collection"),
                        T("Ahora: ", "Now: ") + hooks.CollectionName(), button => hooks.Collection(button))]);
                    break;
                }
                default:
                {
                    var key = HintKey(ShortcutAction.Universal);
                    rows.Add([Action(Card("GridEditLayoutCard"), "GridEditLayout", T("Editar diseño", "Edit layout"),
                        T($"Mueve juegos, carpetas y widgets. Pulsa F4 o mantén {key} sobre la Cuadrícula.",
                            $"Move games, folders and widgets. Press F4 or hold {key} over the Grid."), _ => Away(hooks.EditLayout))]);
                    rows.Add([Action(Card("GridEditWidgetCard"), "GridEditWidget", T("Añadir widget", "Add widget"),
                        T("Elige un widget, ajústalo con su vista previa y colócalo en la Cuadrícula.", "Choose a widget, adjust it with its preview and place it on the Grid."),
                        _ => Away(hooks.AddWidget))]);
                    rows.Add([Action(Card("GridEditResetCard"), "GridEditReset", T("Restablecer diseño", "Reset layout"),
                        T("Los juegos vuelven al orden alfabético y se quitan los huecos. Las carpetas y los widgets se conservan.",
                            "Games return to alphabetical order and gaps are removed. Folders and widgets are kept."), button => hooks.ResetLayout(button))]);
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

        List<Control> Cards(string name, string title, string? description, (GridPreviewCard.Picture Picture, string Caption, bool Chosen, Action Run)[] options)
        {
            var card = Card(name + "Card");
            card.AddChild(GridOptionHeading(title, description));
            var row = new HBoxContainer { Name = name };
            row.AddThemeConstantOverride("separation", 12);
            card.AddChild(row);
            var made = new List<Control>();
            for (int index = 0; index < options.Length; index++)
            {
                var option = options[index];
                var preview = new GridPreviewCard($"{name}{index}", option.Picture, option.Caption, GridFont(700))
                {
                    Chosen = option.Chosen, CustomMinimumSize = new Vector2(0, options.Length > 2 ? 150 : 170)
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

        Control Toggle(VBoxContainer card, string name, string title, string description, bool on, Action<bool> changed)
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
