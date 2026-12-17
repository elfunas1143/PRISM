using Godot;

/// <summary>
/// The identity of PRISM ("One collection. Many worlds."): the emblem of the infinite prism, its colours and its
/// letter-spaced wordmark. The emblem is drawn by tools/branding/make_prism_logo.py and embedded in the assembly, so
/// Godot never imports it.
/// </summary>
public static class PrismBrand
{
    /// <summary>The deep violet behind the emblem.</summary>
    public static readonly Color Background = new(0.075f, 0.067f, 0.118f);
    /// <summary>The pale lavender of the name.</summary>
    public static readonly Color Name = new(0.95f, 0.92f, 1f);
    /// <summary>The soft violet of the slogan.</summary>
    public static readonly Color Slogan = new(0.73f, 0.65f, 0.93f);

    private static ImageTexture? _emblem;

    /// <summary>The emblem on a transparent background, 1024 px.</summary>
    public static ImageTexture? Emblem
    {
        get
        {
            if (_emblem is not null && GodotObject.IsInstanceValid(_emblem))
                return _emblem;
            using var stream = typeof(PrismBrand).Assembly.GetManifestResourceStream("Branding.prism-emblem.png");
            if (stream is null)
                return null;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var image = new Image();
            if (image.LoadPngFromBuffer(memory.ToArray()) != Error.Ok)
                return null;
            image.GenerateMipmaps();
            return _emblem = ImageTexture.CreateFromImage(image);
        }
    }

    /// <summary>
    /// A centred, letter-spaced line of the identity. The spacing follows every letter, the last one included, so the
    /// line is shifted by that much to stay optically centred.
    /// </summary>
    public static Control Wordmark(string nodeName, string text, int size, Color color, float tracking, bool bold)
    {
        size = Math.Max(10, size);
        int spacing = (int)Math.Round(size * tracking);
        var font = new FontVariation { BaseFont = XmbKit.Medium, VariationEmbolden = bold ? 0.9f : 0f };
        font.SetSpacing(TextServer.SpacingType.Glyph, spacing);
        var label = new Label
        {
            Name = nodeName, Text = text, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        var margin = new MarginContainer { Name = nodeName + "Line", MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", spacing);
        margin.AddChild(label);
        return margin;
    }
}
