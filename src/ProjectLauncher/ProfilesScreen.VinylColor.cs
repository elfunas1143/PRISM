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
        // A record of this album already turning on screen is the sample: the window stands at the side and lets it be
        // seen. Without one, the window shows its own.
        bool beside = GetTree().Root.FindChildren("VinylRecord", "Node3D", true, false).OfType<Node3D>().Any(record => record.GetMeta("album", 0L).AsInt64() == album.Id);
        string heading = T("Color del vinilo", "Record colour");
        UniversalWindow window;
        PrismUi ui;
        VBoxContainer column;
        Button cancel;
        if (beside)
        {
            (window, ui, var board) = CreatePrismWindow("VinylColor", heading, opener, back: Colors.Transparent);
            var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
            ui.Pin(board, center, 24, 0, null, 0);
            var box = ui.Panel(ui.Window, 26, 2, ui.Stroke, 28, 26);
            box.Name = "Box";
            box.MouseFilter = MouseFilterEnum.Stop;
            box.CustomMinimumSize = ui.V(520, 0);
            center.AddChild(box);
            column = ui.Column(18, "BoxColumn");
            box.AddChild(column);
            RetireActions(window);
            cancel = BoxHeading(ui, column, heading, window.Dialog);
        }
        else
            (window, ui, column, cancel) = CreateMusicBox("VinylColor", heading, opener, 1100);
        var dialog = window.Dialog;
        string? chosen = before;
        bool applied = false;

        var parts = ui.Row(36);
        column.AddChild(parts);
        MusicSleeveParts? sample = null;
        var left = ui.Column(18);
        if (!beside)
        {
            parts.AddChild(left);
            var place = ui.Panel(ui.PanelMid with { A = 0.6f }, 18);
            place.CustomMinimumSize = ui.V(380, 340);
            left.AddChild(place);
            var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
            place.AddChild(center);
            sample = MusicSleeve("VinylColorSample", ui.Pi(300), ui.Pi(300), 0, 0, discOnly: true);
            // The cover is the label at the centre of the coloured record.
            sample.Cover.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
            sample.Cover.Position = ui.V(99, 99);
            sample.Cover.Size = ui.V(102, 102);
            sample.Cover.Texture = LoadGridMedia(album.Cover, reduceMotion: true)?.Frames[0];
            center.AddChild(sample.Root);
        }
        var body = ui.Column(18);
        SetWide(body);
        parts.AddChild(body);
        var picker = new ColorPicker
        {
            Name = "VinylColorPicker", EditAlpha = false, PresetsVisible = false, CanAddSwatches = false, ColorModesVisible = false,
            HexVisible = false, SamplerVisible = false, SlidersVisible = false, PickerShape = ColorPicker.PickerShapeType.HsvRectangle,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        // User's instruction (2026-12-14): a picker for any colour, besides HEX and the cover's colours.
        var any = ui.Field(T("Cualquier color", "Any colour"), picker);
        (beside ? body : left).AddChild(any);

        var hex = ui.Input("VinylColorHex", placeholder: "#1A1A1A");
        hex.MaxLength = 7;
        hex.AccessibilityName = T("Color en hexadecimal", "Hexadecimal colour");
        Action<string?> choose = _ => { };
        var rows = new List<IEnumerable<Control?>> { new Control?[] { cancel } };
        var swatchButtons = new List<(Button Button, string Color)>();
        var swatches = VinylSwatches(album);
        HFlowContainer Swatches(string name, string caption, IReadOnlyList<string> colors)
        {
            var flow = new HFlowContainer { Name = name, MouseFilter = MouseFilterEnum.Ignore };
            flow.AddThemeConstantOverride("h_separation", ui.Pi(14));
            flow.AddThemeConstantOverride("v_separation", ui.Pi(12));
            body.AddChild(ui.Field(caption, flow, 12));
            foreach (string swatch in colors)
            {
                var button = new Button
                {
                    Name = $"VinylColorSwatch{swatchButtons.Count}", CustomMinimumSize = ui.V(64, 64), TooltipText = "#" + swatch.ToUpperInvariant(),
                    AccessibilityName = T("Color ", "Colour ") + "#" + swatch.ToUpperInvariant(), MouseDefaultCursorShape = CursorShape.PointingHand
                };
                button.Pressed += () => hex.Text = "#" + swatch.ToUpperInvariant();
                button.Pressed += () => choose(swatch);
                flow.AddChild(button);
                swatchButtons.Add((button, swatch));
            }
            rows.Add(flow.GetChildren().OfType<Control>().ToArray());
            return flow;
        }
        if (swatches.FromCover)
            Swatches("VinylColorSwatches", T("De la portada", "From the cover"), [.. swatches.Colors.Take(beside ? 10 : 12)]);
        Swatches("VinylColorClassics", T("Clásicos", "Classics"), ClassicVinylColors);
        body.AddChild(ui.Field(T("Color HEX", "HEX colour"), hex));
        rows.Add([hex]);
        var status = ui.Label("", 17, 400, ui.Soft, 25, wrap: true, name: "VinylColorStatus");
        body.AddChild(status);
        var foot = ui.Row(14);
        body.AddChild(foot);
        var original = ui.Button("VinylColorOriginal", T("Color original", "Original colour"), "rotate-left");
        original.Pressed += () =>
        {
            hex.Text = "";
            choose(null);
        };
        foot.AddChild(original);
        foot.AddChild(PrismUi.Spring());
        var apply = ui.Button("Apply", T("Guardar", "Save"), "check", PrismButton.Main);
        foot.AddChild(apply);
        rows.Add([original, apply]);

        choose = value => Choose(value);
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
            if (sample is not null)
            {
                sample.Record = value is null ? OwnPressing(album.Id) : new Color("#" + value);
                sample.Disc.QueueRedraw();
            }
            foreach (var (button, color) in swatchButtons)
                PaintSwatch(ui, button, new Color("#" + color), color == value);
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
        SetFocusRows(null, [.. rows]);
        OpenFullScreenWindow(dialog, swatchButtons[0].Button);
    }

    private static void PaintSwatch(PrismUi ui, Button button, Color color, bool on)
    {
        foreach (string state in new[] { "normal", "hover", "pressed" })
            button.AddThemeStyleboxOverride(state, ui.Box(color, 32, on ? 4 : 2, on ? ui.Main : ui.Edge));
        button.AddThemeStyleboxOverride("focus", ui.Ring(32));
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
