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

    private void ShowAbout(LauncherProfile active)
    {
        ClearScreen();
        _back = () => ReturnToLauncher(active);
        AddHeading(T("Acerca de Project Launcher", "About Project Launcher"));
        var version = Engine.GetVersionInfo();
        _content.AddChild(new Label
        {
            Name = "AboutVersion",
            Text = T($"Versión {LauncherVersion.Current} · Godot {version["string"].AsString()} · .NET {System.Environment.Version}",
                $"Version {LauncherVersion.Current} · Godot {version["string"].AsString()} · .NET {System.Environment.Version}")
        });
        _content.AddChild(new Label
        {
            Text = T("Launcher de videojuegos para Windows, para usar con mando, teclado y ratón. Proyecto personal, desarrollado con la ayuda de Claude Code (Anthropic) y Codex (OpenAI).",
                "A game launcher for Windows, for controller, keyboard and mouse. A personal project, built with the help of Claude Code (Anthropic) and Codex (OpenAI)."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        string? folder = NoticesFolder();
        string notices = folder is null
            ? T("No se encontraron los avisos de terceros junto al programa.", "The third-party notices were not found next to the program.")
            : File.ReadAllText(Path.Combine(folder, "THIRD_PARTY_NOTICES.md"));
        var viewer = new TextEdit
        {
            Name = "AboutNotices", Text = notices, Editable = false, WrapMode = TextEdit.LineWrappingMode.Boundary,
            CustomMinimumSize = new Vector2(0, 280), SizeFlagsVertical = SizeFlags.ExpandFill,
            AccessibilityName = T("Avisos de terceros", "Third-party notices")
        };
        _content.AddChild(viewer);
        var showNotices = AddButton(T("Avisos de terceros", "Third-party notices"), () => viewer.Text = notices);
        AddButton(T("Licencias del motor Godot", "Godot Engine licenses"), () => viewer.Text = GodotLicenses());
        if (folder is not null && Directory.Exists(Path.Combine(folder, "licenses")))
            AddButton(T("Abrir la carpeta de licencias", "Open the licenses folder"), () => OS.ShellOpen(Path.Combine(folder, "licenses")));
        AddButton(T("Volver", "Back"), () => ReturnToLauncher(active));
        showNotices.GrabFocus();
    }
}
