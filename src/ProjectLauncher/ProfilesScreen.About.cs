using System.Text;
using Godot;
using ProjectLauncher.Core;

/// <summary>F12-09: version, credits and third-party notices, and the engine's license texts for packaging.</summary>
public partial class ProfilesScreen
{
    /// <summary>
    /// Where the notices are: next to the executable in the portable build and the installation, or at the root of
    /// the repository when running from the editor.
    /// </summary>
    private static string? NoticesFolder()
    {
        foreach (string folder in new[]
        {
            Path.GetDirectoryName(OS.GetExecutablePath()) ?? "",
            Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", ".."))
        })
        {
            if (File.Exists(Path.Combine(folder, "THIRD_PARTY_NOTICES.md")))
                return folder;
        }
        return null;
    }

    /// <summary>Godot's license, its components and their license texts, as the engine itself reports them.</summary>
    private static string GodotLicenses()
    {
        var text = new StringBuilder();
        var version = Engine.GetVersionInfo();
        text.AppendLine($"Godot Engine {version["string"].AsString()}").AppendLine().AppendLine(Engine.GetLicenseText()).AppendLine();
        text.AppendLine("Third-party components of Godot Engine").AppendLine("======================================").AppendLine();
        foreach (var component in Engine.GetCopyrightInfo())
        {
            text.AppendLine(component["name"].AsString());
            foreach (var part in component["parts"].AsGodotArray<Godot.Collections.Dictionary>())
            {
                foreach (string copyright in part["copyright"].AsStringArray())
                    text.AppendLine($"  © {copyright}");
                text.AppendLine($"  License: {part["license"].AsString()}");
            }
            text.AppendLine();
        }
        text.AppendLine("License texts").AppendLine("=============").AppendLine();
        foreach (var (name, body) in Engine.GetLicenseInfo())
            text.AppendLine($"--- {name.AsString()} ---").AppendLine(body.AsString()).AppendLine();
        return text.ToString();
    }

