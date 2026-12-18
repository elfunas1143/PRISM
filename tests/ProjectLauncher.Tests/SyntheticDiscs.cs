using System.Numerics;
using ProjectLauncher.Core;

namespace ProjectLauncher.Tests;

/// <summary>
/// Photos drawn by the tests themselves (free of any rights): records of every kind, CDs, DVDs, labels, sleeves and
/// hands on plain or textured backgrounds, with sensor noise.
/// </summary>
public static class SyntheticDiscs
{
    public enum Surface { Black, Solid, Marbled, Splatter, Transparent, Picture }

    public static RgbaImage Canvas(int width, int height, Vector3 colour, bool texture = false, int seed = 1)
    {
        var image = new RgbaImage(width, height);
        var random = new Random(seed);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var c = colour;
                if (texture)
                    // Wood-like grain of a table.
                    c *= 0.85f + 0.15f * MathF.Sin(x * 0.05f + MathF.Sin(y * 0.02f) * 3);
                Put(image, x, y, c, 1);
            }
        return image;
    }

    public static void Noise(RgbaImage image, int amount = 4, int seed = 3)
    {
        var random = new Random(seed);
        for (int index = 0; index < image.Pixels.Length; index++)
        {
            if (index % 4 == 3)
                continue;
            image.Pixels[index] = (byte)Math.Clamp(image.Pixels[index] + random.Next(-amount, amount + 1), 0, 255);
        }
    }

    public static void Vinyl(RgbaImage image, DiscEllipse ellipse, Surface surface = Surface.Black, Vector3? colour = null,
        float label = 0.33f, float hole = 0.025f, bool grooves = true, int seed = 5)
    {
        var tint = colour ?? new Vector3(0.05f, 0.05f, 0.06f);
        var labelColour = new Vector3(0.92f, 0.78f, 0.25f);
        var random = new Random(seed);
        var blobs = Enumerable.Range(0, 40).Select(_ => (new Vector2(random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1), 0.03f + random.NextSingle() * 0.06f,
            new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle()))).ToArray();
        Fill(image, ellipse, (u, v, rho, background) =>
        {
            if (rho < hole)
                return null;
            if (surface == Surface.Picture)
            {
                float angle = MathF.Atan2(v, u);
                return new Vector3(0.5f + 0.5f * MathF.Sin(angle * 3), 0.5f + 0.5f * MathF.Sin(rho * 9), 0.6f + 0.4f * MathF.Cos(angle * 2 + rho * 4));
            }
            if (rho < label)
            {
                // A printed label with a ring and a title band.
                if (MathF.Abs(rho - label * 0.8f) < label * 0.05f || MathF.Abs(v) < label * 0.08f && rho > label * 0.3f)
                    return new Vector3(0.15f, 0.1f, 0.35f);
                return labelColour;
            }
            Vector3 c = surface switch
            {
                Surface.Marbled => Vector3.Lerp(tint, new Vector3(0.95f, 0.95f, 0.9f), 0.5f + 0.5f * MathF.Sin(u * 7 + MathF.Sin(v * 5) * 2.5f)),
                Surface.Splatter => blobs.Any(blob => Vector2.Distance(blob.Item1, new Vector2(u, v)) < blob.Item2)
                    ? blobs.First(blob => Vector2.Distance(blob.Item1, new Vector2(u, v)) < blob.Item2).Item3 : tint,
                Surface.Transparent => Vector3.Lerp(background, new Vector3(1f, 0.55f, 0.1f), 0.22f),
                _ => tint
            };
            // The run-out area near the label is smooth; the grooves fill the rest, with a soft sheen.
            if (grooves && rho > label + 0.06f && rho < 0.97f)
            {
                float radius = rho * ellipse.Minor;
                c *= 0.82f + 0.18f * (0.5f + 0.5f * MathF.Sin(radius * MathF.PI * 0.9f));
                c += new Vector3(0.05f) * MathF.Max(0, MathF.Cos(MathF.Atan2(v, u) * 2));
            }
            if (rho > 0.975f)
                c = surface == Surface.Transparent ? new Vector3(0.95f, 0.75f, 0.45f) : c * 1.3f + new Vector3(0.06f);
            return c;
        });
    }

    public static void OpticalDisc(RgbaImage image, DiscEllipse ellipse, bool printed = false)
    {
        Fill(image, ellipse, (u, v, rho, background) =>
        {
            if (rho < 0.125f)
                return null;
            if (rho < 0.28f)
                return Vector3.Lerp(background, new Vector3(0.85f, 0.87f, 0.9f), 0.55f);
            if (rho < 0.33f)
                return new Vector3(0.78f, 0.8f, 0.82f);
            if (printed)
                return new Vector3(0.2f, 0.4f, 0.8f);
            // Silver with a rainbow that turns with the angle.
            float angle = MathF.Atan2(v, u) * 2;
            var rainbow = new Vector3(0.5f + 0.5f * MathF.Sin(angle), 0.5f + 0.5f * MathF.Sin(angle + 2.1f), 0.5f + 0.5f * MathF.Sin(angle + 4.2f));
            return Vector3.Lerp(new Vector3(0.82f, 0.83f, 0.86f), rainbow, 0.45f);
        });
    }

    /// <summary>A record's centre label alone, filling the picture.</summary>
    public static void LabelAlone(RgbaImage image, DiscEllipse ellipse)
    {
        Fill(image, ellipse, (u, v, rho, background) =>
        {
            if (rho < 0.072f)
                return null;
            if (MathF.Abs(rho - 0.8f) < 0.04f)
                return new Vector3(0.1f, 0.1f, 0.3f);
            if (MathF.Abs(v) < 0.1f && rho > 0.2f)
                return new Vector3(0.9f, 0.2f, 0.2f);
            return new Vector3(0.95f, 0.85f, 0.3f);
        });
    }

    /// <summary>A sleeve (or a hand, or a box): an axis-aligned rectangle of colours.</summary>
    public static void Sleeve(RgbaImage image, int x0, int y0, int x1, int y1)
    {
        for (int y = Math.Max(0, y0); y < Math.Min(image.Height, y1); y++)
            for (int x = Math.Max(0, x0); x < Math.Min(image.Width, x1); x++)
            {
                float u = (x - x0) / (float)(x1 - x0), v = (y - y0) / (float)(y1 - y0);
                Put(image, x, y, new Vector3(0.2f + 0.6f * u, 0.3f + 0.4f * MathF.Sin(v * 6), 0.7f - 0.4f * u), 1);
            }
    }

    private static void Fill(RgbaImage image, DiscEllipse ellipse, Func<float, float, float, Vector3, Vector3?> shade)
    {
        int x0 = Math.Max(0, (int)(ellipse.X - ellipse.Major - 2)), x1 = Math.Min(image.Width, (int)(ellipse.X + ellipse.Major + 3));
        int y0 = Math.Max(0, (int)(ellipse.Y - ellipse.Major - 2)), y1 = Math.Min(image.Height, (int)(ellipse.Y + ellipse.Major + 3));
        float cos = MathF.Cos(ellipse.Angle), sin = MathF.Sin(ellipse.Angle);
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                float dx = x + 0.5f - ellipse.X, dy = y + 0.5f - ellipse.Y;
                float u = (dx * cos + dy * sin) / ellipse.Major, v = (-dx * sin + dy * cos) / ellipse.Minor;
                float rho = MathF.Sqrt(u * u + v * v);
                float alpha = Math.Clamp((1 - rho) * ellipse.Minor + 0.5f, 0, 1);
                if (alpha <= 0)
                    continue;
                var (r, g, b, _) = image.Get(x, y);
                var background = new Vector3(r, g, b) / 255f;
                if (shade(u, v, rho, background) is not { } colour)
                    continue;
                Put(image, x, y, Vector3.Lerp(background, colour, alpha), 1);
            }
    }

    private static void Put(RgbaImage image, int x, int y, Vector3 colour, float alpha) =>
        image.Set(x, y, (byte)Math.Clamp(colour.X * 255, 0, 255), (byte)Math.Clamp(colour.Y * 255, 0, 255), (byte)Math.Clamp(colour.Z * 255, 0, 255),
            (byte)Math.Clamp(alpha * 255, 0, 255));
}
