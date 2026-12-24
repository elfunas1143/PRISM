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
        // Automatic updates: only the exported program (never the editor or the tests) looks for one a little after
        // starting, downloads and verifies it, and installs it when PRISM closes.
        if (preferences.CheckUpdates && !test && !headless && OS.HasFeature("template")
            && !OS.GetCmdlineUserArgs().Any(argument => argument.Contains("gallery", StringComparison.Ordinal) || argument.StartsWith("--capture", StringComparison.Ordinal) || argument == "--benchmark"))
            GetTree().CreateTimer(AutomaticUpdateDelay).Timeout += () => _ = CheckForUpdateAutomatically();
    }

    /// <summary>Seconds after the start before the automatic update check, so it never slows the start.</summary>
    private const double AutomaticUpdateDelay = 20;
    /// <summary>A verified update found by the automatic check, installed when the launcher closes.</summary>
    private bool _installUpdateOnExit;

    private async Task CheckForUpdateAutomatically()
    {
        if (!IsInsideTree() || _stagedUpdate is not null)
            return;
        await CheckForUpdate(_database.GetWindowsPreferences().UpdateFeed);
        if (_stagedUpdate is not { } update || !IsInsideTree())
            return;
        _installUpdateOnExit = true;
        ShowToast("UpdateReady", PrismBrand.Emblem, T($"PRISM {update.Manifest.Version} está lista", $"PRISM {update.Manifest.Version} is ready"),
            T("Se instalará al cerrar PRISM, o ahora desde Ajustes de Windows.", "It installs when PRISM closes, or now from Windows settings."), "download");
    }

    /// <summary>Starts installing the automatically found update as the launcher closes, without opening it again.</summary>
    private void InstallUpdateOnExit()
    {
        if (!_installUpdateOnExit || _stagedUpdate is not { } update || !Directory.Exists(update.Staged))
            return;
        _installUpdateOnExit = false;
        try
        {
            StartUpdateScript(update.Staged, restart: false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            GD.PushWarning($"The update could not start ({error.GetType().Name}).");
        }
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

    // --- Desktop ----------------------------------------------------------------------------------------------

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

    private void ConfirmPower(PowerAction action, Control? opener) =>
        // Cancel first: a second press of Confirm never turns the computer off by accident.
        ShowConfirm("ExitConfirm", T($"¿{PowerName(action)}?", $"{PowerName(action)}?"), action switch
        {
            PowerAction.CloseLauncher => T("PRISM se cerrará y volverá el escritorio. La música y las descargas en curso se detienen.",
                "PRISM closes and the desktop comes back. Music and downloads in progress stop."),
            PowerAction.Sleep => T("El equipo se suspenderá. Al volver, el launcher sigue donde estaba.", "The computer goes to sleep. On return, the launcher is where it was."),
            PowerAction.Hibernate => T("El equipo hibernará. Al volver, el launcher sigue donde estaba.", "The computer hibernates. On return, the launcher is where it was."),
            PowerAction.Restart => T("El equipo se reiniciará. Guarda antes tu trabajo en otras aplicaciones: lo que no esté guardado se perderá.",
                "The computer restarts. Save your work in other applications first: anything unsaved is lost."),
            _ => T("El equipo se apagará. Guarda antes tu trabajo en otras aplicaciones: lo que no esté guardado se perderá.",
                "The computer shuts down. Save your work in other applications first: anything unsaved is lost.")
        }, PowerName(action), () => RunPower(action), opener, icon: action switch { PowerAction.Sleep => "sleep", PowerAction.Hibernate => "hibernate", PowerAction.Restart => "restart", _ => "power" });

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
            QuitWithFade();
    }

    // --- External applications ----------------------------------------------------------------------------------

    /// <summary>Opens an external application; returns why it could not, or null when it opened.</summary>
    private string? LaunchExternalApp(ExternalApp app)
    {
        if (!File.Exists(app.Path) && _startApp == StartExternalApp)
            return T("El programa ya no está en su ruta.", "The program is no longer at its path.");
        try
        {
            _startApp(app);
            _awaitingReturn = true;
            _music.SuspendForGame();
            UpdateRenderState();
            return null;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            GD.PushWarning($"External application failed ({error.GetType().Name}).");
            return T($"No se pudo abrir: {error.Message}", $"It could not open: {error.Message}");
        }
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

    private async Task<string> CheckForUpdate(string feed)
    {
        // An empty channel means the official one: the releases of PRISM on GitHub.
        if (feed.Length == 0)
            feed = LauncherUpdates.OfficialFeed;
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
        ShowConfirm("UpdateConfirm", T("¿Instalar la actualización?", "Install the update?"),
            T($"El launcher se cerrará, se instalará la versión {manifest.Version} y volverá a abrirse. Tu biblioteca, ajustes y respaldos no se tocan; la versión anterior se guarda por si algo falla.",
                $"The launcher closes, version {manifest.Version} is installed and it opens again. Your library, settings and backups are not touched; the previous version is kept in case something fails."),
            T("Instalar y reiniciar", "Install and restart"), () => ApplyUpdate(staged), opener, destructive: false, icon: "download");
    }

    private void ApplyUpdate(string staged)
    {
        _installUpdateOnExit = false;
        StartUpdateScript(staged, restart: true);
        LeaveConsole();
        GetTree().Quit();
    }

    /// <summary>Starts the script that replaces the program once this process ends, and optionally opens it again.</summary>
    private void StartUpdateScript(string staged, bool restart)
    {
        string script = Path.Combine(ApplicationFolder, "updates", "apply.ps1");
        File.WriteAllText(script, LauncherUpdates.ApplyScript());
        var start = new ProcessStartInfo(Path.Combine(System.Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script,
            "-LauncherProcess", OS.GetProcessId().ToString(System.Globalization.CultureInfo.InvariantCulture), "-Application", ApplicationFolder,
            "-Staged", staged, "-Restart", restart ? OS.GetExecutablePath() : "" })
            start.ArgumentList.Add(argument);
        Process.Start(start)?.Dispose();
    }
}
