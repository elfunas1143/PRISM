using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Settings screen (R12; look «Lateral» of the canvas approved 2026-12-23): the categories are in the violet panel at
/// the left; the options of the selected one on the right, in groups, each with a short description and the control that
/// changes it: arrows, a switch, a volume bar or the step to its window or screen. Every setting that existed before keeps its data and its window or screen; the
/// simple values (text size, contrast, motion, frame rate, language, startup interface) change in place.
/// Community content is suspended (R0) and never listed here.
/// </summary>
public partial class ProfilesScreen
{
    private enum SettingsStep { Inline, Window, Screen }

    private sealed record SettingsOption(string Name, string Icon, string Title, string? Value, string? Description, SettingsStep Step,
        Action<Button> Run)
    {
        /// <summary>The heading over the option; the options without one go together at the top.</summary>
        public string Group { get; init; } = "";
        /// <summary>For a switch, whether it is on.</summary>
        public bool? On { get; init; }
        /// <summary>For a volume, from 0 to 100.</summary>
        public int? Level { get; init; }
        /// <summary>For a profile, shown as its avatar.</summary>
        public LauncherProfile? User { get; init; }
        /// <summary>An action done here, without a value to go through.</summary>
        public bool Plain { get; init; }
    }

    /// <summary>−1 while a value of Settings goes back with its left arrow; 1 otherwise.</summary>
    private static int _valueStep = 1;

    private sealed record SettingsCategory(string Name, string Icon, string Title, string Description, Func<IReadOnlyList<SettingsOption>> Options);

    /// <summary>Where Settings returns: the interface it was opened over and, from the menu, the menu where it was.</summary>
    private (Action Restore, List<(string Key, string? Selected)>? Path)? _settingsExit;
    /// <summary>Set while a full screen opened from Settings is shown: leaving it reopens Settings at that option.</summary>
    private (string Category, string? Option)? _settingsReturn;
    private readonly Dictionary<string, string> _settingsMemory = [];
    private SettingsView? _settingsView;

    private sealed class SettingsView
    {
        public required LauncherProfile Profile { get; set; }
        public required VBoxContainer Categories { get; init; }
        public required VBoxContainer Options { get; init; }
        public required ScrollContainer OptionsScroll { get; init; }
        public required Label Title { get; init; }
        public required Label Caption { get; init; }
        public required IReadOnlyList<SettingsCategory> All { get; init; }
        public required PrismUi Ui { get; init; }
        public List<Button> Tabs { get; } = [];
        public List<SettingsRow> Rows { get; } = [];
        public string Category { get; set; } = "";
    }

    private const string SettingsScreenName = "SettingsScreen";

    private bool SettingsShown => _settingsView is not null && _interfaceBrowser is { } browser && IsInstanceValid(browser) && browser.Name == SettingsScreenName;

    /// <summary>From the universal menu: leaving Settings returns to the interface and the menu where it was.</summary>
    private void OpenSettingsFromMenu(LauncherProfile profile)
    {
        _settingsExit = _menuReturn is { } saved ? (saved.Restore, saved.Path) : null;
        _menuReturn = null;
        _settingsReturn = null;
        ShowSettings(profile);
    }

    /// <summary>From the alternative shortcut (F1): leaving Settings returns to the interface.</summary>
    private void OpenSettingsDirectly(LauncherProfile profile)
    {
        var origin = FrontInterface()?.ReturnToSelection() ?? _lastInterfaceReturn;
        if (UniversalMenuOpen && _menu is { } menu)
            FinishMenuClose(menu);
        _settingsExit = origin is null ? null : (origin, null);
        _menuReturn = null;
        _settingsReturn = null;
        ShowSettings(profile);
    }

    private void LeaveSettings(LauncherProfile profile, List<(string Key, string? Selected)>? menuPath = null)
    {
        var exit = _settingsExit;
        _settingsExit = null;
        _settingsReturn = null;
        _settingsView = null;
        if (exit is { } saved && (menuPath ?? saved.Path) is { } path)
            _menuReturn = (saved.Restore, path);
        else if (exit is { } plain)
        {
            plain.Restore();
            if (menuPath is not null && _store.GetActiveProfile() is { } active)
                ShowUniversalMenu(active, GetViewport().GuiGetFocusOwner(), path: menuPath);
            return;
        }
        ReturnToLauncher(profile);
        if (menuPath is not null && exit is null && _store.GetActiveProfile() is { } current)
            ShowUniversalMenu(current, GetViewport().GuiGetFocusOwner(), path: menuPath);
    }

    /// <summary>An option of Settings: a row with its icon, its texts and the control that changes it.</summary>
    private sealed partial class SettingsRow : PrismCard
    {
        public string Title { get; }
        public string? Value { get; }
        public string? Description { get; }

