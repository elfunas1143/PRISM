using System.Runtime.InteropServices;
using Godot;
using ProjectLauncher.Core;

/// <summary>
/// «Equipo» (look «Centro» of the canvas approved 2026-12-24): the applications the user adds, the sound, the monitor and
/// what concerns Windows, and the graphics performance, in one place with five sections. Settings and the side menu open it at the section asked for;
/// the quick settings of the side menu are apart.
/// </summary>
public partial class ProfilesScreen
{
    private enum MachineSection { Apps, Audio, Monitor, Windows, Performance }

    private void ShowExternalApps(LauncherProfile profile, Control? opener) => ShowMachine(MachineSection.Apps, opener);

    private void ShowAudioPanel(LauncherProfile profile, Control? opener) => ShowMachine(MachineSection.Audio, opener);

    private void ShowMonitorChoice(Control? opener) => ShowMachine(MachineSection.Monitor, opener);

    private void ShowWindowsSettings(LauncherProfile profile, Control? opener) => ShowMachine(MachineSection.Windows, opener);

    private void ShowGraphicsQuick(LauncherProfile profile, Control? opener) => ShowMachine(MachineSection.Performance, opener);

    /// <summary>What a section leaves in the page: its rows for the controller, the first one to select, and its foot.</summary>
    private sealed record MachineView(PrismUi Ui, PopupPanel Dialog, VBoxContainer Content, HBoxContainer Foot, List<IReadOnlyList<Control>> Rows, Action Wire)
    {
        public Control? First { get; set; }
    }

    private void ShowMachine(MachineSection start, Control? opener)
    {
        string[] names = ["ExternalApps", "AudioPanel", "MonitorChoice", "WindowsSettings", "GraphicsQuick"];
        (string Icon, string Title, string About)[] sections =
        [
            ("apps", T("Aplicaciones", "Applications"), T("Programas que añades tú", "Programs you add yourself")),
            ("audio", "Audio", T("Volumen y salida", "Volume and output")),
            ("monitor", "Monitor", T("Dónde se ve PRISM", "Where PRISM shows")),
            ("windows", T("Ajustes de Windows", "Windows settings"), T("Modo, energía y versión", "Mode, power and version")),
            ("stats", T("Rendimiento", "Performance"), T("Calidad, fotogramas y energía", "Quality, frames and power"))
        ];
        var (window, page) = CreatePrismPage(names[(int)start], T("Equipo", "Computer"), T("PRISM y Windows", "PRISM and Windows"), opener, (confirm, back) =>
        [
            new(PairKeys(T("Re Pág", "PgUp"), T("Av Pág", "PgDn")), T("Cambiar de apartado", "Change section"), null),
            new(confirm, T("Confirmar", "Confirm"), null), new(back, T("Volver", "Back"), null)
        ]);
        var (ui, dialog) = (page.Ui, window.Dialog);
        var tabs = sections.Select((section, index) => PanelTab(ui, "Machine" + (MachineSection)index, section.Icon, section.Title, section.About)).ToList();
        foreach (var tab in tabs)
            page.Side.AddChild(tab);
        page.Side.AddChild(PrismUi.Spring(vertical: true));
        var leave = WideButton(ui, "MachineBack", T("Volver", "Back"), "prism-back");
        leave.Pressed += dialog.Hide;
        page.Side.AddChild(leave);
        MachineSection? shown = null;
        MachineView? view = null;

        for (int index = 0; index < tabs.Count; index++)
        {
            var section = (MachineSection)index;
            tabs[index].FocusEntered += () => Choose(section);
            tabs[index].Pressed += () => view?.First?.GrabFocus();
        }
        dialog.WindowInput += input =>
        {
            int step = PairStep(input, letters: false);
            if (step == 0 || shown is not { } at)
                return;
            dialog.SetInputAsHandled();
            Choose((MachineSection)(((int)at + step + tabs.Count) % tabs.Count));
            view?.First?.GrabFocus();
        };
        Choose(start);
        OpenFullScreenWindow(dialog, view!.First ?? tabs[(int)start]);

        void Choose(MachineSection section)
        {
            if (shown == section)
                return;
            shown = section;
            for (int index = 0; index < tabs.Count; index++)
                MarkPanelTab(ui, tabs[index], index == (int)section);
            Empty(page.Main);
            page.Main.AddChild(ui.Heading(sections[(int)section].Title, section == MachineSection.Performance ? T("Se aplica al momento", "Applied at once") : sections[(int)section].About));
            var scroll = ui.Scroll("MachineScroll");
            page.Main.AddChild(ScrollRoom(ui, scroll));
            var content = ui.Column(12, "MachineContent");
            content.SizeFlagsVertical = SizeFlags.ExpandFill;
            var inset = ui.Inset(content, 6, 6, 6, 6);
            SetWide(inset);
            inset.SizeFlagsVertical = SizeFlags.ExpandFill;
            scroll.AddChild(inset);
            var foot = ui.Row(16, "MachineFoot");
            page.Main.AddChild(foot);
            var made = view = new MachineView(ui, dialog, content, foot, [], Wire);
            switch (section)
            {
                case MachineSection.Apps: BuildApps(made); break;
                case MachineSection.Audio: BuildAudio(made); break;
                case MachineSection.Monitor: BuildMonitor(made); break;
                case MachineSection.Performance: BuildPerformance(made); break;
                default: BuildWindows(made, opener); break;
            }
            Wire();
        }

        void Wire()
        {
            if (view is null)
                return;
            SetFocusRows(null, [.. view.Rows]);
            // A slider keeps left and right for itself.
            LinkPanel([.. tabs, leave], () => tabs[(int)shown!], [.. view.Rows.Where(row => row[0] is not Slider)]);
            foreach (var tab in tabs.Where(_ => view.First is not null))
                tab.FocusNeighborRight = tab.GetPathTo(view.First);
        }
    }

