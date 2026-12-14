namespace ProjectLauncher.Core;

/// <summary>A colour with channels from 0 to 1.</summary>
public readonly record struct PaletteColor(float R, float G, float B)
{
    public float Luminance => 0.2126f * R + 0.7152f * G + 0.0722f * B;

    public float Saturation
    {
        get
        {
            float max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B));
            return max <= 0 ? 0 : (max - min) / max;
        }
    }

    public PaletteColor Scale(float factor) => new(Math.Clamp(R * factor, 0, 1), Math.Clamp(G * factor, 0, 1), Math.Clamp(B * factor, 0, 1));

    public PaletteColor Mix(PaletteColor other, float amount) =>
        new(R + (other.R - R) * amount, G + (other.G - G) * amount, B + (other.B - B) * amount);
}

/// <summary>
/// The colours of the full-screen player, taken from the album cover (R8, «colores adaptados a la portada»): a dark
/// background from the cover's dominant colour, a second, deeper background for the gradient, and an accent from its
/// most vivid colour that stands apart from the dominant one, kept light enough to read on the background.
/// </summary>
public sealed record CoverPalette(PaletteColor Background, PaletteColor Deep, PaletteColor Accent)
{
    public static CoverPalette Neutral { get; } = new(new(0.11f, 0.11f, 0.13f), new(0.04f, 0.04f, 0.05f), new(0.98f, 0.36f, 0.42f));

    /// <summary>The palette of an RGBA8 image; an empty or fully transparent image gives the neutral palette.</summary>
    public static CoverPalette From(ReadOnlySpan<byte> rgba, int width, int height)
    {
        if (width <= 0 || height <= 0 || rgba.Length < width * height * 4)
            return Neutral;
        // About 4 000 samples whatever the size; 4-bit buckets per channel find the frequent colours.
        int step = Math.Max(1, (int)Math.Sqrt(width * (double)height / 4000));
        var buckets = new Dictionary<int, (int Count, float R, float G, float B)>();
        float sumR = 0, sumG = 0, sumB = 0;
        int samples = 0;
        for (int y = 0; y < height; y += step)
        {
            for (int x = 0; x < width; x += step)
            {
                int at = (y * width + x) * 4;
                if (rgba[at + 3] < 128)
                    continue;
                float r = rgba[at] / 255f, g = rgba[at + 1] / 255f, b = rgba[at + 2] / 255f;
                sumR += r;
                sumG += g;
                sumB += b;
                samples++;
                int key = (rgba[at] >> 4) << 8 | (rgba[at + 1] >> 4) << 4 | rgba[at + 2] >> 4;
                var bucket = buckets.GetValueOrDefault(key);
                buckets[key] = (bucket.Count + 1, bucket.R + r, bucket.G + g, bucket.B + b);
            }
        }
        if (samples == 0)
            return Neutral;
        var average = new PaletteColor(sumR / samples, sumG / samples, sumB / samples);
        // The dominant colour: the most frequent bucket. It sets the background, so a cover reads as its main colour.
        var top = buckets.Values.MaxBy(bucket => bucket.Count);
        var dominant = new PaletteColor(top.R / top.Count, top.G / top.Count, top.B / top.Count);
        // The accent: frequent, vivid and different from the dominant colour; very dark or washed-out buckets count little.
        PaletteColor accent = dominant;
        double best = -1;
        foreach (var (count, r, g, b) in buckets.Values)
        {
            var color = new PaletteColor(r / count, g / count, b / count);
            float light = color.Luminance;
            double distance = Math.Sqrt(Math.Pow(color.R - dominant.R, 2) + Math.Pow(color.G - dominant.G, 2) + Math.Pow(color.B - dominant.B, 2));
            double score = count * (0.1 + color.Saturation) * (0.3 + distance) * (light is < 0.08f or > 0.95f ? 0.2 : 1);
            if (score > best)
            {
                best = score;
                accent = color;
            }
        }
        // Readable on the dark background: lighten a dark accent towards white.
        if (accent.Luminance < 0.45f)
            accent = accent.Mix(new PaletteColor(1, 1, 1), Math.Clamp((0.45f - accent.Luminance) / 0.55f + 0.15f, 0, 0.8f));
        // The background keeps the cover's hue but stays dark, so white text always reads.
        var background = Darken(dominant.Mix(average, 0.2f), 0.22f);
        return new CoverPalette(background, Darken(background, 0.08f), accent);
    }

    /// <summary>
    /// The colours that make up a cover, most frequent first (instrucción del usuario, 2026-12-14: suggestions for the
    /// record's colour): up to <paramref name="count"/> colours, each clearly different from those before it.
    /// </summary>
    public static IReadOnlyList<PaletteColor> Swatches(ReadOnlySpan<byte> rgba, int width, int height, int count = 8)
    {
        var found = new List<PaletteColor>();
        if (width <= 0 || height <= 0 || rgba.Length < width * height * 4 || count <= 0)
            return found;
        int step = Math.Max(1, (int)Math.Sqrt(width * (double)height / 4000));
        var buckets = new Dictionary<int, (int Count, float R, float G, float B)>();
        for (int y = 0; y < height; y += step)
        {
            for (int x = 0; x < width; x += step)
            {
                int at = (y * width + x) * 4;
                if (rgba[at + 3] < 128)
                    continue;
                // 3-bit buckets gather the shades of one colour.
                int key = (rgba[at] >> 5) << 6 | (rgba[at + 1] >> 5) << 3 | rgba[at + 2] >> 5;
                var bucket = buckets.GetValueOrDefault(key);
                buckets[key] = (bucket.Count + 1, bucket.R + rgba[at] / 255f, bucket.G + rgba[at + 1] / 255f, bucket.B + rgba[at + 2] / 255f);
            }
        }
        // Several passes: first only colours far apart, then closer ones, so a cover of few colours still gives several.
        var ordered = buckets.Values.OrderByDescending(bucket => bucket.Count).Select(bucket => new PaletteColor(bucket.R / bucket.Count, bucket.G / bucket.Count, bucket.B / bucket.Count)).ToList();
        foreach (float apart in new[] { 0.28f, 0.16f, 0.08f })
        {
            foreach (var color in ordered)
            {
                if (found.Count >= count)
                    return found;
                if (found.All(other => Distance(other, color) >= apart))
                    found.Add(color);
            }
        }
        return found;
    }

    private static float Distance(PaletteColor a, PaletteColor b) =>
        MathF.Sqrt((a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B));

    private static PaletteColor Darken(PaletteColor color, float target)
    {
        float light = Math.Max(0.001f, color.Luminance);
        return light <= target ? color : color.Scale(target / light);
    }
}
