using System.Numerics;

namespace ProjectLauncher.Core;

/// <summary>What a round object in a photo most likely is.</summary>
public enum DiscKind { Vinyl, PictureDisc, Cd, Dvd, BluRay, LabelOnly, OtherRound, Uncertain }

/// <summary>The classes the results are sorted into (section 6 of the vinyl search): explainable, without any AI model.</summary>
public enum DiscConfidence { High, Medium, Low, Incomplete, UncertainFormat, Invalid }

/// <summary>An ellipse in the source picture: centre, semi-axes (major ≥ minor) and the major axis' angle in radians.</summary>
public readonly record struct DiscEllipse(float X, float Y, float Major, float Minor, float Angle)
{
    public float Ratio => Major > 0 ? Minor / Major : 0;

    /// <summary>The point of the picture for a point of the unit disc (the record seen from the front).</summary>
    public Vector2 Map(float u, float v)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        float px = u * Major, py = v * Minor;
        return new Vector2(X + px * cos - py * sin, Y + px * sin + py * cos);
    }

    /// <summary>The normalised radius of a picture point: 1 on the ellipse, less inside.</summary>
    public float Radius(float x, float y)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        float dx = x - X, dy = y - Y;
        float u = (dx * cos + dy * sin) / Math.Max(1e-3f, Major), v = (-dx * sin + dy * cos) / Math.Max(1e-3f, Minor);
        return MathF.Sqrt(u * u + v * v);
    }

    /// <summary>The direction of a picture point in the record's own frame, from 0 to 2π.</summary>
    public float Direction(float x, float y)
    {
        float cos = MathF.Cos(Angle), sin = MathF.Sin(Angle);
        float dx = x - X, dy = y - Y;
        float u = (dx * cos + dy * sin) / Math.Max(1e-3f, Major), v = (-dx * sin + dy * cos) / Math.Max(1e-3f, Minor);
        float angle = MathF.Atan2(v, u);
        return angle < 0 ? angle + 2 * MathF.PI : angle;
    }

    public DiscEllipse Scaled(float factor) => new(X * factor, Y * factor, Major * factor, Minor * factor, Angle);
}

/// <summary>One reason for a decision, in both languages, with its weight (positive: a vinyl record; negative: not one).</summary>
public sealed record DiscEvidence(string Spanish, string English, float Weight);

/// <summary>Where a picture came from, as far as it says what it shows: the edition's format and its texts.</summary>
public sealed record DiscHints(MusicFormat EditionFormat = MusicFormat.Unknown, string Description = "", int AlbumMatch = 100)
{
    public static DiscHints None { get; } = new();
}

/// <summary>A round object found in a picture, measured and classified.</summary>
public sealed record DetectedDisc(int Index, DiscEllipse Ellipse, float Coverage, float FitError, DiscKind Kind, float VinylProbability,
    IReadOnlyList<DiscEvidence> Evidence)
{
    /// <summary>Partly hidden or cut by the picture's edge: the visible part is kept, the rest stays transparent.</summary>
    public bool Incomplete { get; init; }
    /// <summary>Another disc lies over this one.</summary>
    public bool Overlapped { get; init; }
    /// <summary>The label and the centre hole, as a share of the record's radius (0: not seen).</summary>
    public float LabelRatio { get; init; }
    public float HoleRatio { get; init; }
    public bool Grooves { get; init; }
    /// <summary>A clear or translucent record through which the background shows: kept, but lower quality.</summary>
    public bool Translucent { get; init; }
    /// <summary>The outline is not a clean ellipse (a shaped record, a blurred edge): no perspective correction is applied.</summary>
    public bool IrregularOutline { get; init; }
    /// <summary>Seen at too steep an angle to be corrected reliably.</summary>
    public bool TooSteep { get; init; }
    /// <summary>For each of 120 directions around the record, whether its edge is seen there (false: hidden or cut).</summary>
    public IReadOnlyList<bool> VisibleOutline { get; init; } = [];
    /// <summary>The shorter diameter in pixels of the source picture: the real resolution of the record.</summary>
    public int SourceDiameter => (int)MathF.Round(Ellipse.Minor * 2);
}

/// <summary>A record cut out of a picture: a square texture with a transparent background, centred, for the 3D model.</summary>
public sealed record ExtractedDisc(DetectedDisc Disc, RgbaImage Texture, IReadOnlyList<DiscEvidence> Transformations)
{
    public byte[] Png() => PngCodec.Encode(Texture);
}

/// <summary>The detection of every record in a picture and the extraction of the usable ones.</summary>
public sealed record DiscAnalysis(int Width, int Height, IReadOnlyList<DetectedDisc> Discs, IReadOnlyList<ExtractedDisc> Extracted);

/// <summary>
/// Finds and cuts out vinyl records in photos with classic computer vision written here, without OpenCV or a
/// segmentation model (both evaluated; see docs/VINYL_SEARCH.md): edges (Sobel with thinning), centres voted along the
/// gradient (Hough transform for circles), the outline of each candidate followed around its centre by dynamic
/// programming and fitted with an ellipse (direct least squares with RANSAC), then the record's anatomy measured in
/// its frontal view: label, centre hole, concentric grooves, reflections. A round shape alone never makes a vinyl
/// record: the evidence (geometry, look and where the picture came from) is weighed and every reason is kept.
/// Everything runs on the CPU in a few hundred milliseconds per picture.
/// </summary>
public static class DiscDetector
{
    /// <summary>The longer side the search works at; the cut-out is sampled from the full picture.</summary>
    public const int WorkingSide = 640;
    private const int Bins = 120;

    /// <summary>
    /// An optional segmentation step for difficult photos (SAM 2 or another model in a separate process). Not part of
    /// the standard installation: without it the detection works as it is.
    /// </summary>
    public static IDiscSegmenter? Segmenter { get; set; }

