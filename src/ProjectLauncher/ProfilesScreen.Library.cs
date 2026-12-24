using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>The filters and view of the library screen, kept while its own screens open and close.</summary>
    private sealed record LibraryState(string Search, int Page, Action? ReturnTo, GameSource? Source, int Personal, string? Platform,
        long Collection, LibraryInstallFilter Install)
    {
        /// <summary>The quick view: 0 all, 1 recently played, 2 favourites, 3 installed (2026-12-18).</summary>
        public int View { get; init; }
        /// <summary>The order: 0 title, 1 last played, 2 time played, 3 recently added (2026-12-18).</summary>
        public int Sort { get; init; }
    }

    /// <summary>The library shows a grid of covers (default since 2026-12-18) or a list; the choice lasts the session.</summary>
    private bool _libraryGrid = true;

    /// <param name="focusSearch">The library opens on its search field.</param>
    private void ShowLibrary(LauncherProfile active, string search = "", int page = 0, Action? returnTo = null, GameSource? source = null,
        int personalFilter = 0, bool focusSearch = false) =>
        ShowLibraryScreen(active, new LibraryState(search, page, returnTo, source, personalFilter, null, 0, LibraryInstallFilter.All),
            focusSearch ? "LibrarySearch" : null);

    private string LibraryAvailability(GameEntry game) => game.Availability switch
    {
        GameAvailability.LocalFile => T("Archivo local", "Local file"),
        GameAvailability.MissingFile => T("Archivo ausente", "Missing file"),
        GameAvailability.Installed => (game.Source == GameSource.Epic ? "Epic Games" : "Steam") + T(" · Instalado", " · Installed"),
        GameAvailability.NotInstalled => (game.Source == GameSource.Epic ? "Epic Games" : "Steam") + T(" · Sin instalar", " · Not installed"),
        _ => T("Enlace guardado", "Saved link")
    };

    /// <summary>The game's title, in a violet box over the screen on show.</summary>
    private void ShowTitleEditor(GameEntry entry, Action returnToLibrary)
    {
        var (window, ui, column) = CreatePrismBox("TitleEditor", T("Editar título", "Edit title"), GetViewport().GuiGetFocusOwner(), 820, 0, heading: false);
        RetireActions(window);
        var close = BoxHeading(ui, column, T("Editar título", "Edit title"), window.Dialog);
        var title = ui.Input("TitleEditorField", entry.Title);
        title.MaxLength = 160;
        title.AccessibilityName = T("Título", "Title");
        column.AddChild(ui.Field(T("Título", "Title"), title));
        var foot = ui.Row(14);
        column.AddChild(foot);
        var status = ui.Label("", 18, 500, ui.Error, 26, wrap: true, name: "TitleEditorStatus");
        foot.AddChild(status);
        var save = ui.Button("Apply", T("Guardar", "Save"), "check", PrismButton.Main);
        foot.AddChild(save);
        save.Pressed += Save;
        title.TextSubmitted += _ => Save();
        SetFocusRows(null, [close], [title], [save]);
        OpenFullScreenWindow(window.Dialog, title);

        void Save()
        {
            try
            {
                _library.UpdateTitle(entry.Id, title.Text);
                window.Dialog.Hide();
                returnToLibrary();
            }
            catch (Exception error)
            {
                GD.PushWarning($"Title update failed ({error.GetType().Name}).");
                status.Text = T("No se pudo guardar. Escribe un título válido.", "Could not save. Enter a valid title.");
            }
        }
    }

    private void AddHeading(string text)
    {
        var heading = new Label { Text = text };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        _content.AddChild(heading);
    }

    private LineEdit AddTextField(string caption, string value = "", int maxLength = 0, VBoxContainer? parent = null)
    {
        parent ??= _content;
        parent.AddChild(new Label { Text = caption });
        var row = new HBoxContainer();
        var field = new LineEdit
        {
            Text = value, MaxLength = maxLength, PlaceholderText = caption, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        row.AddChild(field);
        parent.AddChild(row);
        return field;
    }

    /// <summary>Shows or hides a field made by <see cref="AddTextField"/> together with its caption.</summary>
    private static void SetFieldVisible(LineEdit field, bool visible)
    {
        if (field.GetParent() is not Control row)
            return;
        row.Visible = visible;
        if (row.GetIndex() > 0 && row.GetParent()?.GetChild(row.GetIndex() - 1) is Label caption)
            caption.Visible = visible;
    }

    /// <summary>R18: the launcher's own file browser, in place of Godot's file dialog (P-R12-01).</summary>
    private void SelectPath(LineEdit location, GameSource source, bool folder, string? filter = null, string? filterName = null)
    {
        var extensions = new List<string>(FileBrowsing.FromFilter(filter));
        if (source == GameSource.Windows && filter is null)
            extensions.AddRange([".exe", ".lnk"]);
        string typed = location.Text.Trim().Trim('"');
        string? start = Directory.Exists(typed) ? typed : typed.Length > 0 && Path.GetDirectoryName(typed) is { } parent && Directory.Exists(parent) ? parent : null;
        string title = folder ? T("Elegir una carpeta", "Choose a folder")
            : filterName is { Length: > 0 } ? T($"Elegir: {filterName}", $"Choose: {filterName}")
            : source == GameSource.Windows ? T("Elegir un ejecutable o acceso directo", "Choose an executable or shortcut") : T("Elegir un archivo", "Choose a file");
        ShowFileBrowser("PathBrowser", title, location, folder ? FileBrowserMode.OpenFolder : FileBrowserMode.OpenFile, extensions, start, null,
            path => location.Text = path);
    }
}