    private static bool WriteGodotLicenses(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, GodotLicenses(), new UTF8Encoding(false));
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Could not write the engine licenses ({error.GetType().Name}).");
            return false;
        }
    }

    /// <summary>One component of the notices: its name, its version and license as they read, and where its text is.</summary>
    private sealed record NoticeEntry(string Name, string Version, string License, string[] Files, string Source);

    /// <summary>The tables of the notices file: what the program includes, and what it downloads on request.</summary>
    private static (List<NoticeEntry> Bundled, List<NoticeEntry> Optional) ReadNotices(string text, bool english)
    {
        var tables = new List<List<NoticeEntry>> { new(), new() };
        int table = -1;
        // Each cell has both languages, «Spanish · English», when they differ.
        string Pick(string cell)
        {
            cell = System.Text.RegularExpressions.Regex.Replace(cell, @"\[([^\]]+)\]\([^)]*\)", "$1").Replace("`", "").Trim('<', '>', ' ');
            var halves = cell.Split(" · ", 2);
            return halves.Length == 2 ? halves[english ? 1 : 0].Trim() : cell.Trim();
        }
        foreach (string line in text.Split('\n').Select(line => line.Trim()))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
                table = line.StartsWith("## Incluidos", StringComparison.Ordinal) ? 0 : line.StartsWith("## Descargados", StringComparison.Ordinal) ? 1 : -1;
            if (table < 0 || !line.StartsWith('|') || line.StartsWith("| ---", StringComparison.Ordinal) || line.StartsWith("| Componente", StringComparison.Ordinal))
                continue;
            var cells = line.Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
            var files = System.Text.RegularExpressions.Regex.Matches(line, @"`(licenses/[^`]+)`").Select(match => match.Groups[1].Value).ToArray();
            if (table == 0 && cells.Length >= 4)
                tables[0].Add(new(Pick(cells[0]), Pick(cells[1]), Pick(cells[2]), files, ""));
            else if (table == 1 && cells.Length >= 3)
                tables[1].Add(new(Pick(cells[0]), "", Pick(cells[1]), files, Pick(cells[2])));
        }
        return (tables[0], tables[1]);
    }

    /// <summary>Settings › About (look «Presentación» of the canvas approved 2026-12-24).</summary>
    private void ShowAbout(LauncherProfile active)
    {
        var (ui, board) = BeginPrism("AboutScreen", () => ReturnToLauncher(active), active: active, hintBottom: 26);
        var page = LayPrismBoard(ui, board, T("Acerca de", "About"), "", "About");
        var version = Engine.GetVersionInfo();
        var middle = ui.Column(16, "AboutPresentation");
        middle.Alignment = BoxContainer.AlignmentMode.Center;
        middle.SizeFlagsVertical = SizeFlags.ExpandFill;
        page.Main.AddChild(middle);
        middle.AddChild(new TextureRect { Texture = PrismBrand.Emblem, CustomMinimumSize = ui.V(300, 300), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        var word = ui.Label("PRISM", 68, 700, align: HorizontalAlignment.Center);
        word.AddThemeFontOverride("font", PrismUi.Face(700, 0, 0, ui.Pi(14)));
        middle.AddChild(word);
        middle.AddChild(ui.Label(T("Launcher de videojuegos para Windows, para usar con mando, teclado y ratón.", "A game launcher for Windows, for controller, keyboard and mouse."), 22, 400, ui.Soft, 32, wrap: true, align: HorizontalAlignment.Center));
        var versions = ui.Row(8, "AboutVersions");
        versions.Alignment = BoxContainer.AlignmentMode.Center;
        middle.AddChild(versions);
        foreach (var (name, text, on) in new[] { ("AboutVersion", T($"Versión {LauncherVersion.Current}", $"Version {LauncherVersion.Current}"), true),
            ("AboutGodot", $"Godot {version["major"]}.{version["minor"]}", false), ("AboutDotnet", $".NET {System.Environment.Version}", false) })
        {
            var tag = ui.Panel(on ? ui.Main : ui.Card, 12, 2, on ? ui.Main : ui.Edge, 16, 8);
            tag.AddChild(ui.Label(text, 17, on ? 700 : 500, on ? ui.Ink : ui.Text, name: name));
            versions.AddChild(tag);
        }
        middle.AddChild(ui.Label(T("Proyecto personal, desarrollado con la ayuda de Claude Code (Anthropic) y Codex (OpenAI).",
            "A personal project, built with the help of Claude Code (Anthropic) and Codex (OpenAI)."), 18, 400, ui.Dim, 26, wrap: true, align: HorizontalAlignment.Center));

        string? folder = NoticesFolder();
        var cards = ui.Row(16, "AboutCards");
        page.Main.AddChild(cards);
        PrismLine Card(string name, string icon, string title, string about, Action pressed)
        {
            var card = new PrismLine(ui, name, icon, title, about, 124, 22, 64);
            card.Line.AddChild(ui.Icon("chevron", 26, ui.Main));
            card.CustomMinimumSize = ui.V(200, 124);
            card.Pressed += pressed;
            cards.AddChild(card);
            return card;
        }
        PrismLine notices = null!, godot = null!;
        notices = Card("AboutNoticesOpen", "document", T("Avisos de terceros", "Third-party notices"), T("Los componentes que usa PRISM", "The components PRISM uses"), () => ShowNotices(folder, notices));
        godot = Card("AboutGodotOpen", "layers", T("Licencias de Godot", "Godot licenses"), T("El motor y sus partes", "The engine and its parts"),
            () => ShowLicense(T("Licencias de Godot", "Godot licenses"), GodotLicenses(), godot));
        List<Control> all = [notices, godot];
        if (folder is not null && Directory.Exists(Path.Combine(folder, "licenses")))
            all.Add(Card("AboutFolder", "folder", T("Carpeta de licencias", "Licenses folder"), T("Los textos completos", "The full texts"), () => OS.ShellOpen(Path.Combine(folder, "licenses"))));
        var back = ui.Back_("AboutBack", T("Volver", "Back"));
        back.Pressed += () => ReturnToLauncher(active);
        page.Foot.AddChild(back);
        SetFocusRows(null, all, [back]);
        notices.GrabFocus();
        RefreshInputHints();
    }

    private void ShowNotices(string? folder, Control opener)
    {
        string title = T("Avisos de terceros", "Third-party notices");
        var (window, ui, column) = CreatePrismBox("AboutNotices", title, opener, 1080, 850, heading: false);
        RetireActions(window);
        column.AddThemeConstantOverride("separation", ui.Pi(20));
        var close = BoxHeading(ui, column, title, window.Dialog);
        string text = folder is null ? "" : File.ReadAllText(Path.Combine(folder, "THIRD_PARTY_NOTICES.md"));
        var (bundled, optional) = ReadNotices(text, _language == LauncherLanguage.English);
        if (bundled.Count == 0)
        {
            column.AddChild(ui.Note("warning", T("No se encontraron los avisos de terceros junto al programa.", "The third-party notices were not found next to the program.")));
            SetFocusCycle([close]);
            OpenFullScreenWindow(window.Dialog, close);
            return;
        }
        var tabs = ui.Row(8);
        column.AddChild(tabs);
        Button[] chips = [ui.Chip("AboutBundled", T("Incluidos", "Included"), true, 44), ui.Chip("AboutOptional", T("Descargas opcionales", "Optional downloads"), false, 44), ui.Chip("AboutWhole", T("Texto completo", "Full text"), false, 44)];
        foreach (var chip in chips)
            tabs.AddChild(chip);
        var scroll = ui.Scroll("AboutNoticesScroll");
        column.AddChild(ScrollRoom(ui, scroll));
        var list = ui.Column(10, "AboutNoticesList");
        var inset = ui.Inset(list, 6, 6, 6, 6);
        SetWide(inset);
        scroll.AddChild(inset);
        chips[0].Pressed += () => Fill(0);
        chips[1].Pressed += () => Fill(1);
        chips[2].Pressed += () => ShowLicense(title, text, chips[2]);
        var first = Fill(0);
        OpenFullScreenWindow(window.Dialog, first);

        Control Fill(int which)
        {
            ui.MarkChip(chips[0], which == 0);
            ui.MarkChip(chips[1], which == 1);
            Empty(list);
            var rows = new List<Control>();
            foreach (var entry in which == 0 ? bundled : optional)
            {
                var row = new PrismLine(ui, "AboutNotice" + rows.Count, "document", entry.Name, which == 0 ? entry.Version.Length > 0 && char.IsDigit(entry.Version[0]) ? T($"Versión {entry.Version}", $"Version {entry.Version}") : entry.Version : entry.Source);
                row.TooltipText = $"{entry.Name}\n{entry.License}";
                string brief = entry.License.Split([';', '('], 2)[0].Trim();
                var tag = ui.Panel(ui.Window, 12, 2, ui.Edge, 14, 8);
                tag.AddChild(ui.Label(brief.Length > 34 ? brief[..33] + "…" : brief, 17, 500));
                tag.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                row.Line.AddChild(tag);
                row.Line.AddChild(ui.Icon("chevron", 22, ui.Main));
                row.Pressed += () =>
                {
                    var body = new StringBuilder(entry.Name).AppendLine().AppendLine(entry.License).AppendLine(entry.Source);
                    foreach (string file in entry.Files.Select(file => Path.Combine(folder!, file)).Where(File.Exists))
                        body.AppendLine().AppendLine(File.ReadAllText(file));
                    ShowLicense(entry.Name, body.ToString(), row);
                };
                list.AddChild(row);
                rows.Add(row);
            }
            scroll.ScrollVertical = 0;
            SetFocusRows(null, [[close], chips, .. rows.Select(row => (IReadOnlyList<Control>)[row])]);
            return rows.FirstOrDefault() ?? chips[which];
        }
    }

    /// <summary>A long text to read, with its own scroll.</summary>
    private void ShowLicense(string title, string text, Control opener)
    {
        var (window, ui, column) = CreatePrismBox("AboutLicense", title, opener, 1080, 850, heading: false);
        RetireActions(window);
        column.AddThemeConstantOverride("separation", ui.Pi(20));
        var close = BoxHeading(ui, column, title, window.Dialog);
        var viewer = new TextEdit { Name = "AboutText", Text = text, Editable = false, WrapMode = TextEdit.LineWrappingMode.Boundary, SizeFlagsVertical = SizeFlags.ExpandFill, AccessibilityName = title };
        ui.Style(viewer, 17);
        foreach (string state in new[] { "normal", "read_only" })
            viewer.AddThemeStyleboxOverride(state, ui.Box(ui.Well, 14, 0, null, 20, 16));
        viewer.AddThemeStyleboxOverride("focus", ui.Ring(14));
        viewer.AddThemeColorOverride("font_readonly_color", ui.Dim);
        ui.StyleBar(viewer.GetVScrollBar());
        // Up and down read on; at the top, up goes back to the button that closes it.
        viewer.GuiInput += input =>
        {
            int step = input.IsActionPressed("ui_down", true) ? 1 : input.IsActionPressed("ui_up", true) ? -1 : 0;
            if (step == 0)
                return;
            viewer.AcceptEvent();
            if (step < 0 && viewer.ScrollVertical <= 0)
                close.GrabFocus();
            else
                viewer.ScrollVertical += step * 4;
        };
        column.AddChild(viewer);
        SetFocusRows(null, [close], [viewer]);
        OpenFullScreenWindow(window.Dialog, viewer);
    }
}
