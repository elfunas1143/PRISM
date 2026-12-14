using Godot;
using ProjectLauncher.Core;

/// <summary>
/// User's instruction (2026-12-14): the screens that were a narrow column of grey buttons (manual import, batch
/// metadata, video and soundtrack searches and pickers, a game's videos) are full-window pages in the PS5-inspired
/// style of Statistics: a header with an icon, the title and a caption, a main column, a card on the right with the
/// selection's details, and pill buttons with icons (the main action in the accent colour).
/// </summary>
public partial class ProfilesScreen
{
    private sealed record UniversalPage(VBoxContainer Root, HBoxContainer HeaderEnd, VBoxContainer Main, VBoxContainer Side, HFlowContainer Actions,
        Label Title, Label Caption, Func<float, int> Px);

    /// <param name="side">Whether the page has the card on the right.</param>
    private UniversalPage BeginUniversalPage(string name, string icon, string title, string caption = "", bool side = true)
    {
        var browser = BeginPageShell(name);
        browser.Theme = LauncherStyles.UniversalTheme(Theme, _display.HighContrast);
        int font = Math.Max(16, Theme?.DefaultFontSize ?? 16);
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);

        var margin = new MarginContainer { Name = name + "Margin", SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var (edge, value) in new[] { ("left", 56), ("right", 56), ("top", 34), ("bottom", 60) })
            margin.AddThemeConstantOverride($"margin_{edge}", Px(value));
        browser.AddChild(margin);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Px(18));
        margin.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", Px(14));
        column.AddChild(header);
        var badge = new PanelContainer { CustomMinimumSize = new Vector2(Px(52), Px(52)), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        badge.AddThemeStyleboxOverride("panel", PageBox(new Color(_style.Selection, 0.22f), 14, 0));
        badge.AddChild(new TextureRect
        {
            Texture = UniversalIcons.Get(UniversalIcons.Has(icon) ? icon : "apps", Px(28)), StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            CustomMinimumSize = new Vector2(Px(52), Px(52))
        });
        header.AddChild(badge);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        titles.AddThemeConstantOverride("separation", 0);
        header.AddChild(titles);
        var heading = new Label { Name = name + "Heading", Text = title, ThemeTypeVariation = "UniversalHeader", TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        heading.AddThemeFontSizeOverride("font_size", Px(32));
        titles.AddChild(heading);
        var subtitle = new Label { Name = name + "Caption", Text = caption, ThemeTypeVariation = "UniversalCaption", Visible = caption.Length > 0,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        titles.AddChild(subtitle);
        var headerEnd = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        headerEnd.AddThemeConstantOverride("separation", Px(10));
        header.AddChild(headerEnd);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", Px(32));
        column.AddChild(body);
        var main = new VBoxContainer { Name = name + "Main", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.6f };
        main.AddThemeConstantOverride("separation", Px(12));
        body.AddChild(main);
        var card = new PanelContainer { Name = name + "Card", SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = side };
        card.AddThemeStyleboxOverride("panel", PageBox(new Color(1, 1, 1, _display.HighContrast ? 0 : 0.045f), 20, Px(20),
            _display.HighContrast ? Colors.Yellow : new Color(1, 1, 1, 0.08f)));
        body.AddChild(card);
        var sideColumn = new VBoxContainer { Name = name + "Side" };
        sideColumn.AddThemeConstantOverride("separation", Px(10));
        card.AddChild(sideColumn);

        var actions = new HFlowContainer { Name = name + "Actions" };
        actions.AddThemeConstantOverride("h_separation", Px(10));
        actions.AddThemeConstantOverride("v_separation", Px(10));
        column.AddChild(actions);
        return new UniversalPage(browser, headerEnd, main, sideColumn, actions, heading, subtitle, Px);
    }

    /// <summary>The full-window shell of a page, like an interface's, also when no profile is active.</summary>
    private VBoxContainer BeginPageShell(string name)
    {
        if (_store.GetActiveProfile() is { } active)
        {
            // BeginInterface keeps the way back of Settings; the page sets its own Back afterwards.
            var returnTo = _settingsReturn;
            var exit = _settingsExit;
            var view = _settingsView;
            var browser = BeginInterface(FreshProfile(active), name, null, StyleScope.Universal);
            _settingsReturn = returnTo;
            _settingsExit = exit;
            _settingsView = view;
            return browser;
        }
        ClearScreen();
        _style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        _form.Hide();
        var shell = new VBoxContainer { Name = name, ClipContents = true };
        var background = _style.Background;
        shell.Draw += () => shell.DrawRect(new Rect2(Vector2.Zero, shell.Size), background);
        _interfaceBrowser = shell;
        AddChild(shell);
        RefreshFormSize();
        RefreshInputHints();
        return shell;
    }

    private StyleBoxFlat PageBox(Color color, int radius, int margin, Color? border = null)
    {
        var box = new StyleBoxFlat { BgColor = color, BorderColor = border ?? Colors.Transparent, AntiAliasing = true };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(border is null ? 0 : _display.HighContrast ? 2 : 1);
        box.ContentMarginLeft = box.ContentMarginRight = box.ContentMarginTop = box.ContentMarginBottom = margin;
        return box;
    }

    /// <summary>A pill with an icon; the primary one wears the accent colour.</summary>
    private Button PageButton(UniversalPage page, Container parent, string name, string icon, string text, Action pressed, bool primary = false)
    {
        var button = new Button
        {
            Name = name, Text = text, Icon = UniversalIcons.Has(icon) ? UniversalIcons.Get(icon, page.Px(20)) : null,
            CustomMinimumSize = new Vector2(0, page.Px(42)), ExpandIcon = false
        };
        if (primary && !_display.HighContrast)
        {
            int padding = Math.Max(4, page.Px(16) / 4) + 2;
            button.AddThemeStyleboxOverride("normal", Padded(PageBox(_style.Selection.Darkened(0.1f), 22, 0), padding));
            button.AddThemeStyleboxOverride("hover", Padded(PageBox(_style.Selection, 22, 0), padding));
            button.AddThemeStyleboxOverride("disabled", Padded(PageBox(new Color(_style.Selection, 0.25f), 22, 0), padding));
        }
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;

        static StyleBoxFlat Padded(StyleBoxFlat box, int padding)
        {
            box.ContentMarginLeft = box.ContentMarginRight = padding * 2;
            box.ContentMarginTop = box.ContentMarginBottom = padding;
            return box;
        }
    }

    /// <summary>A game's name and platform, for a page's caption.</summary>
    private static string GameCaption(GameEntry game) => game.Platform.Trim().Length > 0 ? $"{game.Title} · {game.Platform.Trim()}" : game.Title;

    /// <summary>A small section title inside a page.</summary>
    private static Label PageSection(UniversalPage page, Container parent, string text)
    {
        var label = new Label { Text = text, ThemeTypeVariation = "UniversalHeader" };
        label.AddThemeFontSizeOverride("font_size", page.Px(20));
        parent.AddChild(label);
        return label;
    }

    /// <summary>A muted line of text (a status or a hint) that wraps.</summary>
    private static Label PageNote(Container parent, string name, string text = "")
    {
        var label = new Label { Name = name, Text = text, ThemeTypeVariation = "UniversalCaption", AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(120, 0) };
        parent.AddChild(label);
        return label;
    }

    /// <summary>A search or filter field with its on-screen keyboard button, in a row of its own.</summary>
    private LineEdit PageField(UniversalPage page, Container parent, string name, string placeholder, string text = "", int maxLength = 0, string? icon = "search")
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", page.Px(10));
        parent.AddChild(row);
        var field = new LineEdit
        {
            Name = name, Text = text, MaxLength = maxLength, PlaceholderText = placeholder, AccessibilityName = placeholder,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, page.Px(42)),
            RightIcon = icon is null ? null : UniversalIcons.Get(icon, page.Px(18))
        };
        row.AddChild(field);
        var keyboard = TextEntry.KeyboardButton(field, () => _language == LauncherLanguage.Spanish);
        keyboard.CustomMinimumSize = new Vector2(0, page.Px(42));
        row.AddChild(keyboard);
        return field;
    }

    /// <summary>
    /// A form field: a caption above and the field with its keyboard button below. <see cref="SetFieldVisible"/> shows
    /// or hides both.
    /// </summary>
    private LineEdit PageFormField(UniversalPage page, Container parent, string name, string caption, string placeholder = "", string text = "", int maxLength = 0)
    {
        parent.AddChild(new Label { Text = caption, ThemeTypeVariation = "UniversalCaption" });
        var field = PageField(page, parent, name, placeholder.Length > 0 ? placeholder : caption, text, maxLength, icon: null);
        field.AccessibilityName = caption;
        return field;
    }

    /// <summary>A list in the page's style, with big rows for a television.</summary>
    private static ItemList PageList(UniversalPage page, Container parent, string name, string accessible, Vector2I? icon = null)
    {
        var list = new ItemList
        {
            Name = name, AccessibilityName = accessible, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, page.Px(220)), AutoHeight = false, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        if (icon is { } size)
            list.FixedIconSize = size;
        list.AddThemeFontSizeOverride("font_size", page.Px(17));
        list.AddThemeConstantOverride("v_separation", page.Px(8));
        list.AddThemeConstantOverride("h_separation", page.Px(14));
        parent.AddChild(list);
        return list;
    }

    /// <summary>A picture at the top of the card (a thumbnail or a cover), hidden while it has none.</summary>
    private static TextureRect PagePicture(UniversalPage page, Container parent, string name, float height = 190)
    {
        var picture = new TextureRect
        {
            Name = name, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(0, page.Px(height)), Visible = false
        };
        parent.AddChild(picture);
        return picture;
    }

    /// <summary>
    /// The card of a game picker: the game's cover (or a controller while it has none), its name, its platform and a
    /// note. Call it with a null title to hide the card.
    /// </summary>
    /// <summary>Shows a game on a page's card; <paramref name="remote"/> fetches the picture of a game that is not in the library.</summary>
    private delegate void GameCard(long game, string? title, string platform, string note, Func<Task<byte[]?>>? remote = null);

    private GameCard PageGameCard(UniversalPage page, LauncherProfile? profile)
    {
        var picture = PagePicture(page, page.Side, page.Root.Name + "Cover", 280);
        var title = PageSection(page, page.Side, "");
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        title.CustomMinimumSize = new Vector2(page.Px(220), 0);
        var platform = PageNote(page.Side, page.Root.Name + "Platform");
        var note = PageNote(page.Side, page.Root.Name + "Note");
        // The suggestions of games outside the library use negative numbers: nothing is shown yet.
        long shown = long.MinValue;
        var placeholder = UniversalIcons.Get("controller", page.Px(96));
        return (game, name, system, text, remote) =>
        {
            page.Side.GetParent<Control>().Visible = name is not null;
            if (name is null)
                return;
            title.Text = name;
            platform.Text = system;
            platform.Visible = system.Length > 0;
            note.Text = text;
            note.Visible = text.Length > 0;
            picture.Visible = true;
            if (shown == game)
                return;
            shown = game;
            // The placeholder keeps its size; a cover fills the card's picture.
            picture.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            picture.Texture = placeholder;
            // The covers come from the shared art loader, which the page starts when no interface did.
            if (game > 0 && GridServices().Art is not null)
                RequestGameArt(profile, game, [ResourceKind.FrontCover, ResourceKind.Card, ResourceKind.Icon], 480, (texture, _) =>
                {
                    if (!IsInstanceValid(picture) || shown != game)
                        return;
                    picture.StretchMode = texture is null ? TextureRect.StretchModeEnum.KeepCentered : TextureRect.StretchModeEnum.KeepAspectCentered;
                    picture.Texture = texture ?? placeholder;
                });
            else if (remote is not null)
                ShowRemote(game, remote);
        };

        async void ShowRemote(long game, Func<Task<byte[]?>> remote)
        {
            byte[]? bytes;
            try { bytes = await remote(); }
            catch (Exception error) when (error is HttpRequestException or IOException or TaskCanceledException or System.Text.Json.JsonException or InvalidOperationException)
            {
                GD.Print($"Game picture failed: {error.GetType().Name}: {error.Message}");
                return;
            }
            if (bytes is null || !IsInstanceValid(picture) || shown != game)
                return;
            var image = new Image();
            var loaded = YouTubeMusic.ImageExtension(bytes) switch
            {
                ".jpg" => image.LoadJpgFromBuffer(bytes),
                ".png" => image.LoadPngFromBuffer(bytes),
                ".webp" => image.LoadWebpFromBuffer(bytes),
                _ => Error.FileUnrecognized
            };
            if (loaded != Error.Ok || image.IsEmpty())
                return;
            picture.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            picture.Texture = ImageTexture.CreateFromImage(image);
        }
    }
}
