using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    // The controller regression shortens the interval to finish within its frame budget.
    private TimeSpan _sessionPoll = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DirectLaunchGrace = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StoreLaunchGrace = TimeSpan.FromMinutes(3);
    /// <summary>How long a store game may vanish between its first process and the real game before the session ends.</summary>
    private static readonly TimeSpan StoreLaunchGap = TimeSpan.FromSeconds(45);
    private CancellationTokenSource? _sessionCancellation;
    private string _dataDirectory = "";
    private bool _gameRunning;
    private bool _awaitingReturn;
    private bool _renderSuspended;
    // The controller regression replaces this to record shell launches instead of opening browsers or stores.
    private Func<LaunchPlan, LaunchResult> _startGame = GameLauncher.Start;

    private Label AddLaunchStatus(Control parent)
    {
        var status = new Label { Name = "InterfaceLaunchStatus", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        parent.AddChild(status);
        return status;
    }

    private Button AddPlayButton(LauncherProfile active, GameEntry game, Label status, Label stats, Container? parent = null)
    {
        var plan = PlanLaunch(game);
        var play = new Button
        {
            Name = "PlayGame",
            Text = plan.Action switch
            {
                LaunchAction.Install => game.Source == GameSource.Steam ? T("Instalar en Steam", "Install in Steam") : T("Instalar en Epic Games", "Install in Epic Games"),
                LaunchAction.OpenLink => T("Abrir enlace", "Open link"),
                _ => T("Jugar", "Play")
            }
        };
        (parent ?? _content).AddChild(play);
        stats.Text = PlayStatsSummary(_database.Sessions.Get(active.Id, game.Id));
        play.Pressed += () => PlayGame(active, game, play, status, () => stats.Text = PlayStatsSummary(_database.Sessions.Get(active.Id, game.Id)));
        return play;
    }

    private void PlayGame(LauncherProfile active, GameEntry game, Control opener, Label status, Action refreshStats)
    {
        if (_gameRunning)
        {
            status.Text = T("Ya hay un juego en curso.", "A game is already running.");
            return;
        }
        LaunchResult result;
        try
        {
            result = _startGame(PlanLaunch(game));
        }
        catch (Exception error)
        {
            LogLaunch(game, null, error.GetType().Name);
            status.Text = T("No se pudo iniciar el juego. Los detalles están en el registro técnico.",
                "Could not start the game. Details are in the technical log.");
            return;
        }
        LogLaunch(game, result, result.TechnicalDetail);
        if (!result.Started)
        {
            status.Text = result.Problem switch
            {
                LaunchProblem.MissingFile => T("No se encontró el archivo del juego.", "The game file was not found."),
                LaunchProblem.InvalidExecutable => T("El archivo no es un programa de Windows que se pueda ejecutar.",
                    "The file is not a Windows program that can run."),
                LaunchProblem.NeedsEmulator => T($"No hay emulador para {game.Platform}. Añádelo en Menú → Usuario y configuración → Emuladores.",
                    $"There is no emulator for {game.Platform}. Add one in Menu → User and settings → Emulators."),
                LaunchProblem.MissingEmulator => T("No se encontró el ejecutable del emulador. Revisa su ruta en Emuladores.",
                    "The emulator executable was not found. Check its path in Emulators."),
                _ => T("No se pudo iniciar el juego. Los detalles están en el registro técnico.",
                    "Could not start the game. Details are in the technical log.")
            };
            return;
        }
        if (result.Plan.Action == LaunchAction.Install)
        {
            result.Process?.Dispose();
            status.Text = T("Se abrió la instalación en la tienda.", "The store opened the installation.");
            return;
        }

        long session = _database.Sessions.Begin(active.Id, game.Id, DateTimeOffset.UtcNow);
        if (result.Process is null && result.Plan.WatchFolder is null)
        {
            // Links and shortcuts without an observable process count as a launch without a duration.
            _database.Sessions.Close(session);
            refreshStats();
            status.Text = result.Plan.Action == LaunchAction.OpenLink
                ? T("Enlace abierto en el navegador. Esta partida no tiene duración medible.", "Link opened in the browser. This session has no measurable duration.")
                : T("Juego iniciado. Esta partida no tiene duración medible.", "Game started. This session has no measurable duration.");
            _awaitingReturn = true;
            _music.SuspendForGame();
            UpdateRenderState();
            return;
        }

        _gameRunning = true;
        _music.SuspendForGame();
        UpdateRenderState();
        status.Text = T($"En juego: {game.Title}", $"Playing: {game.Title}");
        var lifetime = _sessionCancellation = new CancellationTokenSource();
        TimeSpan grace = result.Process is null ? StoreLaunchGrace : DirectLaunchGrace;
        TimeSpan gap = result.Plan.StoreLaunch ? StoreLaunchGap : TimeSpan.Zero;
        _ = Task.Run(async () =>
        {
            SessionObservation? observed = null;
            try
            {
                observed = await _database.Sessions.TrackAsync(session, result.Process, result.Plan.WatchFolder, grace, _sessionPoll, lifetime.Token, gap: gap);
            }
            catch (Exception error)
            {
                GD.PushWarning($"Game session tracking unavailable ({error.GetType().Name}).");
            }
            finally
            {
                result.Process?.Dispose();
            }
            if (!lifetime.IsCancellationRequested)
                Callable.From(() => GameFinished(game, opener, status, refreshStats, observed)).CallDeferred();
        });
    }

    private LaunchPlan PlanLaunch(GameEntry game) =>
        GameLauncher.Plan(game, game.Source == GameSource.Rom ? _database.Emulators.Resolve(game) : null);

    private void GameFinished(GameEntry game, Control opener, Label status, Action refreshStats, SessionObservation? observed)
    {
        _gameRunning = false;
        _awaitingReturn = false;
        _music.ResumeAfterGame();
        UpdateRenderState();
        if (DisplayServer.GetName() != "headless")
            DisplayServer.WindowMoveToForeground();
        if (!IsInstanceValid(opener) || !opener.IsInsideTree())
            return;
        refreshStats();
        status.Text = observed is null
            ? T($"Terminó {game.Title}. No se observó el juego en ejecución.", $"{game.Title} ended. The game was not observed running.")
            : T($"Terminó {game.Title}. Duración observada: {FormatPlayTime(observed.Duration)}.",
                $"{game.Title} ended. Observed time: {FormatPlayTime(observed.Duration)}.");
        opener.GrabFocus();
    }

    /// <summary>
    /// Whether the launcher's window has the focus. User's report (2026-12-13): the controller is read by every
    /// application at once, so once a game (or any other window) has the focus the launcher stops listening to it, and a
    /// direction held when the focus left stops repeating; the keyboard already goes only to the focused window.
    /// The controller regression and the trailer drive the launcher with simulated presses and are not held back.
    /// </summary>
    internal static bool ApplicationFocused { get; private set; } = true;
    private static readonly bool ControllerSmoke = OS.GetCmdlineUserArgs().Any(argument => argument == "--controller-smoke" || argument.StartsWith("prisma-trailer-", StringComparison.Ordinal));

    /// <summary>Controller input goes nowhere while another application has the focus.</summary>
    internal static bool ControllerHeldBack => !ApplicationFocused && !ControllerSmoke && !_walkingPaths;
    /// <summary>The check of the ways through the pages runs several windows at once.</summary>
    private static bool _walkingPaths;

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
            ApplicationFocused = false;
        else if (what == NotificationApplicationFocusIn)
            ApplicationFocused = true;
        if (what == NotificationApplicationFocusIn && _awaitingReturn)
        {
            _awaitingReturn = false;
            if (!_gameRunning)
                _music?.ResumeAfterGame();
        }
        if (what is (int)NotificationApplicationFocusIn or (int)NotificationApplicationFocusOut)
            UpdateRenderState();
        if (what == NotificationApplicationFocusIn)
            WindowsFocusChanged(true);
        if (what == NotificationApplicationFocusOut)
            HoldPopupsOpen();
        else if (what == NotificationApplicationFocusIn)
            ReleasePopupsLater();
    }

    // --- Open windows across a change of application -----------------------------------------------------------

    /// <summary>The windows that stop being popups for the engine while the launcher is in the background.</summary>
    private readonly List<Popup> _heldPopups = [];
    private int _popupRelease;

    /// <summary>
    /// The engine closes a popup when the application loses the focus and again when the launcher's window takes it
    /// back. Leaving for another window, another monitor or Alt+Tab must not close what was open: the launcher hears
    /// of the focus loss before its windows (parents first), so they stop being popups until the launcher is back.
    /// </summary>
    private void HoldPopupsOpen()
    {
        _popupRelease++;
        foreach (var popup in FindChildren("*", "Popup", owned: false).OfType<Popup>())
            if (popup.Visible && popup.PopupWindow && !_heldPopups.Contains(popup))
            {
                popup.PopupWindow = false;
                _heldPopups.Add(popup);
            }
    }

    /// <summary>Back in the launcher, once the window has taken the focus again, the windows are popups again.</summary>
    private void ReleasePopupsLater()
    {
        int release = ++_popupRelease;
        GetTree().CreateTimer(0.3, processAlways: true).Timeout += () =>
        {
            if (release != _popupRelease)
                return;
            foreach (var popup in _heldPopups)
                if (IsInstanceValid(popup))
                    popup.PopupWindow = true;
            _heldPopups.Clear();
        };
    }

    /// <summary>
    /// Stops drawing while a launched game has the foreground, and draws again when the launcher is back.
    /// User's report (2026-12-16): after closing a Steam game the launcher stayed frozen while focused and drew only
    /// when it lost the focus. On Windows the engine updates the window's own focus a moment after it announces the
    /// application's focus change, so asking the window here read the previous state; the application's focus, set by
    /// the same notification that calls this, is already current.
    /// </summary>
    private void UpdateRenderState()
    {
        bool focused = DisplayServer.GetName() == "headless" || ApplicationFocused;
        bool suspend = (_gameRunning || _awaitingReturn) && !focused;
        if (suspend == _renderSuspended)
            return;
        _renderSuspended = suspend;
        RenderingServer.RenderLoopEnabled = !suspend;
        OS.LowProcessorUsageMode = suspend;
    }

    private void LogLaunch(GameEntry game, LaunchResult? result, string? detail)
    {
        try
        {
            string folder = Path.Combine(_dataDirectory, "logs");
            Directory.CreateDirectory(folder);
            string line = string.Join(" | ", DateTimeOffset.UtcNow.ToString("O"), $"game {game.Id}", game.Source,
                result?.Plan.Action.ToString() ?? "Unknown", result?.Problem.ToString() ?? "Exception", detail ?? "-");
            File.AppendAllText(Path.Combine(folder, "launch.log"), line + System.Environment.NewLine);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Launch log unavailable ({error.GetType().Name}).");
        }
    }

    private string PlayStatsSummary(GamePlayStats stats)
    {
        if (stats.Launches == 0)
            return T("Sin partidas registradas.", "No sessions recorded.");
        string last = FormatDate(stats.LastLaunched!.Value);
        string summary = T($"Tiempo jugado: {FormatPlayTime(stats.Observed)} · Última partida: {last} · Partidas: {stats.Launches}",
            $"Time played: {FormatPlayTime(stats.Observed)} · Last session: {last} · Sessions: {stats.Launches}");
        return stats.UnmeasuredLaunches == 0 ? summary
            : summary + T($" ({stats.UnmeasuredLaunches} sin duración medida)", $" ({stats.UnmeasuredLaunches} without a measured duration)");
    }

    private string FormatPlayTime(TimeSpan time)
    {
        if (time < TimeSpan.FromMinutes(1))
            return T("menos de 1 min", "under 1 min");
        long hours = (long)time.TotalHours;
        return hours == 0 ? $"{time.Minutes} min" : $"{hours} h {time.Minutes} min";
    }
}
