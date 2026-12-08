using Godot;
using ProjectLauncher.Core;
using ProjectLauncher.Windows;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

/// <summary>
/// The launcher and Windows: the console mode, the universal menu (interface, user, applications, audio, performance,
/// monitor, settings, desktop and exit), the external applications, sound, power and updates.
/// </summary>
public partial class ProfilesScreen
{
    private IWindowsSystem _windows = new WindowsSystem();
    private ISystemAudio _systemAudio = new SystemAudio();
    private ITaskbar _taskbar = new WindowsTaskbar();
    private ConsoleShell? _console;
    // The controller regression replaces this to record what would start instead of opening programs.
    private Func<ExternalApp, bool> _startApp = StartExternalApp;
    private Action<string>? _openPage;
    private (UpdateManifest Manifest, string Staged)? _stagedUpdate;
    // The regression signs its own feed and stages into its data folder.
    private Func<string>? _updateKey;
    private string? _updateFolder;

    private string ApplicationFolder => Path.GetDirectoryName(OS.GetExecutablePath()) ?? "";

    private void InitializeWindows()
    {
        bool headless = DisplayServer.GetName() == "headless";
        bool test = OS.GetCmdlineUserArgs().Any(argument => argument is "--controller-smoke" or "--youtube-live-check" or "--startup-smoke");
        if (test || headless)
            _taskbar = new HeldTaskbar();
        _console = new ConsoleShell(_dataDirectory, _taskbar);
        if (_console.RecoverIfNeeded())
            GD.Print("The taskbar left hidden by a previous run was restored.");
        _openPage = page => _windows.OpenSettings(page);
        var preferences = _database.GetWindowsPreferences();
        ApplyMonitor(preferences.Monitor);
        ApplyAudioDevice(preferences.AudioDevice);
        // "--console" starts in console mode for this session, for a shortcut or a Steam entry, without changing the setting.
        if ((preferences.Mode == LauncherMode.Console || OS.GetCmdlineUserArgs().Contains("--console")) && !test)
            EnterConsole();
    }

    /// <summary>A taskbar that is never touched: the tests and the headless runs record its state only.</summary>
    private sealed class HeldTaskbar : ITaskbar
    {
        public bool Hidden { get; private set; }
        public void Hide() => Hidden = true;
        public void Show() => Hidden = false;
    }

    private void EnterConsole()
    {
        try
        {
            _console?.Enter(startWatchdog: _taskbar is WindowsTaskbar);
            GuardTaskbar();
            if (DisplayServer.GetName() != "headless")
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            GD.PushWarning($"Console mode unavailable ({error.GetType().Name}).");
        }
    }

    private bool _guardingTaskbar;

    /// <summary>
    /// While the console mode lasts, a restarted Explorer's new taskbar is hidden again within two seconds. A scene
    /// timer, not a node, so the tree of the screen does not change.
    /// </summary>
    private void GuardTaskbar()
    {
        if (_guardingTaskbar || !IsInsideTree())
            return;
        _guardingTaskbar = true;
        GetTree().CreateTimer(2).Timeout += () =>
        {
            _guardingTaskbar = false;
            if (_console is not { Active: true })
                return;
            if (_console.KeepHidden())
                GD.Print("The taskbar came back (Explorer restarted) and was hidden again.");
            GuardTaskbar();
        };
    }

    private void LeaveConsole()
    {
        try
        {
            _console?.Leave();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Console mode did not end cleanly ({error.GetType().Name}).");
        }
    }

    private ulong _desktopShownAt;

    /// <summary>
    /// The launcher has the focus again. Windows may give it back while the window is still minimizing, so focus that
    /// arrives while minimized or within a second of going to the desktop does not count.
    /// </summary>
    private void WindowsFocusChanged(bool focused, bool fromWindows = true)
    {
        if (fromWindows && (Time.GetTicksMsec() - _desktopShownAt < 1000
            || DisplayServer.GetName() != "headless" && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Minimized))
            return;
        if (focused && _console is { Active: true, DesktopShown: true })
        {
            _console.Resume();
            if (DisplayServer.GetName() != "headless")
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
        }
    }

    private void ApplyMonitor(int monitor)
    {
        if (DisplayServer.GetName() == "headless")
            return;
        int screen = monitor >= 0 && monitor < DisplayServer.GetScreenCount() ? monitor : DisplayServer.GetPrimaryScreen();
        if (DisplayServer.WindowGetCurrentScreen() == screen)
            return;
        var mode = DisplayServer.WindowGetMode();
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetCurrentScreen(screen);
        DisplayServer.WindowSetMode(mode);
    }