    public static DiscAnalysis Analyse(RgbaImage source, DiscHints? hints = null, CancellationToken cancellation = default)
    {
        hints ??= DiscHints.None;
        var work = source.Downscaled(WorkingSide, out float scale);
        var gray = Blur(Blur(work.Luminance(), work.Width, work.Height), work.Width, work.Height);
        var (magnitude, gx, gy) = Gradients(gray, work.Width, work.Height);
        var edges = Thin(magnitude, gx, gy, work.Width, work.Height);
        cancellation.ThrowIfCancellationRequested();
        int minSide = Math.Min(work.Width, work.Height), maxSide = Math.Max(work.Width, work.Height);
        int rMin = Math.Max(10, (int)(minSide * 0.09f)), rMax = Math.Max(rMin + 4, (int)(maxSide * 0.6f));
        var centres = VoteCentres(edges, gx, gy, magnitude, work.Width, work.Height, rMin, rMax);
        cancellation.ThrowIfCancellationRequested();

        var found = new List<(DiscEllipse Ellipse, float Coverage, float Error, bool[] Visible)>();
        foreach (var centre in centres)
        {
            cancellation.ThrowIfCancellationRequested();
            if (Outline(edges, gx, gy, magnitude, work.Width, work.Height, centre, rMin, rMax) is { } fitted)
                found.Add(fitted);
        }
        // The same record found from two centres, and the label found as a record of its own, are one record.
        var kept = new List<(DiscEllipse Ellipse, float Coverage, float Error, bool[] Visible)>();
        foreach (var item in found.OrderByDescending(item => item.Coverage * MathF.Sqrt(item.Ellipse.Major)))
        {
            bool duplicate = kept.Any(other =>
            {
                float distance = Vector2.Distance(new(item.Ellipse.X, item.Ellipse.Y), new(other.Ellipse.X, other.Ellipse.Y));
                float bigger = Math.Max(item.Ellipse.Major, other.Ellipse.Major);
                return distance < bigger * 0.18f
                    // An arc of the label, a groove band or a reflection fitted inside a record that was found whole: an
                    // ellipse almost entirely within it and less complete is part of it, not a record lying on it.
                    || item.Coverage < 0.9f && item.Coverage < other.Coverage && Inside(item.Ellipse, other.Ellipse) >= 0.85f;
            });
            if (!duplicate && item.Coverage >= 0.45f)
                kept.Add(item);
        }
        kept = kept.Take(8).ToList();

        var background = BorderColour(source);
        var discs = new List<DetectedDisc>();
        var sourceEllipses = kept.Select(item => item.Ellipse.Scaled(1 / scale)).ToArray();
        for (int index = 0; index < kept.Count; index++)
        {
            cancellation.ThrowIfCancellationRequested();
            var ellipse = sourceEllipses[index];
            // A disc that overlaps a more complete one is under it.
            bool overlapped = Enumerable.Range(0, kept.Count).Any(other => other != index && kept[other].Coverage > kept[index].Coverage + 0.02f
                && Overlap(sourceEllipses[other], ellipse));
            bool cut = ellipse.X - ellipse.Major < -2 || ellipse.Y - ellipse.Major < -2 || ellipse.X + ellipse.Major > source.Width + 2
                || ellipse.Y + ellipse.Major > source.Height + 2;
            discs.Add(Classify(source, index, ellipse, kept[index].Coverage, kept[index].Error, background, hints) with
            {
                Overlapped = overlapped,
                VisibleOutline = kept[index].Visible,
                Incomplete = overlapped || cut || kept[index].Coverage < 0.85f
            });
        }
        // Left to right, then top to bottom: an order that is seen, never an invented disc number.
        discs = discs.OrderBy(disc => MathF.Round(disc.Ellipse.Y / Math.Max(1, source.Height / 3f))).ThenBy(disc => disc.Ellipse.X)
            .Select((disc, order) => disc with { Index = order }).ToList();
        var extracted = new List<ExtractedDisc>();
        foreach (var disc in discs)
        {
            cancellation.ThrowIfCancellationRequested();
            if (disc.TooSteep || disc.SourceDiameter < 96)
                continue;
            var over = discs.Where(other => other != disc && other.Coverage > disc.Coverage + 0.02f && Overlap(other.Ellipse, disc.Ellipse))
                .Select(other => other.Ellipse).ToArray();
            extracted.Add(Extract(source, disc, over, background));
        }
        return new DiscAnalysis(source.Width, source.Height, discs, extracted);
    }

    // ---- Edges ----