        public SettingsRow(PrismUi ui, SettingsOption option, Action<int> step) : base(option.Name, option.User is null && option.Name != "UsersNew" ? ui.Px(74) : 0)
        {
            (Title, Value, Description) = (option.Title, option.Value, option.Description);
            AccessibilityName = option.Value is null ? option.Title : $"{option.Title}: {option.Value}";
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            ui.Paint(this, ui.Card, ui.EdgeLow, ui.Text, 16);
            Pad(ui, 18, 4, 20, 4);
            var row = ui.Row(16);
            Content.AddChild(row);
            row.AddChild(new PrismHex(ui, 44, 50) { Whole = true, Fill = ui.Badge, Icon = option.Icon, IconSize = 24, IconColor = ui.Text });
            var texts = ui.Column();
            texts.Alignment = BoxContainer.AlignmentMode.Center;
            texts.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(texts);
            texts.AddChild(ui.Label(option.Title, 20, 700, line: 27, cut: true));
            texts.AddChild(ui.Label(option.Description ?? "", 16, 400, ui.Dim, 22, cut: true));
            if (option.On is { } on)
                row.AddChild(new PrismSwitch(ui, on));
            else if (option.Step == SettingsStep.Inline && !option.Plain)
            {
                var box = ui.Panel(ui.Contrast ? ui.Muted : ui.PanelMid, 12);
                box.CustomMinimumSize = new Vector2(ui.Px(262), ui.Ph(48));
                box.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                row.AddChild(box);
                var parts = ui.Row();
                box.AddChild(parts);
                Button Arrow(string icon, int direction)
                {
                    // The controller changes the value with Confirm on the row; the arrows are for the mouse.
                    var arrow = new Button { Icon = UniversalIcons.Get(icon, ui.Pi(20)), IconAlignment = HorizontalAlignment.Center, CustomMinimumSize = ui.V(44, 44), FocusMode = FocusModeEnum.None,
                        SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseDefaultCursorShape = CursorShape.PointingHand };
                    ui.Paint(arrow, Colors.Transparent, null, ui.Main, 10, 0, 0, 0);
                    arrow.Pressed += () => step(direction);
                    return arrow;
                }
                bool volume = option.Level is not null;
                parts.AddChild(Arrow(volume ? "prism-minus" : "prism-back", -1));
                if (option.Level is { } level)
                {
                    var bars = ui.Row(3);
                    bars.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    parts.AddChild(bars);
                    for (int index = 0; index < 10; index++)
                    {
                        var bar = ui.Panel(index < (level + 5) / 10 ? ui.Main : ui.Edge with { A = ui.Contrast ? 0.35f : 1 }, 3);
                        bar.CustomMinimumSize = ui.V(4, 18);
                        bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                        bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                        bars.AddChild(bar);
                    }
                    var number = ui.Label(level.ToString(), 17, 700, align: HorizontalAlignment.Right);
                    number.CustomMinimumSize = ui.V(46, 0);
                    parts.AddChild(number);
                }
                else
                    parts.AddChild(ui.Label(option.Value ?? "", 18, 700, cut: true, align: HorizontalAlignment.Center));
                parts.AddChild(Arrow(volume ? "prism-plus" : "prism-next", 1));
            }
            else
            {
                if (option.Value is { Length: > 0 } value)
                    row.AddChild(ui.Label(value, 18, 500, ui.Soft));
                row.AddChild(ui.Icon("prism-next", 22, ui.Soft));
            }
        }

        /// <summary>A profile, or the new one, as its hexagon with its name and what choosing it does.</summary>
        public SettingsRow(PrismUi ui, SettingsOption option, PrismHex hex, string state) : base(option.Name)
        {
            (Title, Value, Description) = (option.Title, option.Value, option.Description);
            AccessibilityName = option.Title;
            CustomMinimumSize = ui.V(200, 0);
            SizeFlagsVertical = SizeFlags.ShrinkBegin;
            ui.Paint(this, Colors.Transparent, null, ui.Text, 20, 0);
            var column = ui.Column();
            Content.AddChild(column);
            column.AddChild(hex);
            column.AddChild(ui.Gap(14));
            column.AddChild(ui.Label(option.Title, 24, 700, line: 32, cut: true, align: HorizontalAlignment.Center));
            column.AddChild(ui.Label(state, 17, 400, ui.Dim, 24, cut: true, align: HorizontalAlignment.Center));
        }
    }

    /// <summary>The violet panel at the left of a screen, with the faces of the prism meeting at <paramref name="foot"/>.</summary>
    private static Control PrismSide(PrismUi ui, Control board, string name, float foot, bool lit = true)
    {
        var panel = new Control { Name = name, MouseFilter = MouseFilterEnum.Ignore };
        ui.Pin(board, panel, 0, 0, null, 0);
        panel.OffsetRight = ui.Px(ui.SideWidth);
        // With larger text the list reaches further down, and the edges never cross it.
        if (ui.TextScale > 1)
            foot = Math.Min(1200, foot * (1 + (ui.TextScale - 1) * 0.6f));
        float side = foot - 127;
        var facets = new PrismFacets(ui, 440, 1050).Face(ui.PanelLight, 0, 0, 440, 0, 440, 1050, 0, 1050).Face(ui.PanelMid, 220, foot, 0, side, 0, 1050, 220, 1050)
            .Face(ui.PanelDark, 220, foot, 440, side, 440, 1050, 220, 1050).Edge(ui.Stroke, 3, 0, side, 220, foot, 440, side).Edge(ui.Stroke, 3, 220, foot, 220, 1050);
        panel.AddChild(facets);
        facets.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (ui.Contrast)
            ui.Pin(panel, new ColorRect { Color = ui.Edge, CustomMinimumSize = new Vector2(Math.Max(1, ui.Px(2)), 0), MouseFilter = MouseFilterEnum.Ignore }, null, 0, 0, 0);
        return panel;
    }

