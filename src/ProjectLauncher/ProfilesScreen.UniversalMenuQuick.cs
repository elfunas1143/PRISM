using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Windows;

/// <summary>
/// The quick settings of the menu's root page (mockup A approved by the user, 2026-12-23): the volume as a slider in a
/// row of its own and, under it, Performance, Monitor and Windows mode, each drawn with its state. Confirm opens the
/// window of each one, as before; left and right change the volume, and the left face button (X on the keyboard) makes
/// the quick change: mute, next quality, next screen, or desktop and console mode.
/// </summary>
public partial class ProfilesScreen
{
    /// <param name="Label">What the quick change does, for the hints; null when there is nothing to change.</param>
    private sealed record MenuQuickAction(Func<string?> Label, Action Run, Action Refresh);

    private const float MenuVolumeStep = 0.05f;

    /// <summary>The button of the quick change: the left face button, or the next one free of Confirm and Back.</summary>
    private FaceButton MenuQuickButton() =>
        new[] { FaceButton.Left, FaceButton.Top, FaceButton.Right, FaceButton.Bottom }.First(button => button != _controls.Confirm && button != _controls.Back);

    private bool MenuQuickInput(UniversalMenu menu, InputEvent input)
    {
        if (menu.Dialog.GuiGetFocusOwner() is not { } focused || !menu.Quick.TryGetValue(focused.Name, out var quick))
            return false;
        if (focused.Name == "UniversalAudio")
        {
            int direction = input.IsActionPressed("ui_right", true) ? 1 : input.IsActionPressed("ui_left", true) ? -1 : 0;
            if (direction != 0)
            {
                StepMenuVolume(direction);
                quick.Refresh();
                return true;
            }
        }
        if (input is InputEventJoypadButton { Pressed: true } button && (int)button.ButtonIndex == (int)MenuQuickButton()
            || input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.X, CtrlPressed: false, AltPressed: false, MetaPressed: false })
        {
            RunMenuQuick(menu, quick);
            return true;
        }
        return false;
    }

    private void RunMenuQuick(UniversalMenu menu, MenuQuickAction quick)
    {
        if (menu.Closing || quick.Label() is null)
            return;
        quick.Run();
        if (_menu != menu || menu.Closing)
            return;
        quick.Refresh();
        BuildMenuHints(menu);
    }

    private List<ControlHint> MenuQuickHints(UniversalMenu menu, bool controller)
    {
        var hints = new List<ControlHint>();
        if (menu.Dialog.GuiGetFocusOwner() is not { } focused || !menu.Quick.TryGetValue(focused.Name, out var quick))
            return hints;
        if (focused.Name == "UniversalAudio" && MenuVolumeNow().Level is not null)
            hints.Add(new("← →", T("Volumen", "Volume"), null));
        if (quick.Label() is { } label)
            hints.Add(new(controller ? LauncherInput.ButtonLabel(CurrentSymbols(), MenuQuickButton()) : "X", label, () => RunMenuQuick(menu, quick)));
        return hints;
    }

    private void BuildMenuQuick(UniversalMenu menu, MenuPage page, List<List<Control>> lines)
    {
        var profile = menu.Profile;
        var entries = QuickPage(profile).Entries;
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        bool shelf = _menuSkin == EditSkin.Shelf, xmb = _menuSkin is EditSkin.Xmb or EditSkin.Panel;
        Color ink = _menuGrid ? GridKit.Ink : shelf ? EditKit.ShelfCream : style.Text;
        Color track = _menuGrid ? GridKit.Groove : shelf ? new Color(EditKit.ShelfCream, 0.16f) : new Color(1, 1, 1, 0.2f);
        // The Grid gives each setting its colour; the Shelf is all brass and lamplight, the XMB only white.
        Color Tone(string light, string dark) => _menuSkin == EditSkin.Panel ? EditKit.PanelLime : _display.HighContrast || xmb ? Colors.White : shelf ? EditKit.ShelfAmber : _menuGrid ? GridKit.Tone(new Color(light)) : new Color(dark);
        Color volumeTint = Tone("2492cc", "5cc0f2"), mutedTint = shelf ? new Color("ef8b6c") : _menuGrid ? GridKit.Danger : Tone("d93c5c", "ff8198");
        Color graphicsTint = Tone("3f9f3e", "7bd47a"), monitorTint = Tone("1f9e8b", "4fd1bd"), windowsTint = Tone("d98a10", "f5b84e");
        var numberFont = GridFont(700);

        Label Words(string text, float size, bool strong)
        {
            var label = new Label
            {
                Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            label.AddThemeFontSizeOverride("font_size", MenuPx(size));
            if (strong)
            {
                label.AddThemeColorOverride("font_color", ink);
                if (_menuSkin is { } own)
                    label.AddThemeFontOverride("font", own switch { EditSkin.Shelf => EditKit.ShelfSerif, EditSkin.Xmb => XmbKit.Medium, EditSkin.Panel => PanelKit.Font, _ => GridFont(800) });
            }
            else
                label.ThemeTypeVariation = "UniversalCaption";
            return label;
        }

        (PanelContainer Plate, Action<string, Color> Paint) Plate(string icon, Color tint, float size)
        {
            var plate = new PanelContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(MenuPx(size), MenuPx(size)), SizeFlagsVertical = SizeFlags.ShrinkCenter
            };
            var image = new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
            plate.AddChild(image);
            void Paint(string name, Color color)
            {
                plate.AddThemeStyleboxOverride("panel", MusicBox(color with { A = xmb ? 0 : _menuGrid || shelf ? 0.14f : 0.18f }, MenuPx(shelf ? 7 : 12)));
                image.Texture = UniversalIcons.Get(name, MenuPx(23));
                image.Modulate = color;
            }
            Paint(icon, tint);
            return (plate, Paint);
        }

        QuickGauge Gauge(QuickGauge.Form form, Color tint) => new()
        {
            Name = "UniversalTileGauge", Kind = form, Tint = tint, Track = track, OnTint = _menuGrid ? GridKit.OnAccent : shelf ? EditKit.ShelfWalnut : new Color("10241f"),
            Slim = xmb, Steps = _menuSkin == EditSkin.Wii, Knob = shelf ? EditKit.ShelfCream : Colors.White,
            OnTrack = _menuGrid ? GridKit.InkSoft : Colors.White, NumberFont = numberFont, Unit = MenuPx(16),
            MouseFilter = Control.MouseFilterEnum.Pass, SizeFlagsVertical = SizeFlags.ShrinkCenter
        };

        // The tile opens its window; back from it the drawings show what changed there.
        void Wire(Button tile, MenuEntry entry, MenuQuickAction? quick)
        {
            tile.Pressed += () => RunMenuEntry(menu, page, entry, tile);
            if (quick is null)
                return;
            menu.Quick[entry.Name] = quick;
            quick.Refresh();
            void Hints()
            {
                if (_menu == menu && !menu.Closing && IsInstanceValid(menu.Dialog))
                    BuildMenuHints(menu);
            }
            tile.FocusEntered += () =>
            {
                quick.Refresh();
                Callable.From(Hints).CallDeferred();
            };
            tile.FocusExited += () => Callable.From(Hints).CallDeferred();
        }

        // ---- The volume, a row of its own so left and right change it ----
        if (entries.FirstOrDefault(entry => entry.Name == "UniversalAudio") is { } audio)
        {
            var tile = MenuTile("UniversalAudio", T("Volumen", "Volume"));
            tile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tile.CustomMinimumSize = new Vector2(0, MenuPx(80));
            menu.Rows.AddChild(tile);
            var content = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            content.AddThemeConstantOverride("separation", MenuPx(16));
            MenuTileContent(tile).AddChild(content);
            var (plate, paint) = Plate("audio", volumeTint, 44);
            plate.Name = "UniversalAudioMute";
            plate.MouseFilter = Control.MouseFilterEnum.Pass;
            plate.TooltipText = T("Silenciar o activar el sonido", "Mute or unmute the sound");
            content.AddChild(plate);
            var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            column.AddThemeConstantOverride("separation", 0);
            content.AddChild(column);
            var heading = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            heading.AddThemeConstantOverride("separation", MenuPx(10));
            column.AddChild(heading);
            var title = Words(T("Volumen", "Volume"), 15, strong: true);
            title.ClipText = false;
            title.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            title.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            heading.AddChild(title);
            var output = Words("", 12, strong: false);
            output.Name = "UniversalAudioOutput";
            heading.AddChild(output);
            var reading = Words("", 16, strong: true);
            reading.Name = "UniversalTileValue";
            reading.ClipText = false;
            reading.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
            reading.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            heading.AddChild(reading);
            var slider = Gauge(QuickGauge.Form.Slider, volumeTint);
            column.AddChild(slider);

            void Refresh()
            {
                var (level, muted) = MenuVolumeNow();
                bool silent = level is not null && (muted || level < 0.005f);
                reading.Text = level is not { } now ? T("Sin salida", "No output") : silent ? T("Silencio", "Muted") : $"{Math.Round(now * 100)} %";
                output.Text = MenuAudioOutput();
                tile.AccessibilityName = $"{T("Volumen", "Volume")}: {reading.Text}";
                slider.Show(level ?? 0, dimmed: silent || level is null);
                paint(silent ? "mute" : "audio", silent ? mutedTint : volumeTint);
            }
            var quick = new MenuQuickAction(
                () => MenuVolumeNow() is { Level: not null } state ? state.Muted ? T("Activar sonido", "Unmute") : T("Silenciar", "Mute") : null,
                () => ChangeAudio(() => _systemAudio.MasterMuted = !_systemAudio.MasterMuted), Refresh);
            slider.Dragged += level =>
            {
                tile.GrabFocus();
                SetMenuVolume(level);
                Refresh();
            };
            plate.GuiInput += input =>
            {
                if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
                    return;
                plate.AcceptEvent();
                if (click.Pressed)
                    RunMenuQuick(menu, quick);
            };
            Wire(tile, audio, quick);
            lines.Add([tile]);
        }

        // ---- Performance, monitor and Windows mode ----
        var tiles = new HBoxContainer { Name = "UniversalMenuQuick" };
        tiles.AddThemeConstantOverride("separation", MenuPx(8));
        menu.Rows.AddChild(tiles);
        var line = new List<Control>();
        void Card(string key, string caption, string icon, Color tint, QuickGauge? gauge, Func<string> value, Action<QuickGauge> draw, Func<string?> label, Action change)
        {
            if (entries.FirstOrDefault(entry => entry.Name == key) is not { } entry)
                return;
            var tile = MenuTile(key, caption);
            tile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tile.CustomMinimumSize = new Vector2(0, MenuPx(114));
            tile.TooltipText = entry.Description ?? "";
            tiles.AddChild(tile);
            var content = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            content.AddThemeConstantOverride("separation", 0);
            MenuTileContent(tile).AddChild(content);
            var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            content.AddChild(top);
            top.AddChild(Plate(icon, tint, xmb ? 26 : 40).Plate);
            top.AddChild(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill });
            if (gauge is not null)
                top.AddChild(gauge);
            content.AddChild(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill });
            content.AddChild(Words(caption, 12, strong: false));
            var reading = Words("", 16, strong: true);
            reading.Name = "UniversalTileValue";
            content.AddChild(reading);
            void Refresh()
            {
                reading.Text = value();
                tile.AccessibilityName = $"{caption}: {reading.Text}";
                if (gauge is not null)
                    draw(gauge);
            }
            Refresh();
            var quick = gauge is null ? null : new MenuQuickAction(label, change, Refresh);
            if (gauge is not null && quick is not null)
                gauge.Clicked += () =>
                {
                    tile.GrabFocus();
                    RunMenuQuick(menu, quick);
                };
            Wire(tile, entry, quick);
            line.Add(tile);
        }

        Card("UniversalGraphics", T("Rendimiento", "Performance"), "gauge", graphicsTint, Gauge(QuickGauge.Form.Bars, graphicsTint),
            () => GraphicsPresetName(CurrentGraphics.Preset), gauge => gauge.Show(Array.IndexOf(GraphicsPresets, CurrentGraphics.Preset) + 1),
            () => T("Cambiar calidad", "Change quality"), () => SaveGraphics(NextGraphicsPreset(CurrentGraphics)));
        Card("UniversalMonitor", T("Monitor", "Monitor"), "monitor", monitorTint, Gauge(QuickGauge.Form.Screens, monitorTint),
            () => MenuScreens() is { Chosen: >= 0 } screens ? T($"Pantalla {screens.Chosen + 1}", $"Screen {screens.Chosen + 1}") : T("Principal", "Main"),
            gauge =>
            {
                var screens = MenuScreens();
                gauge.Show(screens.Chosen >= 0 ? screens.Chosen : screens.Main, screens.Count);
            },
            () => MenuScreens().Count > 1 ? T("Cambiar pantalla", "Change screen") : null, NextMenuScreen);
        Card("UniversalSettings", T("Modo de Windows", "Windows mode"), "windows", windowsTint, Gauge(QuickGauge.Form.Desktop, windowsTint),
            () => MenuConsole() ? T("Consola", "Console") : T("Escritorio", "Desktop"), gauge => gauge.Show(MenuConsole() ? 0 : 1),
            () => MenuConsole() ? T("Modo escritorio", "Desktop mode") : T("Modo consola", "Console mode"), () => SetLauncherMode(MenuConsole() ? LauncherMode.Desktop : LauncherMode.Console));
        // Suspended (R0): only with LauncherFeatures.PerformanceMonitor on, as one more tile.
        Card("UniversalPerformance", T("Sistema", "System"), "stats", graphicsTint, null, () => T("CPU y memoria", "CPU and memory"), _ => { }, () => null, () => { });
        if (line.Count > 0)
            lines.Add(line);
    }

    // --- Volume ---------------------------------------------------------------------------------------------------

    private static bool AudioUnavailable(Exception error) => error is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException or InvalidCastException
        or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception;

    private (float? Level, bool Muted) MenuVolumeNow()
    {
        try
        {
            return _systemAudio.MasterVolume is { } level ? (level, _systemAudio.MasterMuted) : (null, false);
        }
        catch (Exception error) when (AudioUnavailable(error))
        {
            return (null, false);
        }
    }

    private static void ChangeAudio(Action change)
    {
        try
        {
            change();
        }
        catch (Exception error) when (AudioUnavailable(error))
        {
            GD.PushWarning($"The Windows volume could not change ({error.GetType().Name}).");
        }
    }

    /// <summary>Changing the volume brings the sound back, as moving a slider is asking to hear it.</summary>
    private void SetMenuVolume(float level) => ChangeAudio(() =>
    {
        if (_systemAudio.MasterVolume is null)
            return;
        _systemAudio.MasterVolume = Math.Clamp(level, 0, 1);
        if (_systemAudio.MasterMuted)
            _systemAudio.MasterMuted = false;
    });

    /// <summary>To the next multiple of 5 % in that direction.</summary>
    private void StepMenuVolume(int direction)
    {
        if (MenuVolumeNow().Level is not { } level)
            return;
        double steps = level / MenuVolumeStep;
        SetMenuVolume((float)(direction > 0 ? Math.Floor(steps + 0.05) + 1 : Math.Ceiling(steps - 0.05) - 1) * MenuVolumeStep);
    }

    private string MenuAudioOutput()
    {
        string device = AudioServer.OutputDevice;
        return string.IsNullOrEmpty(device) || device == "Default" ? T("Salida predeterminada", "Default output") : device;
    }

    // --- Monitor and Windows mode -----------------------------------------------------------------------------------

    /// <summary>The screens there are, the main one, and the one chosen (-1: the main one, or the chosen one is gone).</summary>
    private (int Count, int Main, int Chosen) MenuScreens()
    {
        bool headless = DisplayServer.GetName() == "headless";
        int count = headless ? 1 : DisplayServer.GetScreenCount();
        int chosen = MenuWindowsPreferences()?.Monitor ?? -1;
        return (count, headless ? 0 : DisplayServer.GetPrimaryScreen(), chosen < count ? chosen : -1);
    }

    private WindowsPreferences? MenuWindowsPreferences()
    {
        try
        {
            return _database.GetWindowsPreferences();
        }
        catch (Exception error) when (error is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return null;
        }
    }

    private void NextMenuScreen()
    {
        var (count, main, chosen) = MenuScreens();
        int next = ((chosen >= 0 ? chosen : main) + 1) % count;
        int monitor = next == main ? -1 : next;
        _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { Monitor = monitor });
        ApplyMonitor(monitor);
    }

    private bool MenuConsole() => _console?.Active ?? MenuWindowsPreferences()?.Mode == LauncherMode.Console;

    /// <summary>Saves the launcher's mode and applies it now, as Windows settings does.</summary>
    private void SetLauncherMode(LauncherMode mode)
    {
        _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { Mode = mode });
        ApplyLauncherMode(mode);
    }

    private void ApplyLauncherMode(LauncherMode mode)
    {
        if (mode == LauncherMode.Console && _console is { Active: false })
            EnterConsole();
        else if (mode == LauncherMode.Desktop && _console is { Active: true })
            LeaveConsole();
    }
}