    private static float[] Blur(float[] input, int width, int height)
    {
        var temp = new float[input.Length];
        var output = new float[input.Length];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int left = Math.Max(0, x - 1), right = Math.Min(width - 1, x + 1);
                temp[y * width + x] = (input[y * width + left] + 2 * input[y * width + x] + input[y * width + right]) / 4;
            }
        for (int y = 0; y < height; y++)
        {
            int up = Math.Max(0, y - 1), down = Math.Min(height - 1, y + 1);
            for (int x = 0; x < width; x++)
                output[y * width + x] = (temp[up * width + x] + 2 * temp[y * width + x] + temp[down * width + x]) / 4;
        }
        return output;
    }

    private static (float[] Magnitude, float[] Gx, float[] Gy) Gradients(float[] gray, int width, int height)
    {
        var magnitude = new float[gray.Length];
        var gx = new float[gray.Length];
        var gy = new float[gray.Length];
        for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int at = y * width + x;
                float a = gray[at - width - 1], b = gray[at - width], c = gray[at - width + 1];
                float d = gray[at - 1], f = gray[at + 1];
                float g = gray[at + width - 1], h = gray[at + width], i = gray[at + width + 1];
                float sx = (c + 2 * f + i) - (a + 2 * d + g), sy = (g + 2 * h + i) - (a + 2 * b + c);
                gx[at] = sx;
                gy[at] = sy;
                magnitude[at] = MathF.Sqrt(sx * sx + sy * sy);
            }
        return (magnitude, gx, gy);
    }

    /// <summary>Thin edges (non-maximum suppression) above an adaptive threshold: the strongest tenth, never the faintest noise.</summary>
    private static bool[] Thin(float[] magnitude, float[] gx, float[] gy, int width, int height)
    {
        var sorted = magnitude.Where(value => value > 0).OrderBy(value => value).ToArray();
        float threshold = sorted.Length == 0 ? 1 : Math.Max(0.035f, sorted[(int)(sorted.Length * 0.85)]);
        var edges = new bool[magnitude.Length];
        for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int at = y * width + x;
                float value = magnitude[at];
                if (value < threshold)
                    continue;
                float angle = MathF.Atan2(gy[at], gx[at]);
                int sector = (int)MathF.Round((angle < 0 ? angle + MathF.PI : angle) / (MathF.PI / 4)) % 4;
                int step = sector switch { 0 => 1, 1 => width + 1, 2 => width, _ => width - 1 };
                if (value >= magnitude[at - step] && value >= magnitude[at + step])
                    edges[at] = true;
            }
        return edges;
    }

    // ---- Centres (Hough transform along the gradient) ----

    private static List<Vector2> VoteCentres(bool[] edges, float[] gx, float[] gy, float[] magnitude, int width, int height, int rMin, int rMax)
    {
        var votes = new float[width * height];
        for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int at = y * width + x;
                if (!edges[at])
                    continue;
                float length = magnitude[at];
                float nx = gx[at] / length, ny = gy[at] / length;
                for (int sign = -1; sign <= 1; sign += 2)
                    for (int r = rMin; r <= rMax; r++)
                    {
                        int cx = (int)(x + sign * nx * r), cy = (int)(y + sign * ny * r);
                        if (cx < 0 || cy < 0 || cx >= width || cy >= height)
                            break;
                        votes[cy * width + cx] += 1f / MathF.Sqrt(r);
                    }
            }
        // Smoothed over a small window: tilted records spread their votes.
        var smooth = new float[votes.Length];
        const int Window = 3;
        for (int y = Window; y < height - Window; y++)
            for (int x = Window; x < width - Window; x++)
            {
                float sum = 0;
                for (int dy = -Window; dy <= Window; dy++)
                    for (int dx = -Window; dx <= Window; dx++)
                        sum += votes[(y + dy) * width + x + dx];
                smooth[y * width + x] = sum;
            }
        float best = smooth.Max();
        var peaks = new List<(Vector2 Point, float Value)>();
        if (best <= 0)
            return [];
        int spacing = Math.Max(6, rMin * 3 / 4);
        for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                float value = smooth[y * width + x];
                if (value < best * 0.18f)
                    continue;
                bool maximum = true;
                for (int dy = -2; dy <= 2 && maximum; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        if ((dx != 0 || dy != 0) && smooth[Math.Clamp(y + dy, 0, height - 1) * width + Math.Clamp(x + dx, 0, width - 1)] > value)
                        {
                            maximum = false;
                            break;
                        }
                if (maximum)
                    peaks.Add((new Vector2(x + 0.5f, y + 0.5f), value));
            }
        var chosen = new List<Vector2>();
        foreach (var peak in peaks.OrderByDescending(peak => peak.Value))
        {
            if (chosen.All(other => Vector2.Distance(other, peak.Point) > spacing))
                chosen.Add(peak.Point);
            if (chosen.Count >= 12)
                break;
        }
        return chosen;
    }

    // ---- The outline around a centre: dynamic programming in polar coordinates, then an ellipse ----

    private static (DiscEllipse Ellipse, float Coverage, float Error, bool[] Visible)? Outline(bool[] edges, float[] gx, float[] gy, float[] magnitude,
        int width, int height, Vector2 centre, int rMin, int rMax)
    {
        int radii = rMax + 1;
        var score = new float[Bins * radii];
        float strongest = 0;
        for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int at = y * width + x;
                if (!edges[at])
                    continue;
                float dx = x + 0.5f - centre.X, dy = y + 0.5f - centre.Y;
                float distance = MathF.Sqrt(dx * dx + dy * dy);
                int r = (int)MathF.Round(distance);
                if (r < rMin / 2 || r > rMax)
                    continue;
                float alignment = MathF.Abs((gx[at] * dx + gy[at] * dy) / (magnitude[at] * distance));
                if (alignment < 0.5f)
                    continue;
                float angle = MathF.Atan2(dy, dx);
                int bin = (int)((angle + MathF.PI) / (2 * MathF.PI) * Bins) % Bins;
                float value = magnitude[at] * alignment;
                if (value > score[bin * radii + r])
                    score[bin * radii + r] = value;
                strongest = Math.Max(strongest, value);
            }
        if (strongest <= 0)
            return null;
        for (int index = 0; index < score.Length; index++)
            score[index] = Math.Min(1, score[index] / (strongest * 0.6f));

        // Two turns so the path closes on itself; the second turn is kept. Larger radii are slightly preferred: the
        // record's outer edge, not its label.
        int low = Math.Max(4, rMin / 2), steps = Bins * 2;
        int jump = Math.Max(2, (int)MathF.Ceiling(rMax * 0.03f));
        var total = new float[radii];
        var next = new float[radii];
        var from = new short[steps * radii];
        for (int r = low; r < radii; r++)
            total[r] = score[r] + 0.12f * r / rMax;
        for (int step = 1; step < steps; step++)
        {
            int bin = step % Bins;
            for (int r = low; r < radii; r++)
            {
                float best = float.MinValue;
                int arg = r;
                for (int d = -jump; d <= jump; d++)
                {
                    int previous = r + d;
                    if (previous < low || previous >= radii)
                        continue;
                    float value = total[previous] - Math.Abs(d) * 0.01f;
                    if (value > best)
                    {
                        best = value;
                        arg = previous;
                    }
                }
                next[r] = best + score[bin * radii + r] + 0.12f * r / rMax;
                from[step * radii + r] = (short)arg;
            }
            (total, next) = (next, total);
        }
        int end = low;
        for (int r = low; r < radii; r++)
            if (total[r] > total[end])
                end = r;
        var path = new int[steps];
        path[steps - 1] = end;
        for (int step = steps - 1; step > 0; step--)
            path[step - 1] = from[step * radii + path[step]];

        var points = new List<(Vector2 Point, float Strength)>();
        for (int bin = 0; bin < Bins; bin++)
        {
            int r = path[Bins + bin];
            float strength = score[bin * radii + r];
            // The strongest edge next to the chosen radius (the path may run a pixel off).
            for (int d = -1; d <= 1; d++)
                if (r + d >= 0 && r + d < radii && score[bin * radii + r + d] > strength)
                {
                    strength = score[bin * radii + r + d];
                    r += d;
                }
            if (strength < 0.15f)
                continue;
            float angle = (bin + 0.5f) / Bins * 2 * MathF.PI - MathF.PI;
            points.Add((new Vector2(centre.X + MathF.Cos(angle) * r, centre.Y + MathF.Sin(angle) * r), strength));
        }
        if (points.Count < Bins * 0.35f)
            return null;
        if (EllipseFit.Robust(points.Select(point => point.Point).ToArray()) is not { } fitted)
            return null;
        var (ellipse, _, error) = fitted;
        if (ellipse.Ratio < 0.3f)
            return null;
        // The outline found may be the label or the hole of a record whose outer edge is fainter: a larger concentric
        // ellipse of the same shape with edges along most of it is the record itself.
        float baseCoverage = Coverage(ellipse);
        for (float factor = 1.08f; ellipse.Major * factor <= rMax * 1.05f; factor += 0.01f)
        {
            var larger = ellipse with { Major = ellipse.Major * factor, Minor = ellipse.Minor * factor };
            float coverage = Coverage(larger);
            if (coverage >= 0.5f && coverage >= baseCoverage * 0.55f)
            {
                // The best fit of the ring around that size.
                float bestFactor = factor, bestCoverage = coverage;
                for (float near = factor + 0.005f; near <= factor + 0.04f; near += 0.005f)
                {
                    float other = Coverage(ellipse with { Major = ellipse.Major * near, Minor = ellipse.Minor * near });
                    if (other > bestCoverage)
                    {
                        bestCoverage = other;
                        bestFactor = near;
                    }
                }
                ellipse = ellipse with { Major = ellipse.Major * bestFactor, Minor = ellipse.Minor * bestFactor };
                baseCoverage = bestCoverage;
                factor = 1.04f;
            }
        }
        if (ellipse.Minor < rMin * 0.7f || ellipse.Major > rMax * 1.05f)
            return null;
        var visible = new bool[Bins];
        Coverage(ellipse, visible);
        return (ellipse, baseCoverage, error, visible);

        // How much of the outline is really there: the bins of the ellipse with an edge on it (outside the picture
        // counts as missing).
        float Coverage(DiscEllipse candidate, bool[]? visible = null)
        {
            int covered = 0;
            for (int bin = 0; bin < Bins; bin++)
            {
                float t = (bin + 0.5f) / Bins * 2 * MathF.PI;
                var point = candidate.Map(MathF.Cos(t), MathF.Sin(t));
                if (point.X < 0 || point.Y < 0 || point.X >= width || point.Y >= height)
                    continue;
                bool hit = false;
                for (int dy = -2; dy <= 2 && !hit; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int px = (int)point.X + dx, py = (int)point.Y + dy;
                        if (px <= 0 || py <= 0 || px >= width - 1 || py >= height - 1 || !edges[py * width + px])
                            continue;
                        // The edge must run along the ellipse (its gradient across it).
                        float nx = point.X - candidate.X, ny = point.Y - candidate.Y;
                        float length = MathF.Sqrt(nx * nx + ny * ny) * magnitude[py * width + px];
                        if (length > 0 && MathF.Abs((gx[py * width + px] * nx + gy[py * width + px] * ny) / length) >= 0.5f)
                        {
                            hit = true;
                            break;
                        }
                    }
                if (hit)
                    covered++;
                if (visible is not null)
                    visible[bin] = hit;
            }
            return covered / (float)Bins;
        }
    }

    /// <summary>The share of <paramref name="inner"/>'s outline that lies within <paramref name="outer"/>.</summary>
    private static float Inside(DiscEllipse inner, DiscEllipse outer)
    {
        int within = 0;
        for (int step = 0; step < 48; step++)
        {
            float angle = step * MathF.Tau / 48;
            var point = inner.Map(MathF.Cos(angle), MathF.Sin(angle));
            if (outer.Radius(point.X, point.Y) <= 1.04f)
                within++;
        }
        return within / 48f;
    }

    private static bool Overlap(DiscEllipse a, DiscEllipse b) =>
        Vector2.Distance(new(a.X, a.Y), new(b.X, b.Y)) < (a.Major + b.Major) * 0.97f;

    /// <summary>The colour of the picture's border (the likely background), as the median of its edge pixels.</summary>
    private static Vector3 BorderColour(RgbaImage image)
    {
        var reds = new List<byte>();
        var greens = new List<byte>();
        var blues = new List<byte>();
        int step = Math.Max(1, (image.Width + image.Height) / 400);
        void Add(int x, int y)
        {
            var (r, g, b, _) = image.Get(x, y);
            reds.Add(r);
            greens.Add(g);
            blues.Add(b);
        }
        for (int x = 0; x < image.Width; x += step)
        {
            Add(x, 0);
            Add(x, image.Height - 1);
        }
        for (int y = 0; y < image.Height; y += step)
        {
            Add(0, y);
            Add(image.Width - 1, y);
        }
        static float Median(List<byte> values)
        {
            values.Sort();
            return values[values.Count / 2] / 255f;
        }
        return new Vector3(Median(reds), Median(greens), Median(blues));
    }

    // ---- Anatomy of a record and the decision ----

    private sealed record Rings(Vector3[] Mean, float[] AngularSpread, float[] HueSpread, float[] Saturation);

    /// <summary>The median colour of 64 rings, which ignores what covers a smaller part of each ring.</summary>
    private static Vector3[] RingMedians(RgbaImage source, DiscEllipse ellipse)
    {
        const int RingCount = 64, Angles = 120;
        var result = new Vector3[RingCount];
        var r = new float[Angles];
        var g = new float[Angles];
        var b = new float[Angles];
        for (int ring = 0; ring < RingCount; ring++)
        {
            float rho = (ring + 0.5f) / RingCount;
            for (int a = 0; a < Angles; a++)
            {
                float t = a / (float)Angles * 2 * MathF.PI;
                var point = ellipse.Map(rho * MathF.Cos(t), rho * MathF.Sin(t));
                var sample = source.Sample(point.X, point.Y);
                r[a] = sample.X;
                g[a] = sample.Y;
                b[a] = sample.Z;
            }
            Array.Sort(r);
            Array.Sort(g);
            Array.Sort(b);
            result[ring] = new Vector3(r[Angles / 2], g[Angles / 2], b[Angles / 2]) / 255f;
        }
        return result;
    }

    /// <summary>Mean colour, spread around the ring and hue spread of 64 rings of the frontal view.</summary>
    private static Rings Measure(RgbaImage source, DiscEllipse ellipse)
    {
        const int RingCount = 64, Angles = 96;
        var mean = new Vector3[RingCount];
        var spread = new float[RingCount];
        var hue = new float[RingCount];
        var saturation = new float[RingCount];
        for (int ring = 0; ring < RingCount; ring++)
        {
            float rho = (ring + 0.5f) / RingCount;
            var colours = new Vector3[Angles];
            Vector3 sum = Vector3.Zero;
            Vector2 hueVector = Vector2.Zero;
            float saturationSum = 0;
            for (int a = 0; a < Angles; a++)
            {
                float t = a / (float)Angles * 2 * MathF.PI;
                var point = ellipse.Map(rho * MathF.Cos(t), rho * MathF.Sin(t));
                var sample = source.Sample(point.X, point.Y);
                var colour = new Vector3(sample.X, sample.Y, sample.Z) / 255f;
                colours[a] = colour;
                sum += colour;
                var (h, s) = HueSaturation(colour);
                saturationSum += s;
                hueVector += new Vector2(MathF.Cos(h), MathF.Sin(h)) * s;
            }
            mean[ring] = sum / Angles;
            spread[ring] = MathF.Sqrt(colours.Average(colour => Vector3.DistanceSquared(colour, mean[ring])));
            saturation[ring] = saturationSum / Angles;
            // 0 when every hue is the same, 1 when they go all around (a rainbow).
            hue[ring] = saturationSum > 1e-3f ? 1 - hueVector.Length() / saturationSum : 0;
        }
        return new Rings(mean, spread, hue, saturation);
    }

    private static (float Hue, float Saturation) HueSaturation(Vector3 colour)
    {
        float max = Math.Max(colour.X, Math.Max(colour.Y, colour.Z)), min = Math.Min(colour.X, Math.Min(colour.Y, colour.Z));
        float delta = max - min;
        if (delta < 1e-4f)
            return (0, 0);
        float hue = max == colour.X ? (colour.Y - colour.Z) / delta : max == colour.Y ? 2 + (colour.Z - colour.X) / delta : 4 + (colour.X - colour.Y) / delta;
        return (hue / 6 * 2 * MathF.PI, delta / Math.Max(1e-4f, max));
    }

    /// <summary>
    /// Concentric texture: how much the brightness changes along the radius compared with along the ring, sampled at
    /// the source's own pixels in the band between the label and the edge.
    /// </summary>
    private static float Concentric(RgbaImage source, DiscEllipse ellipse, float inner)
    {
        float start = Math.Max(inner + 0.04f, 0.4f), stop = 0.95f;
        float length = (stop - start) * ellipse.Minor;
        int samples = Math.Clamp((int)length, 16, 600);
        double radial = 0, tangential = 0;
        int count = 0;
        static float Luma(Vector4 c) => (0.299f * c.X + 0.587f * c.Y + 0.114f * c.Z) / 255f;
        for (int a = 0; a < 48; a++)
        {
            float t = a / 48f * 2 * MathF.PI;
            float cos = MathF.Cos(t), sin = MathF.Sin(t);
            float previous = float.NaN, before = float.NaN;
            for (int s = 0; s < samples; s++)
            {
                float rho = start + (stop - start) * s / (samples - 1);
                var point = ellipse.Map(rho * cos, rho * sin);
                float value = Luma(source.Sample(point.X, point.Y));
                if (!float.IsNaN(before))
                {
                    radial += MathF.Abs(value - 2 * previous + before);
                    // The same step along the ring.
                    float dt = 1f / Math.Max(8, rho * ellipse.Minor);
                    var side = ellipse.Map(rho * MathF.Cos(t + dt), rho * MathF.Sin(t + dt));
                    var other = ellipse.Map(rho * MathF.Cos(t - dt), rho * MathF.Sin(t - dt));
                    tangential += MathF.Abs(Luma(source.Sample(side.X, side.Y)) - 2 * value + Luma(source.Sample(other.X, other.Y)));
                    count++;
                }
                before = previous;
                previous = value;
            }
        }
        if (count == 0)
            return 0;
        radial /= count;
        tangential /= count;
        // Too faint to be texture: no grooves seen (a flat printed record).
        if (radial < 0.004)
            return 0;
        return (float)(radial / (tangential + 0.002));
    }

    private static DetectedDisc Classify(RgbaImage source, int index, DiscEllipse ellipse, float coverage, float error, Vector3 background, DiscHints hints)
    {
        var evidence = new List<DiscEvidence>();
        var rings = Measure(source, ellipse);
        int count = rings.Mean.Length;
        float RingRho(int ring) => (ring + 0.5f) / count;

        // The centre hole: rings from the middle that look like the background.
        float hole = 0;
        for (int ring = 0; ring < count / 4; ring++)
        {
            if (Vector3.Distance(rings.Mean[ring], background) < 0.12f && rings.AngularSpread[ring] < 0.08f)
                hole = RingRho(ring) + 0.5f / count;
            else
                break;
        }
        // The label: the strongest change of colour between 0.18 and 0.6 of the radius, outside the hole.
        float label = 0, step = 0;
        for (int ring = (int)(0.18f * count); ring < (int)(0.6f * count); ring++)
        {
            if (RingRho(ring) <= hole + 0.04f)
                continue;
            float change = Vector3.Distance(rings.Mean[ring - 1], rings.Mean[ring + 2]);
            if (change > step)
            {
                step = change;
                label = RingRho(ring) + 0.5f / count;
            }
        }
        if (step < 0.09f)
            label = 0;
        float concentric = Concentric(source, ellipse, label);
        bool grooves = concentric > 1.5f;
        // The playing surface between the label and the edge.
        int from = (int)(Math.Max(label + 0.05f, 0.5f) * count), to = (int)(0.94f * count);
        var surface = Enumerable.Range(from, Math.Max(1, to - from)).ToArray();
        float surfaceLuma = surface.Average(ring => 0.299f * rings.Mean[ring].X + 0.587f * rings.Mean[ring].Y + 0.114f * rings.Mean[ring].Z);
        float surfaceSpread = surface.Average(ring => rings.AngularSpread[ring]);
        float rainbow = surface.Average(ring => rings.HueSpread[ring] * Math.Min(1, rings.Saturation[ring] * 3));
        float surfaceSaturation = surface.Average(ring => rings.Saturation[ring]);
        float backgroundDistance = surface.Average(ring => Vector3.Distance(rings.Mean[ring], background));

        float score = 0;
        void Add(float weight, string spanish, string english)
        {
            score += weight;
            evidence.Add(new DiscEvidence(spanish, english, weight));
        }
        switch (hints.EditionFormat)
        {
            case MusicFormat.Vinyl: Add(1.0f, "La edición es en vinilo", "The edition is on vinyl"); break;
            case MusicFormat.Cd: Add(-1.5f, "La edición es en CD", "The edition is on CD"); break;
            case MusicFormat.OtherPhysical: Add(-0.2f, "Edición mixta: no dice qué disco muestra", "Mixed edition: it does not say which disc it shows"); break;
        }
        string text = hints.Description.ToLowerInvariant();
        bool saysDvd = System.Text.RegularExpressions.Regex.IsMatch(text, @"\bdvd\b");
        bool saysBluRay = System.Text.RegularExpressions.Regex.IsMatch(text, @"blu[\s-]?ray|\bbd\b");
        bool saysCd = System.Text.RegularExpressions.Regex.IsMatch(text, @"\bcd\b|compact disc|\bcds\b");
        bool saysVinyl = System.Text.RegularExpressions.Regex.IsMatch(text, @"vinyl|vinilo|\blp\b|\b12""|\b7""|record|レコード|アナログ|lp盤");
        if (saysVinyl)
            Add(0.5f, "La descripción habla de vinilo", "The description mentions vinyl");
        if (saysDvd || saysBluRay)
            Add(-1.5f, saysDvd ? "La descripción habla de DVD" : "La descripción habla de Blu-ray", saysDvd ? "The description mentions DVD" : "The description mentions Blu-ray");
        else if (saysCd && !saysVinyl)
            Add(-1.0f, "La descripción habla de CD", "The description mentions CD");

        bool optical = rainbow > 0.35f && surfaceLuma > 0.45f || surfaceLuma > 0.68f && surfaceSaturation < 0.12f && !grooves;
        // A clear hub around the hole (an optical disc's centre seen through) makes the hole look wide.
        bool clearHub = hole is > 0.17f and <= 0.33f && !grooves && hints.EditionFormat != MusicFormat.Vinyl;
        if (hole > 0)
        {
            if (hole is >= 0.012f and <= 0.06f)
                Add(1.2f, $"Orificio central pequeño ({hole:0.00} del radio), como un vinilo", $"Small centre hole ({hole:0.00} of the radius), like a vinyl record");
            else if (hole is >= 0.09f and <= 0.17f)
                Add(-1.6f, $"Orificio central de disco óptico ({hole:0.00} del radio)", $"Optical disc centre hole ({hole:0.00} of the radius)");
            else if (clearHub)
                Add(-1.0f, "Centro transparente ancho, como el de un disco óptico", "Wide clear centre, like an optical disc's");
            else if (hole is > 0.17f and <= 0.25f)
                Add(0.3f, "Orificio grande de single de 7\"", "Large 7\" single hole");
        }
        if (optical || clearHub)
            label = 0;
        else if (label is >= 0.24f and <= 0.43f)
            Add(0.8f, $"Etiqueta central del tamaño de un LP ({label:0.00} del radio)", $"Centre label the size of an LP's ({label:0.00} of the radius)");
        else if (label is > 0.43f and <= 0.56f)
            Add(0.4f, $"Etiqueta central de single ({label:0.00} del radio)", $"Single's centre label ({label:0.00} of the radius)");
        if (grooves)
            Add(1.0f, "Surcos concéntricos visibles", "Concentric grooves visible");
        if (rainbow > 0.35f && surfaceLuma > 0.45f)
            Add(-1.3f, "Reflejo irisado de disco óptico", "Rainbow reflection of an optical disc");
        else if (surfaceLuma > 0.68f && surfaceSaturation < 0.12f && !grooves)
            Add(-0.8f, "Superficie plateada reflectante", "Reflective silver surface");
        if (surfaceLuma < 0.2f && label > 0)
            Add(0.4f, "Superficie negra de vinilo con etiqueta", "Black vinyl surface with a label");

        float backgroundLuma = 0.299f * background.X + 0.587f * background.Y + 0.114f * background.Z;
        bool translucent = backgroundDistance < 0.22f && MathF.Abs(surfaceLuma - backgroundLuma) < 0.12f && surfaceLuma > 0.35f && !optical;
        if (translucent)
            evidence.Add(new DiscEvidence("Material transparente: se ve el fondo a través", "Clear material: the background shows through", 0));

        // A label alone: a small hole for its size, no playing surface around it, nothing concentric.
        bool labelOnly = !grooves && hole is >= 0.05f and <= 0.1f && surfaceLuma > 0.2f && !optical;
        if (labelOnly)
            evidence.Add(new DiscEvidence("Parece solo la etiqueta central, sin el disco", "Looks like the centre label alone, without the record", -2));

        float probability = 1 / (1 + MathF.Exp(-(score - 0.5f)));
        bool pictureDisc = label == 0 && surfaceSpread > 0.12f && !translucent;
        DiscKind kind = labelOnly ? DiscKind.LabelOnly
            : score <= -1.0f ? saysBluRay ? DiscKind.BluRay : saysDvd ? DiscKind.Dvd : DiscKind.Cd
            : score >= 1.0f ? pictureDisc ? DiscKind.PictureDisc : DiscKind.Vinyl
            : score <= -0.4f && evidence.Count == 0 ? DiscKind.OtherRound
            : DiscKind.Uncertain;
        if (kind == DiscKind.PictureDisc)
            evidence.Add(new DiscEvidence("Picture disc: la imagen ocupa el disco", "Picture disc: the artwork fills the record", 0));

        bool irregular = error > 0.035f;
        if (irregular)
            evidence.Add(new DiscEvidence("Contorno irregular: no se corrige la perspectiva", "Irregular outline: perspective is not corrected", 0));
        bool steep = ellipse.Ratio < 0.5f;
        if (steep)
            evidence.Add(new DiscEvidence("Demasiado inclinado para corregirlo con fiabilidad", "Too steep to correct reliably", 0));
        return new DetectedDisc(index, ellipse, coverage, error, kind, probability, evidence)
        {
            LabelRatio = label, HoleRatio = hole, Grooves = grooves, Translucent = translucent, IrregularOutline = irregular, TooSteep = steep
        };
    }

    // ---- The cut-out ----

    /// <summary>The texture side for a record of this real diameter: 2048, 1024 or 512, never more pixels than the photo has.</summary>
    public static int TextureSide(int sourceDiameter) => sourceDiameter >= 2048 ? 2048 : sourceDiameter >= 1024 ? 1024
        : sourceDiameter >= 512 ? 512 : Math.Max(64, sourceDiameter);

    private static ExtractedDisc Extract(RgbaImage source, DetectedDisc disc, IReadOnlyList<DiscEllipse> over, Vector3 background)
    {
        var ellipse = disc.Ellipse;
        // Shaped or blurred outlines are not stretched: the cut-out keeps the photo's proportions.
        bool correct = !disc.IrregularOutline && ellipse.Ratio < 0.97f;
        var frame = correct ? ellipse : ellipse with { Minor = ellipse.Major, Angle = 0 };
        int side = TextureSide(disc.SourceDiameter);
        var texture = new RgbaImage(side, side);
        float factor = frame.Major * 2 / side;
        int super = factor > 1.5f ? 2 : 1;
        float hole = disc.HoleRatio > 0 && disc.HoleRatio < 0.3f ? disc.HoleRatio : 0;
        // Where the edge is hidden, what does not look like the rest of its ring (a sleeve, a hand) is left out.
        var visible = disc.VisibleOutline;
        bool hidden = visible.Count > 0 && visible.Any(seen => !seen);
        var medians = hidden ? RingMedians(source, ellipse) : [];
        float outside = Math.Max(disc.LabelRatio, hole) + 0.04f;
        bool removed = false;
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float u = (x + 0.5f) / side * 2 - 1, v = (y + 0.5f) / side * 2 - 1;
                float rho = MathF.Sqrt(u * u + v * v);
                float alpha = Math.Clamp((1 - rho) * side / 2 + 0.5f, 0, 1);
                if (!correct)
                    alpha = Math.Min(alpha, Math.Clamp((1 - ellipse.Radius(frame.Map(u, v).X, frame.Map(u, v).Y)) * side / 2 + 0.5f, 0, 1));
                if (hole > 0)
                    alpha = Math.Min(alpha, Math.Clamp((rho - hole) * side / 2 + 0.5f, 0, 1));
                if (alpha <= 0)
                    continue;
                Vector4 colour = Vector4.Zero;
                for (int sy = 0; sy < super; sy++)
                    for (int sx = 0; sx < super; sx++)
                    {
                        float su = u + (sx + 0.5f - super / 2f) / side * 2 / super, sv = v + (sy + 0.5f - super / 2f) / side * 2 / super;
                        var point = frame.Map(su, sv);
                        colour += source.Sample(point.X, point.Y);
                    }
                colour /= super * super;
                var centre = frame.Map(u, v);
                // What lies on top of this record, or beyond the photo's edge, is not part of it.
                foreach (var other in over)
                    if (other.Radius(centre.X, centre.Y) < 1.02f)
                        alpha = 0;
                if (centre.X < 0 || centre.Y < 0 || centre.X >= source.Width || centre.Y >= source.Height)
                    alpha = 0;
                if (hidden && alpha > 0 && rho > outside)
                {
                    int bin = (int)(ellipse.Direction(centre.X, centre.Y) / (2 * MathF.PI) * visible.Count) % visible.Count;
                    bool unseen = !visible[bin] || !visible[(bin + 1) % visible.Count] || !visible[(bin + visible.Count - 1) % visible.Count];
                    int ring = Math.Min(medians.Length - 1, (int)(ellipse.Radius(centre.X, centre.Y) * medians.Length));
                    if (unseen && Vector3.Distance(new Vector3(colour.X, colour.Y, colour.Z) / 255f, medians[ring]) > 0.22f)
                    {
                        alpha = 0;
                        removed = true;
                    }
                }
                alpha *= colour.W / 255f;
                texture.Set(x, y, (byte)Math.Clamp(colour.X, 0, 255), (byte)Math.Clamp(colour.Y, 0, 255), (byte)Math.Clamp(colour.Z, 0, 255),
                    (byte)Math.Clamp(alpha * 255, 0, 255));
            }
        var steps = new List<DiscEvidence>
        {
            new("Disco recortado y centrado", "Record cut out and centred", 0),
            new("Fondo eliminado (máscara de transparencia)", "Background removed (transparency mask)", 0)
        };
        if (correct)
            steps.Add(new($"Perspectiva corregida (ejes {ellipse.Ratio:0.00}, {ellipse.Angle * 180 / MathF.PI:0}°)",
                $"Perspective corrected (axes {ellipse.Ratio:0.00}, {ellipse.Angle * 180 / MathF.PI:0}°)", 0));
        if (hole > 0)
            steps.Add(new("Orificio central transparente", "Centre hole made transparent", 0));
        if (removed)
            steps.Add(new("Se quitaron objetos que tapaban parte del disco", "Objects covering part of the record were removed", 0));
        if (over.Count > 0)
            steps.Add(new("Se quitó el disco que lo tapaba", "The record on top of it was removed", 0));
        steps.Add(new($"Textura de {side} × {side} desde {disc.SourceDiameter} px reales", $"{side} × {side} texture from {disc.SourceDiameter} real px", 0));
        _ = background;
        return new ExtractedDisc(disc, texture, steps);
    }
}