    private void ShowSettings(LauncherProfile profile, string? category = null, string? option = null)
    {
        profile = _store.ListProfiles().FirstOrDefault(item => item.Id == profile.Id) ?? profile;
        var (ui, board) = BeginPrism(SettingsScreenName, null, active: profile);
        _settingsReturn = null;

        // ---- Categories ----
        var side = PrismSide(ui, board, "SettingsSidebar", 1000);
        var sideColumn = ui.Column();
        ui.Pin(side, sideColumn, 24, 40, 24, 32);
        var head = ui.Row(18);
        sideColumn.AddChild(ui.Inset(head, 20, 0, 20, 0));
        var avatar = new PrismHex(ui, 77, 87) { Frame = 16 };
        FillAvatar(ui, avatar, SavedAvatar(profile.Id), profile.Name, 87);
        head.AddChild(avatar);
        var names = ui.Column();
        names.Alignment = BoxContainer.AlignmentMode.Center;
        SetWide(names);
        head.AddChild(names);
        names.AddChild(ui.Label(T("Ajustes", "Settings"), 38, 700, line: 46, name: "SettingsHeading"));
        names.AddChild(ui.Label(profile.Name, 18, 400, ui.Soft, 26, cut: true, name: "SettingsProfile"));
        sideColumn.AddChild(ui.Gap(20));
        var categoryScroll = ui.Scroll("SettingsCategoryScroll", bar: false);
        sideColumn.AddChild(ScrollRoom(ui, categoryScroll));
        var categories = ui.Column(4, "SettingsCategories");
        var categoryInset = ui.Inset(categories, 6, 6, 6, 6);
        SetWide(categoryInset);
        categoryScroll.AddChild(categoryInset);

        // ---- Options ----
        var column = ui.Column();
        ui.Pin(board, column, ui.SideWidth + 56, 48, 0, 84);
        var title = ui.Label("", 46, 700, line: 58, name: "SettingsCategoryTitle");
        column.AddChild(title);
        column.AddChild(ui.Gap(6));
        var caption = ui.Label("", 20, 400, ui.Dim, 30, cut: true, name: "SettingsCategoryCaption");
        column.AddChild(caption);
        column.AddChild(ui.Gap(18));
        var optionsScroll = ui.Scroll("SettingsOptionsScroll");
        var room = ui.Inset(optionsScroll, -6, 0, 12, 0);
        room.SizeFlagsVertical = SizeFlags.ExpandFill;
        column.AddChild(room);
        var options = ui.Column(22, "SettingsOptions");
        var inset = ui.Inset(options, 6, 6, 52, 16);
        SetWide(inset);
        optionsScroll.AddChild(inset);

        var view = new SettingsView
        {
            Profile = profile, Categories = categories, Options = options, OptionsScroll = optionsScroll, Title = title, Caption = caption,
            All = SettingsCategories(profile), Ui = ui
        };
        _settingsView = view;
        foreach (var entry in view.All)
        {
            var tab = ui.SideTab(entry.Name, entry.Title, entry.Icon, false);
            tab.ToggleMode = true;
            categories.AddChild(tab);
            view.Tabs.Add(tab);
            var current = entry;
            // Selecting a category shows its options at once.
            tab.FocusEntered += () =>
            {
                if (view.Category != current.Name && _settingsView == view)
                    RenderSettingsOptions(view, current.Name, null, focus: false);
            };
            tab.Pressed += () =>
            {
                tab.SetPressedNoSignal(true);
                EnterSettingsOptions(view);
            };
            tab.GuiInput += input =>
            {
                if (input.IsActionPressed("ui_right") && !LauncherInput.IsRepeat(input))
                {
                    tab.AcceptEvent();
                    EnterSettingsOptions(view);
                }
            };
        }
        LinkFocus(view.Tabs, vertical: true, around: true);
        foreach (var tab in view.Tabs)
            tab.FocusNeighborLeft = tab.GetPathTo(tab);

        _back = () =>
        {
            var focused = GetViewport().GuiGetFocusOwner();
            if (focused is not null && options.IsAncestorOf(focused) && view.Tabs.FirstOrDefault(tab => tab.Name == view.Category) is { } selected)
                selected.GrabFocus();
            else
                LeaveSettings(view.Profile);
        };

        string first = category is not null && view.All.Any(item => item.Name == category) ? category : view.All[0].Name;
        RenderSettingsOptions(view, first, option, focus: option is not null);
        if (option is null)
            view.Tabs.First(tab => tab.Name == first).GrabFocus();
        RefreshInputHints();
    }

    private void EnterSettingsOptions(SettingsView view)
    {
        if (view.Rows.Count == 0)
            return;
        var remembered = _settingsMemory.TryGetValue(view.Category, out var name) ? view.Rows.FirstOrDefault(row => row.Name == name) : null;
        (remembered ?? view.Rows[0]).GrabFocus();
    }

    private void RenderSettingsOptions(SettingsView view, string category, string? select, bool focus)
    {
        var ui = view.Ui;
        var entry = view.All.First(item => item.Name == category);
        view.Category = category;
        foreach (var tab in view.Tabs)
        {
            tab.SetPressedNoSignal(tab.Name == category);
            if (tab.GetMeta("prism_on").AsBool() != (tab.Name == category))
                ui.MarkTab(tab, tab.Name == category);
        }
        view.Title.Text = entry.Title;
        view.Caption.Text = entry.Description;
        foreach (Node child in view.Options.GetChildren())
        {
            view.Options.RemoveChild(child);
            child.QueueFree();
        }
        view.Rows.Clear();
        var lines = new List<IEnumerable<Control?>>();
        var options = entry.Options();
        void Ready(SettingsRow row, SettingsOption option)
        {
            view.Rows.Add(row);
            row.Pressed += () => RunSettingsOption(view, option, row);
            row.FocusEntered += () => _settingsMemory[view.Category] = option.Name;
        }
        // The profiles and the new one, as hexagons in their band.
        var people = options.Where(option => option.User is not null || option.Name == "UsersNew").ToList();
        if (people.Count > 0)
        {
            var band = ui.Panel(ui.Contrast ? ui.Back : new Color("#211B38"), 20, ui.Contrast ? 2 : 0, ui.Edge, 24, 28);
            view.Options.AddChild(band);
            var flow = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
            flow.AddThemeConstantOverride("h_separation", ui.Pi(28));
            flow.AddThemeConstantOverride("v_separation", ui.Pi(22));
            band.AddChild(flow);
            foreach (var option in people)
            {
                var hex = new PrismHex(ui, 162, 183);
                bool active = option.User?.Id == view.Profile.Id;
                if (option.User is { } user)
                {
                    FillAvatar(ui, hex, SavedAvatar(user.Id), user.Name, 183);
                    hex.Frame = active ? 16 : 10;
                    hex.FrameColor = active ? null : ui.Edge;
                }
                else
                    (hex.Fill, hex.Icon, hex.IconSize, hex.IconColor, hex.Frame, hex.FrameColor) = (ui.Card, "plus", 64, ui.Main, 6, ui.EdgeStrong);
                var card = new SettingsRow(ui, option, hex, active ? T("Activo", "Active") : option.User is null ? T("Solo sus datos", "Only its data") : T("Cambiar", "Switch"));
                flow.AddChild(card);
                Ready(card, option);
            }
            lines.Add(view.Rows.ToList());
        }
        foreach (var group in options.Except(people).GroupBy(option => option.Group))
        {
            var box = ui.Column(10);
            view.Options.AddChild(box);
            if (group.Key.Length > 0)
                box.AddChild(ui.Label(group.Key, 20, 700, ui.Soft, 28));
            foreach (var option in group)
            {
                SettingsRow row = null!;
                row = new SettingsRow(ui, option, direction =>
                {
                    row.GrabFocus();
                    _valueStep = direction;
                    try { RunSettingsOption(view, option, row); }
                    finally { _valueStep = 1; }
                });
                box.AddChild(row);
                Ready(row, option);
                lines.Add([row]);
            }
        }
        var back = view.Tabs.First(tab => tab.Name == category);
        foreach (var tab in view.Tabs)
            tab.FocusNeighborRight = new NodePath();
        for (int index = 0; index < lines.Count; index++)
        {
            var line = lines[index].OfType<Control>().ToList();
            LinkFocus(line, vertical: false);
            line[0].FocusNeighborLeft = line[0].GetPathTo(back);
            foreach (var control in line)
            {
                control.FocusNeighborTop = control.GetPathTo(lines[(index + lines.Count - 1) % lines.Count].First()!);
                control.FocusNeighborBottom = control.GetPathTo(lines[(index + 1) % lines.Count].First()!);
            }
        }
        if (view.Rows.Count > 0)
            back.FocusNeighborRight = back.GetPathTo(view.Rows[0]);
        view.OptionsScroll.ScrollVertical = 0;
        if (focus && view.Rows.Count > 0)
            (view.Rows.FirstOrDefault(row => select is not null && row.Name == select) ?? view.Rows[0]).GrabFocus();
    }

