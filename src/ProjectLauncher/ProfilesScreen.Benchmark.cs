using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// F12-06: measures the launcher on a large synthetic library (scripts/Benchmark.ps1). It builds the library in a
/// throwaway data folder, then opens each interface and records how long it takes to appear, the frame times while
/// idle and while browsing with the controller, memory, CPU and draw calls. Nothing is judged here: the report holds
/// the numbers, and the documentation states only what was measured.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record BenchmarkPhase(string Interface, string Phase, int Frames, double AverageMs, double P95Ms, double WorstMs, double Fps);

    private sealed record BenchmarkInterface(string Interface, double OpenMs, long WorkingSetMb, long ManagedMb, long VideoMemoryMb, long TextureMemoryMb, long BufferMemoryMb,
        double CpuPercent, int DrawCalls, int Objects, IReadOnlyList<BenchmarkPhase> Phases);

    private async Task RunBenchmark(string reportPath, int games)
    {
        try
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            var setup = new Dictionary<string, double>();
            var clock = Stopwatch.StartNew();
            if (_store.GetActiveProfile() is null)
                _store.CreateAndActivate("Benchmark",
                    new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid | LauncherInterface.Shelf | LauncherInterface.Xmb, LauncherInterface.Grid));
            var profile = _store.GetActiveProfile()!;
            _store.UpdateSettings(profile.Id, profile.Settings with { Display = profile.Settings.Display with { Fps = 0 } });
            foreach (var type in new[] { LauncherInterface.Grid, LauncherInterface.Shelf, LauncherInterface.Xmb })
                _store.CompleteTutorial(profile.Id, type);
            profile = _store.GetActiveProfile()!;
            // R17: the graphics profile measured (--quality low|medium|high|ultra; «high» by default).
            var arguments = OS.GetCmdlineUserArgs();
            int qualityAt = Array.IndexOf(arguments, "--quality");
            var preset = qualityAt >= 0 && qualityAt + 1 < arguments.Length && Enum.TryParse<GraphicsPreset>(arguments[qualityAt + 1], true, out var parsed)
                ? parsed : GraphicsPreset.High;
            SaveGraphics(GraphicsPreferences.For(preset));
            ApplyAppearance(profile.Settings.Display);
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);

            // The library: ROM files over twelve platforms, each game with a front cover and a spine out of 48 images.
            string folder = Path.Combine(_dataDirectory, "benchmark-roms");
            Directory.CreateDirectory(folder);
            string[] platforms = ["PlayStation", "PlayStation 2", "Nintendo 64", "GameCube", "Wii", "Super Nintendo", "Mega Drive",
                "Game Boy Advance", "Nintendo DS", "PSP", "Dreamcast", "Windows"];
            var imports = new List<GameImport>(games);
            for (int index = 0; index < games; index++)
            {
                string file = Path.Combine(folder, $"game-{index:D5}.bin");
                File.WriteAllBytes(file, [1]);
                imports.Add(new GameImport(GameSource.Rom, file, platforms[index % platforms.Length], Title: $"Benchmark game {index:D5}"));
            }
            _database.Library.ImportMany(imports);
            setup["import_games_ms"] = clock.Elapsed.TotalMilliseconds;

            clock.Restart();
            var covers = new List<string>();
            for (int index = 0; index < 48; index++)
            {
                string path = Path.Combine(folder, $"cover-{index:D2}.png");
                using var image = Image.CreateEmpty(256, 360, false, Image.Format.Rgba8);
                image.Fill(Color.FromHsv(index / 48f, 0.55f, 0.8f));
                image.FillRect(new Rect2I(16, 16, 224, 120), Color.FromHsv((index + 24) / 48f, 0.4f, 0.95f));
                image.SavePng(path);
                covers.Add(path);
            }
            var library = _database.Library.ListAll(profile.Id);
            for (int index = 0; index < library.Count; index++)
            {
                _database.Resources.Import(library[index].Id, ResourceKind.FrontCover, covers[index % covers.Count]);
                _database.Resources.Import(library[index].Id, ResourceKind.Spine, covers[(index + 7) % covers.Count]);
            }
            setup["import_artwork_ms"] = clock.Elapsed.TotalMilliseconds;

            clock.Restart();
            int listed = _database.Library.ListAll(profile.Id).Count;
            setup["list_library_ms"] = clock.Elapsed.TotalMilliseconds;
            GD.Print($"Benchmark: {listed} games ready.");

            var results = new List<BenchmarkInterface>();
            var first = library[0];
            foreach (var (name, show) in new (string, Action)[]
            {
                ("Grid", () => ShowGrid(profile)),
                ("Shelf", () => ShowShelf(profile, first.Platform, first.Id)),
                ("XMB", () => ShowXmb(profile, null, first.Id))
            })
            {
                ShowProfileSelector();
                await BenchmarkFrames(10);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                var process = Process.GetCurrentProcess();
                var cpuBefore = process.TotalProcessorTime;
                var wall = Stopwatch.StartNew();
                var open = Stopwatch.StartNew();
                show();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                double openMs = open.Elapsed.TotalMilliseconds;
                var phases = new List<BenchmarkPhase>
                {
                    Phase(name, "idle", await BenchmarkFrames(240)),
                    Phase(name, "browse", await BenchmarkBrowse(name))
                };
                process.Refresh();
                double cpu = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds / wall.Elapsed.TotalMilliseconds / System.Environment.ProcessorCount * 100;
                results.Add(new BenchmarkInterface(name, Math.Round(openMs, 1), process.WorkingSet64 / (1024 * 1024),
                    GC.GetTotalMemory(false) / (1024 * 1024), (long)Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024 * 1024),
                    (long)Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / (1024 * 1024), (long)Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) / (1024 * 1024),
                    Math.Round(cpu, 1), (int)Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame),
                    (int)Performance.GetMonitor(Performance.Monitor.ObjectCount), phases));
                GD.Print($"Benchmark: {name} measured.");
            }

            // R17: fifty changes of interface. Memory after a first round (everything loaded once) and after the fifty:
            // what keeps growing between the two is a leak.
            var cycle = new Action[] { () => ShowGrid(profile), () => ShowShelf(profile, first.Platform, first.Id), () => ShowXmb(profile, null, first.Id) };
            async Task<(long Objects, long Nodes, long StaticMb, long VideoMb, long WorkingSetMb, long ManagedMb)> Settled()
            {
                await BenchmarkFrames(60);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                await BenchmarkFrames(10);
                var current = Process.GetCurrentProcess();
                return ((long)Performance.GetMonitor(Performance.Monitor.ObjectCount), (long)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount),
                    (long)Performance.GetMonitor(Performance.Monitor.MemoryStatic) / (1024 * 1024), (long)Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024 * 1024),
                    current.WorkingSet64 / (1024 * 1024), GC.GetTotalMemory(true) / (1024 * 1024));
            }
            for (int change = 0; change < cycle.Length; change++)
            {
                cycle[change]();
                await BenchmarkFrames(5);
            }
            var before = await Settled();
            var switching = Stopwatch.StartNew();
            // Fifty changes, then fifty more: bounded caches fill up during the first fifty; a leak keeps growing after.
            async Task Fifty()
            {
                for (int change = 0; change < 50; change++)
                {
                    cycle[change % cycle.Length]();
                    await BenchmarkFrames(5);
                }
                // The fiftieth change ends on the Shelf; the XMB again leaves the same interface as at the start.
                cycle[2]();
                await BenchmarkFrames(5);
            }
            await Fifty();
            double perChange = switching.Elapsed.TotalMilliseconds / 51;
            var middle = await Settled();
            await Fifty();
            var after = await Settled();
            var switches = new
            {
                Changes = 100,
                AverageChangeMs = Math.Round(perChange, 1),
                Before = new { before.Objects, before.Nodes, before.StaticMb, before.VideoMb, before.WorkingSetMb, before.ManagedMb },
                After50 = new { middle.Objects, middle.Nodes, middle.StaticMb, middle.VideoMb, middle.WorkingSetMb, middle.ManagedMb },
                After = new { after.Objects, after.Nodes, after.StaticMb, after.VideoMb, after.WorkingSetMb, after.ManagedMb }
            };
            GD.Print("Benchmark: 100 interface changes measured.");

            var window = DisplayServer.WindowGetSize();
            var report = new
            {
                Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Games = listed,
                Window = $"{window.X}x{window.Y}",
                Renderer = RenderingServer.GetVideoAdapterName(),
                Driver = RenderingServer.GetVideoAdapterApiVersion(),
                Cpu = OS.GetProcessorName(),
                Cores = System.Environment.ProcessorCount,
                Os = OS.GetName() + " " + OS.GetVersion(),
                Headless = DisplayServer.GetName() == "headless",
                Quality = CurrentGraphics.Preset.ToString(),
                Switches = switches,
                Setup = setup.ToDictionary(pair => pair.Key, pair => Math.Round(pair.Value, 1)),
                Interfaces = results
            };
            File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            GD.Print("PROJECT_LAUNCHER_BENCHMARK_OK");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static BenchmarkPhase Phase(string name, string phase, List<double> frames)
    {
        var sorted = frames.Order().ToList();
        double average = frames.Average();
        return new BenchmarkPhase(name, phase, frames.Count, Math.Round(average, 2), Math.Round(sorted[(int)(sorted.Count * 0.95)], 2),
            Math.Round(sorted[^1], 2), Math.Round(1000 / average, 1));
    }

    /// <summary>Frame times in milliseconds, from one drawn frame to the next.</summary>
    private async Task<List<double>> BenchmarkFrames(int count)
    {
        var times = new List<double>(count);
        var clock = Stopwatch.StartNew();
        for (int frame = 0; frame < count; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            times.Add(clock.Elapsed.TotalMilliseconds);
            clock.Restart();
        }
        return times;
    }

    /// <summary>Browses with the D-pad: 160 presses to the right with a move down every 16, one press every 3 frames.</summary>
    private async Task<List<double>> BenchmarkBrowse(string name)
    {
        int device = Enumerable.Range(0, 16).First(id => !Input.GetConnectedJoypads().Contains(id));
        var times = new List<double>();
        for (int press = 0; press < 160; press++)
        {
            var button = press % 16 == 15 ? JoyButton.DpadDown : JoyButton.DpadRight;
            // The press is handled here, between frames: its time counts towards the next frame, as a user would see it.
            var handling = Stopwatch.StartNew();
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = true });
            Input.FlushBufferedEvents();
            double pressed = handling.Elapsed.TotalMilliseconds;
            var frames = await BenchmarkFrames(2);
            frames[0] += pressed;
            times.AddRange(frames);
            handling.Restart();
            Input.ParseInputEvent(new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = false });
            Input.FlushBufferedEvents();
            double released = handling.Elapsed.TotalMilliseconds;
            frames = await BenchmarkFrames(1);
            frames[0] += released;
            times.AddRange(frames);
        }
        return times;
    }
}