    private static void ApplyAudioDevice(string device)
    {
        string chosen = AudioServer.GetOutputDeviceList().Contains(device) ? device : "Default";
        if (AudioServer.OutputDevice != chosen)
            AudioServer.OutputDevice = chosen;
    }

    private static bool StartExternalApp(ExternalApp app)
    {
        var start = new ProcessStartInfo(app.Path)
        {
            UseShellExecute = true,
            Arguments = app.Arguments,
            WorkingDirectory = Path.GetDirectoryName(app.Path) ?? ""
        };
        using var process = Process.Start(start);
        return true;
    }

    // --- Universal menu ---------------------------------------------------------------------------------------

    private void ShowUniversalMenu(LauncherProfile profile, Control? opener)
    {
        opener ??= GetViewport().GuiGetFocusOwner();
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("UniversalMenu", T("Menú universal", "Universal menu"), opener);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        var buttons = new List<Button>();
        void Item(string name, string text, Action open)
        {
            var button = new Button { Name = name, Text = text, Alignment = HorizontalAlignment.Left };
            button.Pressed += () =>
            {
                dialog.Hide();
                open();
            };
            body.AddChild(button);
            buttons.Add(button);
        }
        // R1: what the shared toolbar offered lives here now, next to the switch of interface.
        var front = FrontInterface();
        if (front is not null)
        {
            Item("UniversalSearch", T("Buscar", "Search"), () => OpenSearch(front));
            Item("UniversalLibrary", T("Biblioteca de juegos", "Game library"), () => ShowLibrary(profile, returnTo: front.ReturnToSelection()));
            Item("UniversalMusic", T("Música", "Music"), () => ShowMusic(profile, front.ReturnToSelection()));
            if (_interfaceOptions is { } options)
                Item("UniversalInterfaceOptions", T($"Opciones de {InterfaceName(front.Type)}", $"{InterfaceName(front.Type)} options"),
                    () => options(WindowLayer.CanTakeFocus(opener) ? opener : front.Surface));
        }
        Item("UniversalInterface", T("Cambiar de interfaz", "Switch interface"), () => ShowInterfaceSelector(profile, opener!));
        Item("UniversalUser", T("Usuario y ajustes del launcher", "User and launcher settings"), () => ShowProfiles(profile));
        Item("UniversalApps", T("Aplicaciones", "Applications"), () => ShowExternalApps(profile, opener));
        Item("UniversalAudio", T("Audio", "Audio"), () => ShowAudioPanel(profile, opener));
        // Suspended by the user in the redesign (R0): see LauncherFeatures.
        if (LauncherFeatures.PerformanceMonitor)
            Item("UniversalPerformance", T("Rendimiento", "Performance"), () => ShowPerformance(opener));
        Item("UniversalMonitor", T("Monitor", "Monitor"), () => ShowMonitorChoice(opener));
        Item("UniversalSettings", T("Ajustes de Windows", "Windows settings"), () => ShowWindowsSettings(profile, opener));
        if (LauncherFeatures.CommunityContent)
            Item("UniversalPackages", T("Contenido comunitario", "Community content"), () => ShowPackages(profile, opener));
        Item("UniversalDesktop", T("Ir al escritorio", "Go to the desktop"), ShowDesktop);
        Item("UniversalExit", T("Salir y energía", "Exit and power"), () => ShowExitMenu(opener));
        SetFocusCycle([.. buttons, cancel]);
        OpenPreferencesDialog(dialog, new Vector2I(480, 720), buttons[0]);
    }