    private void RunSettingsOption(SettingsView view, SettingsOption option, Button row)
    {
        if (_settingsView != view)
            return;
        _settingsMemory[view.Category] = option.Name;
        switch (option.Step)
        {
            case SettingsStep.Screen:
                // The screen replaces Settings; leaving it comes back here, on this option. Leaving Settings or showing
                // an interface clears the way back.
                _settingsReturn = (view.Category, option.Name);
                _settingsView = null;
                option.Run(row);
                if (_interfaceBrowser is { } browser && IsInstanceValid(browser) && browser.Name == SettingsScreenName && _settingsView is null)
                {
                    _settingsReturn = null;
                    _settingsView = view;
                }
                break;
            case SettingsStep.Window:
                var before = _windowLayer.Active;
                option.Run(row);
                // When the window closes, the values on the right show what it saved.
                if (_windowLayer.Active is Popup window && window != before)
                    window.PopupHide += () => Callable.From(() => RefreshSettingsOptions(view)).CallDeferred();
                break;
            default:
                option.Run(row);
                break;
        }
    }

    /// <summary>Shows the saved values again without leaving the option that is selected.</summary>
    private void RefreshSettingsOptions(SettingsView view)
    {
        if (_settingsView != view || !SettingsShown)
            return;
        view.Profile = _store.ListProfiles().FirstOrDefault(item => item.Id == view.Profile.Id) ?? view.Profile;
        var focused = GetViewport().GuiGetFocusOwner();
        bool inOptions = focused is not null && view.Options.IsAncestorOf(focused);
        string? selected = inOptions ? focused!.Name : null;
        RenderSettingsOptions(view, view.Category, selected, focus: inOptions || _windowLayer.Count == 0 && focused is null);
    }

    /// <summary>A value changed in place: the screen is built again with it (text size and language change the whole screen).</summary>
    private void SettingsChanged(SettingsView view, string option)
    {
        if (_settingsView == view)
            ShowSettings(_store.GetActiveProfile() ?? view.Profile, view.Category, option);
    }

    private string OnOff(bool value) => value ? T("Activado", "On") : T("Desactivado", "Off");

    private string FrameRateName(int fps) => fps == 0 ? T("Ilimitado", "Unlimited") : $"{fps} FPS";

    private string PresetName(DisplayPreferences display) => System.Array.IndexOf(AppearancePresets, display) switch
    {
        0 => T("Estándar", "Standard"),
        1 => T("Lectura", "Reading"),
        2 => T("Bajo consumo", "Low power"),
        _ => T("Personalizado", "Custom")
    };

    private static readonly int[] Volumes = [0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100];

    private static T2 NextOf<T2>(IReadOnlyList<T2> values, T2 current)
    {
        int index = values.ToList().IndexOf(current);
        return values[(index + _valueStep + values.Count) % values.Count];
    }