/// <summary>A segmentation model (SAM 2, for example) run apart from the launcher; optional.</summary>
public interface IDiscSegmenter
{
    string Name { get; }
    /// <summary>A mask (0–255 per pixel) of the record around a point, or null when it cannot tell.</summary>
    Task<byte[]?> SegmentAsync(RgbaImage image, Vector2 point, CancellationToken cancellation);
}

/// <summary>Direct least-squares ellipse fitting (Halír and Flusser) with RANSAC against stray points.</summary>
public static class EllipseFit
{
    public static (DiscEllipse Ellipse, int Inliers, float Error)? Robust(IReadOnlyList<Vector2> points, int seed = 17)
    {
        if (points.Count < 6)
            return null;
        var random = new Random(seed);
        (DiscEllipse Ellipse, int[] Inliers)? best = null;
        var all = Enumerable.Range(0, points.Count).ToArray();
        // The whole set first: a clean outline needs no sampling.
        var candidates = new List<int[]> { all };
        for (int attempt = 0; attempt < 80; attempt++)
        {
            var sample = new HashSet<int>();
            while (sample.Count < 6)
                sample.Add(random.Next(points.Count));
            candidates.Add(sample.ToArray());
        }
        foreach (var sample in candidates)
        {
            if (Fit(sample.Select(index => points[index]).ToArray()) is not { } ellipse)
                continue;
            var inliers = all.Where(index => MathF.Abs(ellipse.Radius(points[index].X, points[index].Y) - 1) < 0.03f).ToArray();
            if (best is null || inliers.Length > best.Value.Inliers.Length)
                best = (ellipse, inliers);
        }
        if (best is not { } chosen || chosen.Inliers.Length < Math.Max(6, points.Count * 0.4f))
            return null;
        var refined = Fit(chosen.Inliers.Select(index => points[index]).ToArray()) ?? chosen.Ellipse;
        var final = all.Where(index => MathF.Abs(refined.Radius(points[index].X, points[index].Y) - 1) < 0.03f).ToArray();
        if (final.Length < chosen.Inliers.Length)
        {
            refined = chosen.Ellipse;
            final = chosen.Inliers;
        }
        float error = final.Average(index => MathF.Abs(refined.Radius(points[index].X, points[index].Y) - 1));
        return (refined, final.Length, error);
    }

