using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Windows;

/// <summary>
/// The universal menu (R2): a side panel on the right, 35 % of the window and its full height, with the identity of the
/// universal windows. Its sections open in the same panel (a stack of pages: Back returns to the previous page with the
/// same option selected); windows open over it; full screens close it and, when left, bring back the interface and the
/// menu where it was. It replaces the old centred menu and the "Local profiles" screen, whose options live here now.
/// </summary>
public partial class ProfilesScreen
{
    private enum MenuStep { Page, Window, Screen, Stay, Close }

    /// <summary>One option of a page: <paramref name="Step"/> says what selecting it does to the menu.</summary>
    private sealed record MenuEntry(string Name, string Icon, string Title, MenuStep Step, Action<Control> Run, string? Description = null)
    {
        public bool Current { get; init; }
        public bool Disabled { get; init; }
        public bool Destructive { get; init; }
        /// <summary>The heading the option is listed under, on the root page (2026-12-18).</summary>
        public string? Group { get; init; }
        /// <summary>A short value at the end of the row (downloads in progress).</summary>
        public string? Value { get; init; }
        /// <summary>A picture in place of the icon (a profile's photo).</summary>
        public Texture2D? Picture { get; init; }
    }

    private sealed record MenuPage(string Key, string Title, IReadOnlyList<MenuEntry> Entries, string? Caption = null, string? Empty = null);

    private sealed class UniversalMenu
    {
        public required PopupPanel Dialog { get; init; }
        public required Control Root { get; init; }
        public required PanelContainer Side { get; init; }
        public required Control Header { get; init; }
        public required HSeparator HeaderLine { get; init; }
        /// <summary>Desktop and Exit and power, under the list on the root page.</summary>
        public required HBoxContainer Footer { get; init; }
        /// <summary>Every option of the page shown, rows and the root page's tiles, in the order of the focus route.</summary>
        public List<Control> Options { get; } = [];
        public required Label Title { get; init; }
        public required Label Caption { get; init; }
        public required Button Back { get; init; }
        public required VBoxContainer Rows { get; init; }
        public required ScrollContainer Scroll { get; init; }
        public required HBoxContainer Hints { get; init; }
        public required SelectionIndicator Indicator { get; init; }
        public required LauncherProfile Profile { get; set; }
        /// <summary>The open pages, the root first, each with the option selected when the next one opened.</summary>
        public List<(string Key, string? Selected)> Path { get; } = [];
        public Tween? Motion { get; set; }
        public Tween? PageMotion { get; set; }
        public bool Closing { get; set; }
        /// <summary>The look of the interface it opened over (Grid 2026-12-20, Shelf and XMB 2026-12-23); null: the universal one.</summary>
        public EditSkin? Skin { get; init; }
        public bool GridLook => Skin is EditSkin.Grid or EditSkin.Spiral or EditSkin.Console;
        /// <summary>The HOME menu of the Wii: black bands, grey glass and white pills.</summary>
        public bool WiiLook => Skin == EditSkin.Wii;
        public bool Columns => Floating || WiiLook;
        /// <summary>The panel stands away from the edges and its later groups go in two columns.</summary>
        public bool Floating => Skin is EditSkin.Grid or EditSkin.Shelf or EditSkin.Spiral or EditSkin.Console;
        /// <summary>The quick settings of the root page that change without opening their window, by the name of their tile.</summary>
        public Dictionary<string, MenuQuickAction> Quick { get; } = [];
    }

    private UniversalMenu? _menu;
    /// <summary>The option last selected on each page, while it stays valid (R2).</summary>
    private readonly Dictionary<string, string> _menuMemory = [];
    /// <summary>Restores the interface and selection the menu was opened over.</summary>
    private Action? _menuOrigin;
    /// <summary>Set when an option opened a full screen: leaving it restores the interface and reopens the menu there.</summary>
    private (Action Restore, List<(string Key, string? Selected)> Path)? _menuReturn;
    /// <summary>The interface and selection shown last, for screens reached without the menu.</summary>
    private Action? _lastInterfaceReturn;

    private bool UniversalMenuOpen => _menu is { Closing: false } menu && IsInstanceValid(menu.Dialog) && menu.Dialog.Visible;

