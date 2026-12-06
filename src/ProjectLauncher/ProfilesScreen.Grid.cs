using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    private VBoxContainer? _gridBrowser;
    private bool _interfaceShortcut;
    private Action<Control?>? _openGridOptions;

    private void ShowStartupInterface(LauncherProfile profile)
    {
        if (profile.Settings.StartupInterface == LauncherInterface.Grid)
            ShowGrid(profile);
        else
            ShowProfiles(profile);
    }

    private void ShowInterfaceSelector(LauncherProfile profile, Control? opener)
    {
        var (dialog, body, open, cancel) = CreatePreferencesDialog("InterfaceSelector",
            T("Cambiar de interfaz", "Switch interface"), opener);
        open.Text = T("Abrir", "Open");
        var choices = new OptionButton();
        foreach (var choice in Interfaces.Where(choice => profile.Settings.Interfaces.HasFlag(choice)))
        {
            bool available = choice == LauncherInterface.Grid;
            choices.AddItem(InterfaceName(choice) + (available ? "" : T(" · Pendiente", " · Pending")), (int)choice);
            choices.SetItemDisabled(choices.ItemCount - 1, !available);
            if (available)
                choices.Select(choices.ItemCount - 1);
        }
        bool canOpen = profile.Settings.Interfaces.HasFlag(LauncherInterface.Grid);
        open.Disabled = choices.Disabled = !canOpen;
        body.AddChild(choices);
        open.Pressed += () =>
        {
            dialog.Hide();
            ShowGrid(profile);
        };
        SetPreferencesFocus(open, cancel, choices);
        OpenPreferencesDialog(dialog, new Vector2I(450, 240), canOpen ? choices : cancel);
    }

    private void ShowGrid(LauncherProfile active, int page = 0, long selected = 0)
    {
        _language = active.Settings.Language;
        ApplyAppearance(active.Settings.Display);
        ClearScreen();
        _back = () => ShowProfiles(active);
        _interfaceShortcut = true;
        _form.Hide();
        var browser = new VBoxContainer { Name = "GridBrowser" };
        _gridBrowser = browser;
        AddChild(browser);
        RefreshFormSize();

        var tools = new HBoxContainer();
        var heading = new Label { Text = InterfaceName(LauncherInterface.Grid), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeFontSizeOverride("font_size", HeadingSize);
        tools.AddChild(heading);
        var choose = new Button { Text = T("Opciones", "Options") };
        choose.Pressed += () => _openGridOptions?.Invoke(choose);
        tools.AddChild(choose);
        var library = new Button { Text = T("Biblioteca", "Library") };
        library.Pressed += () => ShowLibrary(active);
        tools.AddChild(library);
        var menu = new Button { Text = T("Menú", "Menu") };
        menu.Pressed += () => ShowProfiles(active);
        tools.AddChild(menu);
        browser.AddChild(tools);

        var firstFocus = BuildGrid(browser, active, preview: false, page, selected);
        (firstFocus ?? library).GrabFocus();
        if (!_store.HasCompletedTutorial(active.Id, LauncherInterface.Grid))
        {
            Callable.From(() =>
            {
                if (_gridBrowser == browser)
                    ShowGridTutorial(active, firstFocus ?? library);
            }).CallDeferred();
        }
    }

    private void ShowGridTutorial(LauncherProfile active, Control opener)
    {
        var (dialog, body, finish, later) = CreatePreferencesDialog("GridTutorial",
            T("Primer uso de Cuadrícula", "Getting started with Grid"), opener);
        body.AddChild(new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text = T("Muévete entre los juegos para ver su presentación y confirma para abrir la ficha. Opciones permite cambiar de página, ajustar la vista o acceder al selector. Usa Biblioteca para importar juegos.",
                "Move between games to see their presentation and confirm to open the game details. Options lets you change pages, adjust the view or open the interface selector. Use Library to import games.")
        });
        later.Text = T("Más tarde", "Later");
        finish.Text = T("Entendido", "Got it");
        finish.Pressed += () =>
        {
            _store.CompleteTutorial(active.Id, LauncherInterface.Grid);
            dialog.Hide();
        };
        SetPreferencesFocus(finish, later);
        OpenPreferencesDialog(dialog, new Vector2I(500, 270), finish);
    }

    private void ShowGridPreview(LauncherProfile? profile, DisplayPreferences display, Button opener)
    {
        var (dialog, body, close, cancel) = CreatePreferencesDialog("GridPreview",
            T("Vista previa de Cuadrícula", "Grid preview"), opener);
        dialog.Theme = AppearanceTheme(display);
        var browser = new VBoxContainer { CustomMinimumSize = new Vector2(0, Mathf.Clamp(GetWindow().Size.Y - 150, 174, 440)) };
        body.AddChild(browser);
        Control? firstFocus = BuildGrid(browser, profile, preview: true);
        cancel.Hide();
        close.Text = T("Cerrar", "Close");
        close.Pressed += dialog.Hide;
        OpenPreferencesDialog(dialog, new Vector2I(860, 570), firstFocus ?? close);
    }

    private Control? BuildGrid(VBoxContainer browser, LauncherProfile? profile, bool preview, int page = 0, long selected = 0)
    {
        GamePage results = _library.ListPage(page: page);
        bool samples = preview && results.Entries.Count == 0;
        IReadOnlyList<GameEntry> entries = samples
            ? [new(0, GameSource.Windows, "", T("Carrera nocturna", "Night race"), "Windows", ""),
                new(0, GameSource.Rom, "", T("Órbita lejana", "Distant orbit"), T("Consola", "Console"), ""),
                new(0, GameSource.Windows, "", T("Bosque de niebla", "Forest of mist"), "Windows", "")]
            : results.Entries;

        var split = new VSplitContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        browser.AddChild(split);
        var presentation = new PanelContainer { Name = "GridPresentation", SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true };
        split.AddChild(presentation);
        var artwork = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(0.48f, 0.48f, 0.48f)
        };
        presentation.AddChild(artwork);
        var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        inset.AddThemeConstantOverride("margin_left", 20);
        inset.AddThemeConstantOverride("margin_right", 20);
        presentation.AddChild(inset);
        var details = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
        inset.AddChild(details);
        var logo = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0, 48), Visible = false, MouseFilter = MouseFilterEnum.Ignore
        };
        details.AddChild(logo);
        var title = new Label { Name = "GridSelectionTitle", HorizontalAlignment = HorizontalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        title.AddThemeFontSizeOverride("font_size", HeadingSize);
        details.AddChild(title);
        var caption = new Label { HorizontalAlignment = HorizontalAlignment.Center, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        details.AddChild(caption);

        var tiles = new ItemList
        {
            Name = "GridTiles", MaxColumns = 0, SameColumnWidth = true, FixedColumnWidth = 114,
            FixedIconSize = new Vector2I(96, 96), IconMode = ItemList.IconModeEnum.Top,
            MaxTextLines = 2, SizeFlagsVertical = SizeFlags.ExpandFill, Visible = entries.Count > 0
        };
        split.AddChild(tiles);
        var empty = new Label { Text = T("Importa juegos desde Biblioteca.", "Import games from Library."), Visible = entries.Count == 0 };
        browser.AddChild(empty);
        var bar = new HBoxContainer();
        browser.AddChild(bar);
        var show = new Button { Text = T("Ocultar presentación", "Hide presentation"), Visible = entries.Count > 0 };
        show.Pressed += TogglePresentation;
        bar.AddChild(show);
        if (!preview)
        {
            var previous = new Button { Text = T("Anterior", "Previous"), Disabled = page == 0, Visible = entries.Count > 0 };
            var next = new Button { Text = T("Siguiente", "Next"), Disabled = !results.HasMore, Visible = entries.Count > 0 };
            previous.Pressed += () => ShowGrid(profile!, page - 1);
            next.Pressed += () => ShowGrid(profile!, page + 1);
            bar.AddChild(previous);
            if (entries.Count > 0)
                bar.AddChild(new Label { Text = (page + 1).ToString() });
            bar.AddChild(next);
        }

        using var tileFill = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        tileFill.Fill(new Color(0.20f, 0.32f, 0.44f));
        using var fallback = ImageTexture.CreateFromImage(tileFill);
        foreach (var game in entries)
        {
            using var icon = Art(game, ResourceKind.Icon);
            tiles.AddItem(game.Title, icon ?? fallback);
        }
        tiles.ItemSelected += RenderSelection;
        if (entries.Count > 0)
        {
            int index = Math.Max(0, Array.FindIndex(entries.ToArray(), entry => entry.Id == selected));
            tiles.Select(index);
            tiles.EnsureCurrentIsVisible();
            RenderSelection(index);
        }
        else
            title.Text = T("Biblioteca vacía", "Library is empty");

        if (!preview)
        {
            _openGridOptions = opener =>
            {
                var actions = new List<(string Text, Action Run)>();
                if (entries.Count > 0)
                    actions.Add((show.Text, TogglePresentation));
                if (presentation.Visible && entries.Count > 0)
                {
                    actions.Add((T("Ampliar presentación", "Enlarge presentation"), () => AdjustSplit(1)));
                    actions.Add((T("Ampliar cuadrícula", "Enlarge grid"), () => AdjustSplit(-1)));
                }
                if (page > 0)
                    actions.Add((T("Página anterior", "Previous page"), () => ShowGrid(profile!, page - 1)));
                if (results.HasMore)
                    actions.Add((T("Página siguiente", "Next page"), () => ShowGrid(profile!, page + 1)));
                actions.Add((T("Cambiar de interfaz", "Switch interface"), () => ShowInterfaceSelector(profile!, opener)));
                actions.Add((T("Biblioteca de juegos", "Game library"), () => ShowLibrary(profile!)));
                ShowGridOptions(opener, actions);
            };
            tiles.ItemActivated += index =>
            {
                var game = entries[(int)index];
                ShowMetadata(profile!, game, "", () => ShowGrid(profile!, page, game.Id));
            };
        }
        return entries.Count > 0 ? tiles : null;

        void TogglePresentation()
        {
            presentation.Visible = !presentation.Visible;
            show.Text = presentation.Visible ? T("Ocultar presentación", "Hide presentation") : T("Mostrar presentación", "Show presentation");
        }

        void AdjustSplit(int direction)
        {
            split.SplitOffset += direction * Math.Max(32, (int)split.Size.Y / 8);
            split.ClampSplitOffset();
        }

        void RenderSelection(long index)
        {
            var game = entries[(int)index];
            title.Text = game.Title;
            caption.Text = samples ? T("Juego de ejemplo", "Sample game") : game.Edition.Length == 0
                ? game.Platform : $"{game.Platform} · {game.Edition}";
            using var background = Art(game, ResourceKind.Background);
            using var logoArt = Art(game, ResourceKind.Logo);
            artwork.Texture = background;
            logo.Texture = logoArt;
            logo.Visible = logoArt is not null;
        }

        ImageTexture? Art(GameEntry game, ResourceKind kind) => samples ||
            (profile is not null && !profile.Settings.Resources.Allows(LauncherInterface.Grid, kind)) ? null : LoadGridArt(game.Id, kind);
    }

    private void ShowGridOptions(Control? opener, IReadOnlyList<(string Text, Action Run)> actions)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("GridOptions", T("Opciones de Cuadrícula", "Grid options"), opener);
        var options = new OptionButton();
        foreach (var action in actions)
            options.AddItem(action.Text);
        options.Select(0);
        body.AddChild(options);
        apply.Pressed += () =>
        {
            var action = actions[options.Selected].Run;
            dialog.Hide();
            action();
        };
        SetPreferencesFocus(apply, cancel, options);
        OpenPreferencesDialog(dialog, new Vector2I(460, 240), options);
    }

    private ImageTexture? LoadGridArt(long game, ResourceKind kind)
    {
        try
        {
            if (_database.Resources.ReadPresentationImage(game, kind) is not { } stored)
                return null;
            using var image = new Image();
            Error decoded = stored.Extension switch
            {
                ".png" => image.LoadPngFromBuffer(stored.Bytes),
                ".webp" => image.LoadWebpFromBuffer(stored.Bytes),
                ".bmp" => image.LoadBmpFromBuffer(stored.Bytes),
                _ => image.LoadJpgFromBuffer(stored.Bytes)
            };
            if (decoded != Error.Ok || image.IsEmpty())
                return null;
            int limit = kind == ResourceKind.Icon ? 192 : 1920;
            int longest = Math.Max(image.GetWidth(), image.GetHeight());
            if (longest > limit)
                image.Resize(Math.Max(1, image.GetWidth() * limit / longest), Math.Max(1, image.GetHeight() * limit / longest), Image.Interpolation.Bilinear);
            return ImageTexture.CreateFromImage(image);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