    public static DiscEllipse? Fit(IReadOnlyList<Vector2> points)
    {
        if (points.Count < 5)
            return null;
        // Normalised coordinates keep the sums well conditioned.
        double mx = points.Average(p => p.X), my = points.Average(p => p.Y);
        double scale = Math.Max(1e-6, points.Average(p => Math.Sqrt((p.X - mx) * (p.X - mx) + (p.Y - my) * (p.Y - my))));
        var s1 = new double[3, 3];
        var s2 = new double[3, 3];
        var s3 = new double[3, 3];
        foreach (var p in points)
        {
            double x = (p.X - mx) / scale, y = (p.Y - my) / scale;
            double[] d1 = [x * x, x * y, y * y], d2 = [x, y, 1];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    s1[i, j] += d1[i] * d1[j];
                    s2[i, j] += d1[i] * d2[j];
                    s3[i, j] += d2[i] * d2[j];
                }
        }
        if (Invert(s3) is not { } s3i)
            return null;
        // T = -S3⁻¹ S2ᵀ; M = S1 + S2 T; then C1⁻¹ M.
        var t = new double[3, 3];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                for (int k = 0; k < 3; k++)
                    t[i, j] -= s3i[i, k] * s2[j, k];
        var m = new double[3, 3];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                m[i, j] = s1[i, j];
                for (int k = 0; k < 3; k++)
                    m[i, j] += s2[i, k] * t[k, j];
            }
        var c = new double[3, 3];
        for (int j = 0; j < 3; j++)
        {
            c[0, j] = m[2, j] / 2;
            c[1, j] = -m[1, j];
            c[2, j] = m[0, j] / 2;
        }
        double[]? vector = null;
        foreach (double lambda in RealEigenvalues(c))
        {
            if (NullVector(c, lambda) is not { } candidate)
                continue;
            if (4 * candidate[0] * candidate[2] - candidate[1] * candidate[1] > 0)
            {
                vector = candidate;
                break;
            }
        }
        if (vector is null)
            return null;
        var rest = new double[3];
        for (int i = 0; i < 3; i++)
            for (int k = 0; k < 3; k++)
                rest[i] += t[i, k] * vector[k];
        double a = vector[0], b = vector[1], cc = vector[2], d = rest[0], e = rest[1], f = rest[2];
        double den = b * b - 4 * a * cc;
        if (den >= 0)
            return null;
        double x0 = (2 * cc * d - b * e) / den, y0 = (2 * a * e - b * d) / den;
        double f0 = a * x0 * x0 + b * x0 * y0 + cc * y0 * y0 + d * x0 + e * y0 + f;
        // The quadratic form's eigenvalues give the axes.
        double trace = a + cc, diff = Math.Sqrt((a - cc) * (a - cc) + b * b);
        double l1 = (trace + diff) / 2, l2 = (trace - diff) / 2;
        if (l1 * f0 >= 0 || l2 * f0 >= 0)
            return null;
        double axis1 = Math.Sqrt(-f0 / l1), axis2 = Math.Sqrt(-f0 / l2);
        // The major axis follows the eigenvector of the eigenvalue that gives the longer axis.
        double along = axis2 >= axis1 ? l2 : l1;
        double angle = Math.Abs(b) < 1e-12 ? (Math.Abs(along - a) < Math.Abs(along - cc) ? 0 : Math.PI / 2) : Math.Atan2(along - a, b / 2);
        double major = Math.Max(axis1, axis2) * scale, minor = Math.Min(axis1, axis2) * scale;
        if (double.IsNaN(major) || double.IsNaN(minor) || minor <= 0)
            return null;
        return new DiscEllipse((float)(x0 * scale + mx), (float)(y0 * scale + my), (float)major, (float)minor, (float)angle);
    }

    private static double[,]? Invert(double[,] m)
    {
        double det = m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0])
            + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
        if (Math.Abs(det) < 1e-12)
            return null;
        var r = new double[3, 3];
        r[0, 0] = (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) / det;
        r[0, 1] = (m[0, 2] * m[2, 1] - m[0, 1] * m[2, 2]) / det;
        r[0, 2] = (m[0, 1] * m[1, 2] - m[0, 2] * m[1, 1]) / det;
        r[1, 0] = (m[1, 2] * m[2, 0] - m[1, 0] * m[2, 2]) / det;
        r[1, 1] = (m[0, 0] * m[2, 2] - m[0, 2] * m[2, 0]) / det;
        r[1, 2] = (m[0, 2] * m[1, 0] - m[0, 0] * m[1, 2]) / det;
        r[2, 0] = (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]) / det;
        r[2, 1] = (m[0, 1] * m[2, 0] - m[0, 0] * m[2, 1]) / det;
        r[2, 2] = (m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0]) / det;
        return r;
    }

    private static IEnumerable<double> RealEigenvalues(double[,] m)
    {
        // λ³ + p2 λ² + p1 λ + p0 = 0.
        double trace = m[0, 0] + m[1, 1] + m[2, 2];
        double minors = m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0] + m[0, 0] * m[2, 2] - m[0, 2] * m[2, 0] + m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1];
        double det = m[0, 0] * (m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1]) - m[0, 1] * (m[1, 0] * m[2, 2] - m[1, 2] * m[2, 0])
            + m[0, 2] * (m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0]);
        double a2 = -trace, a1 = minors, a0 = -det;
        double q = (3 * a1 - a2 * a2) / 9, r = (9 * a2 * a1 - 27 * a0 - 2 * a2 * a2 * a2) / 54;
        double discriminant = q * q * q + r * r;
        if (discriminant > 0)
        {
            double s = Math.Cbrt(r + Math.Sqrt(discriminant)), t = Math.Cbrt(r - Math.Sqrt(discriminant));
            yield return s + t - a2 / 3;
            yield break;
        }
        double theta = Math.Acos(Math.Clamp(r / Math.Sqrt(-q * q * q), -1, 1));
        double root = 2 * Math.Sqrt(-q);
        for (int k = 0; k < 3; k++)
            yield return root * Math.Cos((theta + 2 * Math.PI * k) / 3) - a2 / 3;
    }

    private static double[]? NullVector(double[,] m, double lambda)
    {
        double[][] rows = Enumerable.Range(0, 3).Select(i => new[] { m[i, 0] - (i == 0 ? lambda : 0), m[i, 1] - (i == 1 ? lambda : 0), m[i, 2] - (i == 2 ? lambda : 0) }).ToArray();
        double[]? best = null;
        double bestNorm = 0;
        for (int i = 0; i < 3; i++)
            for (int j = i + 1; j < 3; j++)
            {
                double[] cross = [rows[i][1] * rows[j][2] - rows[i][2] * rows[j][1], rows[i][2] * rows[j][0] - rows[i][0] * rows[j][2], rows[i][0] * rows[j][1] - rows[i][1] * rows[j][0]];
                double norm = Math.Sqrt(cross.Sum(value => value * value));
                if (norm > bestNorm)
                {
                    bestNorm = norm;
                    best = cross;
                }
            }
        return best is null || bestNorm < 1e-14 ? null : best.Select(value => value / bestNorm).ToArray();
    }
}

