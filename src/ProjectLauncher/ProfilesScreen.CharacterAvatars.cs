using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The character avatars (instrucción del usuario, 2026-12-12): pictures installed with the launcher (the
/// avatars folder, read through <see cref="CharacterAvatarCatalog"/>), chosen in the screen «Índice» (canvas
/// approved 2026-12-23): the list of categories with how many characters each has, and the ones of the category chosen
/// as a honeycomb with the one in focus larger. Choosing one applies it and goes back; Back keeps the avatar the
/// profile had. Pictures are only read when their tile comes near the screen.
/// </summary>
public partial class ProfilesScreen
{
    private CharacterAvatarCatalog? _characters;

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

    /// <summary>
    /// The character avatar screen. <paramref name="choose"/> gets the chosen avatar (the caller shows it and saves it
    /// with the profile); leaving without choosing changes nothing.
    /// </summary>
    private void ShowCharacterAvatars(ProfileAvatar current, Action<ProfileAvatar> choose, Control opener)
    {
        var catalog = Characters;
        var (window, ui, board) = CreatePrismWindow("CharacterAvatars", T("Avatares de personajes", "Character avatars"), opener);
        var dialog = window.Dialog;
        var side = new ColorRect { Color = ui.PanelMid, MouseFilter = MouseFilterEnum.Ignore };
        ui.At(board, side, 0, 0, 440);
        side.AnchorBottom = 1;
        side.OffsetBottom = 0;
        var title = ui.Label(T("Avatares de personajes", "Character avatars"), 40, 700, line: 50, wrap: true, name: "CharacterAvatarsTitle");
        var panel = ui.Column(26);
        side.AddChild(ui.Inset(panel, 0, 48, 0, 0));
        ((Control)panel.GetParent()).SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.AddChild(ui.Inset(title, 48, 0, 32, 0));
        var index = ui.Scroll("CharacterCategories", bar: false);
        panel.AddChild(index);
        var list = ui.Column(4);
        SetWide(list);
        var inset = ui.Inset(list, 24, 4, 24, 24);
        SetWide(inset);
        index.AddChild(inset);

        var right = new Control { MouseFilter = MouseFilterEnum.Ignore };
        ui.Pin(board, right, 440, 0, 0, 0);
        var header = ui.Row(24);
        var focusedName = ui.Label("", 46, 700, line: 60, cut: true, name: "CharacterAvatarName");
        header.AddChild(focusedName);
        var place = ui.Label("", 21, 400, ui.Soft, 40, name: "CharacterAvatarPlace");
        place.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        header.AddChild(place);
        ui.Pin(right, header, 56, 48, 72, null);
        var comb = new Control { Name = "CharacterHoneycomb", ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        ui.Pin(right, comb, 0, 122, 0, 114);
        var back = ui.Back_("CharacterAvatarsBack", T("Volver", "Back"));
        ui.Pin(right, back, 56, null, null, 32);
        back.Pressed += dialog.Hide;
        var hintRow = PrismHintRow(ui, "CharacterAvatarHints");
        ui.Pin(right, hintRow, null, null, 72, 48);

        var categories = catalog.Categories.ToList();
        var tabs = new List<Button>();
        var tiles = new List<(PrismCard Tile, PrismHex Hex, CharacterAvatar Avatar)>();
        var shown = new HashSet<Button>();
        int category = -1, position = 0, columns = 7, pictureSize = ui.Pi(176);
        bool open = true;

        void Lay()
        {
            float width = right.Size.X / ui.K;
            columns = Math.Max(3, (int)((width - 176) / 152));
            int rows = (tiles.Count + columns - 1) / columns, visible = Math.Max(1, (int)(comb.Size.Y / ui.K / 162.8f));
            float top = Math.Clamp(position / columns - visible / 2, 0, Math.Max(0, rows - visible)) * 136;
            for (int at = 0; at < tiles.Count; at++)
            {
                var (tile, hex, _) = tiles[at];
                bool on = at == position;
                int row = at / columns;
                var size = on ? ui.V(182, 208) : ui.V(146, 167);
                var middle = ui.V(129 + at % columns * 152 + row % 2 * 76, 113.5f + row * 136 - top);
                (tile.Position, tile.Size, tile.ZIndex) = (middle - size / 2, size, on ? 1 : 0);
                hex.Frame = on ? 22 : 7;
                hex.FrameColor = on ? null : ui.Edge;
                hex.QueueRedraw();
                bool last = row == rows - 1;
                tile.FocusNeighborLeft = tile.GetPathTo(at % columns == 0 ? tabs[category] : tiles[at - 1].Tile);
                tile.FocusNeighborRight = tile.GetPathTo(tiles[Math.Min(tiles.Count - 1, at + 1)].Tile);
                tile.FocusNeighborTop = tile.GetPathTo(row == 0 ? tile : tiles[at - columns].Tile);
                tile.FocusNeighborBottom = tile.GetPathTo(last ? back : tiles[Math.Min(tiles.Count - 1, at + columns)].Tile);
            }
        }
        void Point(int at)
        {
            position = at;
            focusedName.Text = tiles[at].Avatar.Name;
            place.Text = $"{(Spanish ? categories[category].Spanish : categories[category].English)} · {at + 1} {T("de", "of")} {tiles.Count}";
            back.FocusNeighborTop = back.GetPathTo(tiles[at].Tile);
            Lay();
        }
        void Forget()
        {
            // The pictures of a category are not kept once another one is on screen.
            foreach (var (tile, _, avatar) in tiles)
                _avatarCache.Remove((CharacterCacheKey(avatar, 0), pictureSize));
        }
        void Open(int next, int at, bool focus)
        {
            next = Math.Clamp(next, 0, categories.Count - 1);
            if (next != category)
            {
                Forget();
                foreach (var (tile, _, _) in tiles)
                {
                    comb.RemoveChild(tile);
                    tile.QueueFree();
                }
                tiles.Clear();
                shown.Clear();
                if (category >= 0)
                    ui.MarkTab(tabs[category], false);
                category = next;
                ui.MarkTab(tabs[category], true);
                foreach (var avatar in catalog.In(categories[category].Key))
                {
                    var tile = new PrismCard($"Character_{categories[category].Key}_{avatar.Id}") { TooltipText = avatar.Name, AccessibilityName = avatar.Name };
                    foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
                        tile.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
                    var hex = new PrismHex(ui, 0, 0) { Name = "Picture", Fill = ui.PanelMid, PictureScale = 1.005f };
                    tile.AddChild(hex);
                    hex.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                    comb.AddChild(tile);
                    int own = tiles.Count;
                    tiles.Add((tile, hex, avatar));
                    tile.FocusEntered += () => Point(own);
                    // A click brings a character to the front; on the one in front it chooses it.
                    tile.GuiInput += input =>
                    {
                        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && own != position)
                        {
                            tile.AcceptEvent();
                            tile.GrabFocus();
                        }
                    };
                    tile.Pressed += () =>
                    {
                        choose(new ProfileAvatar(avatar.PresetKey, null));
                        dialog.Hide();
                    };
                }
            }
            Point(Math.Clamp(at, 0, tiles.Count - 1));
            foreach (var tab in tabs)
                tab.FocusNeighborRight = tab.GetPathTo(tiles[position].Tile);
            if (focus)
                tiles[position].Tile.GrabFocus();
            // The category stays near the middle of the list.
            Callable.From(() =>
            {
                if (IsInstanceValid(index))
                    index.ScrollVertical = (int)Math.Max(0, tabs[category].Position.Y - ui.Px(56) * 6);
            }).CallDeferred();
        }
        for (int at = 0; at < categories.Count; at++)
        {
            int own = at;
            var tab = ui.SideTab($"CharacterCategory_{categories[at].Key}", Spanish ? categories[at].Spanish : categories[at].English, null, false, 52, 21, 24, 20, 12);
            ui.TabCount(tab, catalog.In(categories[at].Key).Count().ToString());
            tab.Pressed += () => Open(own, 0, focus: true);
            list.AddChild(tab);
            tabs.Add(tab);
        }
        LinkFocus(tabs, vertical: true);
        foreach (var tab in tabs)
            tab.FocusNeighborLeft = tab.GetPathTo(tab);
        back.FocusNeighborLeft = back.FocusNeighborRight = back.FocusNeighborBottom = back.GetPathTo(back);
        back.FocusNeighborTop = back.GetPathTo(back);
        if (categories.Count == 0)
            ui.At(right, ui.Label(T("No se encontraron los avatares de personajes de la instalación.", "The character avatars of the installation were not found."),
                24, 400, ui.Dim, name: "CharacterAvatarsMissing"), 56, 160);
        else
        {
            int start = Math.Max(0, categories.FindIndex(each => catalog.In(each.Key).Any(avatar => avatar.PresetKey == current.Preset)));
            Open(start, Math.Max(0, catalog.In(categories[start].Key).ToList().FindIndex(avatar => avatar.PresetKey == current.Preset)), focus: false);
            right.Resized += Lay;
        }
        dialog.WindowInput += input =>
        {
            int step = categories.Count == 0 ? 0 : PairStep(input, letters: false);
            if (step == 0)
                return;
            dialog.SetInputAsHandled();
            if (category + step >= 0 && category + step < categories.Count)
                Open(category + step, 0, focus: true);
        };
        PrismWindowHints(dialog, hintRow, (confirm, leave) =>
        {
            string[] pair = PairKeys(T("Re Pág", "Pg Up"), T("Av Pág", "Pg Dn")).Split('|');
            return [new(confirm, T("Elegir", "Choose"), null), new("←↑↓→", T("Personaje", "Character"), null),
                new(pair[0], T("Categoría anterior", "Previous category"), () => Open(category - 1, 0, focus: true)),
                new(pair[1], T("Siguiente", "Next"), () => Open(category + 1, 0, focus: true)), new(leave, T("Volver", "Back"), dialog.Hide)];
        });

        // Pictures are read only for the tiles on screen or close to it, a few each frame, so scrolling stays smooth.
        void LoadSoon()
        {
            if (!open || !IsInstanceValid(dialog) || !dialog.Visible)
                return;
            var area = comb.GetGlobalRect().Grow(ui.Px(280));
            int budget = 3;
            foreach (var (tile, hex, avatar) in tiles)
            {
                if (budget == 0)
                    break;
                if (shown.Contains(tile) || !area.Intersects(tile.GetGlobalRect()))
                    continue;
                shown.Add(tile);
                // The canvas shows them 16 % larger than the width of the hexagon: about the height of it.
                hex.Picture = CharacterTexture(avatar, pictureSize, 0);
                hex.QueueRedraw();
                budget--;
            }
        }
        var tree = GetTree();
        tree.ProcessFrame += LoadSoon;
        dialog.TreeExiting += () =>
        {
            open = false;
            tree.ProcessFrame -= LoadSoon;
            Forget();
        };
        OpenFullScreenWindow(dialog, tiles.Count > 0 ? tiles[position].Tile : back);
    }
}
