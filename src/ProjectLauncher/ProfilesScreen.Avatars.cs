using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R15: profile avatars. Twelve default ones of the launcher's own (its line icons on a two-colour gradient, drawn
/// here: no third-party art), the user's own picture (cropped to a square and kept as a small PNG in the database) or
/// the initial of the name on a colour.
/// </summary>
public partial class ProfilesScreen
{
    private sealed record AvatarPreset(string Key, string Icon, Color Top, Color Bottom, string Spanish, string English);

    private static readonly AvatarPreset[] AvatarPresets =
    [
        new("controller", "controller", new("#3f7ff0"), new("#1b3f9e"), "Mando", "Controller"),
        new("star", "star-filled", new("#f2b233"), new("#c0631d"), "Estrella", "Star"),
        new("heart", "heart", new("#ef5d93"), new("#8e1f5a"), "Corazón", "Heart"),
        new("music", "music", new("#22b8a0"), new("#0d5f63"), "Música", "Music"),
        new("disc", "disc", new("#9a80f0"), new("#47309c"), "Disco", "Disc"),
        new("globe", "globe", new("#3fb760"), new("#1a6331"), "Mundo", "World"),
        new("palette", "palette", new("#ff8a4c"), new("#b23b1e"), "Paleta", "Palette"),
        new("cloud", "cloud", new("#62b7ff"), new("#2b5f9e"), "Nube", "Cloud"),
        new("moon", "sleep", new("#6b74c9"), new("#20234f"), "Luna", "Moon"),
        new("chart", "stats", new("#e0574f"), new("#7c1f2a"), "Gráfica", "Chart"),
        new("shuffle", "shuffle", new("#d6a23a"), new("#5f4a14"), "Aleatorio", "Shuffle"),
        new("keyboard", "keyboard", new("#7d8a9c"), new("#2c3440"), "Teclado", "Keyboard")
    ];

    private readonly Dictionary<(string, int), Texture2D> _avatarCache = [];

    /// <summary>The avatar picture of a profile at <paramref name="size"/> pixels, or null for its initial.</summary>
    private Texture2D? AvatarTexture(ProfileAvatar avatar, int size)
    {
        if (avatar.Preset is { } key && AvatarPresets.FirstOrDefault(preset => preset.Key == key) is { } preset)
            return PresetAvatar(preset, size);
        if (avatar.Image is { } bytes)
        {
            var image = new Image();
            if (image.LoadPngFromBuffer(bytes) != Error.Ok || image.IsEmpty())
                return null;
            return ImageTexture.CreateFromImage(Round(image, size));
        }
        return null;
    }

    private Texture2D? ProfileAvatarTexture(long profileId, int size)
    {
        try { return AvatarTexture(_store.GetAvatar(profileId), size); }
        catch (Exception error) when (error is KeyNotFoundException or Microsoft.Data.Sqlite.SqliteException)
        {
            return null;
        }
    }