/// <summary>The explainable evaluation of one extracted record (section 6): a class, a score for the order and the reasons.</summary>
public sealed record DiscEvaluation(DiscConfidence Confidence, int Score, IReadOnlyList<DiscEvidence> Reasons);

public static class DiscEvaluator
{
    public static DiscEvaluation Evaluate(DetectedDisc disc, int albumMatch, bool editionKnown)
    {
        var reasons = new List<DiscEvidence>(disc.Evidence);
        int diameter = disc.SourceDiameter;
        DiscConfidence confidence;
        if (disc.Kind is DiscKind.Cd or DiscKind.Dvd or DiscKind.BluRay)
        {
            confidence = DiscConfidence.Invalid;
            reasons.Add(new("Es un disco óptico, no un vinilo", "It is an optical disc, not a vinyl record", 0));
        }
        else if (disc.Kind is DiscKind.LabelOnly or DiscKind.OtherRound)
        {
            confidence = DiscConfidence.Invalid;
            reasons.Add(new("No muestra un disco completo", "It does not show a whole record", 0));
        }
        else if (disc.TooSteep)
            confidence = DiscConfidence.Invalid;
        else if (disc.Kind == DiscKind.Uncertain)
            confidence = DiscConfidence.UncertainFormat;
        else if (disc.Incomplete)
            confidence = DiscConfidence.Incomplete;
        else if (disc.VinylProbability >= 0.85f && disc.Coverage >= 0.9f && diameter >= 900 && disc.Ellipse.Ratio >= 0.75f
            && !disc.Translucent && !disc.IrregularOutline && albumMatch >= 90)
            confidence = DiscConfidence.High;
        else if (disc.VinylProbability >= 0.65f && diameter >= 450 && albumMatch >= 64)
            confidence = DiscConfidence.Medium;
        else
            confidence = DiscConfidence.Low;
        if (diameter < 500)
            reasons.Add(new($"Resolución limitada ({diameter} px)", $"Limited resolution ({diameter} px)", 0));
        if (disc.Translucent)
            reasons.Add(new("Calidad menor: el fondo se ve a través del disco", "Lower quality: the background shows through the record", 0));
        // A number for the order inside each class: the vinyl evidence, the visible share, the sharpness of the outline,
        // the real resolution, the frontal view and the album's match.
        float score = disc.VinylProbability * 40 + disc.Coverage * 20 + Math.Max(0, 1 - disc.FitError * 20) * 10
            + Math.Min(1, diameter / 1600f) * 15 + disc.Ellipse.Ratio * 5 + albumMatch / 100f * 10 + (editionKnown ? 0 : -3);
        return new DiscEvaluation(confidence, (int)Math.Round(Math.Clamp(score, 0, 100)), reasons);
    }

    /// <summary>Whether a class can be applied at all (with the user's confirmation): never an uncertain or invalid one.</summary>
    public static bool Usable(DiscConfidence confidence) => confidence is DiscConfidence.High or DiscConfidence.Medium or DiscConfidence.Low or DiscConfidence.Incomplete;
}
