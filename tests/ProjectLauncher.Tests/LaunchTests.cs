using System.Diagnostics;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class LaunchTests : IDisposable
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-launch-test-");

    [Fact]
    public void PlansEachSourceWithoutTouchingTheSystem()
    {
        string folder = Folder("Game");
        string exe = Path.Combine(folder, "game.exe");
        System.IO.File.Copy(Path.Combine(Environment.SystemDirectory, "whoami.exe"), exe);
        string shortcut = File(Path.Combine(folder, "game.lnk"));

        var direct = GameLauncher.Plan(new GameEntry(1, GameSource.Windows, exe, "Game", "Windows", ""));
        Assert.True(direct is { Ready: true, Action: LaunchAction.Play, UseShell: false, Observable: true });
        Assert.Equal(folder, direct.WorkingDirectory);
        Assert.Equal(folder, direct.WatchFolder);

        var link = GameLauncher.Plan(new GameEntry(2, GameSource.Windows, shortcut, "Link", "Windows", ""));
        Assert.True(link is { Ready: true, UseShell: true, WatchFolder: null, Observable: false });

        var missing = GameLauncher.Plan(new GameEntry(3, GameSource.Windows, Path.Combine(folder, "gone.exe"), "Gone", "Windows", ""));
        Assert.Equal(LaunchProblem.MissingFile, missing.Problem);
        Assert.Equal(LaunchProblem.MissingFile, GameLauncher.Start(missing).Problem);

        var cloud = GameLauncher.Plan(new GameEntry(4, GameSource.Cloud, "https://play.example.test/game", "Cloud", "Cloud", ""));
        Assert.True(cloud is { Action: LaunchAction.OpenLink, UseShell: true, Observable: false });
        Assert.Equal(LaunchProblem.InvalidLink,
            GameLauncher.Plan(new GameEntry(5, GameSource.Cloud, "file:///C:/Windows/notepad.exe", "Bad", "Cloud", "")).Problem);

        var steam = GameLauncher.Plan(new GameEntry(6, GameSource.Steam, "steam:620", "Portal 2", "Windows", "")
            { SteamAppId = 620, InstallPath = folder });
        Assert.True(steam is { Action: LaunchAction.Play, Target: "steam://rungameid/620", Observable: true });
        Assert.Equal(folder, steam.WatchFolder);
        var steamMissing = GameLauncher.Plan(new GameEntry(7, GameSource.Steam, "steam:620", "Portal 2", "Windows", "")
            { SteamAppId = 620, InstallPath = Path.Combine(folder, "removed") });
        Assert.True(steamMissing is { Action: LaunchAction.Install, Target: "steam://install/620", Observable: false });

        var epic = GameLauncher.Plan(new GameEntry(8, GameSource.Epic, "epic:fixture:c1:Base", "Epic", "Windows", "")
            { EpicProductKey = "fixture:c1:Base", InstallPath = folder });
        Assert.Equal("com.epicgames.launcher://apps/fixture%3Ac1%3ABase?action=launch&silent=true", epic.Target);
        Assert.Equal(folder, epic.WatchFolder);

        Assert.Equal(LaunchProblem.NeedsEmulator,
            GameLauncher.Plan(new GameEntry(9, GameSource.Rom, exe, "Rom", "Console", "")).Problem);
    }

    [Fact]
    public void WatchFoldersExcludeSharedLocations()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.Null(GameLauncher.WatchableFolder(Path.GetPathRoot(windows)));
        Assert.Null(GameLauncher.WatchableFolder(windows));
        Assert.Null(GameLauncher.WatchableFolder(Environment.SystemDirectory));
        Assert.Null(GameLauncher.WatchableFolder(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));
        Assert.Null(GameLauncher.WatchableFolder(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        Assert.Null(GameLauncher.WatchableFolder(Path.GetTempPath()));
        Assert.Null(GameLauncher.WatchableFolder(Path.GetDirectoryName(Environment.ProcessPath)));
        Assert.Null(GameLauncher.WatchableFolder(@"\\server\share\game"));
        Assert.Null(GameLauncher.WatchableFolder(Path.Combine(_temp.FullName, "absent")));
        Assert.Equal(Folder("Owned"), GameLauncher.WatchableFolder(Folder("Owned") + Path.DirectorySeparatorChar));
    }

    [Fact]
    public async Task StartsARealExecutableAndRecordsItsObservedSession()
    {
        var (database, profile) = Library();
        string exe = Path.Combine(Folder("Tool"), "whoami.exe");
        System.IO.File.Copy(Path.Combine(Environment.SystemDirectory, "whoami.exe"), exe);
        database.Library.Import(new GameImport(GameSource.Windows, exe, "Windows"));
        var game = Assert.Single(database.Library.ListPage().Entries);

        var result = GameLauncher.Start(GameLauncher.Plan(game));
        Assert.True(result.Started);
        Assert.NotNull(result.Process);
        long session = database.Sessions.Begin(profile, game.Id, DateTimeOffset.UtcNow);
        var observed = await database.Sessions.TrackAsync(session, result.Process, result.Plan.WatchFolder, TimeSpan.FromSeconds(2), Poll);
        Assert.NotNull(observed);
        Assert.True(observed.Duration >= TimeSpan.Zero && observed.Duration < TimeSpan.FromMinutes(1));
        var stats = database.Sessions.Get(profile, game.Id);
        Assert.Equal(1, stats.Launches);
        Assert.Equal(0, stats.UnmeasuredLaunches);
        Assert.Equal(0, database.Sessions.CloseInterrupted());
    }

    [Fact]
    public void RejectsFilesThatAreNotWindowsProgramsWithoutStartingThem()
    {
        string folder = Folder("Broken");
        string text = File(Path.Combine(folder, "text.exe"), "Synthetic file; never execute.");
        string dosStub = Path.Combine(folder, "dos.exe");
        byte[] stub = new byte[256];
        stub[0] = (byte)'M';
        stub[1] = (byte)'Z';
        stub[0x3C] = 0x80;
        System.IO.File.WriteAllBytes(dosStub, stub);
        foreach (string path in new[] { text, dosStub })
        {
            var result = GameLauncher.Start(GameLauncher.Plan(new GameEntry(1, GameSource.Windows, path, "Broken", "Windows", "")));
            Assert.Equal(LaunchProblem.InvalidExecutable, result.Problem);
            Assert.Null(result.Process);
        }
        Assert.True(GameLauncher.Plan(new GameEntry(2, GameSource.Windows, Path.Combine(Environment.SystemDirectory, "whoami.exe"),
            "Real", "Windows", "")).Ready);
    }

    [Fact]
    public async Task FolderObservationFollowsAGameStartedByAnotherProgram()
    {
        var (database, profile) = Library();
        string folder = Folder("Store game");
        string game = Path.Combine(folder, "game.exe");
        System.IO.File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), game);
        database.Library.Import(new GameImport(GameSource.Windows, game, "Windows"));
        long id = Assert.Single(database.Library.ListPage().Entries).Id;

        long session = database.Sessions.Begin(profile, id, DateTimeOffset.UtcNow);
        var tracking = database.Sessions.TrackAsync(session, null, folder, TimeSpan.FromSeconds(10), Poll);
        await Task.Delay(300);
        using (var running = StartQuiet(game, "/c", "ping", "-n", "4", "127.0.0.1"))
            await running.WaitForExitAsync();
        var observed = await tracking.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.NotNull(observed);
        Assert.InRange(observed.Duration, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));
        Assert.Equal(0, database.Sessions.Get(profile, id).UnmeasuredLaunches);
    }

    [Fact]
    public async Task StoreGamesKeepTheirSessionAcrossAGapBetweenProcesses()
    {
        // Steam and Epic: the store's helper process is never the game, and the game may close a first process and
        // open the real one a while later.
        var steam = GameLauncher.Plan(new GameEntry(1, GameSource.Steam, "steam://rungameid/10", "Store", "Windows", "")
            { SteamAppId = 10, InstallPath = Folder("Steam store game") });
        Assert.True(steam.StoreLaunch);
        var (database, profile) = Library();
        string folder = Folder("Gap game");
        string game = Path.Combine(folder, "game.exe");
        System.IO.File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), game);
        database.Library.Import(new GameImport(GameSource.Windows, game, "Windows"));
        long id = Assert.Single(database.Library.ListPage().Entries).Id;

        long session = database.Sessions.Begin(profile, id, DateTimeOffset.UtcNow);
        var tracking = database.Sessions.TrackAsync(session, null, folder, TimeSpan.FromSeconds(10), Poll, gap: TimeSpan.FromSeconds(3));
        using (var launcher = StartQuiet(game, "/c", "ping", "-n", "2", "127.0.0.1"))
            await launcher.WaitForExitAsync();
        await Task.Delay(1000);
        Assert.False(tracking.IsCompleted);
        using (var real = StartQuiet(game, "/c", "ping", "-n", "3", "127.0.0.1"))
            await real.WaitForExitAsync();
        var observed = await tracking.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.NotNull(observed);
        Assert.InRange(observed.Duration, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task UnobservedLaunchesStayWithoutDuration()
    {
        var (database, profile) = Library();
        long id = Game(database);
        long session = database.Sessions.Begin(profile, id, DateTimeOffset.UtcNow);
        Assert.Null(await database.Sessions.TrackAsync(session, null, Folder("Empty"), TimeSpan.FromMilliseconds(300), Poll));
        long link = database.Sessions.Begin(profile, id, DateTimeOffset.UtcNow);
        database.Sessions.Close(link);
        var stats = database.Sessions.Get(profile, id);
        Assert.Equal(2, stats.Launches);
        Assert.Equal(2, stats.UnmeasuredLaunches);
        Assert.Equal(TimeSpan.Zero, stats.Observed);
        Assert.Null(stats.LastObserved);
    }

    [Fact]
    public async Task ClosingTheLauncherKeepsWhatWasObserved()
    {
        var (database, profile) = Library();
        long id = Game(database);
        string folder = Folder("Long game");
        string game = Path.Combine(folder, "game.exe");
        System.IO.File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), game);
        using var running = StartQuiet(game, "/c", "ping", "-n", "30", "127.0.0.1");
        try
        {
            long session = database.Sessions.Begin(profile, id, DateTimeOffset.UtcNow);
            using var closing = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
            var observed = await database.Sessions.TrackAsync(session, null, folder, TimeSpan.FromSeconds(5), Poll, closing.Token);
            Assert.NotNull(observed);
            Assert.False(running.HasExited);
            Assert.Equal(0, database.Sessions.CloseInterrupted());
            // Sessions are stored in whole seconds.
            Assert.InRange((database.Sessions.Get(profile, id).Observed - observed.Duration).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
        finally
        {
            running.Kill();
        }

        long crashed = database.Sessions.Begin(profile, id, DateTimeOffset.UtcNow.AddMinutes(5));
        var start = DateTimeOffset.UtcNow.AddMinutes(6);
        database.Sessions.Observe(crashed, new SessionObservation(start, start.AddSeconds(90)));
        var reopened = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        Assert.Equal(1, reopened.Sessions.CloseInterrupted());
        database.Sessions.Observe(crashed, new SessionObservation(start, start.AddHours(1)));
        var stats = reopened.Sessions.Get(profile, id);
        Assert.Equal(2, stats.Launches);
        Assert.Equal(TimeSpan.FromSeconds(90), stats.LastObserved);
        Assert.Throws<ArgumentException>(() => database.Sessions.Observe(crashed, new SessionObservation(start, start.AddSeconds(-1))));
    }

    [Fact]
    public void SessionsAreKeptPerProfileAndSurviveBackups()
    {
        var (database, profile) = Library();
        long other = database.Profiles.CreateAndActivate("Second", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        long id = Game(database);
        long session = database.Sessions.Begin(profile, id, DateTimeOffset.FromUnixTimeSeconds(1_800_000_000));
        database.Sessions.Observe(session, new(DateTimeOffset.FromUnixTimeSeconds(1_800_000_010), DateTimeOffset.FromUnixTimeSeconds(1_800_000_610)));
        database.Sessions.Close(session);
        Assert.Equal(0, database.Sessions.Get(other, id).Launches);

        string backup = Path.Combine(_temp.FullName, "sessions" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        database.Backups.Reset();
        database.Backups.Restore(backup);
        var stats = database.Sessions.Get(profile, id);
        Assert.Equal(TimeSpan.FromMinutes(10), stats.Observed);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000), stats.LastLaunched);
    }

    [Fact]
    public void StatisticsGroupPlatformsAndSeparateUnmeasuredLaunches()
    {
        var (database, profile) = Library();
        long other = database.Profiles.CreateAndActivate("Other", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        string Rom(string name) => File(Path.Combine(Folder("Roms"), name));
        database.Library.Import(new GameImport(GameSource.Rom, Rom("a.sfc"), "Super Console", Title: "Alpha"));
        database.Library.Import(new GameImport(GameSource.Rom, Rom("b.sfc"), "super console", Title: "Beta"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/gamma", "Cloud", Title: "Gamma"));
        var games = database.Library.ListPage().Entries.ToDictionary(entry => entry.Title, entry => entry.Id);
        var start = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        void Play(long who, string title, int minutesAfter, int? minutes)
        {
            long session = database.Sessions.Begin(who, games[title], start.AddMinutes(minutesAfter));
            if (minutes is { } length)
                database.Sessions.Observe(session, new(start.AddMinutes(minutesAfter), start.AddMinutes(minutesAfter + length)));
            database.Sessions.Close(session);
        }
        Play(profile, "Alpha", 0, 30);
        Play(profile, "Alpha", 100, 15);
        Play(profile, "Beta", 200, 60);
        Play(profile, "Gamma", 300, null);
        Play(other, "Gamma", 400, 90);

        var platforms = database.Sessions.ByPlatform(profile);
        Assert.Equal(2, platforms.Count);
        Assert.Equal(new PlatformPlayStats("Super Console", 2, 3, 0, TimeSpan.FromMinutes(105)), platforms[0] with { Platform = "Super Console" });
        Assert.Equal(new PlatformPlayStats("Cloud", 1, 1, 1, TimeSpan.Zero), platforms[1]);

        var history = database.Sessions.History(profile);
        Assert.Equal(["Gamma", "Beta", "Alpha", "Alpha"], history.Select(record => record.Title));
        Assert.Null(history[0].Duration);
        Assert.Equal(TimeSpan.FromMinutes(60), history[1].Duration);
        Assert.Equal([TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30)],
            database.Sessions.History(profile, games["Alpha"]).Select(record => record.Duration!.Value));
        Assert.Single(database.Sessions.History(profile, limit: 1));

        var ranking = database.Sessions.MostPlayed(profile);
        Assert.Equal(["Beta", "Alpha", "Gamma"], ranking.Select(game => game.Title));
        Assert.Equal((2, TimeSpan.FromMinutes(45), start.AddMinutes(100)), (ranking[1].Launches, ranking[1].Observed, ranking[1].LastLaunched));
        Assert.Equal(TimeSpan.FromMinutes(90), Assert.Single(database.Sessions.MostPlayed(other)).Observed);
    }

    private (LauncherDatabase Database, long Profile) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Tester", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        return (database, profile);
    }

    private long Game(LauncherDatabase database)
    {
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/game", "Cloud", Title: "Cloud"));
        return Assert.Single(database.Library.ListPage().Entries).Id;
    }

    private static Process StartQuiet(string file, params string[] arguments)
    {
        var start = new ProcessStartInfo(file) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        var process = Process.Start(start)!;
        process.StandardOutput.ReadToEndAsync();
        return process;
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_temp.FullName, name)).FullName;

    private static string File(string path, string contents = "fixture")
    {
        System.IO.File.WriteAllText(path, contents);
        return path;
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