    private IReadOnlyList<SettingsCategory> SettingsCategories(LauncherProfile start)
    {
        long id = start.Id;
        LauncherProfile Profile() => _store.ListProfiles().FirstOrDefault(item => item.Id == id) ?? start;
        SettingsView View() => _settingsView!;
        void Display(string option, Func<DisplayPreferences, DisplayPreferences> change)
        {
            var view = View();
            SaveProfileSettings(id, settings => settings with { Display = change(settings.Display) });
            SettingsChanged(view, option);
        }
        void Graphics(string option, Func<GraphicsPreferences, GraphicsPreferences> change)
        {
            var view = View();
            SaveGraphics(change(CurrentGraphics));
            SettingsChanged(view, option);
        }
        void GraphicsOption(string option, Func<GraphicsPreferences, GraphicsPreferences> change) => Graphics(option, current => change(current).Recomputed());
        SoundPreferences Sound() => _database.GetSoundPreferences(id);
        void SoundChange(string option, Func<SoundPreferences, SoundPreferences> change)
        {
            var view = View();
            SaveSoundPreferences(id, change);
            SettingsChanged(view, option);
        }
        string PackName(SoundPack pack) => pack switch
        {
            SoundPack.Soft => T("Suave", "Soft"),
            SoundPack.Custom => T("Personalizado", "Custom"),
            _ => T("Diseñado", "Designed")
        };

        return
        [
            new("SettingsUsers", "user", T("Usuarios y perfiles", "Users and profiles"),
                T("Cambia de perfil, edita el actual o crea uno nuevo.", "Switch profile, edit the current one or create a new one."), () =>
                {
                    var profile = Profile();
                    var list = _store.ListProfiles().Select(other => new SettingsOption($"UsersProfile{other.Id}", "user", other.Name,
                        other.Id == profile.Id ? T("Activo", "Active") : null,
                        other.Id == profile.Id ? T("El perfil que usas ahora", "The profile you are using now") : T("Cambiar a este perfil", "Switch to this profile"),
                        other.Id == profile.Id ? SettingsStep.Inline : SettingsStep.Screen, _ =>
                        {
                            if (other.Id != profile.Id)
                            {
                                _settingsExit = null;
                                _settingsView = null;
                                ActivateProfile(other.Id);
                            }
                        }) { User = other }).ToList();
                    list.Add(new("UsersLanguage", "globe", T("Idioma", "Language"), profile.Settings.Language == LauncherLanguage.Spanish ? "Español" : "English",
                        T("Idioma de todo el launcher para este perfil", "Language of the whole launcher for this profile"), SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            SaveProfileSettings(id, settings => settings with { Language = NextOf(Languages, settings.Language) });
                            SettingsChanged(view, "UsersLanguage");
                        }));
                    list.Add(new("UsersEdit", "settings", T("Ajustes del perfil", "Profile settings"), null,
                        T("Nombre, idioma, interfaces, apariencia y recursos", "Name, language, interfaces, appearance and resources"), SettingsStep.Screen,
                        _ => ShowEditor(editing: Profile(), previous: Profile())));
                    list.Add(new("UsersNew", "user-add", T("Nuevo perfil", "New profile"), null,
                        T("Solo los datos del perfil; la configuración general se conserva", "Profile data only; the general setup is kept"), SettingsStep.Screen,
                        _ => ShowEditor(previous: Profile())));
                    return list;
                }),
            new("SettingsInterfaces", "interfaces", T("Interfaces", "Interfaces"),
                T("La de inicio, las activas y sus tutoriales.", "The startup one, the enabled ones and their tutorials."), () =>
                {
                    var profile = Profile();
                    var enabled = Interfaces.Where(type => profile.Settings.Interfaces.HasFlag(type)).ToList();
                    var list = new List<SettingsOption>
                    {
                        new("SettingsStartup", "home", T("Interfaz de inicio", "Startup interface"), InterfaceName(profile.Settings.StartupInterface),
                            T("La que se abre al iniciar el launcher", "The one that opens when the launcher starts"), SettingsStep.Inline, _ =>
                            {
                                var view = View();
                                SaveProfileSettings(id, settings => settings with { StartupInterface = NextOf(enabled, settings.StartupInterface) });
                                SettingsChanged(view, "SettingsStartup");
                            }),
                        new("StartupEnabled", "check", T("Activar o desactivar interfaces", "Enable or disable interfaces"),
                            (enabled.Count == 1 ? T("1 activa", "1 active") : T($"{enabled.Count} activas", $"{enabled.Count} active")), T("En los ajustes del perfil", "In the profile settings"), SettingsStep.Screen,
                            _ => ShowEditor(editing: Profile(), previous: Profile()))
                    };
                    // R15: each interface's interactive tutorial, again, over the interface itself.
                    foreach (var tutorial in enabled)
                        list.Add(new($"SettingsTutorial{tutorial}", "wizard", T($"Tutorial de {InterfaceName(tutorial)}", $"{InterfaceName(tutorial)} tutorial"),
                            _store.HasCompletedTutorial(profile.Id, tutorial) ? T("Completado", "Completed") : T("Pendiente", "Pending"),
                            T("Te guía sobre la interfaz real", "Guides you over the real interface"), SettingsStep.Screen, _ =>
                            {
                                _settingsExit = null;
                                _settingsReturn = null;
                                _settingsView = null;
                                _tutorialRequest = tutorial;
                                EndTutorial(completed: false);
                                ShowInterface(Profile(), tutorial);
                            }) { Group = T("Tutoriales", "Tutorials") });
                    if (MenuInterface() is { } type)
                        list.Add(new("SettingsInterfaceOptions", "options", T($"Opciones de {InterfaceName(type)}", $"{InterfaceName(type)} options"), null,
                            T("Se abren sobre la interfaz", "They open over the interface"),
                            SettingsStep.Screen, _ => LeaveSettings(Profile(), [("root", "UniversalInterfaceOptions"), ("options", null)])));
                    return list;
                }),
            new("SettingsDisplay", "monitor", T("Pantalla y accesibilidad", "Display and accessibility"),
                T("Tamaño del texto, contraste, movimiento, fotogramas y monitor.", "Text size, contrast, motion, frame rate and monitor."), () =>
                {
                    var display = Profile().Settings.Display;
                    return
                    [
                        new("DisplayPreset", "palette", T("Preajuste", "Preset"), PresetName(display),
                            T("Estándar, lectura o bajo consumo", "Standard, reading or low power"),
                            SettingsStep.Inline, _ => Display("DisplayPreset", current =>
                                NextOf(AppearancePresets, current))) { Group = T("Lectura", "Reading") },
                        new("DisplayTextSize", "text", T("Tamaño del texto", "Text size"), $"{display.TextPercent} %",
                            T("Se aplica a todo el launcher", "It applies to the whole launcher"), SettingsStep.Inline,
                            _ => Display("DisplayTextSize", current => current with { TextPercent = NextOf(TextSizes, current.TextPercent) })) { Group = T("Lectura", "Reading") },
                        new("DisplayContrast", "eye", T("Alto contraste", "High contrast"), OnOff(display.HighContrast),
                            T("Fondo negro y selección amarilla", "Black background and a yellow selection"), SettingsStep.Inline,
                            _ => Display("DisplayContrast", current => current with { HighContrast = !current.HighContrast })) { Group = T("Lectura", "Reading"), On = display.HighContrast },
                        new("DisplayMotion", "resize", T("Reducir movimiento", "Reduce motion"), OnOff(display.ReduceMotion),
                            T("Quita las animaciones", "Removes the animations"), SettingsStep.Inline,
                            _ => Display("DisplayMotion", current => current with { ReduceMotion = !current.ReduceMotion })) { Group = T("Lectura", "Reading"), On = display.ReduceMotion },
                        new("DisplayFps", "stats", T("Límite de fotogramas", "Frame rate limit"), FrameRateName(display.Fps),
                            T("Menos fotogramas gastan menos energía", "Fewer frames use less power"), SettingsStep.Inline,
                            _ => Display("DisplayFps", current => current with { Fps = NextOf(FrameRates, current.Fps) })) { Group = T("Rendimiento", "Performance") },
                        // R17: the graphics profile of this computer and its individual options, applied at once.
                        new("GraphicsPreset", "gauge", T("Calidad gráfica", "Graphics quality"), GraphicsPresetName(CurrentGraphics.Preset),
                            T("Equilibra calidad y rendimiento", "Balances quality and performance"),
                            SettingsStep.Inline, _ => Graphics("GraphicsPreset", NextGraphicsPreset)) { Group = T("Rendimiento", "Performance") },
                        new("UniversalMonitor", "monitor", T("Monitor", "Monitor"), null, T("Pantalla en la que se muestra", "Screen that shows it"),
                            SettingsStep.Window, row => ShowMonitorChoice(row)) { Group = T("Rendimiento", "Performance") },
                        new("GraphicsShadows", "layers", T("Sombras", "Shadows"), ShadowQualityName(CurrentGraphics.Shadows),
                            T("En el Librero y al inspeccionar", "On the Shelf and when inspecting"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsShadows", current => current with { Shadows = NextOf(Enum.GetValues<ShadowQuality>(), current.Shadows) })) { Group = T("Detalle gráfico", "Graphics detail") },
                        new("GraphicsAntialiasing", "interfaces", T("Suavizado de bordes", "Edge smoothing"), AntiAliasingName(CurrentGraphics.AntiAliasing),
                            T("MSAA es más nítido; FXAA cuesta menos", "MSAA is sharper; FXAA costs less"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsAntialiasing", current => current with { AntiAliasing = NextOf(Enum.GetValues<AntiAliasing>(), current.AntiAliasing) })) { Group = T("Detalle gráfico", "Graphics detail") },
                        new("GraphicsReflections", "star", T("Reflejos", "Reflections"), OnOff(CurrentGraphics.Reflections),
                            T("El brillo de las cajas", "The shine of the boxes"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsReflections", current => current with { Reflections = !current.Reflections })) { Group = T("Detalle gráfico", "Graphics detail"), On = CurrentGraphics.Reflections },
                        new("GraphicsOcclusion", "shelf", T("Oclusión ambiental", "Ambient occlusion"), OnOff(CurrentGraphics.AmbientOcclusion),
                            T("Oscurece rincones y estantes", "Darkens corners and shelves"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsOcclusion", current => current with { AmbientOcclusion = !current.AmbientOcclusion })) { Group = T("Detalle gráfico", "Graphics detail"), On = CurrentGraphics.AmbientOcclusion },
                        new("GraphicsAnisotropy", "inspect", T("Filtrado anisotrópico", "Anisotropic filtering"),
                            CurrentGraphics.Anisotropy == 1 ? T("Desactivado", "Off") : $"{CurrentGraphics.Anisotropy}×",
                            T("Nitidez de carátulas en ángulo", "Sharpness of artwork at an angle"), SettingsStep.Inline,
                            _ => GraphicsOption("GraphicsAnisotropy", current => current with { Anisotropy = NextOf(GraphicsPreferences.Anisotropies, current.Anisotropy) })) { Group = T("Detalle gráfico", "Graphics detail") },
                        new("GraphicsTextures", "image", T("Resolución de las texturas", "Texture resolution"), TextureSizeName(CurrentGraphics.TextureMax),
                            T("Menos usa menos memoria de vídeo", "Less uses less video memory"),
                            SettingsStep.Inline, _ => GraphicsOption("GraphicsTextures", current => current with { TextureMax = NextOf(GraphicsPreferences.TextureSizes, current.TextureMax) })) { Group = T("Detalle gráfico", "Graphics detail") }
                    ];
                }),
            new("SettingsAudio", "audio", T("Sonido, música y vídeo", "Sound, music and video"),
                T("Volumen y salida, preferencias de la música y de los vídeos.", "Volume and output, music and video preferences."), () =>
                [
                    new("SoundInterfaceVolume", "audio", T("Sonidos de la interfaz", "Interface sounds"), $"{Sound().InterfaceVolume} %",
                        T("Navegación, confirmación y errores", "Moving, confirming and errors"), SettingsStep.Inline,
                        _ => SoundChange("SoundInterfaceVolume", sound => sound with { InterfaceVolume = NextOf(Volumes, sound.InterfaceVolume) })) { Group = T("Volumen", "Volume"), Level = Sound().InterfaceVolume },
                    new("SoundMusicVolume", "music", T("Música", "Music"), $"{_music.Volume} %", T("Álbumes y playlists", "Albums and playlists"),
                        SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            _music.SetVolume(NextOf(Volumes, _music.Volume / 10 * 10));
                            SettingsChanged(view, "SoundMusicVolume");
                        }) { Group = T("Volumen", "Volume"), Level = _music.Volume },
                    new("SoundGameMusicVolume", "disc", T("Música de los juegos", "Game music"), $"{Sound().GameMusicVolume} %",
                        T("Las bandas sonoras", "The soundtracks"), SettingsStep.Inline,
                        _ => SoundChange("SoundGameMusicVolume", sound => sound with { GameMusicVolume = NextOf(Volumes, sound.GameMusicVolume) })) { Group = T("Volumen", "Volume"), Level = Sound().GameMusicVolume },
                    // R16: the volume of each category, the ambient music and the interface sound pack.
                    new("SoundTrailerVolume", "video", T("Tráilers", "Trailers"), $"{_database.GetVideoPreferences(id).Volume} %",
                        T("La música se pausa mientras suenan", "The music pauses while they play"),
                        SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            var video = _database.GetVideoPreferences(id);
                            _database.SaveVideoPreferences(id, video with { Volume = NextOf(Volumes, video.Volume / 10 * 10) });
                            SettingsChanged(view, "SoundTrailerVolume");
                        }) { Group = T("Volumen", "Volume"), Level = _database.GetVideoPreferences(id).Volume },
                    new("SoundAmbient", "music", T("Música ambiental", "Ambient music"), OnOff(Sound().Ambient),
                        T("Una distinta en cada interfaz", "A different one in each interface"),
                        SettingsStep.Inline, _ => SoundChange("SoundAmbient", sound => sound with { Ambient = !sound.Ambient })) { Group = T("Volumen", "Volume"), On = Sound().Ambient },
                    new("SoundAmbientVolume", "audio", T("Volumen de la música ambiental", "Ambient music volume"), $"{Sound().AmbientVolume} %",
                        T("Aparte de la música", "Apart from the music"), SettingsStep.Inline,
                        _ => SoundChange("SoundAmbientVolume", sound => sound with { AmbientVolume = NextOf(Volumes, sound.AmbientVolume) })) { Group = T("Volumen", "Volume"), Level = Sound().AmbientVolume },
                    new("UniversalAudio", "audio", T("Volumen y salida", "Volume and output"), null, T("Volumen general y dispositivo", "Master volume and device"),
                        SettingsStep.Window, row => ShowAudioPanel(Profile(), row)) { Group = T("Preferencias", "Preferences") },
                    new("SettingsMusic", "music", T("Música", "Music"), null, T("Reproducción, visualizadores y portadas", "Playback, visualisers and covers"),
                        SettingsStep.Window, row => ShowMusicPreferences(id, row)) { Group = T("Preferencias", "Preferences") },
                    new("SettingsVideo", "video", T("Vídeos", "Videos"), null, T("Calidad, volumen y descargas", "Quality, volume and downloads"),
                        SettingsStep.Window, row => ShowVideoPreferences(Profile(), row, () => { })) { Group = T("Preferencias", "Preferences") },
                    new("SoundPack", "audio", T("Juego de sonidos", "Sound set"), PackName(Sound().Pack),
                        T("Diseñado, suave o tus archivos", "Designed, soft or your files"), SettingsStep.Inline,
                        _ => SoundChange("SoundPack", sound => sound with { Pack = NextOf(Enum.GetValues<SoundPack>(), sound.Pack) })) { Group = T("Preferencias", "Preferences") },
                    new("SoundCustomFolder", "folder", T("Carpeta de sonidos", "Sounds folder"), null,
                        T("Tus sonidos personalizados", "Your own sounds"),
                        SettingsStep.Inline, _ =>
                        {
                            string folder = Directory.CreateDirectory(Path.Combine(_dataDirectory, "sounds")).FullName;
                            if (DisplayServer.GetName() != "headless")
                                OS.ShellOpen(folder);
                        }) { Group = T("Preferencias", "Preferences"), Plain = true }
                ]),
            new("SettingsControls", "controller", T("Controles", "Controls"),
                T("Mandos, convención de botones, símbolos, teclado y atajos.", "Controllers, button convention, symbols, keyboard and shortcuts."), () =>
                [
                    new("ControlsOpen", "controller", T("Mandos y atajos", "Controllers and shortcuts"), null,
                        T("Mandos conectados, convención, símbolos y atajos", "Connected controllers, convention, symbols and shortcuts"),
                        SettingsStep.Screen, _ => ShowControls(Profile()))
                ]),
            new("SettingsEmulators", "chip", T("Emuladores", "Emulators"),
                T("Emuladores detectados, rutas y emulador de cada plataforma.", "Detected emulators, paths and the emulator of each platform."), () =>
                [
                    new("EmulatorsOpen", "chip", T("Administrar emuladores", "Manage emulators"), null,
                        T("Buscar, añadir y asignar emuladores", "Find, add and assign emulators"), SettingsStep.Screen, _ => ShowEmulators(Profile()))
                ]),
            new("SettingsMetadata", "document", T("Biblioteca y metadatos", "Library and metadata"),
                T("De dónde salen las fichas de los juegos.", "Where the game details come from."), () =>
                [
                    new("MetadataSources", "document", T("Fuentes de metadatos", "Metadata sources"), MetadataModeSummary(),
                        T("Cuándo buscar y qué fuentes usar", "When to search and which sources to use"), SettingsStep.Window,
                        row => ShowMetadataPreferences(_database.Metadata.Preferences, preferences => _database.Metadata.Preferences = preferences, row))
                ]),
            new("SettingsResources", "image", T("Recursos gráficos", "Artwork"),
                T("Región del arte, recursos de cada interfaz y proveedores.", "Artwork region, resources of each interface and providers."), () =>
                [
                    new("ResourcesRegion", "globe", T("Región del arte", "Artwork region"), null, T("Portadas de la región preferida", "Covers from the preferred region"),
                        SettingsStep.Window, row => ShowArtworkRegion(null, row)),
                    new("ResourcesPerInterface", "image", T("Recursos por interfaz", "Resources per interface"), null,
                        T("Qué se descarga y se muestra en cada una", "What is downloaded and shown in each one"), SettingsStep.Window,
                        row => ShowResourcePreferences(Profile(), Profile().Settings.Interfaces, Profile().Settings.Resources,
                            resources => SaveProfileSettings(id, settings => settings with { Resources = resources }), row)),
                    // PC games without a format of their own show as a DVD case (the default), a big box or a booklet
                    // (instrucción del usuario, 2026-12-18); Confirm goes to the next of the three.
                    new("ResourcesPcFormat", "disc", T("Juegos de PC", "PC games"), PcPresentationName(_database.PhysicalFormats.PcDefault),
                        T("Cómo se muestran sin formato propio", "How they are shown without a format of their own"),
                        SettingsStep.Inline, _ =>
                        {
                            var view = View();
                            _database.PhysicalFormats.PcDefault = NextOf<PcPresentation>([PcPresentation.Dvd, PcPresentation.BigBox, PcPresentation.Booklet],
                                _database.PhysicalFormats.PcDefault);
                            SettingsChanged(view, "ResourcesPcFormat");
                        }),
                    new("ResourcesProviders", "download", T("Proveedores de imágenes", "Image providers"), null,
                        T("Orden y claves de los proveedores", "Order and keys of the providers"), SettingsStep.Screen,
                        _ => ShowProviderSettings())
                ]),
            new("SettingsStorage", "storage", T("Almacenamiento y descargas", "Storage and downloads"),
                T("Espacio que ocupa el launcher y cola de descargas.", "Space used by the launcher and the download queue."), () =>
                [
                    new("StorageOpen", "storage", T("Almacenamiento", "Storage"), null, T("Espacio de recursos, caché y limpieza", "Resource space, cache and cleanup"),
                        SettingsStep.Screen, _ => ShowStorage(Profile())),
                    new("StorageDownloads", "download", T("Descargas", "Downloads"), null, T("Recursos gráficos y otras descargas", "Artwork and other downloads"),
                        SettingsStep.Screen, _ => ShowDownloads(Profile())),
                    // R17: the image cache keeps under this size; the copies used least recently go first.
                    new("StorageCacheLimit", "layers", T("Tamaño máximo de la caché", "Largest cache size"), $"{CurrentGraphics.CacheMb} MB",
                        T("Copias reducidas de las imágenes", "Reduced copies of the images"),
                        SettingsStep.Inline, _ => Graphics("StorageCacheLimit", current => current with { CacheMb = NextOf(GraphicsPreferences.CacheSizes, current.CacheMb) }))
                ]),
            new("SettingsWindows", "windows", T("Windows y energía", "Windows and power"),
                T("Modo consola, inicio con Windows y opciones de energía.", "Console mode, start with Windows and power options."), () =>
                [
                    new("UniversalSettings", "windows", T("Ajustes de Windows", "Windows settings"), null,
                        T("Modo consola, inicio y páginas de Windows", "Console mode, startup and Windows pages"), SettingsStep.Window, row => ShowWindowsSettings(Profile(), row)),
                    new("SettingsPower", "power", T("Salir y energía", "Exit and power"), null,
                        T("Cerrar, suspender, hibernar o reiniciar", "Close, sleep, hibernate or restart"), SettingsStep.Screen,
                        _ => LeaveSettings(Profile(), [("root", "UniversalExit"), ("power", null)]))
                ]),
            new("SettingsSystem", "settings", T("Sistema", "System"),
                T("Respaldo, asistente inicial y acerca de.", "Backup, initial setup and about."), () =>
                [
                    new("SystemBackup", "backup", T("Respaldo y restablecimiento", "Backup and reset"), null,
                        T("Exportar, importar o restablecer los datos", "Export, import or reset the data"), SettingsStep.Screen, _ => ShowDataTools(Profile())),
                    new("SystemWizard", "wizard", T("Repetir asistente", "Run setup again"), null, T("Vuelve a la configuración inicial", "Goes back to the initial setup"),
                        SettingsStep.Screen, _ => ShowEditor(editing: Profile(), previous: Profile(), repeat: true)),
                    new("SystemAbout", "info", T("Acerca de", "About"), $"{LauncherVersion.Current}", T("Versión, licencias y actualizaciones", "Version, licenses and updates"),
                        SettingsStep.Screen, _ => ShowAbout(Profile()))
                ])
        ];
    }

    private string MetadataModeSummary()
    {
        try
        {
            var sources = _database.Metadata.Preferences.Sources;
            return sources == MetadataSources.All ? T("Local y Wikidata", "Local and Wikidata")
                : sources.HasFlag(MetadataSources.Wikidata) ? "Wikidata" : T("Biblioteca local", "Local library");
        }
        catch (Exception error) when (error is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return "";
        }
    }

    /// <summary>Quick graphics settings of the universal menu (R12): frame rate and motion, saved at once.</summary>
    private void ShowGraphicsQuick(LauncherProfile profile, Control? opener)
    {
        var window = CreateUniversalWindow("GraphicsQuick", T("Rendimiento gráfico", "Graphics performance"), opener);
        window.Apply.Hide();
        window.Cancel.Text = T("Cerrar", "Close");
        var indicator = AddSelection(window);
        indicator.Scope = window.Body;
        long id = profile.Id;
        DisplayPreferences Current() => (_store.ListProfiles().FirstOrDefault(item => item.Id == id) ?? profile).Settings.Display;
        var quality = new UniversalRow("GraphicsQuality", "stats", T("Calidad gráfica", "Graphics quality"), T("Bajo, medio, alto o ultra", "Low, medium, high or ultra"));
        var fps = new UniversalRow("GraphicsFps", "stats", T("Límite de fotogramas", "Frame rate limit"), T("Menos fotogramas gastan menos energía", "Fewer frames use less power"));
        var motion = new UniversalRow("GraphicsMotion", "resize", T("Reducir movimiento", "Reduce motion"), T("Sin animaciones ni desplazamientos de cámara", "No animations or camera moves"));
        var saver = new UniversalRow("GraphicsLowPower", "sleep", T("Bajo consumo", "Low power"), T("30 FPS y sin animaciones", "30 FPS and no animations"));
        foreach (var row in new[] { quality, fps, motion, saver })
        {
            row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            window.Body.AddChild(row);
        }
        void Show()
        {
            var display = Current();
            quality.Value = GraphicsPresetName(CurrentGraphics.Preset);
            fps.Value = FrameRateName(display.Fps);
            motion.Value = OnOff(display.ReduceMotion);
            saver.Value = display.Fps == 30 && display.ReduceMotion ? OnOff(true) : OnOff(false);
        }
        void Change(Func<DisplayPreferences, DisplayPreferences> change)
        {
            SaveProfileSettings(id, settings => settings with { Display = change(settings.Display) });
            Show();
        }
        quality.Pressed += () =>
        {
            SaveGraphics(NextGraphicsPreset(CurrentGraphics));
            Show();
        };
        fps.Pressed += () => Change(display => display with { Fps = NextOf(FrameRates, display.Fps) });
        motion.Pressed += () => Change(display => display with { ReduceMotion = !display.ReduceMotion });
        saver.Pressed += () => Change(display => display.Fps == 30 && display.ReduceMotion
            ? display with { Fps = DisplayPreferences.Default.Fps, ReduceMotion = DisplayPreferences.Default.ReduceMotion }
            : display with { Fps = 30, ReduceMotion = true });
        Show();
        SetFocusCycle([quality, fps, motion, saver, window.Cancel]);
        OpenPreferencesDialog(window.Dialog, new Vector2I(560, 470), quality);
    }
}