    /// <param name="page">A page to open directly (F2 opens the interfaces; F1 opens the Settings screen, R12); the root is under it.</param>
    private void ShowUniversalMenu(LauncherProfile profile, Control? opener, string? page = null, IReadOnlyList<(string Key, string? Selected)>? path = null)
    {
        if (_menu is { } existing && IsInstanceValid(existing.Dialog))
        {
            // A fast second press never duplicates the panel: a closing menu finishes at once and opens again.
            if (!existing.Closing)
            {
                if (page is not null)
                    OpenMenuPage(page, forward: true);
                return;
            }
            FinishMenuClose(existing);
        }
        opener ??= GetViewport().GuiGetFocusOwner();
        _menuOrigin = FrontInterface()?.ReturnToSelection() ?? _lastInterfaceReturn;
        EditSkin? skin = _display.HighContrast ? null : MenuInterface() switch
        {
            LauncherInterface.Grid => EditSkin.Grid,
            LauncherInterface.Shelf => EditSkin.Shelf,
            LauncherInterface.Xmb => EditSkin.Xmb,
            LauncherInterface.Panel => EditSkin.Panel,
            LauncherInterface.Wii => EditSkin.Wii,
            LauncherInterface.Spiral => EditSkin.Spiral,
            { } console when console.IsConsole() => EditSkin.Console,
            _ => null
        };
        _menuSkin = skin;
        var dialog = new PopupPanel
        {
            Name = "UniversalMenu", Exclusive = true, Transient = true, WrapControls = false, Transparent = true, TransparentBg = true,
            PopupWindow = false, Theme = skin switch
            {
                EditSkin.Grid => GridKit.MenuTheme(Theme, GridFont(600), GridFont(800)),
                EditSkin.Wii => WiiMenuTheme(),
                EditSkin.Spiral or EditSkin.Console => SpiralMenuTheme(),
                { } own => EditKit.MenuTheme(own, Theme),
                _ => LauncherStyles.UniversalTheme(Theme, _display.HighContrast)
            }
        };
        _windowLayer.Declare(dialog, opener);
        var root = new Control { Name = "UniversalMenuRoot" };
        dialog.AddChild(root);
        // The interface stays visible on the left, dimmed and blurred; a click there closes the menu.
        var outside = new Control { Name = "UniversalMenuOutside", MouseFilter = MouseFilterEnum.Stop };
        root.AddChild(outside);
        outside.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        outside.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true })
            {
                outside.AcceptEvent();
                CloseUniversalMenu();
            }
        };
        var side = new PanelContainer { Name = "UniversalMenuPanel", ThemeTypeVariation = "UniversalSide" };
        root.AddChild(side);
        if (skin == EditSkin.Shelf)
        {
            // The fine second line inside the brass edge, as the gilt frame of a book cover.
            var inlay = new MarginContainer { Name = "UniversalMenuInlay", MouseFilter = MouseFilterEnum.Ignore };
            foreach (string edge in new[] { "left", "right", "top", "bottom" })
                inlay.AddThemeConstantOverride($"margin_{edge}", MenuPx(6));
            var gilt = new Panel { MouseFilter = MouseFilterEnum.Ignore };
            gilt.AddThemeStyleboxOverride("panel", EditKit.Box(Colors.Transparent, 9, 1, new Color(EditKit.ShelfBrass, 0.35f), 0));
            inlay.AddChild(gilt);
            side.AddChild(inlay);
        }
        WiiHomeFrame? bands = skin == EditSkin.Wii ? new WiiHomeFrame { Name = "UniversalMenuBands", Accent = GridKit.Glow } : null;
        if (bands is not null)
            side.AddChild(bands);
        var margin = new MarginContainer();
        side.AddChild(margin);
        var frame = new VBoxContainer();
        frame.AddThemeConstantOverride("separation", 10);
        margin.AddChild(frame);

        var header = new HBoxContainer { Name = "UniversalMenuHeader" };
        header.AddThemeConstantOverride("separation", 12);
        var back = new Button { Name = "UniversalMenuBack", FocusMode = FocusModeEnum.None, Flat = true, TooltipText = T("Volver", "Back"),
            SizeFlagsVertical = SizeFlags.ShrinkCenter };
        back.Pressed += () => MenuBack();
        header.AddChild(back);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 0);
        var title = new Label { Name = "UniversalMenuTitle", ThemeTypeVariation = "UniversalHeader", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        var caption = new Label { Name = "UniversalMenuCaption", ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        titles.AddChild(title);
        titles.AddChild(caption);
        header.AddChild(titles);
        if (bands is not null)
        {
            var shut = MenuPill("UniversalMenuClose", T("Cerrar", "Close"), "prism-close");
            (shut.FocusMode, shut.SizeFlagsVertical) = (FocusModeEnum.None, SizeFlags.ShrinkCenter);
            shut.Pressed += () => CloseUniversalMenu();
            header.AddChild(shut);
            foreach (var words in new[] { title, caption })
                words.AddThemeColorOverride("font_color", Colors.White);
        }
        frame.AddChild(header);
        var headerLine = new HSeparator();
        frame.AddChild(headerLine);

        // The selection glides under the rows; the list scrolls when it does not fit.
        var listArea = new Control { Name = "UniversalMenuList", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        var indicator = new SelectionIndicator { Name = "UniversalMenuSelection", ThemeTypeVariation = "SelectionIndicator", ReduceMotion = _display.ReduceMotion };
        listArea.AddChild(indicator);
        var scroll = new ScrollContainer
        {
            Name = "UniversalMenuScroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, FocusMode = FocusModeEnum.None
        };
        listArea.AddChild(scroll);
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var rows = new VBoxContainer { Name = "UniversalMenuItems", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", skin switch { EditSkin.Grid or EditSkin.Shelf or EditSkin.Wii or EditSkin.Spiral or EditSkin.Console => MenuPx(6), EditSkin.Xmb or EditSkin.Panel => 0, _ => 2 });
        scroll.AddChild(rows);
        indicator.Scope = scroll;
        // Room at both sides for the outline of the selection, which the list would cut (2026-12-24).
        int slack = MenuPx(8);
        var room = new MarginContainer { Name = "UniversalMenuRoom", SizeFlagsVertical = SizeFlags.ExpandFill };
        room.AddThemeConstantOverride("margin_left", -slack);
        room.AddThemeConstantOverride("margin_right", -slack);
        (scroll.OffsetLeft, scroll.OffsetRight) = (slack, -slack);
        room.AddChild(listArea);
        frame.AddChild(room);
        frame.AddChild(new HSeparator());
        var footer = new HBoxContainer { Name = "UniversalMenuFooter" };
        footer.AddThemeConstantOverride("separation", MenuPx(8));
        frame.AddChild(footer);
        if (bands is not null)
            (bands.Top, bands.Bottom) = (headerLine, footer);
        var hints = new HBoxContainer { Name = "UniversalMenuHints", Alignment = BoxContainer.AlignmentMode.End };
        frame.AddChild(hints);

        var menu = new UniversalMenu
        {
            Dialog = dialog, Root = root, Side = side, Header = header, HeaderLine = headerLine, Footer = footer, Title = title, Caption = caption, Back = back, Rows = rows, Scroll = scroll,
            Hints = hints, Indicator = indicator, Profile = profile, Skin = skin
        };
        _menu = menu;
        // The console's own sound of its HOME menu (instrucción del usuario, 2026-12-24).
        if (skin == EditSkin.Wii)
            _wii?.Sounds?.Play(WiiCue.MenuIn);
        if (skin == EditSkin.Spiral)
            _spiral?.Sounds?.Play(WiiCue.MenuIn);
        if (skin == EditSkin.Console)
            _consoleDeck?.Sounds?.Play(WiiCue.MenuIn);
        AddChild(dialog);
        dialog.WindowInput += input => MenuInput(menu, input);
        dialog.PopupHide += () =>
        {
            if (_menu == menu)
                _menu = null;
            dialog.QueueFree();
            if (opener is not null && IsInstanceValid(opener) && opener.IsInsideTree())
                RestoreFocus(opener);
        };

        var viewport = GetWindow().Size;
        dialog.PopupOnParent(new Rect2I(Vector2I.Zero, viewport));
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        int pad = Math.Max(18, (Theme?.DefaultFontSize ?? 16) + 6);
        foreach (string edge in new[] { "left", "right" })
            margin.AddThemeConstantOverride($"margin_{edge}", pad);
        margin.AddThemeConstantOverride("margin_top", pad + 8);
        margin.AddThemeConstantOverride("margin_bottom", pad - 4);
        back.Icon = UniversalIcons.Get("back", (int)Math.Round((Theme?.DefaultFontSize ?? 16) * 1.5));

        menu.Path.Clear();
        menu.Path.Add(("root", null));
        if (path is not null)
            foreach (var step in path.Skip(1))
                menu.Path.Add(step);
        if (page is not null && page != "root")
            menu.Path.Add((page, null));
        // Pages that are no longer valid (an interface without options, a removed section) are left out.
        while (menu.Path.Count > 1 && MenuPageFor(menu.Path[^1].Key, profile) is null)
            menu.Path.RemoveAt(menu.Path.Count - 1);
        LayoutUniversalMenu();
        RenderMenuPage(menu, animate: false, forward: true,
            path is not null && path.Count > 0 && path[^1].Key == menu.Path[^1].Key ? path[^1].Selected : null);

        // Slides in from the right (250 ms); the backdrop darkens and blurs at the same time.
        double seconds = UniversalMotion.Scaled(UniversalMotion.MenuOpen, _display.ReduceMotion);
        if (seconds > 0)
        {
            float rest = side.Position.X;
            side.Position = side.Position with { X = root.Size.X };
            menu.Motion = side.CreateTween();
            menu.Motion.TweenProperty(side, "position:x", rest, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        RefreshInputHints();
    }

    /// <summary>Places the panel: 35 % of the width (of a 16:9 area on ultrawide screens), never narrower than its text needs.</summary>
    private void LayoutUniversalMenu()
    {
        if (_menu is not { } menu || !IsInstanceValid(menu.Dialog) || !menu.Dialog.Visible)
            return;
        var viewport = GetWindow().Size;
        if (menu.Dialog.Size != viewport)
        {
            menu.Dialog.Position = Vector2I.Zero;
            menu.Dialog.Size = viewport;
        }
        float width = MenuWidth(viewport);
        bool sliding = menu.Motion is { } motion && motion.IsValid() && motion.IsRunning();
        // Over the Grid and the Shelf the panel floats, away from the edges.
        int inset = menu.Floating ? MenuPx(16) : 0;
        menu.Side.Size = new Vector2(width, viewport.Y - inset * 2);
        if (!sliding)
            menu.Side.Position = new Vector2(viewport.X - width - inset, inset);
    }

    private float MenuWidth(Vector2I viewport)
    {
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        float reference = Math.Min(viewport.X, viewport.Y * 16f / 9f) * 0.35f;
        float readable = font * 28;
        return Math.Min(viewport.X, Math.Max(reference, readable));
    }

    private void CloseUniversalMenu(bool instant = false, Action? then = null)
    {
        if (_menu is not { } menu || !IsInstanceValid(menu.Dialog))
        {
            then?.Invoke();
            return;
        }
        if (menu.Closing)
            return;
        RememberMenuSelection(menu);
        if (menu.WiiLook && !instant)
            _wii?.Sounds?.Play(WiiCue.MenuOut);
        if (menu.Skin == EditSkin.Spiral && !instant)
            _spiral?.Sounds?.Play(WiiCue.MenuOut);
        if (menu.Skin == EditSkin.Console && !instant)
            _consoleDeck?.Sounds?.Play(WiiCue.MenuOut);
        double seconds = instant ? 0 : UniversalMotion.Scaled(UniversalMotion.MenuClose, _display.ReduceMotion);
        if (seconds <= 0)
        {
            menu.Dialog.Hide();
            then?.Invoke();
            return;
        }
        menu.Closing = true;
        _backdrop?.FadeTo(false, seconds, _display.HighContrast);
        _backdropShown = false;
        menu.Motion?.Kill();
        menu.Motion = menu.Side.CreateTween();
        menu.Motion.TweenProperty(menu.Side, "position:x", menu.Root.Size.X, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        menu.Motion.TweenCallback(Callable.From(() =>
        {
            FinishMenuClose(menu);
            then?.Invoke();
        }));
    }

    private void FinishMenuClose(UniversalMenu menu)
    {
        menu.Motion?.Kill();
        if (IsInstanceValid(menu.Dialog) && menu.Dialog.Visible)
            menu.Dialog.Hide();
        if (_menu == menu)
            _menu = null;
    }

    private void MenuInput(UniversalMenu menu, InputEvent input)
    {
        if (menu.Closing)
        {
            menu.Dialog.SetInputAsHandled();
            return;
        }
        if (input.IsActionPressed("ui_cancel"))
        {
            menu.Dialog.SetInputAsHandled();
            MenuBack();
        }
        else if (input.IsActionPressed("launcher_universal"))
        {
            menu.Dialog.SetInputAsHandled();
            CloseUniversalMenu();
        }
        else if (MenuQuickInput(menu, input))
            menu.Dialog.SetInputAsHandled();
        else if (input.IsActionPressed("ui_left") && !LauncherInput.IsRepeat(input) && menu.Path.Count > 1)
        {
            menu.Dialog.SetInputAsHandled();
            MenuBack();
        }
    }

    /// <summary>Back: the previous page with the same option selected, or closes the menu at the root.</summary>
    private void MenuBack()
    {
        if (_menu is not { Closing: false } menu)
            return;
        if (menu.Path.Count <= 1)
        {
            CloseUniversalMenu();
            return;
        }
        RememberMenuSelection(menu);
        menu.Path.RemoveAt(menu.Path.Count - 1);
        RenderMenuPage(menu, animate: true, forward: false, menu.Path[^1].Selected);
    }

    private void OpenMenuPage(string key, bool forward)
    {
        if (_menu is not { Closing: false } menu || MenuPageFor(key, menu.Profile) is null)
            return;
        RememberMenuSelection(menu);
        menu.Path[^1] = (menu.Path[^1].Key, menu.Dialog.GuiGetFocusOwner() is Control focused && menu.Options.Contains(focused) ? focused.Name.ToString() : menu.Path[^1].Selected);
        menu.Path.Add((key, null));
        RenderMenuPage(menu, animate: true, forward);
    }

    private void RememberMenuSelection(UniversalMenu menu)
    {
        if (IsInstanceValid(menu.Dialog) && menu.Dialog.GuiGetFocusOwner() is Control row && menu.Options.Contains(row) && menu.Path.Count > 0)
        {
            _menuMemory[menu.Path[^1].Key] = row.Name;
            menu.Path[^1] = (menu.Path[^1].Key, row.Name);
        }
    }

    /// <summary>Shows the page on top of the path, replacing the rows of the previous one (150 ms, no extra panel).</summary>
    private void RenderMenuPage(UniversalMenu menu, bool animate, bool forward, string? select = null)
    {
        var page = MenuPageFor(menu.Path[^1].Key, menu.Profile);
        if (page is null)
        {
            menu.Path.RemoveAt(menu.Path.Count - 1);
            if (menu.Path.Count == 0)
                menu.Path.Add(("root", null));
            page = MenuPageFor(menu.Path[^1].Key, menu.Profile)!;
        }
        menu.Title.Text = page.Title;
        menu.Caption.Text = page.Caption ?? "";
        menu.Caption.Visible = !string.IsNullOrEmpty(page.Caption);
        menu.Back.Visible = menu.Path.Count > 1;
        foreach (Node child in menu.Rows.GetChildren())
        {
            menu.Rows.RemoveChild(child);
            child.QueueFree();
        }
        // 2026-12-18: the root page shows the profile instead of a title, and Desktop and Exit and power under the list.
        bool home = page.Key == "root";
        menu.Quick.Clear();
        menu.Header.Visible = menu.HeaderLine.Visible = !home || menu.WiiLook;
        if (home && menu.WiiLook)
            menu.Caption.Visible = false;
        var lines = home ? BuildMenuHome(menu, page) : new List<List<Control>>();
        var built = new List<UniversalRow>();
        string? group = null;
        // Over the Grid and the Shelf, every group after the first goes in two columns so the page fits without scrolling (2026-12-20).
        GridContainer? columns = null;
        var groups = page.Entries.Select(item => item.Group).Where(name => name is not null).Distinct().ToList();
        foreach (var entry in page.Entries)
        {
            if (entry.Group is { } heading && heading != group)
            {
                group = heading;
                var label = new Label
                {
                    Name = $"UniversalMenuGroup{built.Count}", Text = menu.Skin is EditSkin.Xmb or EditSkin.Panel ? heading : heading.ToUpperInvariant(), ThemeTypeVariation = "UniversalCaption",
                    CustomMinimumSize = new Vector2(0, MenuPx(34)), VerticalAlignment = VerticalAlignment.Bottom
                };
                if (menu.WiiLook)
                    label.AddThemeColorOverride("font_color", Colors.White);
                label.AddThemeFontSizeOverride("font_size", MenuPx(menu.Skin is EditSkin.Xmb or EditSkin.Panel ? 14 : 12));
                if (menu.Skin is EditSkin.Shelf or EditSkin.Xmb or EditSkin.Panel)
                {
                    label.CustomMinimumSize = Vector2.Zero;
                    menu.Rows.AddChild(EditKit.MenuHeading(menu.Skin.Value, label, MenuPx(38), MenuPx));
                }
                else
                    menu.Rows.AddChild(label);
                columns = null;
                if (menu.Columns && home && groups.IndexOf(heading) > 0)
                {
                    columns = new GridContainer { Name = $"UniversalMenuColumns{built.Count}", Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    columns.AddThemeConstantOverride("h_separation", MenuPx(6));
                    columns.AddThemeConstantOverride("v_separation", MenuPx(6));
                    menu.Rows.AddChild(columns);
                }
            }
            var row = new UniversalRow(entry.Name, entry.Icon, entry.Title, entry.Description,
                entry.Current ? RowTrail.Current : entry.Step == MenuStep.Page ? RowTrail.Submenu : RowTrail.None)
            {
                Disabled = entry.Disabled, Destructive = entry.Destructive, SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.All
            };
            if (entry.Value is { } value)
                row.Value = value;
            if (entry.Picture is { } picture)
                row.Picture = picture;
            row.Pressed += () => RunMenuEntry(menu, page, entry, row);
            built.Add(row);
            if (columns is not null)
            {
                // Two to a line: the description moves to the tooltip so both fit.
                row.TooltipText = entry.Description ?? "";
                row.Description = null;
                columns.AddChild(row);
                if (columns.GetChildCount() % 2 == 1)
                    lines.Add([row]);
                else
                    lines[^1].Add(row);
            }
            else
            {
                menu.Rows.AddChild(row);
                lines.Add([row]);
            }
        }
        menu.Footer.Visible = home;
        if (home)
            lines.Add(BuildMenuFooter(menu, page));
        menu.Options.Clear();
        menu.Options.AddRange(lines.SelectMany(line => line));
        if (built.Count == 0)
            menu.Rows.AddChild(new Label
            {
                Name = "UniversalMenuEmpty", Text = page.Empty ?? T("No hay opciones aquí.", "There are no options here."),
                ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        if (built.Count > 0)
        {
            // Rows of the route: the profile, the tiles and the music are each one row, left and right move along it.
            SetFocusRows(null, lines.Select(line => (IEnumerable<Control?>)line).ToArray());
            string? wanted = select ?? _menuMemory.GetValueOrDefault(page.Key);
            var focus = menu.Options.FirstOrDefault(option => wanted is not null && option.Name.ToString() == wanted)
                ?? built.FirstOrDefault(row => !row.Disabled) ?? built[0];
            focus.GrabFocus();
        }
        else
            menu.Dialog.GrabFocus();
        BuildMenuHints(menu);
        // The XMB's page fits whole (2026-12-24): what is missing comes from the second lines, from the last row up.
        if (home && menu.Skin is EditSkin.Xmb or EditSkin.Panel)
            Callable.From(() =>
            {
                if (_menu != menu || !IsInstanceValid(menu.Scroll) || menu.Closing)
                    return;
                foreach (var row in Enumerable.Reverse(built).Where(IsInstanceValid))
                {
                    if (menu.Rows.GetCombinedMinimumSize().Y <= menu.Scroll.Size.Y)
                        break;
                    row.TooltipText = row.Description ?? "";
                    row.Description = null;
                    row.FitNow();
                }
                menu.Scroll.ScrollVertical = 0;
            }).CallDeferred();

        double seconds = animate ? UniversalMotion.Scaled(UniversalMotion.PageChange, _display.ReduceMotion) : 0;
        menu.PageMotion?.Kill();
        if (seconds > 0)
        {
            menu.Rows.Modulate = new Color(1, 1, 1, 0);
            menu.Rows.Position = menu.Rows.Position with { X = forward ? 28 : -28 };
            menu.PageMotion = menu.Rows.CreateTween().SetParallel();
            menu.PageMotion.TweenProperty(menu.Rows, "modulate:a", 1f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            menu.PageMotion.TweenProperty(menu.Rows, "position:x", 0f, seconds).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        else
            menu.Rows.Modulate = Colors.White;
    }

    private void RunMenuEntry(UniversalMenu menu, MenuPage page, MenuEntry entry, Control row)
    {
        if (menu.Closing || entry.Disabled || _menu != menu)
            return;
        _menuMemory[page.Key] = entry.Name;
        menu.Path[^1] = (page.Key, entry.Name);
        switch (entry.Step)
        {
            case MenuStep.Page:
            case MenuStep.Window:
            case MenuStep.Stay:
                entry.Run(row);
                if (entry.Step == MenuStep.Stay && _menu == menu && !menu.Closing)
                    RenderMenuPage(menu, animate: false, forward: true, entry.Name);
                break;
            case MenuStep.Screen:
                // The full screen replaces the interface; leaving it restores the interface and this page of the menu.
                var path = menu.Path.ToList();
                var origin = _menuOrigin;
                _menuReturn = origin is null ? null : (origin, path);
                CloseUniversalMenu(instant: true);
                entry.Run(row);
                break;
            default:
                CloseUniversalMenu(then: () => entry.Run(row));
                break;
        }
    }

    /// <summary>The way back from a full screen opened from the menu, or from any screen to the last interface.</summary>
    private void ReturnToLauncher(LauncherProfile active)
    {
        // R12: a screen opened from Settings returns to Settings, on the option that opened it.
        if (_settingsReturn is { } settings && _store.GetActiveProfile() is { } owner)
        {
            _settingsReturn = null;
            ShowSettings(owner, settings.Category, settings.Option);
            return;
        }
        if (_menuReturn is { } saved)
        {
            _menuReturn = null;
            saved.Restore();
            if (_store.GetActiveProfile() is { } profile)
                ShowUniversalMenu(profile, GetViewport().GuiGetFocusOwner(), path: saved.Path);
            return;
        }
        if (_lastInterfaceReturn is { } last)
            last();
        else
            ShowStartupInterface(_store.GetActiveProfile() ?? active);
    }

    /// <summary>A full screen of the menu returns here: the interface, then the menu where it was.</summary>
    private Action ReturnFromMenu(LauncherProfile profile) => () => ReturnToLauncher(profile);

    private void BuildMenuHints(UniversalMenu menu)
    {
        foreach (Node child in menu.Hints.GetChildren())
        {
            menu.Hints.RemoveChild(child);
            child.QueueFree();
        }
        bool controller = _lastInput == InputKind.Controller;
        var symbols = CurrentSymbols();
        string confirm = controller ? LauncherInput.ButtonLabel(symbols, _controls.Confirm) : "Enter";
        string back = controller ? LauncherInput.ButtonLabel(symbols, _controls.Back) : "Esc";
        var hints = MenuQuickHints(menu, controller);
        hints.AddRange(
        [
            new(confirm, T("Seleccionar", "Select"), null),
            new(back, menu.Path.Count > 1 ? T("Volver", "Back") : T("Cerrar", "Close"), MenuBack)
        ]);
        if (menu.Path.Count > 1)
            hints.Add(new(HintKey(ShortcutAction.Universal), T("Cerrar", "Close"), () => CloseUniversalMenu()));
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var style = LauncherStyles.For(menu.Skin switch { EditSkin.Shelf => StyleScope.Shelf, EditSkin.Xmb => StyleScope.Xmb, EditSkin.Panel => StyleScope.Panel, _ => StyleScope.Universal }, _display.HighContrast);
        menu.Hints.AddThemeConstantOverride("separation", style.HintSpacing);
        foreach (var hint in hints)
            menu.Hints.AddChild(HintItem(hint, style, size));
        // On the Grid's light panel the words are dark; the keys keep their own pill.
        if (menu.GridLook || menu.WiiLook)
            foreach (var label in menu.Hints.FindChildren("*", "Label", true, false).OfType<Label>().Where(label => !label.HasThemeStyleboxOverride("normal")))
                label.AddThemeColorOverride("font_color", menu.WiiLook ? Colors.White : GridKit.InkSoft);
    }

    // --- Pages ----------------------------------------------------------------------------------------------------

    private LauncherInterface? MenuInterface() => FrontInterface()?.Type ?? _interface?.Type ?? _lastInterfaceType;

    private LauncherInterface? _lastInterfaceType;

    private MenuPage? MenuPageFor(string key, LauncherProfile profile) => key switch
    {
        "root" => RootPage(profile),
        "interfaces" => InterfacesPage(profile),
        "library" => LibraryPage(profile),
        "options" => InterfaceOptionsPage(profile),
        "apps" => AppsPage(profile),
        "quick" => QuickPage(profile),
        "power" => PowerPage(),
        "profiles" => ProfilesPage(profile),
        _ => null
    };

    private MenuEntry Sub(string name, string icon, string title, string page, string? description = null) =>
        new(name, icon, title, MenuStep.Page, _ => OpenMenuPage(page, forward: true), description);

    private MenuPage RootPage(LauncherProfile profile)
    {
        var type = MenuInterface();
        // Order set by the user (2026-12-12), regrouped in the redesign of 2026-12-18 (mockup approved by the user): the
        // library, interface and tools sections under headings; the profile (User and settings, Switch user) and the quick
        // settings are above them, Desktop and Exit and power under the list (UniversalMenuHome.cs).
        string library = T("Biblioteca", "Library"), shown = T("Interfaz", "Interface"), tools = T("Herramientas", "Tools");
        int games = 0, apps = 0;
        try
        {
            games = _library.ListAll(profile.Id).Count;
            apps = _database.Apps.List().Count;
        }
        catch (Exception error) when (error is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PushWarning($"Menu counts unavailable ({error.GetType().Name}).");
        }
        var entries = new List<MenuEntry>
        {
            Sub("UniversalLibrary", "library", T("Biblioteca de juegos", "Game library"), "library",
                games > 0 ? T($"{games} juegos · Administrar, importar y estadísticas", $"{games} games · Manage, import and statistics")
                    : T("Administrar, importar, metadatos y estadísticas", "Manage, import, metadata and statistics")) with { Group = library },
            // Music opens the music library directly; what plays is in the card above and in each interface's mini player.
            new("UniversalMusic", "music", T("Música", "Music"), MenuStep.Screen, _ => ShowMusic(profile, ReturnFromMenu(profile)),
                T("Álbumes, bandas sonoras y playlists", "Albums, soundtracks and playlists")) { Group = library },
            Sub("UniversalApps", "apps", T("Aplicaciones", "Applications"), "apps",
                apps > 0 ? T($"{apps} programas añadidos", $"{apps} programs added") : T("Programas añadidos al launcher", "Programs added to the launcher")) with { Group = library },
            Sub("UniversalInterface", "interfaces", T("Cambiar de interfaz", "Switch interface"), "interfaces",
                type is { } current ? T($"Ahora: {InterfaceName(current)}", $"Now: {InterfaceName(current)}") : null) with { Group = shown }
        };
        // 2026-12-15: «Editar interfaz». An interface with a panel of its own (the Grid; the Shelf and the XMB since
        // 2026-12-16) opens it over itself and the menu closes.
        if (type is not null && FrontInterface() is { EditInterface: { } edit })
            entries.Add(new("UniversalInterfaceOptions", "options", T("Editar interfaz", "Edit interface"), MenuStep.Close, _ => edit(null), type switch
            {
                LauncherInterface.Shelf => T("Estantes, habitación, luz, vinilos, televisor y decoración", "Shelves, room, light, records, television and decoration"),
                LauncherInterface.Panel => T("Color, emblema, malla y sonidos", "Colour, emblem, mesh and sounds"),
                LauncherInterface.Wii => T("Color, fondo, canales, sonidos y manita", "Colour, background, channels, sounds and hand"),
                LauncherInterface.Spiral => T("Color, fondo, movimiento, tarjeta y sonidos", "Colour, background, motion, card and sounds"),
                { } console when console.IsConsole() => T("Color, fondo, movimiento y sonidos", "Colour, background, motion and sounds"),
                LauncherInterface.Xmb => T("Tema, fondo, presentación, logotipos y colecciones", "Theme, background, presentation, logos and collections"),
                _ => T("Distribución, fondo, iconos, carpetas y widgets", "Layout, background, icons, folders and widgets")
            }) { Group = shown });
        else if (type is not null)
            entries.Add(Sub("UniversalInterfaceOptions", "options", T("Editar interfaz", "Edit interface"), "options",
                T("Distribución, organización y personalización", "Layout, organisation and customisation")) with { Group = shown });
        entries.Add(new("UniversalSearch", "search", T("Buscar", "Search"), MenuStep.Close,
            _ => OpenSearchFromMenu(profile), T("Juegos, música y aplicaciones", "Games, music and applications")) { Group = tools });
        // Suspended by the user in the redesign (R0): only with LauncherFeatures.CommunityContent on.
        if (LauncherFeatures.CommunityContent)
            entries.Add(new("UniversalPackages", "collection", T("Contenido comunitario", "Community content"), MenuStep.Window, row => ShowPackages(profile, row)) { Group = tools });
        int downloading = 0;
        try
        {
            downloading = DownloadCards(profile).Count(card => card.State is DownloadState.Active or DownloadState.Pending);
        }
        catch (Exception error) when (error is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PushWarning($"Download count unavailable ({error.GetType().Name}).");
        }
        entries.Add(new("UniversalDownloads", "download", T("Descargas", "Downloads"), MenuStep.Screen,
            _ => ShowDownloads(profile, ReturnFromMenu(profile)),
            downloading > 0 ? T($"{downloading} en curso o en cola", $"{downloading} in progress or queued") : T("Recursos gráficos y otras descargas", "Artwork and other downloads"))
            { Group = tools, Value = downloading > 0 ? downloading.ToString(PlayCulture()) : null });
        return new MenuPage("root", T("Menú", "Menu"), entries, T($"{profile.Name} · {(type is { } t ? InterfaceName(t) : "PRISM")}",
            $"{profile.Name} · {(type is { } u ? InterfaceName(u) : "PRISM")}"));
    }

    private MenuPage InterfacesPage(LauncherProfile profile)
    {
        var current = FrontInterface()?.Type;
        var entries = Interfaces.Where(type => profile.Settings.Interfaces.HasFlag(type)).Select(type =>
            new MenuEntry($"UniversalInterface{type}", type switch { LauncherInterface.Shelf => "shelf", LauncherInterface.Xmb => "xmb", LauncherInterface.Panel => "panel", LauncherInterface.Wii => "wii", LauncherInterface.Spiral => "spiral", _ when type.IsConsole() => ConsoleSlug(type), _ => "grid" },
                InterfaceName(type), type == current ? MenuStep.Close : MenuStep.Screen, _ =>
                {
                    if (type == current)
                        return;
                    // Switching starts the new interface at its beginning; the music and the downloads go on.
                    _menuReturn = null;
                    ShowInterface(_store.GetActiveProfile() ?? profile, type);
                }, type == current ? T("Interfaz activa", "Active interface") : null) { Current = type == current }).ToList();
        return new MenuPage("interfaces", T("Cambiar de interfaz", "Switch interface"), entries,
            T("Solo las interfaces activadas en el perfil", "Only the interfaces enabled in the profile"));
    }

    private MenuPage LibraryPage(LauncherProfile profile)
    {
        var back = ReturnFromMenu(profile);
        bool hidden = _library.ShowHidden(profile.Id);
        var entries = new List<MenuEntry>
        {
            new("LibraryManage", "library", T("Administrar biblioteca", "Manage library"), MenuStep.Screen, _ => ShowLibrary(profile, returnTo: back),
                T("Lista, filtros, ficha y recursos de cada juego", "List, filters, details and resources of each game")),
            new("LibraryImport", "import", T("Añadir o importar juegos", "Add or import games"), MenuStep.Screen, _ => ShowImportMenu(back),
                T("Steam, Epic, carpetas, ROM y archivos", "Steam, Epic, folders, ROMs and files")),
            new("LibraryShowHidden", "options", T("Ver juegos ocultos", "Show hidden games"), MenuStep.Screen, _ =>
            {
                _library.SetShowHidden(profile.Id, !hidden);
                back();
            }, hidden ? T("Activado", "On") : T("Desactivado", "Off")) { Current = hidden },
            new("LibraryExclusions", "settings", T("Lista de exclusión", "Exclusion list"), MenuStep.Window, ShowGameExclusions),
            new("LibraryMetadataReview", "document", T("Revisar metadatos en lote", "Review metadata in batch"), MenuStep.Screen, _ => ShowMetadataBatch(back)),
            new("LibraryMetadataEdit", "text", T("Editar metadatos en lote", "Edit metadata in batch"), MenuStep.Screen, _ => ShowBulkMetadataEdit(back)),
            new("LibraryStatistics", "stats", T("Estadísticas", "Statistics"), MenuStep.Screen, _ => ShowStatistics(profile),
                T("Tiempo de juego e historial", "Play time and history"))
        };
        return new MenuPage("library", T("Biblioteca de juegos", "Game library"), entries);
    }

    private MenuPage? InterfaceOptionsPage(LauncherProfile profile)
    {
        if (MenuInterface() is not { } type)
            return null;
        var entries = new List<MenuEntry>();
        if (FrontInterface() is { InterfaceActions: { } actions } context)
        {
            int index = 0;
            foreach (var action in actions(context.Surface).Interface)
            {
                var run = action.Run;
                entries.Add(new($"InterfaceOption{index++}", "options", action.Text, MenuStep.Close, _ => run()));
            }
        }
        return new MenuPage("options", T("Editar interfaz", "Edit interface"), entries,
            T("Se aplican a la interfaz activa", "They apply to the active interface"),
            T("Vuelve a la interfaz para ver sus opciones.", "Go back to the interface to see its options."));
    }

    private MenuPage AppsPage(LauncherProfile profile)
    {
        var entries = _database.Apps.List().Select(app => new MenuEntry($"AppsLaunch{app.Id}", "apps", app.Name, MenuStep.Stay, row =>
        {
            var problem = LaunchExternalApp(app);
            if (problem is not null)
                ShowNotice("ExternalAppProblem", NoticeKind.Error, T("No se pudo abrir la aplicación", "The application could not open"), problem, null, row);
        }, T("Abrir", "Open"))).ToList();
        entries.Add(new("AppsManage", "settings", T("Administrar aplicaciones", "Manage applications"), MenuStep.Window, row => ShowExternalApps(profile, row),
            T("Añadir, abrir o quitar programas", "Add, open or remove programs")));
        return new MenuPage("apps", T("Aplicaciones", "Applications"), entries);
    }

    private MenuPage QuickPage(LauncherProfile profile) => new("quick", T("Ajustes rápidos", "Quick settings"),
    [
        new("UniversalAudio", "audio", T("Audio", "Audio"), MenuStep.Window, row => ShowAudioPanel(profile, row), T("Volumen y salida de sonido", "Volume and sound output")),
        new("UniversalGraphics", "stats", T("Rendimiento gráfico", "Graphics performance"), MenuStep.Window, row => ShowGraphicsQuick(profile, row),
            T("Límite de fotogramas y movimiento", "Frame rate limit and motion")),
        new("UniversalMonitor", "monitor", T("Monitor", "Monitor"), MenuStep.Window, row => ShowMonitorChoice(row), T("Pantalla del launcher", "Launcher screen")),
        new("UniversalSettings", "windows", T("Ajustes de Windows", "Windows settings"), MenuStep.Window, row => ShowWindowsSettings(profile, row),
            T("Modo consola, inicio y páginas de Windows", "Console mode, startup and Windows pages")),
        // Suspended by the user in the redesign (R0): only with LauncherFeatures.PerformanceMonitor on.
        .. LauncherFeatures.PerformanceMonitor
            ? [new MenuEntry("UniversalPerformance", "stats", T("Rendimiento", "Performance"), MenuStep.Window, row => ShowPerformance(row))]
            : Array.Empty<MenuEntry>()
    ]);

    private MenuPage PowerPage()
    {
        IReadOnlySet<PowerAction> available;
        try
        {
            available = _windows.AvailablePowerActions();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            available = new HashSet<PowerAction> { PowerAction.CloseLauncher };
        }
        var entries = Enum.GetValues<PowerAction>().Where(available.Contains).Select(action => new MenuEntry($"Exit{action}", action switch
        {
            PowerAction.CloseLauncher => "exit",
            PowerAction.Sleep => "sleep",
            PowerAction.Hibernate => "hibernate",
            PowerAction.Restart => "restart",
            _ => "power"
        }, PowerName(action), MenuStep.Window, row => ConfirmPower(action, row))).ToList();
        return new MenuPage("power", T("Salir y energía", "Exit and power"), entries,
            available.Contains(PowerAction.Hibernate) ? null : T("Windows no ofrece hibernar en este equipo.", "Windows does not offer hibernation on this computer."));
    }

    /// <summary>Saves a change of the active profile's settings and refreshes the menu that shows them.</summary>
    private void SaveProfileSettings(long profileId, Func<ProfileSettings, ProfileSettings> change)
    {
        var profile = _store.ListProfiles().FirstOrDefault(item => item.Id == profileId);
        if (profile is null)
            return;
        try
        {
            _store.UpdateSettings(profileId, change(profile.Settings));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PushWarning($"Profile settings not saved ({error.GetType().Name}).");
            ShowNotice("SettingsProblem", NoticeKind.Error, T("No se guardó el ajuste", "The setting was not saved"),
                T("El ajuste no es válido para este perfil.", "The setting is not valid for this profile."), error.Message, null);
            return;
        }
        var updated = _store.GetActiveProfile();
        if (updated is not null && updated.Id == profileId)
        {
            ApplyAppearance(updated.Settings.Display);
            if (_menu is { } menu)
                menu.Profile = updated;
        }
    }

    /// <summary>Switches the active profile: its music settings load and its startup interface opens.</summary>
    private void ActivateProfile(long id)
    {
        try
        {
            _store.Activate(id);
            // Listening belongs to a profile: the new profile starts silent with its own player settings.
            _music.Stop();
            _music.LoadPreferences();
            _menuReturn = null;
            _lastInterfaceReturn = null;
            _introDue = true;
            ShowStartupInterface(_store.GetActiveProfile()!);
        }
        catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or Microsoft.Data.Sqlite.SqliteException)
        {
            GD.PushError($"Profile activation failed ({error.GetType().Name}).");
            ShowNotice("ProfileProblem", NoticeKind.Error, T("No se pudo cambiar de perfil", "Could not switch profiles"),
                T("El perfil sigue siendo el mismo.", "The profile stays the same."), error.Message, null);
        }
    }
}