    // --- Applications -------------------------------------------------------------------------------------------

    private void BuildApps(MachineView view, long? select = null)
    {
        var ui = view.Ui;
        Empty(view.Content);
        Empty(view.Foot);
        view.Rows.Clear();
        var apps = _database.Apps.List();
        const int columns = 3;
        var grid = PrismGrid(ui, "ExternalAppList", columns, 16);
        view.Content.AddChild(grid);
        var picked = ui.Two("", "", 22, "ExternalAppName", "ExternalAppStatus");
        view.Foot.AddChild(picked);
        var (name, status) = (picked.GetChild<Label>(0), picked.GetChild<Label>(1));
        var remove = ui.Button("ExternalAppRemove", T("Quitar", "Remove"), "trash", PrismButton.Danger, 58);
        var open = ui.Button("Apply", T("Abrir", "Open"), "play", PrismButton.Main, 58);
        view.Foot.AddChild(remove);
        view.Foot.AddChild(open);
        ExternalApp? selected = null;
        var tiles = new List<Control>();

        PrismCard Tile(string key, string title, Control mark)
        {
            var tile = new PrismCard(key, ui.Px(200)) { AccessibilityName = title };
            SetWide(tile);
            ui.Paint(tile, ui.Card, ui.EdgeLow, ui.Text, 18);
            tile.Pad(ui, 18, 24, 18, 24);
            var stack = ui.Column(12);
            stack.Alignment = BoxContainer.AlignmentMode.Center;
            tile.Content.AddChild(stack);
            mark.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            stack.AddChild(mark);
            stack.AddChild(ui.Label(title, 21, 700, line: 30, cut: true, align: HorizontalAlignment.Center));
            grid.AddChild(tile);
            tiles.Add(tile);
            return tile;
        }

        foreach (var app in apps)
        {
            var mark = new PrismHex(ui, 92, 104) { Whole = true, Fill = ui.Badge, IconColor = ui.Text };
            // R13-06: each application with its original icon, as Windows shows it; its initial when it has none.
            if (AppIconTexture(app) is { } icon)
            {
                var image = new TextureRect { Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
                mark.AddChild(image);
                (image.Position, image.Size) = (ui.V(22, 28), ui.V(48, 48));
            }
            else
                (mark.Letter, mark.LetterSize, mark.LetterWeight) = (app.Name[..1].ToUpperInvariant(), 40, 700);
            var tile = Tile($"ExternalApp{app.Id}", app.Name, mark);
            tile.TooltipText = app.Path;
            tile.FocusEntered += () => Select(app);
            tile.Pressed += () =>
            {
                Select(app);
                Open();
            };
            if (app.Id == select)
                view.First = tile;
        }
        var add = Tile("ExternalAppAdd", T("Añadir", "Add"), new PrismHex(ui, 92, 104) { Whole = true, Fill = ui.PanelMid, Icon = "plus", IconSize = 44, IconColor = ui.Text });
        DashEdge(ui, add);
        add.Pressed += () => ShowAddExternalApp(add, id =>
        {
            BuildApps(view, id);
            view.Wire();
            view.First?.GrabFocus();
        });
        // The cards keep their width when the row is not full.
        for (int blank = tiles.Count; blank < columns; blank++)
            grid.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        if (select is null || view.First is null)
            view.First = tiles[0];
        if (apps.Count == 0)
        {
            name.Text = T("Todavía no hay aplicaciones", "There are no applications yet");
            Say(T("Usa Añadir para elegir un programa o acceso directo.", "Use Add to choose a program or shortcut."));
            remove.Visible = open.Visible = false;
        }
        else
            Select(apps.FirstOrDefault(app => app.Id == select) ?? apps[0]);
        open.Pressed += Open;
        remove.Pressed += () =>
        {
            if (selected is not { } app)
                return;
            ShowConfirm("ExternalAppRemoveConfirm", T("¿Quitar la aplicación?", "Remove the application?"),
                T($"{app.Name} se quitará de la lista de PRISM. El programa no se desinstala ni se borra.",
                  $"{app.Name} is removed from PRISM's list. The program is not uninstalled or deleted."),
                T("Quitar", "Remove"), () =>
                {
                    _database.Apps.Remove(app.Id);
                    BuildApps(view);
                    view.Wire();
                    // The window under the confirmation takes the controls once it is gone.
                    Callable.From(() => { if (view.First is { } first && IsInstanceValid(first)) first.GrabFocus(); }).CallDeferred();
                }, remove);
        };
        view.Rows.AddRange(tiles.Chunk(columns));
        if (apps.Count > 0)
            view.Rows.Add([remove, open]);

        void Say(string text) => (status.Text, status.Visible) = (text, true);

        void Select(ExternalApp app)
        {
            selected = app;
            name.Text = app.Name;
            Say(app.Path);
        }

        void Open()
        {
            if (selected is { } app)
                Say(LaunchExternalApp(app) ?? T($"Se abrió {app.Name}.", $"{app.Name} opened."));
        }
    }

    /// <summary>The dashed edge of a place still empty, over the box of a card.</summary>
    private static void DashEdge(PrismUi ui, PrismCard card)
    {
        ui.Paint(card, ui.Card, null, ui.Text, 18, 0);
        card.Draw += () =>
        {
            float inset = ui.Px(1), dash = ui.Px(8);
            var area = new Rect2(inset, inset, card.Size.X - inset * 2, card.Size.Y - inset * 2);
            float radius = ui.Px(18);
            var points = new List<Vector2>();
            foreach (var (center, from) in new[] { (area.Position + new Vector2(radius, radius), 180f), (new Vector2(area.End.X - radius, area.Position.Y + radius), 270f),
                (area.End - new Vector2(radius, radius), 0f), (new Vector2(area.Position.X + radius, area.End.Y - radius), 90f) })
                for (int step = 0; step <= 8; step++)
                    points.Add(center + Vector2.FromAngle(Mathf.DegToRad(from + step * 90 / 8f)) * radius);
            points.Add(points[0]);
            float travelled = 0;
            for (int index = 0; index + 1 < points.Count; index++)
            {
                var (from, to) = (points[index], points[index + 1]);
                float length = from.DistanceTo(to), at = 0;
                while (at < length)
                {
                    bool on = (int)(travelled / dash) % 2 == 0;
                    float next = Math.Min(length - at, dash - travelled % dash + 0.001f);
                    if (on)
                        card.DrawLine(from.Lerp(to, at / length), from.Lerp(to, (at + next) / length), ui.EdgeStrong, ui.Px(2), true);
                    at += next;
                    travelled += next;
                }
            }
        };
    }

    private void ShowAddExternalApp(Control? opener, Action<long> added)
    {
        var (window, ui, column) = CreatePrismBox("ExternalAppAdd", T("Añadir aplicación", "Add application"), opener, 860, 0, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Añadir aplicación", "Add application"), window.Dialog);
        var path = ui.Input("ExternalAppPath", placeholder: T("Elige un programa o pega su ruta", "Choose a program or paste its path"), height: 54);
        path.MaxLength = ExternalAppStore.PathLimit;
        var place = ui.Row(16);
        var field = ui.Field(T("Programa o acceso directo", "Program or shortcut"), path);
        SetWide(field);
        place.AddChild(field);
        var browse = ui.Button("ExternalAppBrowse", T("Explorar", "Browse"), "folder", height: 54);
        browse.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        browse.Pressed += () => SelectPath(path, GameSource.Windows, folder: false, "*.exe, *.lnk, *.bat, *.url", T("Programas", "Programs"));
        place.AddChild(browse);
        column.AddChild(place);
        var name = ui.Input("ExternalAppName", placeholder: T("Se toma del programa", "Taken from the program"), height: 54);
        name.MaxLength = ExternalAppStore.NameLimit;
        column.AddChild(ui.Field(T("Nombre (opcional)", "Name (optional)"), name));
        var arguments = ui.Input("ExternalAppArguments", placeholder: T("Vacío", "Empty"), height: 54);
        arguments.MaxLength = ExternalAppStore.ArgumentLimit;
        column.AddChild(ui.Field(T("Argumentos (opcional)", "Arguments (optional)"), arguments));
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "ExternalAppAddStatus");
        column.AddChild(status);
        var foot = ui.Row(16);
        column.AddChild(foot);
        foot.AddChild(PrismUi.Spring());
        var apply = ui.Button("Apply", T("Añadir", "Add"), "plus", PrismButton.Main);
        foot.AddChild(apply);
        apply.Pressed += () =>
        {
            try
            {
                long id = _database.Apps.Add(name.Text, path.Text, arguments.Text);
                window.Dialog.Hide();
                added(id);
            }
            catch (ArgumentException)
            {
                status.Text = T("Escribe la ruta completa del programa (por ejemplo C:\\Programas\\App\\app.exe).",
                    "Type the full path of the program (for example C:\\Programs\\App\\app.exe).");
            }
        };
        SetFocusRows(null, [close], [path, browse], [name], [arguments], [apply]);
        OpenFullScreenWindow(window.Dialog, browse);
    }

    /// <summary>The heading of a violet box with the button that closes it.</summary>
    private Button BoxHeading(PrismUi ui, VBoxContainer column, string title, PopupPanel dialog, Control? extra = null)
    {
        var head = ui.Row(12, "BoxHead");
        column.AddChild(head);
        head.AddChild(ui.Label(title, 32, 700, line: 42, wrap: true, name: "BoxTitle"));
        if (extra is not null)
            head.AddChild(extra);
        var close = ui.Button("Cancel", T("Cerrar", "Close"), "prism-close", height: 54);
        close.Pressed += dialog.Hide;
        head.AddChild(close);
        return close;
    }

    // --- Audio --------------------------------------------------------------------------------------------------

    private void BuildAudio(MachineView view)
    {
        var ui = view.Ui;
        float? master = null;
        try
        {
            master = _systemAudio.MasterVolume;
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            GD.Print($"System volume unavailable ({error.GetType().Name}).");
        }

        PrismSlider Volume(string name, string icon, string title, float value, Action<float> change)
        {
            var row = new PrismLine(ui, name + "Row", icon, title);
            var texts = row.TitleLabel.GetParent<Control>();
            texts.SizeFlagsHorizontal = SizeFlags.Fill;
            texts.CustomMinimumSize = ui.V(200, 0);
            var slider = new PrismSlider(ui, name, title, Math.Round(value * 100));
            row.Hold(slider);
            var number = ui.Label($"{slider.Value:0} %", 20, 700, align: HorizontalAlignment.Right);
            number.CustomMinimumSize = ui.V(76, 0);
            row.Line.AddChild(number);
            slider.ValueChanged += changed =>
            {
                change((float)changed / 100f);
                number.Text = $"{changed:0} %";
            };
            view.Content.AddChild(row);
            view.Rows.Add([slider]);
            return slider;
        }

        view.Content.AddChild(ui.Caption(T("Volumen general de Windows", "Windows volume")));
        if (master is { } level)
        {
            view.First = Volume("AudioMaster", "audio", T("General", "Overall"), level, value => _systemAudio.MasterVolume = value);
            var mute = new PrismToggle(ui, "AudioMute", T("Silenciar", "Mute"), T("Todo el sonido de Windows", "All the sound of Windows"), _systemAudio.MasterMuted, 74, 20, 18, edge: ui.EdgeLow, icon: "mute");
            mute.Toggled += muted => _systemAudio.MasterMuted = muted;
            view.Content.AddChild(mute);
            view.Rows.Add([mute]);
        }
        else
            view.Content.AddChild(ui.Note("mute", T("No hay una salida de sonido.", "There is no sound output.")));

        view.Content.AddChild(ui.Caption(T("Aplicaciones que suenan ahora", "Applications playing now")));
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
            view.Content.AddChild(ui.Note("info", T("Ninguna aplicación reproduce sonido ahora.", "No application is playing sound now.")));
        foreach (var session in sessions)
        {
            int process = session.ProcessId;
            if (session.Volume is { } volume)
            {
                Volume($"AudioApp{process}", process == OS.GetProcessId() ? "music" : "apps", session.Name, volume, value => _systemAudio.SetSessionVolume(process, value));
                continue;
            }
            var row = new PrismLine(ui, $"AudioFixed{process}", "apps", session.Name, T("Windows no deja cambiarlo desde aquí; usa su mezclador", "Windows does not let it change from here; use its mixer"));
            var open = ui.Button($"AudioMixer{process}", T("Mezclador", "Mixer"), "options", height: 48, size: 19);
            open.Pressed += () => OpenWindowsPage("mixer");
            view.Content.AddChild(row.Hold(open));
            view.Rows.Add([open]);
        }

        view.Content.AddChild(ui.Caption(T("Salida de PRISM", "PRISM output")));
        var output = new PrismLine(ui, "AudioDeviceRow", "audio", T("Dispositivo", "Device"), T("Dónde se oye PRISM", "Where PRISM is heard"));
        var devices = new PrismStepper(ui, "AudioDevice", T("Salida de PRISM", "PRISM output"), 48);
        devices.CustomMinimumSize = new Vector2(ui.Px(420), devices.CustomMinimumSize.Y);
        devices.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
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
        view.Content.AddChild(output.Hold(devices));
        view.Rows.Add([devices]);
        view.First ??= devices;

        view.Foot.AddChild(PrismUi.Spring());
        var mixer = ui.Button("AudioMixer", T("Mezclador de Windows", "Windows mixer"), "options", height: 58);
        mixer.Pressed += () => OpenWindowsPage("mixer");
        var sound = ui.Button("AudioSettings", T("Sonido en Windows", "Sound in Windows"), "settings", height: 58);
        sound.Pressed += () => OpenWindowsPage("sound");
        view.Foot.AddChild(mixer);
        view.Foot.AddChild(sound);
        view.Rows.Add([mixer, sound]);
    }

    // --- Monitor ------------------------------------------------------------------------------------------------

    private void BuildMonitor(MachineView view)
    {
        var ui = view.Ui;
        bool headless = DisplayServer.GetName() == "headless";
        int count = headless ? 1 : DisplayServer.GetScreenCount();
        int main = headless ? 0 : DisplayServer.GetPrimaryScreen(), here = headless ? 0 : GetWindow().CurrentScreen;
        int chosen = Math.Clamp(_database.GetWindowsPreferences().Monitor, -1, count - 1);
        view.Content.AddChild(ui.Label(T("PRISM se mueve al monitor que elijas y lo recuerda.", "PRISM moves to the monitor you choose and remembers it."), 20, 400, ui.Soft, 29, wrap: true));
        var stage = ui.Row(40, "MonitorStage");
        stage.Alignment = BoxContainer.AlignmentMode.Center;
        stage.SizeFlagsVertical = SizeFlags.ExpandFill;
        view.Content.AddChild(stage);
        var sizes = Enumerable.Range(0, count).Select(screen => headless ? new Vector2I(1920, 1080) : DisplayServer.ScreenGetSize(screen)).ToList();
        // The widest one measures 520; with several they shrink together until they fit.
        float scale = Math.Min(520f / sizes.Max(size => size.X), (1080f - 40 * (count - 1)) / sizes.Sum(size => size.X));
        scale = Math.Min(scale, 440f / sizes.Max(size => size.Y));
        Action<int> pick = _ => { };
        var cards = new List<(PrismCard Card, TextureRect Emblem, Label Number)>();
        for (int screen = 0; screen < count; screen++)
        {
            int index = screen;
            var place = ui.Column(14);
            place.Alignment = BoxContainer.AlignmentMode.Center;
            stage.AddChild(place);
            var size = new Vector2(Math.Max(160, sizes[screen].X * scale), Math.Max(110, sizes[screen].Y * scale));
            string title = $"Monitor {screen + 1}", about = $"{sizes[screen].X} × {sizes[screen].Y}" + (screen == here ? T(" · Aquí está PRISM", " · PRISM is here") : "");
            var card = new PrismCard($"Monitor{screen}", ui.Px(size.Y)) { AccessibilityName = $"{title}, {about}", SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            card.CustomMinimumSize = ui.V(size.X, size.Y);
            var emblem = new TextureRect { Texture = PrismBrand.Emblem, CustomMinimumSize = ui.V(110, 110), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
            var number = ui.Label((screen + 1).ToString(), 72, 700, ui.Faint, align: HorizontalAlignment.Center);
            card.Content.AddChild(emblem);
            card.Content.AddChild(number);
            card.Pressed += () => pick(index);
            place.AddChild(card);
            place.AddChild(ui.Label(title, 21, 700, line: 29, align: HorizontalAlignment.Center));
            place.AddChild(ui.Label(about, 16, 400, ui.Dim, 22, align: HorizontalAlignment.Center));
            cards.Add((card, emblem, number));
        }
        view.Rows.Add([.. cards.Select(card => card.Card)]);
        var always = new PrismToggle(ui, "MonitorMain", T("Usar siempre el principal de Windows", "Always use the Windows main monitor"), T("Aunque cambies cuál es", "Even if you change which one it is"),
            chosen < 0, 74, 20, 18, edge: ui.EdgeLow, icon: "monitor");
        always.Toggled += on => Choose(on ? -1 : main);
        view.Content.AddChild(always);
        view.Rows.Add([always]);
        var display = ui.Button("MonitorDisplaySettings", T("Pantalla en Windows", "Display in Windows"), "settings", height: 58);
        display.Pressed += () => OpenWindowsPage("display");
        var apply = ui.Button("Apply", T("Aplicar", "Apply"), "check", PrismButton.Main, 58);
        apply.Pressed += () =>
        {
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { Monitor = chosen });
            ApplyMonitor(chosen);
            view.Dialog.Hide();
        };
        view.Foot.AddChild(display);
        view.Foot.AddChild(PrismUi.Spring());
        view.Foot.AddChild(apply);
        view.Rows.Add([display, apply]);
        pick = Choose;
        Choose(chosen);
        view.First = cards[chosen < 0 ? main : chosen].Card;

        void Choose(int monitor)
        {
            chosen = monitor;
            always.Set(monitor < 0);
            for (int index = 0; index < cards.Count; index++)
            {
                bool on = index == (monitor < 0 ? main : monitor);
                ui.Paint(cards[index].Card, on ? ui.Picked : ui.Card, on ? ui.Main : ui.Edge, ui.Text, 18, 4);
                (cards[index].Emblem.Visible, cards[index].Number.Visible) = (on, !on);
            }
        }
    }

    // --- Performance: quality, frames, motion and low power, each saved at once ----------------------------------

    private void BuildPerformance(MachineView view)
    {
        var (ui, body) = (view.Ui, view.Content);
        var profile = _store.GetActiveProfile();
        DisplayPreferences Now() => _store.GetActiveProfile()?.Settings.Display ?? _display;
        // «Low power» is what holds the other two: 30 FPS and no motion.
        static bool Saving(DisplayPreferences display) => display is { Fps: 30, ReduceMotion: true };
        var chips = new List<Button>();
        Label note = null!;
        PrismToggle motion = null!, saver = null!;

        body.AddChild(ui.Caption(T("Calidad gráfica", "Graphics quality")));
        var levels = PrismGrid(ui, "GraphicsQuality", 4, 16);
        body.AddChild(levels);
        var cards = new List<(PrismCard Card, GraphicsPreset Preset, TextureRect Tick)>();
        foreach (var (preset, about) in new[]
        {
            (GraphicsPreset.Low, T("Para equipos modestos", "For modest computers")), (GraphicsPreset.Medium, T("Sombras simples", "Simple shadows")),
            (GraphicsPreset.High, T("Recomendado", "Recommended")), (GraphicsPreset.Ultra, T("Todos los efectos", "Every effect"))
        })
        {
            var card = new PrismCard($"GraphicsQuality{preset}", ui.Ph(170)) { AccessibilityName = $"{GraphicsPresetName(preset)}, {about}" };
            SetWide(card);
            card.Pad(ui, 20, 20, 20, 20);
            var stack = ui.Column(0);
            card.Content.AddChild(stack);
            var head = ui.Row(0);
            stack.AddChild(head);
            head.AddChild(new PrismLevel(ui, cards.Count + 1, 4));
            head.AddChild(PrismUi.Spring());
            var tick = ui.Icon("check", 26, ui.Main);
            tick.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            head.AddChild(tick);
            stack.AddChild(PrismUi.Spring(vertical: true));
            stack.AddChild(ui.Two(GraphicsPresetName(preset), about, 22));
            card.Pressed += () =>
            {
                // The size of the cache is not part of any level.
                SaveGraphics(GraphicsPreferences.For(preset, CurrentGraphics.CacheMb));
                Paint();
            };
            levels.AddChild(card);
            cards.Add((card, preset, tick));
        }
        view.Rows.Add([.. cards.Select(card => card.Card)]);

        body.AddChild(ui.Caption(T("Límite de fotogramas", "Frame rate limit")));
        var limits = ChipFlow(ui, "GraphicsFps");
        body.AddChild(limits);
        foreach (int limit in FrameRates)
        {
            var chip = ui.Chip($"GraphicsFps{limit}", FrameRateName(limit), false, 56, 20, 26);
            chip.Pressed += () => Save(display => display with { Fps = limit });
            limits.AddChild(chip);
            chips.Add(chip);
        }
        view.Rows.Add(chips);
        note = ui.Label("", 18, 400, ui.Dim, 26, wrap: true, name: "GraphicsFpsNote");
        body.AddChild(note);

        motion = new PrismToggle(ui, "GraphicsMotion", T("Reducir movimiento", "Reduce motion"), " ", false, 74, 20, 18, edge: ui.EdgeLow, icon: "resize");
        motion.Toggled += on => Save(display => display with { ReduceMotion = on });
        body.AddChild(motion);
        view.Rows.Add([motion]);
        saver = new PrismToggle(ui, "GraphicsLowPower", T("Bajo consumo", "Low power"), T("30 FPS y sin animaciones", "30 FPS and no animations"), false, 74, 20, 18, edge: ui.EdgeLow, icon: "sleep");
        saver.Toggled += on => Save(display => on ? display with { Fps = 30, ReduceMotion = true }
            : display with { Fps = DisplayPreferences.Default.Fps, ReduceMotion = DisplayPreferences.Default.ReduceMotion });
        body.AddChild(saver);
        view.Rows.Add([saver]);
        Paint();
        view.First = cards.FirstOrDefault(card => card.Preset == CurrentGraphics.Preset).Card ?? cards[2].Card;

        void Save(Func<DisplayPreferences, DisplayPreferences> change)
        {
            if (profile is not null)
                SaveProfileSettings(profile.Id, settings => settings with { Display = change(settings.Display) });
            Paint();
        }

        void Paint()
        {
            var display = Now();
            bool saving = Saving(display);
            foreach (var (card, preset, tick) in cards)
            {
                bool on = CurrentGraphics.Preset == preset;
                ui.Paint(card, on ? ui.Picked : ui.Card, on ? ui.Main : ui.EdgeLow, ui.Text, 18, on ? 4 : 2, 0, 0);
                tick.Visible = on;
            }
            for (int index = 0; index < chips.Count; index++)
                ui.MarkChip(chips[index], FrameRates[index] == display.Fps);
            string custom = CurrentGraphics.Preset == GraphicsPreset.Custom ? T(" Calidad: a tu medida, en Ajustes › Pantalla.", " Quality: your own, in Settings › Display.") : "";
            note.Text = (saving ? T("Lo fija Bajo consumo.", "Set by Low power.") : T("Menos fotogramas gastan menos energía.", "Fewer frames use less power.")) + custom;
            motion.Set(display.ReduceMotion);
            motion.About!.Text = saving ? T("Lo fija Bajo consumo", "Set by Low power") : T("Sin animaciones ni desplazamientos de cámara", "No animations or camera moves");
            saver.Set(saving);
        }
    }

    // --- Windows: mode, start, power plans, notifications, updates ------------------------------------------------

    private void BuildWindows(MachineView view, Control? opener)
    {
        var (ui, dialog, body) = (view.Ui, view.Dialog, view.Content);
        var preferences = _database.GetWindowsPreferences();
        var chosen = preferences.Mode;
        body.AddChild(ui.Caption(T("Modo de PRISM", "PRISM mode")));
        var modes = PrismGrid(ui, "WindowsMode", 2);
        body.AddChild(modes);
        var modeRows = new List<(PrismLine Row, LauncherMode Mode)>();
        foreach (var (mode, icon, title, about) in new[]
        {
            (LauncherMode.Desktop, "desktop", T("Escritorio", "Desktop"), T("Una aplicación más", "One more application")),
            (LauncherMode.Console, "controller", T("Consola", "Console"), T("Oculta la barra de tareas; vuelve al salir", "Hides the taskbar; it is back on exit"))
        })
        {
            var row = new PrismLine(ui, $"WindowsMode{mode}", icon, title, about, 96, 21, 54);
            row.Pressed += () =>
            {
                chosen = mode;
                foreach (var each in modeRows)
                    each.Row.Mark(each.Mode == chosen);
            };
            row.Mark(mode == chosen);
            modes.AddChild(row);
            modeRows.Add((row, mode));
        }
        view.Rows.Add([.. modeRows.Select(row => row.Row)]);
        view.First = modeRows.First(row => row.Mode == chosen).Row;
        bool startsNow = false;
        try
        {
            startsNow = _windows.StartsWithWindows();
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            GD.Print($"Start with Windows unavailable ({error.GetType().Name}).");
        }
        var autostart = new PrismToggle(ui, "WindowsAutoStart", T("Abrir al iniciar sesión", "Open when signing in"), T("PRISM se abre con Windows", "PRISM opens with Windows"), startsNow, 74, 20, 18, edge: ui.EdgeLow, icon: "play");
        body.AddChild(autostart);
        view.Rows.Add([autostart]);

        var plans = new PrismStepper(ui, "WindowsPowerPlan", T("Plan de energía", "Power plan"), 48);
        plans.CustomMinimumSize = new Vector2(ui.Px(340), plans.CustomMinimumSize.Y);
        plans.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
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
        body.AddChild(new PrismLine(ui, "WindowsPowerPlanRow", "power", T("Plan de energía", "Power plan")).Hold(plans));
        if (available.Count > 0)
            view.Rows.Add([plans]);

        body.AddChild(ui.Caption(T("Abrir en Windows", "Open in Windows")));
        var pages = ChipFlow(ui, "WindowsPages");
        var chips = new List<Control>();
        foreach (var (page, icon, text) in new[]
        {
            ("display", "monitor", T("Pantalla", "Display")), ("network", "globe", T("Conectividad", "Connectivity")), ("bluetooth", "controller", "Bluetooth"),
            ("power", "power", T("Energía", "Power")), ("notifications", "info", T("Notificaciones", "Notifications"))
        })
        {
            var chip = IconChip(ui, $"WindowsPage{page}", text, icon, false, 52);
            chip.Pressed += () => OpenWindowsPage(page);
            pages.AddChild(chip);
            chips.Add(chip);
        }
        body.AddChild(pages);
        view.Rows.Add(chips);

        body.AddChild(ui.Caption(T($"Actualizaciones · versión {LauncherVersion.Text}", $"Updates · version {LauncherVersion.Text}")));
        var automatic = new PrismToggle(ui, "UpdateAutomatic", T("Buscar e instalar solas", "Find and install on their own"), T("Se instalan al cerrar PRISM", "They install when PRISM closes"),
            preferences.CheckUpdates, 74, 20, 18, edge: ui.EdgeLow, icon: "refresh");
        body.AddChild(automatic);
        view.Rows.Add([automatic]);
        var feed = ui.Input("UpdateFeed", preferences.UpdateFeed, LauncherUpdates.OfficialFeed, 54, 18);
        feed.MaxLength = 1000;
        feed.AccessibilityName = T("Canal de actualizaciones (vacío: el oficial de PRISM)", "Update channel (empty: the official PRISM one)");
        feed.Visible = false;
        var channel = new PrismLine(ui, "UpdateFeedRow", "globe", T("Canal de actualizaciones", "Update channel"));
        var change = ui.Button("UpdateFeedChange", T("Cambiar", "Change"), "edit", height: 48, size: 19);
        void ShowChannel() => channel.About = feed.Text.Trim().Length == 0 ? T("El oficial de PRISM", "The official PRISM one") : feed.Text.Trim();
        ShowChannel();
        feed.TextChanged += _ => ShowChannel();
        change.Pressed += () =>
        {
            feed.Visible = !feed.Visible;
            if (feed.Visible)
                feed.GrabFocus();
        };
        body.AddChild(channel.Hold(change));
        view.Rows.Add([change]);
        body.AddChild(feed);
        feed.VisibilityChanged += () => view.Wire();
        view.Rows.Add([feed]);
        var note = ui.Note("info", "", "UpdateStatus");
        note.Visible = false;
        body.AddChild(note);
        var updateStatus = (Label)note.FindChild("UpdateStatus", true, false);

        var check = ui.Button("UpdateCheck", T("Buscar actualizaciones", "Check for updates"), "refresh", height: 58);
        var install = ui.Button("UpdateInstall", T("Instalar y reiniciar", "Install and restart"), "download", height: 58);
        var apply = ui.Button("Apply", T("Aplicar", "Apply"), "check", PrismButton.Main, 58);
        view.Foot.AddChild(check);
        view.Foot.AddChild(install);
        view.Foot.AddChild(PrismUi.Spring());
        view.Foot.AddChild(apply);
        view.Rows.Add([check, install, apply]);
        install.Disabled = _stagedUpdate is null;
        install.Visible = _stagedUpdate is not null;

        void Say(string text)
        {
            updateStatus.Text = text;
            note.Visible = text.Length > 0;
            Callable.From(() =>
            {
                if (IsInstanceValid(note) && note.IsVisibleInTree() && note.GetParent()?.GetParent()?.GetParent() is ScrollContainer scroll)
                    scroll.EnsureControlVisible(note);
            }).CallDeferred();
        }

        check.Pressed += async () =>
        {
            check.Disabled = true;
            Say(T("Comprobando…", "Checking…"));
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with { UpdateFeed = feed.Text.Trim() });
            string result = await CheckForUpdate(feed.Text.Trim());
            if (!IsInstanceValid(check))
                return;
            Say(result);
            check.Disabled = false;
            install.Disabled = _stagedUpdate is null;
            install.Visible = _stagedUpdate is not null;
            view.Wire();
        };
        install.Pressed += () =>
        {
            if (_stagedUpdate is { } update)
                ConfirmUpdate(update.Manifest, update.Staged, install);
        };
        apply.Pressed += () =>
        {
            _database.SaveWindowsPreferences(_database.GetWindowsPreferences() with
            {
                Mode = chosen, AutoStart = autostart.ButtonPressed, UpdateFeed = feed.Text.Trim(), CheckUpdates = automatic.ButtonPressed
            });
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
            ApplyLauncherMode(chosen);
            dialog.Hide();
        };
    }
}
