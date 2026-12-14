using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The colour of an album's record (instrucción del usuario, 2026-12-14): a hexadecimal colour or one of the colours
/// that make up its cover. Every change paints the records of that album on screen at once, even one turning on the
/// turntable; the window stands at the side without dimming the scene, so the record stays in view. Apply keeps the
/// colour for the profile; closing without it puts the previous one back.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>Records for albums without a cover: the usual colours of pressed vinyl.</summary>
    private static readonly string[] ClassicVinylColors = ["0d0d0f", "b3121f", "1f4fb3", "e0c21a", "1f8a3b", "6c2bb3", "f2f2f2", "d96a1c"];

    private void ShowVinylColor(MusicAlbum album, Control? opener, Action? changed = null)
    {
        if (_store.GetActiveProfile() is not { } profile)
            return;
        long profileId = profile.Id;
        var stored = _database.Music.GetPreferences(profileId);
        string? before = stored.VinylColors.GetValueOrDefault(album.Id);
        var window = CreateUniversalWindow("VinylColor", T("Cambiar color de vinilo", "Change record colour"), opener);
        var dialog = window.Dialog;
        dialog.SetMeta(WindowSideMeta, true);
        var body = window.Body;
        var apply = window.Apply;
        var cancel = window.Cancel;
        string? chosen = before;
        bool applied = false;

        var sample = new ColorRect { Name = "VinylColorSample", CustomMinimumSize = new Vector2(44, 44), MouseFilter = Control.MouseFilterEnum.Ignore };
        var hex = new LineEdit
        {
            Name = "VinylColorHex", PlaceholderText = "#1A1A1A", MaxLength = 7, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AccessibilityName = T("Color en hexadecimal", "Hexadecimal colour")
        };
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 12);
        top.AddChild(sample);
        top.AddChild(hex);
        body.AddChild(new Label { Text = T("Color HEX", "HEX colour") });
        body.AddChild(top);
        var status = new Label { Name = "VinylColorStatus", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        status.AddThemeFontSizeOverride("font_size", Math.Max(12, (Theme?.DefaultFontSize ?? 16) - 3));
        body.AddChild(status);
        // User's instruction (2026-12-14): a picker for any colour, besides HEX and the cover's colours.
        var picker = new ColorPicker
        {
            Name = "VinylColorPicker", EditAlpha = false, PresetsVisible = false, CanAddSwatches = false, ColorModesVisible = false,
            HexVisible = false, SamplerVisible = false, SlidersVisible = false, PickerShape = ColorPicker.PickerShapeType.HsvRectangle,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        body.AddChild(new Label { Text = T("Cualquier color", "Any colour") });
        body.AddChild(picker);

        var swatches = VinylSwatches(album);
        body.AddChild(new Label
        {
            Text = swatches.FromCover ? T("Colores de la portada", "Colours of the cover") : T("Colores clásicos (el álbum no tiene portada)", "Classic colours (the album has no cover)")
        });
        var grid = new GridContainer { Name = "VinylColorSwatches", Columns = 6 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        body.AddChild(grid);
        var route = new List<Control> { hex };
        foreach (string swatch in swatches.Colors)
        {
            var button = new Button
            {
                Name = $"VinylColorSwatch{grid.GetChildCount()}", CustomMinimumSize = new Vector2(52, 52), TooltipText = "#" + swatch.ToUpperInvariant(),
                AccessibilityName = T("Color ", "Colour ") + "#" + swatch.ToUpperInvariant()
            };
            var color = new Color("#" + swatch);
            foreach (var (state, border) in new[] { ("normal", 0), ("hover", 2), ("pressed", 3), ("focus", 3) })
            {
                var style = new StyleBoxFlat { BgColor = color, BorderColor = _display.HighContrast ? Colors.Yellow : new Color("e8c27a") };
                style.SetCornerRadiusAll(8);
                style.SetBorderWidthAll(border);
                if (state == "normal")
                {
                    style.BorderColor = new Color(1, 1, 1, 0.25f);
                    style.SetBorderWidthAll(1);
                }
                button.AddThemeStyleboxOverride(state, style);
            }
            button.Pressed += () => hex.Text = "#" + swatch.ToUpperInvariant();
            button.Pressed += () => Choose(swatch);
            grid.AddChild(button);
            route.Add(button);
        }
        var original = new Button { Name = "VinylColorOriginal", Text = T("Color original", "Original colour") };
        original.Pressed += () =>
        {
            hex.Text = "";
            Choose(null);
        };
        body.AddChild(original);
        route.Add(original);
        route.Add(cancel);
        route.Add(apply);

        picker.ColorChanged += color =>
        {
            string value = color.ToHtml(false).ToLowerInvariant();
            hex.Text = "#" + value.ToUpperInvariant();
            Choose(value, fromPicker: true);
        };

        void Choose(string? value, bool fromPicker = false)
        {
            chosen = value;
            if (!fromPicker)
                picker.Color = value is null ? OwnPressing(album.Id) : new Color("#" + value);
            sample.Color = value is null ? new Color(0, 0, 0, 0) : new Color("#" + value);
            status.Text = value is null ? T("Color propio del álbum", "The album's own colour") : "#" + value.ToUpperInvariant();
            PaintAlbumRecords(album.Id, value is null ? null : new Color("#" + value));
        }
        hex.TextChanged += text =>
        {
            if (text.Trim().Length == 0)
            {
                Choose(null);
                return;
            }
            if (MusicPreferences.NormalizeHex(text) is { } value)
                Choose(value);
            else
                status.Text = T("Escribe un color como #A01E2B.", "Type a colour such as #A01E2B.");
        };
        hex.TextSubmitted += _ => apply.EmitSignal(BaseButton.SignalName.Pressed);
        hex.Text = before is null ? "" : "#" + before.ToUpperInvariant();
        Choose(before);

        apply.Pressed += () =>
        {
            applied = true;
            var preferences = _database.Music.GetPreferences(profileId);
            var colors = new Dictionary<long, string>(preferences.VinylColors);
            if (chosen is null)
                colors.Remove(album.Id);
            else
                colors[album.Id] = chosen;
            _database.Music.SavePreferences(profileId, preferences with { VinylColors = colors });
            dialog.Hide();
            changed?.Invoke();
        };
        // User's instruction (2026-12-14): the songs of the turntable step aside while the colour is chosen.
        var songs = GetTree().Root.FindChildren("ShelfRecordTracksPanel", "Control", true, false).OfType<Control>().Where(card => card.Visible).ToList();
        foreach (var card in songs)
            card.Visible = false;
        // Closed without Apply: the records go back to the colour they had.
        dialog.PopupHide += () =>
        {
            foreach (var card in songs.Where(IsInstanceValid))
                card.Visible = true;
            if (!applied)
                PaintAlbumRecords(album.Id, before is null ? null : new Color("#" + before));
        };
        SetFocusCycle(route);
        OpenPreferencesDialog(dialog, new Vector2I(460, 900), grid.GetChildCount() > 0 ? (Control)grid.GetChild(0) : hex);
    }

    /// <summary>The colour an album's record has without a chosen one, read from a record on screen.</summary>
    private Color OwnPressing(long albumId) => GetTree().Root.FindChildren("VinylRecord", "Node3D", true, false).OfType<Node3D>()
        .FirstOrDefault(record => record.GetMeta("album", 0L).AsInt64() == albumId) is { } found
            ? found.GetMeta("pressing", new Color("0d0d0f")).AsColor() : new Color("0d0d0f");

    /// <summary>Paints every record of the album now in the scene: the one on the turntable, in the inspection or in the XMB.</summary>
    private void PaintAlbumRecords(long albumId, Color? color)
    {
        foreach (var node in GetTree().Root.FindChildren("VinylRecord", "Node3D", true, false))
            if (node is Node3D record && record.GetMeta("album", 0L).AsInt64() == albumId)
                PaintRecord(record, color);
    }

    /// <summary>The colours of the album's cover, or the classic colours when it has none.</summary>
    private (IReadOnlyList<string> Colors, bool FromCover) VinylSwatches(MusicAlbum album)
    {
        var cover = LoadGridMedia(album.Cover, reduceMotion: true)?.Frames[0];
        using var image = cover?.GetImage();
        if (image is null || image.IsEmpty())
            return (ClassicVinylColors, false);
        if (image.IsCompressed())
            image.Decompress();
        image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() > 128)
            image.Resize(128, Math.Max(1, image.GetHeight() * 128 / image.GetWidth()), Image.Interpolation.Bilinear);
        var found = CoverPalette.Swatches(image.GetData(), image.GetWidth(), image.GetHeight(), 12)
            .Select(color => new Color(color.R, color.G, color.B).ToHtml(false)).ToList();
        return found.Count == 0 ? (ClassicVinylColors, false) : (found, true);
    }
}