    private void ShowDesktop()
    {
        _desktopShownAt = Time.GetTicksMsec();
        if (_console is { Active: true })
            _console.ShowDesktop();
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized);
        GD.Print("Desktop shown.");
    }

    // --- Exit and power -----------------------------------------------------------------------------------------

    private string PowerName(PowerAction action) => action switch
    {
        PowerAction.CloseLauncher => T("Cerrar el launcher", "Close the launcher"),
        PowerAction.Sleep => T("Suspender", "Sleep"),
        PowerAction.Hibernate => T("Hibernar", "Hibernate"),
        PowerAction.Restart => T("Reiniciar", "Restart"),
        _ => T("Apagar", "Shut down")
    };

    private void ShowExitMenu(Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ExitMenu", T("Salir y energía", "Exit and power"), opener);
        apply.Hide();
        IReadOnlySet<PowerAction> available;
        try
        {
            available = _windows.AvailablePowerActions();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            available = new HashSet<PowerAction> { PowerAction.CloseLauncher };
        }
        var buttons = new List<Button>();
        foreach (var action in Enum.GetValues<PowerAction>().Where(available.Contains))
        {
            var button = new Button { Name = $"Exit{action}", Text = PowerName(action), Alignment = HorizontalAlignment.Left };
            button.Pressed += () =>
            {
                dialog.Hide();
                ConfirmPower(action, opener);
            };
            body.AddChild(button);
            buttons.Add(button);
        }
        if (!available.Contains(PowerAction.Hibernate))
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("Windows no ofrece hibernar en este equipo.", "Windows does not offer hibernation on this computer.")
            });
        SetFocusCycle([.. buttons, cancel]);
        OpenPreferencesDialog(dialog, new Vector2I(420, 420), buttons[0]);
    }

    private void ConfirmPower(PowerAction action, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ExitConfirm", PowerName(action), opener);
        apply.Name = "Apply";
        apply.Text = PowerName(action);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = action switch
            {
                PowerAction.CloseLauncher => T("¿Cerrar el launcher? El escritorio vuelve a mostrarse.", "Close the launcher? The desktop comes back."),
                PowerAction.Sleep => T("¿Suspender el equipo?", "Put the computer to sleep?"),
                PowerAction.Hibernate => T("¿Hibernar el equipo?", "Hibernate the computer?"),
                PowerAction.Restart => T("¿Reiniciar el equipo? Guarda antes tu trabajo en otras aplicaciones.", "Restart the computer? Save your work in other applications first."),
                _ => T("¿Apagar el equipo? Guarda antes tu trabajo en otras aplicaciones.", "Shut down the computer? Save your work in other applications first.")
            }
        });
        apply.Pressed += () =>
        {
            dialog.Hide();
            RunPower(action);
        };
        SetPreferencesFocus(apply, cancel);
        // Cancel first: a second press of Confirm never turns the computer off by accident.
        OpenPreferencesDialog(dialog, new Vector2I(480, 240), cancel);
    }

    private void RunPower(PowerAction action)
    {
        GD.Print($"Power action: {action}");
        if (action is PowerAction.Sleep or PowerAction.Hibernate)
        {
            _music.Pause();
            _video.Stop();
            try
            {
                _windows.Execute(action);
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
            {
                GD.PushWarning($"Power action unavailable ({error.GetType().Name}).");
            }
            return;
        }
        LeaveConsole();
        if (action is PowerAction.Restart or PowerAction.ShutDown)
        {
            try
            {
                _windows.Execute(action);
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                GD.PushWarning($"Power action unavailable ({error.GetType().Name}).");
                return;
            }
        }
        if (_windows is WindowsSystem)
            GetTree().Quit();
    }

    // --- External applications ----------------------------------------------------------------------------------

    private void ShowExternalApps(LauncherProfile profile, Control? opener, long? select = null)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ExternalApps", T("Aplicaciones", "Applications"), opener);
        apply.Text = T("Abrir", "Open");
        apply.Name = "Apply";
        cancel.Text = T("Cerrar", "Close");
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Programas que añades tú, aparte de la biblioteca de juegos.", "Programs you add yourself, apart from the game library.")
        });
        var list = new ItemList { AccessibilityName = T("Aplicaciones externas", "External apps"), Name = "ExternalAppList", CustomMinimumSize = new Vector2(0, 180), SizeFlagsVertical = SizeFlags.ExpandFill };
        var apps = _database.Apps.List();
        foreach (var app in apps)
        {
            list.AddItem(app.Name);
            list.SetItemTooltip(list.ItemCount - 1, app.Path);
        }
        body.AddChild(list);
        var status = new Label { Name = "ExternalAppStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        var row = new HBoxContainer();
        var add = new Button { Name = "ExternalAppAdd", Text = T("Añadir…", "Add…") };
        var remove = new Button { Name = "ExternalAppRemove", Text = T("Quitar", "Remove") };
        row.AddChild(add);
        row.AddChild(remove);
        body.AddChild(row);
        if (apps.Count == 0)
            status.Text = T("Todavía no hay aplicaciones. Usa Añadir… para elegir un programa o acceso directo.",
                "There are no applications yet. Use Add… to choose a program or shortcut.");
        else
            list.Select(Math.Max(0, apps.ToList().FindIndex(app => app.Id == select)));
        ExternalApp? Selected() => list.GetSelectedItems() is [var index] && index < apps.Count ? apps[index] : null;
        apply.Disabled = remove.Disabled = apps.Count == 0;
        apply.Pressed += () =>
        {
            if (Selected() is not { } app)
                return;
            if (!File.Exists(app.Path) && _startApp == StartExternalApp)
            {
                status.Text = T("El programa ya no está en su ruta.", "The program is no longer at its path.");
                return;
            }
            try
            {
                _startApp(app);
                status.Text = T($"Se abrió {app.Name}.", $"{app.Name} opened.");
                _awaitingReturn = true;
                _music.SuspendForGame();
                UpdateRenderState();
            }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                status.Text = T($"No se pudo abrir: {error.Message}", $"It could not open: {error.Message}");
            }
        };
        add.Pressed += () =>
        {
            dialog.Hide();
            ShowAddExternalApp(profile, opener);
        };
        remove.Pressed += () =>
        {
            if (Selected() is not { } app)
                return;
            dialog.Hide();
            var (confirm, confirmBody, yes, no) = CreatePreferencesDialog("ExternalAppRemoveConfirm", T("Quitar aplicación", "Remove application"), opener);
            yes.Text = T("Quitar", "Remove");
            confirmBody.AddChild(new Label { Text = T($"¿Quitar {app.Name} de la lista? El programa no se borra.", $"Remove {app.Name} from the list? The program is not deleted.") });
            yes.Pressed += () =>
            {
                _database.Apps.Remove(app.Id);
                confirm.Hide();
                ShowExternalApps(profile, opener);
            };
            SetPreferencesFocus(yes, no);
            OpenPreferencesDialog(confirm, new Vector2I(460, 220), no);
        };
        SetPreferencesFocus(apply, cancel, add, remove);
        OpenPreferencesDialog(dialog, new Vector2I(560, 520), apps.Count == 0 ? add : list);
    }

    private void ShowAddExternalApp(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("ExternalAppAdd", T("Añadir aplicación", "Add application"), opener);
        apply.Text = T("Añadir", "Add");
        var name = AddTextField(T("Nombre (opcional)", "Name (optional)"), "", ExternalAppStore.NameLimit, body);
        name.Name = "ExternalAppName";
        var path = AddTextField(T("Programa o acceso directo", "Program or shortcut"), "", ExternalAppStore.PathLimit, body);
        path.Name = "ExternalAppPath";
        var browse = new Button { Name = "ExternalAppBrowse", Text = T("Explorar…", "Browse…") };
        browse.Pressed += () => SelectPath(path, GameSource.Windows, folder: false, "*.exe, *.lnk, *.bat, *.url", T("Programas", "Programs"));
        body.AddChild(browse);
        var arguments = AddTextField(T("Argumentos (opcional)", "Arguments (optional)"), "", ExternalAppStore.ArgumentLimit, body);
        arguments.Name = "ExternalAppArguments";
        var status = new Label { Name = "ExternalAppAddStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        apply.Pressed += () =>
        {
            try
            {
                long id = _database.Apps.Add(name.Text, path.Text, arguments.Text);
                dialog.Hide();
                ShowExternalApps(profile, opener, id);
            }
            catch (ArgumentException)
            {
                status.Text = T("Escribe la ruta completa del programa (por ejemplo C:\\Programas\\App\\app.exe).",
                    "Type the full path of the program (for example C:\\Programs\\App\\app.exe).");
            }
        };
        SetPreferencesFocus(apply, cancel, browse);
        OpenPreferencesDialog(dialog, new Vector2I(620, 460), path);
    }

    // --- Audio -------------------------------------------------------------------------------------------------

    private void ShowAudioPanel(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("AudioPanel", T("Audio", "Audio"), opener);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        var focus = new List<Control>();
        float? master = null;
        try
        {
            master = _systemAudio.MasterVolume;
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            GD.Print($"System volume unavailable ({error.GetType().Name}).");
        }
        body.AddChild(new Label { Text = T("Volumen general de Windows", "Windows volume") });
        if (master is { } level)
        {
            var row = new HBoxContainer();
            var slider = new HSlider { Name = "AudioMaster", MinValue = 0, MaxValue = 100, Step = 1, Value = Math.Round(level * 100), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(220, 0), AccessibilityName = T("Volumen general", "Windows volume") };
            var value = new Label { Text = $"{slider.Value:0}%", CustomMinimumSize = new Vector2(52, 0) };
            slider.ValueChanged += changed =>
            {
                _systemAudio.MasterVolume = (float)changed / 100f;
                value.Text = $"{changed:0}%";
            };
            var mute = new CheckBox { Name = "AudioMute", Text = T("Silenciar", "Mute"), ButtonPressed = _systemAudio.MasterMuted };
            mute.Toggled += muted => _systemAudio.MasterMuted = muted;
            row.AddChild(slider);
            row.AddChild(value);
            row.AddChild(mute);
            body.AddChild(row);
            focus.Add(slider);
            focus.Add(mute);
        }
        else
            body.AddChild(new Label { Text = T("No hay una salida de sonido.", "There is no sound output.") });

        body.AddChild(new Label { Text = T("Aplicaciones", "Applications") });
        IReadOnlyList<AudioSession> sessions = [];
        try
        {
            sessions = _systemAudio.Sessions();
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            GD.Print($"Application volumes unavailable ({error.GetType().Name}).");
        }
        if (sessions.Count == 0)
            body.AddChild(new Label { Text = T("Ninguna aplicación reproduce sonido ahora.", "No application is playing sound now.") });
        bool uncontrolled = false;
        foreach (var session in sessions)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = session.Name, CustomMinimumSize = new Vector2(180, 0), TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
            if (session.Volume is { } volume)
            {
                var slider = new HSlider { Name = $"AudioApp{session.ProcessId}", MinValue = 0, MaxValue = 100, Step = 1, Value = Math.Round(volume * 100),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = session.Name };
                int process = session.ProcessId;
                slider.ValueChanged += changed => _systemAudio.SetSessionVolume(process, (float)changed / 100f);
                row.AddChild(slider);
                focus.Add(slider);
            }
            else
            {
                uncontrolled = true;
                row.AddChild(new Label { Text = T("(en el mezclador de Windows)", "(in the Windows mixer)") });
            }
            body.AddChild(row);
        }
        if (uncontrolled)
            body.AddChild(new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("Windows no deja cambiar desde aquí el volumen de algunas aplicaciones; usa su mezclador.",
                    "Windows does not let the launcher change the volume of some applications; use its mixer.")
            });

        body.AddChild(new Label { Text = T("Salida del launcher", "Launcher output") });
        var devices = new OptionButton { Name = "AudioDevice" };
        var names = AudioServer.GetOutputDeviceList();
        foreach (string device in names)
            devices.AddItem(device == "Default" ? T("Predeterminada de Windows", "Windows default") : device);
        devices.Select(Math.Max(0, Array.IndexOf(names, AudioServer.OutputDevice)));
        devices.ItemSelected += index =>
        {
            string chosen = names[(int)index];
            ApplyAudioDevice(chosen);
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { AudioDevice = chosen });
        };
        body.AddChild(devices);
        focus.Add(devices);
        var mixer = new Button { Name = "AudioMixer", Text = T("Mezclador de Windows", "Windows mixer") };
        mixer.Pressed += () => OpenWindowsPage("mixer");
        var sound = new Button { Name = "AudioSettings", Text = T("Ajustes de sonido de Windows", "Windows sound settings") };
        sound.Pressed += () => OpenWindowsPage("sound");
        body.AddChild(mixer);
        body.AddChild(sound);
        focus.Add(mixer);
        focus.Add(sound);
        SetFocusCycle([.. focus, cancel]);
        OpenPreferencesDialog(dialog, new Vector2I(640, 560), focus[0]);
    }

    private void OpenWindowsPage(string page)
    {
        try
        {
            _openPage?.Invoke(page);
            GD.Print($"Windows settings opened: {page}");
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            GD.PushWarning($"Windows settings unavailable ({error.GetType().Name}).");
        }
    }

    // --- Performance -------------------------------------------------------------------------------------------

    private void ShowPerformance(Control? opener)
    {
        if (!LauncherFeatures.PerformanceMonitor)
            return;
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("PerformancePanel", T("Rendimiento", "Performance"), opener);
        apply.Hide();
        cancel.Text = T("Cerrar", "Close");
        var cpu = new Label { Name = "PerformanceCpu" };
        var memory = new Label { Name = "PerformanceMemory" };
        var battery = new Label { Name = "PerformanceBattery" };
        var clock = new Label { Name = "PerformanceClock" };
        var fps = new Label { Name = "PerformanceFps" };
        foreach (var label in new[] { cpu, memory, battery, clock, fps })
            body.AddChild(label);
        var power = new Button { Name = "PerformancePower", Text = T("Energía y suspensión de Windows", "Windows power and sleep") };
        power.Pressed += () => OpenWindowsPage("power");
        body.AddChild(power);
        void Refresh()
        {
            if (!IsInstanceValid(cpu))
                return;
            var snapshot = _windows.Snapshot();
            cpu.Text = T($"Procesador: {snapshot.CpuPercent:0}%", $"Processor: {snapshot.CpuPercent:0}%");
            memory.Text = T($"Memoria: {snapshot.MemoryUsed / 1073741824.0:0.0} de {snapshot.MemoryTotal / 1073741824.0:0.0} GB ({snapshot.MemoryPercent:0}%)",
                $"Memory: {snapshot.MemoryUsed / 1073741824.0:0.0} of {snapshot.MemoryTotal / 1073741824.0:0.0} GB ({snapshot.MemoryPercent:0}%)");
            battery.Text = snapshot.BatteryPercent is { } percent
                ? T($"Batería: {percent}%{(snapshot.Charging == true ? " (cargando)" : "")}", $"Battery: {percent}%{(snapshot.Charging == true ? " (charging)" : "")}")
                : T("Batería: sin batería", "Battery: none");
            clock.Text = DateTime.Now.ToString("t", PlayCulture());
            fps.Text = T($"Launcher: {Engine.GetFramesPerSecond():0} FPS", $"Launcher: {Engine.GetFramesPerSecond():0} FPS");
        }
        _windows.Snapshot();
        Refresh();
        var timer = new Godot.Timer { WaitTime = 1, Autostart = true };
        timer.Timeout += Refresh;
        dialog.AddChild(timer);
        SetFocusCycle([power, cancel]);
        OpenPreferencesDialog(dialog, new Vector2I(460, 380), power);
    }

    // --- Monitor -----------------------------------------------------------------------------------------------

    private void ShowMonitorChoice(Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("MonitorChoice", T("Monitor", "Monitor"), opener);
        var preferences = _database.GetWindowsPreferences();
        var choice = new OptionButton { Name = "MonitorList" };
        choice.AddItem(T("Monitor principal de Windows", "Windows main monitor"), 0);
        int count = DisplayServer.GetName() == "headless" ? 1 : DisplayServer.GetScreenCount();
        for (int screen = 0; screen < count; screen++)
        {
            var size = DisplayServer.GetName() == "headless" ? Vector2I.Zero : DisplayServer.ScreenGetSize(screen);
            choice.AddItem(T($"Monitor {screen + 1} ({size.X} × {size.Y})", $"Monitor {screen + 1} ({size.X} × {size.Y})"), screen + 1);
        }
        choice.Select(Math.Clamp(preferences.Monitor + 1, 0, choice.ItemCount - 1));
        body.AddChild(choice);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("El launcher se mueve al monitor elegido ahora y lo recuerda.", "The launcher moves to the chosen monitor now and remembers it.")
        });
        var display = new Button { Name = "MonitorDisplaySettings", Text = T("Pantalla en Windows", "Windows display settings") };
        display.Pressed += () => OpenWindowsPage("display");
        body.AddChild(display);
        apply.Pressed += () =>
        {
            int monitor = choice.GetSelectedId() - 1;
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { Monitor = monitor });
            ApplyMonitor(monitor);
            dialog.Hide();
        };
        SetPreferencesFocus(apply, cancel, choice, display);
        OpenPreferencesDialog(dialog, new Vector2I(480, 300), choice);
    }

    // --- Windows settings: mode, start, power plans, notifications, updates --------------------------------------

    private void ShowWindowsSettings(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("WindowsSettings", T("Ajustes de Windows", "Windows settings"), opener);
        var preferences = _database.GetWindowsPreferences();
        var focus = new List<BaseButton>();
        body.AddChild(new Label { Text = T("Modo del launcher", "Launcher mode") });
        var mode = new OptionButton { Name = "WindowsMode" };
        mode.AddItem(T("Escritorio: una aplicación más", "Desktop: one more application"), (int)LauncherMode.Desktop);
        mode.AddItem(T("Consola: oculta la barra de tareas mientras está abierto", "Console: hides the taskbar while it is open"), (int)LauncherMode.Console);
        mode.Select((int)preferences.Mode);
        body.AddChild(mode);
        focus.Add(mode);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("El modo consola no sustituye al escritorio de Windows: la barra vuelve al salir, si el launcher falla y desde «Ir al escritorio».",
                "The console mode does not replace the Windows desktop: the taskbar comes back on exit, if the launcher fails and from \"Go to the desktop\".")
        });
        bool startsNow = false;
        try
        {
            startsNow = _windows.StartsWithWindows();
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            GD.Print($"Start with Windows unavailable ({error.GetType().Name}).");
        }
        var autostart = new CheckBox { Name = "WindowsAutoStart", Text = T("Abrir el launcher al iniciar sesión en Windows", "Open the launcher when signing in to Windows"), ButtonPressed = startsNow };
        body.AddChild(autostart);
        focus.Add(autostart);

        body.AddChild(new Label { Text = T("Plan de energía", "Power plan") });
        var plans = new OptionButton { Name = "WindowsPowerPlan" };
        IReadOnlyList<PowerPlan> available = [];
        try
        {
            available = _windows.PowerPlans();
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            GD.Print($"Power plans unavailable ({error.GetType().Name}).");
        }
        foreach (var plan in available)
            plans.AddItem(plan.Name);
        if (available.Count == 0)
            plans.AddItem(T("No disponible", "Unavailable"));
        plans.Select(Math.Max(0, available.ToList().FindIndex(plan => plan.Active)));
        plans.Disabled = available.Count == 0;
        body.AddChild(plans);
        focus.Add(plans);

        body.AddChild(new Label { Text = T("En Windows", "In Windows") });
        var pages = new HFlowContainer();
        foreach (var (page, spanish, english) in new[]
        {
            ("display", "Pantalla", "Display"), ("network", "Conectividad", "Connectivity"), ("bluetooth", "Bluetooth", "Bluetooth"),
            ("power", "Energía", "Power"), ("notifications", "Notificaciones", "Notifications")
        })
        {
            var button = new Button { Name = $"WindowsPage{page}", Text = T(spanish, english) };
            button.Pressed += () => OpenWindowsPage(page);
            pages.AddChild(button);
            focus.Add(button);
        }
        body.AddChild(pages);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Notificaciones: Windows no deja que otro programa active «No molestar»; ábrelo en Notificaciones. El launcher no muestra notificaciones propias.",
                "Notifications: Windows does not let another program turn on Do not disturb; open it in Notifications. The launcher shows no notifications of its own.")
        });

        body.AddChild(new Label { Text = T($"Actualizaciones · versión {LauncherVersion.Text}", $"Updates · version {LauncherVersion.Text}") });
        var feed = AddTextField(T("Canal de actualizaciones (HTTPS o archivo)", "Update channel (HTTPS or file)"), preferences.UpdateFeed, 1000, body);
        feed.Name = "UpdateFeed";
        var check = new Button { Name = "UpdateCheck", Text = T("Buscar actualizaciones", "Check for updates") };
        var install = new Button { Name = "UpdateInstall", Text = T("Instalar y reiniciar", "Install and restart"), Disabled = _stagedUpdate is null };
        var updateRow = new HBoxContainer();
        updateRow.AddChild(check);
        updateRow.AddChild(install);
        body.AddChild(updateRow);
        var updateStatus = new Label { Name = "UpdateStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(updateStatus);
        focus.Add(check);
        focus.Add(install);
        check.Pressed += async () =>
        {
            check.Disabled = true;
            updateStatus.Text = T("Comprobando…", "Checking…");
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { UpdateFeed = feed.Text.Trim() });
            updateStatus.Text = await CheckForUpdate(feed.Text.Trim());
            if (IsInstanceValid(check))
            {
                check.Disabled = false;
                install.Disabled = _stagedUpdate is null;
            }
        };
        install.Pressed += () =>
        {
            if (_stagedUpdate is not { } update)
                return;
            dialog.Hide();
            ConfirmUpdate(update.Manifest, update.Staged, opener);
        };

        apply.Pressed += () =>
        {
            var chosen = (LauncherMode)mode.GetSelectedId();
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { Mode = chosen, AutoStart = autostart.ButtonPressed, UpdateFeed = feed.Text.Trim() });
            try
            {
                if (autostart.ButtonPressed != startsNow)
                    _windows.SetStartWithWindows(autostart.ButtonPressed, OS.GetExecutablePath());
                if (available.Count > 0 && available[plans.Selected] is { Active: false } plan)
                    _windows.ActivatePowerPlan(plan.Id);
            }
            catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException or InvalidOperationException)
            {
                GD.PushWarning($"A Windows setting could not change ({error.GetType().Name}).");
            }
            if (chosen == LauncherMode.Console && _console is { Active: false })
                EnterConsole();
            else if (chosen == LauncherMode.Desktop && _console is { Active: true })
                LeaveConsole();
            dialog.Hide();
        };
        SetPreferencesFocus(apply, cancel, [.. focus]);
        OpenPreferencesDialog(dialog, new Vector2I(700, 640), mode);
    }

    private async Task<string> CheckForUpdate(string feed)
    {
        if (feed.Length == 0)
            return T("No hay un canal de actualizaciones configurado. Las versiones oficiales lo traerán cuando se publiquen.",
                "No update channel is set. Official releases will bring it once they are published.");
        string key = _updateKey?.Invoke() ?? LauncherUpdates.TrustedKey(ApplicationFolder);
        if (key.Length == 0)
            return T("Esta versión no tiene la clave de publicación para verificar actualizaciones, así que no instala ninguna.",
                "This build has no release key to verify updates, so it installs none.");
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            var manifest = await LauncherUpdates.CheckAsync(feed, key, http, CancellationToken.None);
            if (manifest is null)
                return T($"Ya tienes la versión más reciente ({LauncherVersion.Text}).", $"You have the latest version ({LauncherVersion.Text}).");
            byte[] package = await LauncherUpdates.FetchAsync(LauncherUpdates.PackageLocation(feed, manifest), manifest.Size, http, CancellationToken.None);
            string staged = await Task.Run(() => LauncherUpdates.Stage(package, manifest, _updateFolder ?? Path.Combine(ApplicationFolder, "updates")));
            _stagedUpdate = (manifest, staged);
            GD.Print($"Update {manifest.Version} verified and staged.");
            return T($"Versión {manifest.Version} descargada y verificada (firma y SHA-256). {manifest.Notes}",
                $"Version {manifest.Version} downloaded and verified (signature and SHA-256). {manifest.Notes}");
        }
        catch (Exception error) when (error is UpdateRejectedException or ArchiveRejectedException)
        {
            GD.Print($"Update rejected: {error.Message}");
            return T($"Actualización rechazada: {error.Message}.", $"Update rejected: {error.Message}.");
        }
        catch (Exception error) when (error is IOException or System.Net.Http.HttpRequestException or TaskCanceledException
            or UnauthorizedAccessException or UriFormatException or InvalidDataException)
        {
            GD.Print($"Update check failed: {error.Message}");
            return T($"No se pudo comprobar: {error.Message}", $"Could not check: {error.Message}");
        }
    }

    private void ConfirmUpdate(UpdateManifest manifest, string staged, Control? opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("UpdateConfirm", T("Instalar actualización", "Install update"), opener);
        apply.Text = T("Instalar y reiniciar", "Install and restart");
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T($"El launcher se cerrará, se instalará la versión {manifest.Version} y volverá a abrirse. Tu biblioteca, ajustes y respaldos no se tocan; la versión anterior se guarda por si algo falla.",
                $"The launcher closes, version {manifest.Version} is installed and it opens again. Your library, settings and backups are not touched; the previous version is kept in case something fails.")
        });
        apply.Pressed += () =>
        {
            dialog.Hide();
            ApplyUpdate(staged);
        };
        SetPreferencesFocus(apply, cancel);
        OpenPreferencesDialog(dialog, new Vector2I(560, 280), cancel);
    }

    private void ApplyUpdate(string staged)
    {
        string script = Path.Combine(ApplicationFolder, "updates", "apply.ps1");
        File.WriteAllText(script, LauncherUpdates.ApplyScript());
        var start = new ProcessStartInfo(Path.Combine(System.Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script,
            "-LauncherProcess", OS.GetProcessId().ToString(System.Globalization.CultureInfo.InvariantCulture), "-Application", ApplicationFolder,
            "-Staged", staged, "-Restart", OS.GetExecutablePath() })
            start.ArgumentList.Add(argument);
        Process.Start(start)?.Dispose();
        LeaveConsole();
        GetTree().Quit();
    }
}
