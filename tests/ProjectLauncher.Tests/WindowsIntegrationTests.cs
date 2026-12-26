using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using ProjectLauncher.Core;
using ProjectLauncher.Windows;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class WindowsIntegrationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pl-windows-" + Guid.NewGuid().ToString("N"));

    public WindowsIntegrationTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string Local(string name) => Path.Combine(_folder, name);

    [Fact]
    public void WindowsPreferencesAreSharedAndValidated()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        Assert.Equal(WindowsPreferences.Default, database.GetWindowsPreferences());
        database.SaveWindowsPreferences(new WindowsPreferences(LauncherMode.Console, true, 1, "Speakers", "https://example.org/feed.json"));
        var reopened = new LauncherDatabase(Local("data.sqlite")).GetWindowsPreferences();
        Assert.Equal(LauncherMode.Console, reopened.Mode);
        Assert.True(reopened.AutoStart);
        Assert.Equal(1, reopened.Monitor);
        Assert.Equal("Speakers", reopened.AudioDevice);
        Assert.Equal(-1, new WindowsPreferences(Monitor: -9).Validated().Monitor);
        Assert.Equal("Default", new WindowsPreferences(AudioDevice: " ").Validated().AudioDevice);
    }

    [Fact]
    public void ExternalAppsAreAddedEditedAndRemoved()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        long discord = database.Apps.Add("", @"C:\Apps\Discord\Discord.exe");
        long obs = database.Apps.Add("OBS Studio", "\"C:\\Program Files\\obs-studio\\bin\\64bit\\obs64.exe\"", "--minimize-to-tray");
        Assert.Equal(["Discord", "OBS Studio"], database.Apps.List().Select(app => app.Name));
        Assert.Equal(@"C:\Program Files\obs-studio\bin\64bit\obs64.exe", database.Apps.Get(obs)!.Path);
        database.Apps.Update(discord, "Chat", "--start-minimized");
        Assert.Equal("--start-minimized", database.Apps.Get(discord)!.Arguments);
        Assert.Throws<ArgumentException>(() => database.Apps.Add("Relative", "tools\\app.exe"));
        Assert.Throws<ArgumentException>(() => database.Apps.Add("Empty", ""));
        database.Apps.Remove(discord);
        Assert.Single(database.Apps.List());
        database.Backups.Reset();
        Assert.Empty(database.Apps.List());
    }

    [Fact]
    public void PowerPlansAreReadInAnyLanguage()
    {
        const string spanish = """
            Combinaciones de energía existentes (* Activo)
            -----------------------------------
            GUID del plan de energía: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado) *
            GUID del plan de energía: 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c  (Alto rendimiento)
            """;
        const string english = "Power Scheme GUID: a1841308-3541-4fab-bc81-f71556f20b4a  (Power saver)\r\nPower Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced) *\r\n";
        var plans = PowerPlans.Parse(spanish);
        Assert.Equal(2, plans.Count);
        Assert.True(plans[0].Active);
        Assert.Equal("Alto rendimiento", plans[1].Name);
        Assert.Equal("Balanced", PowerPlans.Parse(english).Single(plan => plan.Active).Name);
        Assert.Empty(PowerPlans.Parse("Error"));
    }

    [Fact]
    public void ThisComputerReportsItsPlansPowerActionsAndUsage()
    {
        var system = new WindowsSystem();
        var plans = system.PowerPlans();
        Assert.NotEmpty(plans);
        Assert.Single(plans, plan => plan.Active);
        var actions = system.AvailablePowerActions();
        Assert.Contains(PowerAction.CloseLauncher, actions);
        Assert.Contains(PowerAction.Restart, actions);
        Assert.Contains(PowerAction.ShutDown, actions);
        system.Snapshot();
        Thread.Sleep(250);
        var snapshot = system.Snapshot();
        Assert.InRange(snapshot.CpuPercent, 0, 100);
        Assert.True(snapshot.MemoryTotal > 0 && snapshot.MemoryUsed > 0 && snapshot.MemoryUsed <= snapshot.MemoryTotal);
        Assert.Equal(WindowsSystem.Pages.Keys.Order(), new[] { "bluetooth", "clock", "display", "mixer", "network", "notifications", "power", "sound" });
    }

    [Fact]
    public void StartWithWindowsIsWrittenOnlyForTheUserAndRemoved()
    {
        string key = @"Software\ProjectLauncherTests\Run" + Guid.NewGuid().ToString("N")[..6];
        var system = new WindowsSystem(key);
        try
        {
            Assert.False(system.StartsWithWindows());
            system.SetStartWithWindows(true, @"C:\Launcher\ProjectLauncher.exe");
            Assert.True(system.StartsWithWindows());
            using (var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key))
                Assert.Equal("\"C:\\Launcher\\ProjectLauncher.exe\"", run!.GetValue("ProjectLauncher"));
            system.SetStartWithWindows(false, "");
            Assert.False(system.StartsWithWindows());
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\ProjectLauncherTests", throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void SystemAudioReadsTheMixerWithoutChangingIt()
    {
        var audio = new SystemAudio();
        if (audio.MasterVolume is { } volume)
        {
            Assert.InRange(volume, 0, 1);
            audio.MasterVolume = volume;
            Assert.InRange(audio.MasterVolume!.Value, volume - 0.01f, volume + 0.01f);
            bool muted = audio.MasterMuted;
            audio.MasterMuted = muted;
            Assert.Equal(muted, audio.MasterMuted);
        }
        IReadOnlyList<AudioSession> sessions = [];
        var sta = new Thread(() => sessions = audio.Sessions());
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        sta.Join();
        Console.WriteLine($"AUDIO sessions {sessions.Count}, with their own volume {sessions.Count(s => s.Controllable)}");
        foreach (var session in sessions)
        {
            if (session.Volume is { } level)
                Assert.InRange(level, 0, 1);
            Assert.True(session.ProcessId > 0 && session.Name.Length > 0);
        }
    }

    private sealed class FakeTaskbar : ITaskbar
    {
        public bool Hidden { get; private set; }
        public void Hide() => Hidden = true;
        public void Show() => Hidden = false;
    }

    [Fact]
    public void ConsoleModeHidesTheTaskbarAndAlwaysRestoresIt()
    {
        var taskbar = new FakeTaskbar();
        var shell = new ConsoleShell(_folder, taskbar);
        shell.Enter(startWatchdog: false);
        Assert.True(taskbar.Hidden && shell.Active && File.Exists(shell.Marker));
        // Explorer restarts and its new taskbar appears: the console hides it again, but not while on the desktop.
        taskbar.Show();
        Assert.True(shell.KeepHidden());
        Assert.True(taskbar.Hidden);
        Assert.False(shell.KeepHidden());
        shell.ShowDesktop();
        Assert.False(taskbar.Hidden);
        Assert.True(shell.DesktopShown);
        Assert.False(shell.KeepHidden());
        Assert.False(taskbar.Hidden);
        shell.Resume();
        Assert.True(taskbar.Hidden);
        shell.Leave();
        Assert.False(taskbar.Hidden || File.Exists(shell.Marker) || shell.Active);

        // A launcher that ended without restoring the taskbar: the next start does it.
        var crashed = new ConsoleShell(_folder, taskbar);
        crashed.Enter(startWatchdog: false);
        var next = new ConsoleShell(_folder, taskbar);
        Assert.True(next.RecoverIfNeeded());
        Assert.False(taskbar.Hidden || File.Exists(next.Marker));
        Assert.False(next.RecoverIfNeeded());
    }

    [Fact]
    public async Task TheWatchdogRestoresTheTaskbarWhenTheLauncherDies()
    {
        // Real watchdog against a process that is killed. The taskbar is visible already, so showing it changes nothing.
        var shell = new ConsoleShell(_folder, new FakeTaskbar());
        Directory.CreateDirectory(Path.GetDirectoryName(shell.Marker)!);
        File.WriteAllText(shell.Marker, "test");
        using var launcher = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 30 127.0.0.1")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        using var watchdog = shell.StartWatchdog(launcher.Id);
        Assert.NotNull(watchdog);
        await Task.Delay(1500);
        Assert.True(File.Exists(shell.Marker));
        launcher.Kill();
        for (int wait = 0; wait < 100 && File.Exists(shell.Marker); wait++)
            await Task.Delay(100);
        Assert.False(File.Exists(shell.Marker));
        Assert.True(watchdog!.WaitForExit(5000));
    }

    /// <summary>Hides the real taskbar; only on request (PROJECT_LAUNCHER_TASKBAR_TEST=1), because it changes the desktop for a moment.</summary>
    [Fact]
    public async Task TheRealTaskbarIsHiddenAndRestoredAfterACrash()
    {
        if (Environment.GetEnvironmentVariable("PROJECT_LAUNCHER_TASKBAR_TEST") != "1" || WindowsTaskbar.Windows().Count == 0)
            return;
        var taskbar = new WindowsTaskbar();
        var shell = new ConsoleShell(_folder, taskbar);
        try
        {
            using var launcher = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 30 127.0.0.1")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
            Directory.CreateDirectory(Path.GetDirectoryName(shell.Marker)!);
            File.WriteAllText(shell.Marker, "test");
            using var watchdog = shell.StartWatchdog(launcher.Id);
            taskbar.Hide();
            await Task.Delay(500);
            Assert.True(taskbar.Hidden);
            launcher.Kill();
            for (int wait = 0; wait < 100 && taskbar.Hidden; wait++)
                await Task.Delay(100);
            Assert.False(taskbar.Hidden);
        }
        finally
        {
            taskbar.Show();
        }
    }

    private static byte[] Zip(params (string Name, byte[] Data)[] files)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in files)
            {
                using var stream = archive.CreateEntry(name).Open();
                stream.Write(data);
            }
        }
        return memory.ToArray();
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("folder/../../evil.txt")]
    [InlineData("/evil.txt")]
    [InlineData("C:/evil.txt")]
    [InlineData("notes.txt:stream")]
    [InlineData("CON.txt")]
    [InlineData("folder\\..\\..\\evil.txt")]
    [InlineData("trailing./file.txt")]
    public void UnsafeArchiveNamesAreRefused(string name)
    {
        using var archive = new ZipArchive(new MemoryStream(Zip((name, [1, 2, 3]))));
        Assert.Throws<ArchiveRejectedException>(() => SafeArchive.Extract(archive, Local("out"), ArchiveLimits.Update));
        Assert.False(Directory.Exists(Local("out")));
        Assert.Empty(Directory.GetDirectories(_folder));
    }

    [Fact]
    public void ArchiveBombsAndForbiddenTypesAreRefused()
    {
        byte[] zeros = new byte[20 * 1024 * 1024];
        using (var bomb = new ZipArchive(new MemoryStream(Zip(("big.bin", zeros)))))
            Assert.Contains("compression", Assert.Throws<ArchiveRejectedException>(() => SafeArchive.Extract(bomb, Local("bomb"), ArchiveLimits.Update)).Message);
        var strict = new ArchiveLimits(10, 1024, 2048, 50, new HashSet<string> { ".json", ".png" });
        using (var exe = new ZipArchive(new MemoryStream(Zip(("manifest.json", [1]), ("tool.exe", [2])))))
            Assert.Contains("not allowed", Assert.Throws<ArchiveRejectedException>(() => SafeArchive.Inspect(exe, strict)).Message);
        using (var many = new ZipArchive(new MemoryStream(Zip(Enumerable.Range(0, 11).Select(i => ($"{i}.png", new byte[] { 1 })).ToArray()))))
            Assert.Contains("too many", Assert.Throws<ArchiveRejectedException>(() => SafeArchive.Inspect(many, strict)).Message);
        using (var duplicate = new ZipArchive(new MemoryStream(Zip(("a.png", [1]), ("A.png", [2])))))
            Assert.Contains("duplicate", Assert.Throws<ArchiveRejectedException>(() => SafeArchive.Inspect(duplicate, strict)).Message);
        using var good = new ZipArchive(new MemoryStream(Zip(("manifest.json", [1]), ("art/cover.png", [2]))));
        Assert.Equal(["manifest.json", "art/cover.png"], SafeArchive.Extract(good, Local("good"), strict));
        Assert.True(File.Exists(Path.Combine(Local("good"), "art", "cover.png")));
    }

    private static (UpdateManifest Manifest, byte[] Package) Release(string version, params (string, byte[])[] files)
    {
        byte[] package = Zip(files);
        return (new UpdateManifest(LauncherUpdates.Product, version, $"ProjectLauncher-{version}.zip",
            Convert.ToHexString(SHA256.HashData(package)), package.Length, "Notas"), package);
    }

    [Fact]
    public async Task OnlyUpdatesSignedByTheReleaseKeyAreAccepted()
    {
        using var release = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string publicKey = release.ExportSubjectPublicKeyInfoPem();
        var (manifest, package) = Release("99.0.0", (LauncherUpdates.Executable, Encoding.UTF8.GetBytes("new")));
        string feed = LauncherUpdates.Sign(manifest, release);
        Assert.Equal(manifest, LauncherUpdates.Verify(feed, publicKey));

        Assert.Contains("signature", Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Verify(LauncherUpdates.Sign(manifest, stranger), publicKey)).Message);
        // Changing one byte of the signed manifest breaks the signature.
        var parsed = System.Text.Json.JsonDocument.Parse(feed).RootElement;
        byte[] bytes = Convert.FromBase64String(parsed.GetProperty("manifest").GetString()!);
        bytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("99.0.0", "99.0.1"));
        string tampered = System.Text.Json.JsonSerializer.Serialize(new { manifest = Convert.ToBase64String(bytes), signature = parsed.GetProperty("signature").GetString() });
        Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Verify(tampered, publicKey));
        Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Verify(feed, ""));
        Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Verify("{}", publicKey));
        Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Verify(LauncherUpdates.Sign(manifest with { Product = "Other" }, release), publicKey));

        // A local feed: checked, then the package is verified and staged.
        File.WriteAllText(Local("feed.json"), feed);
        File.WriteAllBytes(Local(manifest.Package), package);
        using var http = new HttpClient();
        var offered = await LauncherUpdates.CheckAsync(Local("feed.json"), publicKey, http, CancellationToken.None);
        Assert.Equal("99.0.0", offered!.Version);
        File.WriteAllText(Local("old.json"), LauncherUpdates.Sign(manifest with { Version = "0.0.1" }, release));
        Assert.Null(await LauncherUpdates.CheckAsync(Local("old.json"), publicKey, http, CancellationToken.None));
        await Assert.ThrowsAsync<UpdateRejectedException>(() => LauncherUpdates.FetchAsync("http://example.org/feed.json", 1000, http, CancellationToken.None));

        byte[] fetched = await LauncherUpdates.FetchAsync(LauncherUpdates.PackageLocation(Local("feed.json"), manifest), manifest.Size, http, CancellationToken.None);
        byte[] corrupt = (byte[])fetched.Clone();
        corrupt[^5] ^= 0xFF;
        Assert.Contains("SHA-256", Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Stage(corrupt, manifest, Local("updates"))).Message);
        Assert.Contains("size", Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Stage(fetched[..^1], manifest, Local("updates"))).Message);
        string staged = LauncherUpdates.Stage(fetched, manifest, Local("updates"));
        Assert.Equal("new", File.ReadAllText(Path.Combine(staged, LauncherUpdates.Executable)));

        var (empty, emptyPackage) = Release("99.0.1", ("readme.txt", [1]));
        Assert.Contains(LauncherUpdates.Executable, Assert.Throws<UpdateRejectedException>(() => LauncherUpdates.Stage(emptyPackage, empty, Local("updates"))).Message);
        Assert.Equal("https://example.org/releases/ProjectLauncher-99.0.0.zip",
            LauncherUpdates.PackageLocation("https://example.org/releases/feed.json", manifest));
    }

    private static int RunApply(string application, string staged)
    {
        File.WriteAllText(Path.Combine(application, "updates", "apply.ps1"), LauncherUpdates.ApplyScript());
        using var finished = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit") { UseShellExecute = false, CreateNoWindow = true })!;
        finished.WaitForExit();
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"))
        { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(application, "updates", "apply.ps1"),
            "-LauncherProcess", finished.Id.ToString(), "-Application", application, "-Staged", staged, "-Restart", "" })
            start.ArgumentList.Add(argument);
        using var apply = Process.Start(start)!;
        Assert.True(apply.WaitForExit(60_000));
        return apply.ExitCode;
    }

    private string FakeApplication(string name)
    {
        string application = Local(name);
        Directory.CreateDirectory(Path.Combine(application, "data"));
        Directory.CreateDirectory(Path.Combine(application, "updates"));
        Directory.CreateDirectory(Path.Combine(application, "libvlc"));
        File.WriteAllText(Path.Combine(application, LauncherUpdates.Executable), "old");
        File.WriteAllText(Path.Combine(application, "libvlc", "plugin.dll"), "old plugin");
        File.WriteAllText(Path.Combine(application, "data", "launcher.sqlite"), "my library");
        string staged = Path.Combine(application, "updates", "99.0.0");
        Directory.CreateDirectory(Path.Combine(staged, "libvlc"));
        Directory.CreateDirectory(Path.Combine(staged, "data"));
        File.WriteAllText(Path.Combine(staged, LauncherUpdates.Executable), "new");
        File.WriteAllText(Path.Combine(staged, "libvlc", "plugin.dll"), "new plugin");
        File.WriteAllText(Path.Combine(staged, "data", "launcher.sqlite"), "must never replace the data");
        return application;
    }

    [Fact]
    public void TheApplyScriptReplacesTheProgramAndKeepsTheData()
    {
        string application = FakeApplication("app");
        Assert.Equal(0, RunApply(application, Path.Combine(application, "updates", "99.0.0")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(application, LauncherUpdates.Executable)));
        Assert.Equal("new plugin", File.ReadAllText(Path.Combine(application, "libvlc", "plugin.dll")));
        Assert.Equal("my library", File.ReadAllText(Path.Combine(application, "data", "launcher.sqlite")));
        string backup = Directory.GetDirectories(Path.Combine(application, "updates"), "previous-*").Single();
        Assert.Equal("old", File.ReadAllText(Path.Combine(backup, LauncherUpdates.Executable)));
        Assert.False(Directory.Exists(Path.Combine(application, "updates", "99.0.0")));
    }

    [Fact]
    public void AFailedUpdateIsRolledBack()
    {
        string application = FakeApplication("locked");
        // A file in use cannot be moved: the update fails half way and everything returns to the old version.
        using (new FileStream(Path.Combine(application, "libvlc", "plugin.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(1, RunApply(application, Path.Combine(application, "updates", "99.0.0")));
        Assert.Equal("old", File.ReadAllText(Path.Combine(application, LauncherUpdates.Executable)));
        Assert.Equal("old plugin", File.ReadAllText(Path.Combine(application, "libvlc", "plugin.dll")));
        Assert.Contains("rolled back", File.ReadAllText(Path.Combine(application, "updates", "apply.log")));
    }
}