    private Texture2D PresetAvatar(AvatarPreset preset, int size)
    {
        if (_avatarCache.TryGetValue((preset.Key, size), out var cached))
            return cached;
        var canvas = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            var color = preset.Top.Lerp(preset.Bottom, y / (float)(size - 1));
            for (int x = 0; x < size; x++)
                canvas.SetPixel(x, y, color);
        }
        var glyph = UniversalIcons.Get(preset.Icon, size * 52 / 100).GetImage();
        glyph.Convert(Image.Format.Rgba8);
        var offset = new Vector2I((size - glyph.GetWidth()) / 2, (size - glyph.GetHeight()) / 2);
        canvas.BlendRect(glyph, new Rect2I(Vector2I.Zero, glyph.GetSize()), offset);
        var texture = ImageTexture.CreateFromImage(Round(canvas, size));
        _avatarCache[(preset.Key, size)] = texture;
        return texture;
    }

    /// <summary>A square centred crop of the picture, resized and masked to a circle with a soft edge.</summary>
    private static Image Round(Image source, int size)
    {
        var image = (Image)source.Duplicate();
        image.Convert(Image.Format.Rgba8);
        int side = Math.Min(image.GetWidth(), image.GetHeight());
        image = image.GetRegion(new Rect2I((image.GetWidth() - side) / 2, (image.GetHeight() - side) / 2, side, side));
        image.Resize(size, size, Image.Interpolation.Lanczos);
        float radius = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + 0.5f - radius, y + 0.5f - radius).Length();
                float alpha = Mathf.Clamp(radius - distance, 0, 1);
                if (alpha < 1)
                {
                    var pixel = image.GetPixel(x, y);
                    pixel.A *= alpha;
                    image.SetPixel(x, y, pixel);
                }
            }
        return image;
    }

    /// <summary>
    /// The user's own picture as an avatar: a PNG or JPEG file, cropped to its centre square and saved at 256 pixels.
    /// Returns null (and says why) when the file cannot be used.
    /// </summary>
    private byte[]? AvatarFromFile(string path, out string problem)
    {
        problem = "";
        path = path.Trim().Trim('"');
        var image = new Image();
        if (path.Length == 0 || !File.Exists(path))
        {
            problem = T("No se encontró ese archivo.", "That file was not found.");
            return null;
        }
        if (new FileInfo(path).Length > 32 * 1024 * 1024 || image.Load(path) != Error.Ok || image.IsEmpty())
        {
            problem = T("No es una imagen PNG, JPEG o WebP válida.", "It is not a valid PNG, JPEG or WebP picture.");
            return null;
        }
        image.Convert(Image.Format.Rgba8);
        int side = Math.Min(image.GetWidth(), image.GetHeight());
        image = image.GetRegion(new Rect2I((image.GetWidth() - side) / 2, (image.GetHeight() - side) / 2, side, side));
        image.Resize(256, 256, Image.Interpolation.Lanczos);
        byte[] png = image.SavePngToBuffer();
        if (!ProfileAvatar.IsPng(png))
        {
            problem = T("La imagen es demasiado grande.", "The picture is too large.");
            return null;
        }
        return png;
    }

    /// <summary>
    /// The avatar chooser: the default avatars, the initial, or a picture of the user's. <paramref name="choose"/> gets
    /// the new avatar (the caller saves it, or keeps it as a draft for a profile not created yet).
    /// </summary>
    private void ShowAvatarPicker(string name, ProfileAvatar current, Action<ProfileAvatar> choose, Control opener)
    {
        var (dialog, body, apply, cancel) = CreatePreferencesDialog("AvatarPicker", T("Elige un avatar", "Choose an avatar"), opener);
        int font = Theme?.DefaultFontSize > 0 ? Theme.DefaultFontSize : 16;
        int side = font * 4;
        ProfileAvatar chosen = current;
        var grid = new GridContainer { Name = "AvatarGrid", Columns = 7 };
        grid.AddThemeConstantOverride("h_separation", font / 2);
        grid.AddThemeConstantOverride("v_separation", font / 2);
        body.AddChild(grid);
        var buttons = new List<Button>();
        Button Option(string key, Texture2D? picture, string label, ProfileAvatar value)
        {
            var button = new Button
            {
                Name = $"Avatar{key}", ToggleMode = true, ButtonPressed = value.Preset == current.Preset && (value.Image is null) == (current.Image is null)
                    && value.Image is null, TooltipText = label, AccessibilityName = label, CustomMinimumSize = new Vector2(side + font, side + font)
            };
            if (picture is not null)
                button.AddChild(new TextureRect
                {
                    Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1, OffsetLeft = font / 2, OffsetTop = font / 2,
                    OffsetRight = -font / 2, OffsetBottom = -font / 2
                });
            else
            {
                button.Text = Initial(name);
                button.AddThemeFontSizeOverride("font_size", side / 2);
            }
            button.Pressed += () =>
            {
                chosen = value;
                foreach (var other in buttons)
                    other.SetPressedNoSignal(other == button);
            };
            grid.AddChild(button);
            buttons.Add(button);
            return button;
        }
        Option("Initial", null, T("Inicial del nombre", "Initial of the name"), ProfileAvatar.Initial);
        foreach (var preset in AvatarPresets)
            Option(preset.Key, PresetAvatar(preset, side), T(preset.Spanish, preset.English), new ProfileAvatar(preset.Key, null));
        if (current.Image is not null)
            Option("Own", AvatarTexture(current, side), T("Tu imagen", "Your picture"), current).SetPressedNoSignal(true);

        body.AddChild(new Label { Text = T("O usa una imagen tuya (se recorta al centro):", "Or use a picture of yours (cropped to the centre):"), AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", font / 2);
        body.AddChild(row);
        var path = new LineEdit
        {
            Name = "AvatarPath", PlaceholderText = T("Ruta de una imagen PNG, JPEG o WebP", "Path of a PNG, JPEG or WebP picture"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 1024
        };
        row.AddChild(path);
        var keyboard = TextEntry.KeyboardButton(path, () => Spanish);
        keyboard.Name = "KeyboardForAvatar";
        row.AddChild(keyboard);
        var load = new Button { Name = "AvatarLoad", Text = T("Usar imagen", "Use picture") };
        // R18: the picture is chosen with the launcher's own file browser, usable with the controller.
        var browse = new Button { Name = "AvatarBrowse", Text = T("Explorar…", "Browse…") };
        row.AddChild(browse);
        row.AddChild(load);
        browse.Pressed += () => ShowFileBrowser("AvatarBrowser", T("Elegir una imagen", "Choose a picture"), browse, FileBrowserMode.OpenFile,
            [".png", ".jpg", ".jpeg", ".webp"], File.Exists(path.Text.Trim().Trim('"')) ? Path.GetDirectoryName(path.Text.Trim().Trim('"'))
                : System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), null, chosenPath =>
            {
                path.Text = chosenPath;
                load.EmitSignal(BaseButton.SignalName.Pressed);
            });
        var status = new Label { Name = "AvatarStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(status);
        load.Pressed += () =>
        {
            if (AvatarFromFile(path.Text, out string problem) is not { } png)
            {
                status.Text = problem;
                return;
            }
            chosen = new ProfileAvatar(null, png);
            foreach (var other in buttons)
                other.SetPressedNoSignal(false);
            var own = buttons.FirstOrDefault(button => button.Name == "AvatarOwn");
            if (own is null)
            {
                own = Option("Own", null, T("Tu imagen", "Your picture"), chosen);
                WireFocus();
            }
            foreach (Node child in own.GetChildren())
                child.QueueFree();
            own.Text = "";
            own.AddChild(new TextureRect
            {
                Texture = AvatarTexture(chosen, side), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1, OffsetLeft = font / 2, OffsetTop = font / 2,
                OffsetRight = -font / 2, OffsetBottom = -font / 2
            });
            own.SetPressedNoSignal(true);
            status.Text = T("Imagen lista: pulsa Aplicar.", "Picture ready: press Apply.");
        };
        apply.Pressed += () =>
        {
            choose(chosen);
            dialog.Hide();
        };
        // The avatars move as the grid they form: left and right along a row, up and down between rows; below them
        // the row of the picture buttons, then Cancel and Apply.
        void WireFocus()
        {
            int columns = grid.Columns, count = buttons.Count, lastRow = (count - 1) / columns * columns;
            Control[] pictureRow = [keyboard, browse, load];
            static NodePath To(Control from, Control target) => from.GetPathTo(target);
            for (int index = 0; index < count; index++)
            {
                var button = buttons[index];
                int column = index % columns;
                button.FocusNeighborLeft = To(button, buttons[Math.Max(index - 1, 0)]);
                button.FocusNeighborRight = To(button, buttons[Math.Min(index + 1, count - 1)]);
                button.FocusNeighborTop = To(button, buttons[index >= columns ? index - columns : index]);
                // A column with no avatar below goes to the last one of the next row.
                button.FocusNeighborBottom = To(button, index < lastRow ? buttons[Math.Min(index + columns, count - 1)]
                    : pictureRow[Math.Min(column * pictureRow.Length / columns, pictureRow.Length - 1)]);
            }
            for (int index = 0; index < pictureRow.Length; index++)
            {
                var control = pictureRow[index];
                control.FocusNeighborLeft = To(control, pictureRow[Math.Max(index - 1, 0)]);
                control.FocusNeighborRight = To(control, pictureRow[Math.Min(index + 1, pictureRow.Length - 1)]);
                int column = Math.Min(index * columns / pictureRow.Length, count - 1 - lastRow);
                control.FocusNeighborTop = To(control, buttons[lastRow + column]);
                control.FocusNeighborBottom = To(control, apply);
            }
            foreach (var action in new[] { cancel, apply })
            {
                action.FocusNeighborTop = To(action, load);
                action.FocusNeighborBottom = To(action, action);
            }
            apply.FocusNeighborLeft = apply.FocusNeighborRight = To(apply, cancel);
            cancel.FocusNeighborLeft = cancel.FocusNeighborRight = To(cancel, apply);
            // Tab, inside a window, goes through everything in reading order.
            Control[] reading = [.. buttons, path, .. pictureRow, cancel, apply];
            for (int index = 0; index < reading.Length; index++)
            {
                reading[index].FocusNext = To(reading[index], reading[(index + 1) % reading.Length]);
                reading[index].FocusPrevious = To(reading[index], reading[(index + reading.Length - 1) % reading.Length]);
            }
        }
        WireFocus();
        OpenPreferencesDialog(dialog, new Vector2I(760, 520), buttons.FirstOrDefault(button => button.ButtonPressed) ?? buttons[0]);
    }
}
