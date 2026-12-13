using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The character avatars (instrucción del usuario, 2026-12-12): some 300 pictures installed with the launcher (the
/// avatars folder, read through <see cref="CharacterAvatarCatalog"/>), chosen in a screen of their own laid out like the
/// profile avatar pickers of streaming services: one row per category, the name above it, up and down between rows,
/// left and right along a row. Choosing one applies it and goes back; Back keeps the avatar the profile had. Pictures
/// are only read when their tile comes near the screen.
/// </summary>
public partial class ProfilesScreen
{
    private CharacterAvatarCatalog? _characters;
    private PopupPanel? _characterWindow;
    private HBoxContainer? _characterHints;

    private CharacterAvatarCatalog Characters => _characters ??= CharacterAvatarCatalog.Load(CharacterAvatarFolder());

    /// <summary>The avatars folder: next to the program once exported, at the root of the repository while developing.</summary>
    private static string? CharacterAvatarFolder()
    {
        foreach (string folder in new[]
        {
            Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "avatars"),
            Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "..", "avatars"))
        })
            if (File.Exists(Path.Combine(folder, "catalog.json")))
                return folder;
        return null;
    }

    /// <summary>
    /// A character's picture at <paramref name="size"/> pixels on the colour of its first category (pictures with a
    /// transparent background then look like the others), with rounded corners. Null when it cannot be read.
    /// </summary>
    private Image? CharacterImage(CharacterAvatar avatar, int size, float corner)
    {
        var image = new Image();
        try
        {
            string path = Characters.ImagePath(avatar);
            if (!File.Exists(path) || image.LoadWebpFromBuffer(File.ReadAllBytes(path)) != Error.Ok || image.IsEmpty())
                return null;
        }
        catch (IOException)
        {
            return null;
        }
        image.Convert(Image.Format.Rgba8);
        int side = Math.Min(image.GetWidth(), image.GetHeight());
        if (image.GetWidth() != image.GetHeight())
            image = image.GetRegion(new Rect2I((image.GetWidth() - side) / 2, (image.GetHeight() - side) / 2, side, side));
        image.Resize(size, size, side < size / 2 ? Image.Interpolation.Nearest : Image.Interpolation.Lanczos);
        var tint = new Color(Characters.Categories.FirstOrDefault(category => category.Key == avatar.Categories[0])?.Color ?? "#6b6f80");
        var canvas = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            canvas.FillRect(new Rect2I(0, y, size, 1), tint.Lightened(0.1f).Lerp(tint.Darkened(0.5f), y / (float)Math.Max(1, size - 1)));
        canvas.BlendRect(image, new Rect2I(Vector2I.Zero, image.GetSize()), Vector2I.Zero);
        return Round(canvas, size, corner);
    }

    private Texture2D? CharacterTexture(CharacterAvatar avatar, int size, float corner)
    {
        string cacheKey = CharacterCacheKey(avatar, corner);
        if (_avatarCache.TryGetValue((cacheKey, size), out var cached))
            return cached;
        if (CharacterImage(avatar, size, corner) is not { } image)
            return null;
        var texture = ImageTexture.CreateFromImage(image);
        _avatarCache[(cacheKey, size)] = texture;
        return texture;
    }

    private static string CharacterCacheKey(CharacterAvatar avatar, float corner) =>
        avatar.PresetKey + "@" + corner.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The control hints of the character avatar screen.</summary>
    private List<ControlHint> CharacterAvatarHints(string confirm, string back, PopupPanel window) =>
    [
        new(confirm, T("Elegir", "Choose"), null),
        new("↑↓", T("Categoría", "Category"), null),
        new("←→", T("Personaje", "Character"), null),
        new(back, T("Volver", "Back"), window.Hide)
    ];

    /// <summary>The screen covers the launcher's hint bar, so it shows the same hints at its own foot.</summary>
    private void MirrorCharacterHints(List<ControlHint> hints)
    {
        if (_characterHints is not { } row || !IsInstanceValid(row) || _characterWindow is not { Visible: true })
            return;
        foreach (Node child in row.GetChildren())
        {
            row.RemoveChild(child);
            child.QueueFree();
        }
        int size = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        row.AddThemeConstantOverride("separation", style.HintSpacing);
        foreach (var hint in hints)
            row.AddChild(HintItem(hint, style, size));
    }

    /// <summary>
    /// The character avatar screen. <paramref name="choose"/> gets the chosen avatar (the caller shows it and saves it
    /// with the profile); leaving without choosing changes nothing.
    /// </summary>
    private void ShowCharacterAvatars(ProfileAvatar current, Action<ProfileAvatar> choose, Control opener)
    {
        var catalog = Characters;
        var window = CreateUniversalWindow("CharacterAvatars", T("Avatares de personajes", "Character avatars"), opener);
        var dialog = window.Dialog;
        _characterWindow = dialog;
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        float unit = font / 16f;
        int Px(float value) => (int)Math.Round(value * unit);
        var style = LauncherStyles.For(StyleScope.Universal, _display.HighContrast);
        Color White(float alpha) => new(1, 1, 1, alpha);
        StyleBoxFlat Box(Color background, int border, Color edge)
        {
            var box = new StyleBoxFlat { BgColor = background, BorderColor = edge, AntiAliasing = true };
            box.SetCornerRadiusAll(Px(20));
            box.SetBorderWidthAll(border);
            return box;
        }

        // Back first in the header, the name of the character in focus at the other end; no Apply: choosing applies.
        var back = new Button { Name = "CharacterAvatarsBack", Text = T("Volver", "Back"), Icon = UniversalIcons.Get("back", Px(20)) };
        window.Header.AddChild(back);
        window.Header.MoveChild(back, 0);
        var focusedName = new Label
        {
            Name = "CharacterAvatarName", HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true
        };
        focusedName.AddThemeColorOverride("font_color", White(0.75f));
        window.Header.AddChild(focusedName);
        back.Pressed += dialog.Hide;
        window.Actions.Visible = false;
        var hintRow = new HBoxContainer { Name = "CharacterAvatarHints", Alignment = BoxContainer.AlignmentMode.End, MouseFilter = MouseFilterEnum.Ignore };
        window.Frame.AddChild(hintRow);
        _characterHints = hintRow;
        window.Body.AddThemeConstantOverride("separation", Px(6));

        int side = Px(132);
        var rows = new List<List<Button>>();
        var pictures = new List<(Button Tile, CharacterAvatar Avatar, TextureRect Picture)>();
        var scrolls = new List<ScrollContainer>();
        Button? chosen = null;
        var shown = new HashSet<Button>();
        bool open = true;
        var normal = Box(style.Background.Lerp(Colors.White, 0.05f), 1, White(0.12f));
        var hover = Box(style.Background.Lerp(Colors.White, 0.1f), 2, White(0.45f));
        var focus = Box(Colors.Transparent, 4, White(0.95f));
        var current_ = Box(style.Background.Lerp(Colors.White, 0.05f), 4, style.Selection);
        foreach (var category in catalog.Categories)
        {
            var members = catalog.In(category.Key).ToList();
            var heading = new HBoxContainer { Name = $"CharacterHeading_{category.Key}" };
            var title = new Label { Text = Spanish ? category.Spanish : category.English, SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
            title.AddThemeFontSizeOverride("font_size", Px(21));
            heading.AddChild(title);
            var scroll = new ScrollContainer
            {
                Name = $"CharacterRow_{category.Key}", SizeFlagsHorizontal = SizeFlags.ExpandFill, FollowFocus = true, FocusMode = FocusModeEnum.None,
                HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
                CustomMinimumSize = new Vector2(0, side + Px(16))
            };
            // The arrows move a row with the mouse; the controller and the keyboard move it by moving the focus.
            foreach (int direction in new[] { -1, 1 })
            {
                var arrow = new Button
                {
                    Name = $"CharacterRow_{category.Key}_{(direction < 0 ? "Left" : "Right")}", FocusMode = FocusModeEnum.None, Flat = true,
                    Text = direction < 0 ? "‹" : "›", TooltipText = direction < 0 ? T("Anteriores", "Previous") : T("Siguientes", "Next"),
                    CustomMinimumSize = new Vector2(Px(40), 0)
                };
                arrow.AddThemeFontSizeOverride("font_size", Px(26));
                arrow.Pressed += () => scroll.ScrollHorizontal += direction * (int)(scroll.Size.X * 0.8f);
                heading.AddChild(arrow);
            }
            window.Body.AddChild(heading);
            var margin = new MarginContainer();
            foreach (string edge in new[] { "left", "right", "top", "bottom" })
                margin.AddThemeConstantOverride($"margin_{edge}", Px(6));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", Px(14));
            margin.AddChild(row);
            scroll.AddChild(margin);
            window.Body.AddChild(scroll);
            scrolls.Add(scroll);
            var tiles = new List<Button>();
            foreach (var avatar in members)
            {
                bool isCurrent = current.Preset == avatar.PresetKey;
                var tile = new Button
                {
                    Name = $"Character_{category.Key}_{avatar.Id}", CustomMinimumSize = new Vector2(side, side), TooltipText = avatar.Name,
                    AccessibilityName = avatar.Name, FocusMode = FocusModeEnum.All
                };
                tile.AddThemeStyleboxOverride("normal", isCurrent ? current_ : normal);
                tile.AddThemeStyleboxOverride("pressed", isCurrent ? current_ : normal);
                tile.AddThemeStyleboxOverride("hover", isCurrent ? current_ : hover);
                tile.AddThemeStyleboxOverride("focus", focus);
                var picture = new TextureRect
                {
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1, OffsetLeft = Px(6), OffsetTop = Px(6),
                    OffsetRight = -Px(6), OffsetBottom = -Px(6)
                };
                tile.AddChild(picture);
                if (isCurrent)
                {
                    var tick = new TextureRect { Texture = UniversalIcons.Get("check", Px(26)), MouseFilter = MouseFilterEnum.Ignore };
                    tick.SetAnchorsPreset(LayoutPreset.TopRight);
                    tick.OffsetLeft = -Px(32);
                    tick.OffsetTop = Px(6);
                    tick.OffsetRight = -Px(6);
                    tick.OffsetBottom = Px(32);
                    tile.AddChild(tick);
                    chosen ??= tile;
                }
                tile.Pressed += () =>
                {
                    choose(new ProfileAvatar(avatar.PresetKey, null));
                    dialog.Hide();
                };
                tile.FocusEntered += () =>
                {
                    focusedName.Text = avatar.Name;
                    AimRows(tile);
                };
                tile.MouseEntered += () => focusedName.Text = avatar.Name;
                row.AddChild(tile);
                tiles.Add(tile);
                pictures.Add((tile, avatar, picture));
            }
            rows.Add(tiles);
        }
        if (rows.Count == 0)
            window.Body.AddChild(new Label
            {
                Name = "CharacterAvatarsMissing", AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Text = T("No se encontraron los avatares de personajes de la instalación.", "The character avatars of the installation were not found.")
            });

        // Left and right stay in the row (its ends stop); up and down go to the nearest tile of the row above or below,
        // set when a tile takes the focus, so the column on screen is kept as in the reference.
        for (int index = 0; index < rows.Count; index++)
        {
            var tiles = rows[index];
            for (int at = 0; at < tiles.Count; at++)
            {
                tiles[at].FocusNeighborLeft = tiles[at].GetPathTo(tiles[Math.Max(0, at - 1)]);
                tiles[at].FocusNeighborRight = tiles[at].GetPathTo(tiles[Math.Min(tiles.Count - 1, at + 1)]);
                tiles[at].FocusPrevious = tiles[at].FocusNeighborLeft;
                tiles[at].FocusNext = tiles[at].FocusNeighborRight;
            }
        }
        // The rows scroll inside the screen's own scroll: it keeps the focused row (with its name) in view itself,
        // since Godot cannot follow a focus inside a nested scroll.
        window.Scroll.FollowFocus = false;
        void ShowRow(int index)
        {
            if (index < 0 || !IsInstanceValid(window.Scroll))
                return;
            var heading = (Control)scrolls[index].GetParent().GetChild(scrolls[index].GetIndex() - 1);
            float top = heading.Position.Y, bottom = scrolls[index].Position.Y + scrolls[index].Size.Y;
            float view = window.Scroll.Size.Y;
            if (top < window.Scroll.ScrollVertical)
                window.Scroll.ScrollVertical = (int)top;
            else if (bottom > window.Scroll.ScrollVertical + view)
                window.Scroll.ScrollVertical = (int)Math.Ceiling(bottom - view);
        }
        void AimRows(Button tile)
        {
            int index = rows.FindIndex(tiles => tiles.Contains(tile));
            ShowRow(index);
            float x = tile.GetGlobalRect().GetCenter().X;
            Button Nearest(List<Button> tiles) => tiles.MinBy(other => Math.Abs(other.GetGlobalRect().GetCenter().X - x))!;
            tile.FocusNeighborTop = tile.GetPathTo(index > 0 ? Nearest(rows[index - 1]) : back);
            tile.FocusNeighborBottom = tile.GetPathTo(index < rows.Count - 1 ? Nearest(rows[index + 1]) : tile);
            LoadSoon();
        }
        var first = chosen ?? rows.FirstOrDefault()?.FirstOrDefault();
        back.FocusNeighborBottom = first is null ? back.GetPathTo(back) : back.GetPathTo(first);
        back.FocusNeighborTop = back.FocusNeighborLeft = back.FocusNeighborRight = back.GetPathTo(back);

        // Pictures are read only for the tiles on screen or close to it, a few each frame, so scrolling stays smooth.
        void LoadSoon()
        {
            if (!open || !IsInstanceValid(dialog))
                return;
            var area = new Rect2(Vector2.Zero, dialog.Size).Grow(side * 2);
            int budget = 3;
            foreach (var (tile, avatar, picture) in pictures)
            {
                if (budget == 0)
                    break;
                if (shown.Contains(tile) || !tile.IsVisibleInTree() || !area.Intersects(tile.GetGlobalRect()))
                    continue;
                shown.Add(tile);
                picture.Texture = CharacterTexture(avatar, side, 0.15f);
                budget--;
            }
        }
        void Each() => LoadSoon();
        var tree = GetTree();
        tree.ProcessFrame += Each;
        dialog.TreeExiting += () =>
        {
            open = false;
            tree.ProcessFrame -= Each;
            if (_characterWindow == dialog)
            {
                _characterWindow = null;
                _characterHints = null;
            }
            // The small tile pictures are not kept once the screen is closed.
            foreach (var (_, avatar, _) in pictures)
                _avatarCache.Remove((CharacterCacheKey(avatar, 0.15f), side));
        };
        OpenFullScreenWindow(dialog, first ?? back);
    }
}
