using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The room's included textures (2026-12-17): large greyscale tiles that the surface colour tints, built from noise that
/// repeats exactly at the tile's edges, so no seam shows, and with enough variation (bent rings, fibres, knots, boards of
/// different tones) that the repetition is hard to notice. Each covers four times the area of the earlier 128-pixel
/// tiles at the same detail per unit.
/// </summary>
public partial class ProfilesScreen
{
    private const int ShelfTextureSize = 512;

    /// <summary>How many times larger than the surface's tile the grain texture is laid.</summary>
    private const float ShelfGrainSpan = 4f, ShelfPlankSpan = 2f;

    private static readonly Dictionary<ShelfMaterial, ImageTexture> ShelfGrains = [];
    private static ImageTexture? _shelfPlanks;

    /// <summary>The grain of wood, stone or fabric, generated once per material.</summary>
    private static ImageTexture ShelfGrain(ShelfMaterial kind)
    {
        if (ShelfGrains.TryGetValue(kind, out var cached) && IsInstanceValid(cached))
            return cached;
        int seed = 31 + (int)kind * 101;
        var texture = ShelfTexture((x, y) =>
        {
            float u = x / (float)ShelfTextureSize, v = y / (float)ShelfTextureSize;
            return kind switch
            {
                ShelfMaterial.Wood => WoodGrain(u, v, seed, rings: 18, knots: true),
                ShelfMaterial.Stone => 0.8f + 0.16f * TileNoise(u, v, 4, 4, 5, seed) + 0.04f * (CellHash(x, y, seed) - 0.5f),
                // A fine weave with slubs: thicker threads that wander through the cloth.
                _ => 0.86f + 0.07f * ((((x >> 1) + (y >> 1)) & 1) == 0 ? 1 : -1) + 0.06f * TileNoise(u, v, 2, 24, 3, seed)
                    + 0.03f * TileNoise(u, v, 6, 6, 2, seed + 3)
            };
        });
        ShelfGrains[kind] = texture;
        return texture;
    }

    /// <summary>
    /// Floor boards: sixteen rows per tile, each cut in three boards of different lengths, with their own tone and grain
    /// and the joints staggered from row to row.
    /// </summary>
    private static ImageTexture ShelfPlanks()
    {
        if (_shelfPlanks is not null && IsInstanceValid(_shelfPlanks))
            return _shelfPlanks;
        const int rows = 16, height = ShelfTextureSize / rows;
        _shelfPlanks = ShelfTexture((x, y) =>
        {
            int plank = y / height, inside = y % height;
            // Two joints per row: three boards, never lined up with the next row's.
            int first = (int)(CellHash(plank, 7, 5) * ShelfTextureSize);
            int second = (first + 150 + (int)(CellHash(plank, 11, 5) * 180)) % ShelfTextureSize;
            int from = Math.Min(first, second), to = Math.Max(first, second);
            int board = plank * 3 + (x >= from && x < to ? 1 : 0);
            if (x == first || x == second || inside == 0)
                return 0.42f;
            float u = x / (float)ShelfTextureSize, v = y / (float)ShelfTextureSize;
            float tone = 0.8f + 0.16f * (CellHash(board, 3, 9) - 0.5f);
            // Each board shows its own part of the grain.
            float grain = WoodGrain(u + CellHash(board, 1, 2), v + CellHash(board, 2, 3), 70 + board, rings: 40, knots: false) - 0.85f;
            float bevel = inside == 1 ? 0.06f : inside == height - 1 ? -0.07f : 0;
            return tone + 0.8f * grain + bevel;
        });
        return _shelfPlanks;
    }

    /// <summary>
    /// Wood along X: growth rings across the board bent by slow noise and by knots, darker late wood, fine fibres and a
    /// gentle change of tone. Between about 0.6 and 1.
    /// </summary>
    private static float WoodGrain(float u, float v, int seed, int rings, bool knots)
    {
        float bend = 0.9f * TileNoise(u, v, 2, 3, 4, seed) + 0.15f * TileNoise(u, v, 1, 6, 2, seed + 5);
        float knot = 0;
        if (knots)
        {
            // Two knots per tile, where the rings swirl and the wood darkens.
            for (int index = 0; index < 2; index++)
            {
                float kx = CellHash(index, 1, seed), ky = CellHash(index, 2, seed);
                float dx = Wrap(u - kx) * 3.5f, dy = Wrap(v - ky) * 1.2f;
                float near = MathF.Exp(-(dx * dx + dy * dy) / 0.0009f);
                bend += 2.2f * MathF.Exp(-(dx * dx + dy * dy) / 0.006f);
                knot = Math.Max(knot, near);
            }
        }
        float phase = v * rings + bend;
        float ring = phase - MathF.Floor(phase);
        float late = Smooth(0.55f, 0.92f, ring) * (1 - Smooth(0.92f, 1f, ring));
        float fibres = TileNoise(u, v, 8, 160, 3, seed + 9);
        float tone = TileNoise(u, v, 1, 2, 3, seed + 13);
        return 0.86f + 0.07f * tone - 0.15f * late + 0.05f * fibres - 0.3f * knot;
    }

    private static ImageTexture ShelfTexture(Func<int, int, float> shade)
    {
        const int size = ShelfTextureSize;
        var pixels = new byte[size * size * 3];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte value = (byte)Math.Clamp((int)MathF.Round(shade(x, y) * 255), 0, 255);
                int at = (y * size + x) * 3;
                pixels[at] = pixels[at + 1] = pixels[at + 2] = value;
            }
        }
        using var image = Image.CreateFromData(size, size, false, Image.Format.Rgb8, pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// Fractal value noise over the unit square that repeats exactly at its edges: <paramref name="cellsX"/> by
    /// <paramref name="cellsY"/> cells at the first octave, twice as many at each next one. Between about -1 and 1.
    /// </summary>
    private static float TileNoise(float u, float v, int cellsX, int cellsY, int octaves, int seed)
    {
        float sum = 0, weight = 0, amplitude = 1;
        for (int octave = 0; octave < octaves; octave++)
        {
            int scale = 1 << octave;
            sum += amplitude * (2 * CellNoise(Wrap01(u) * cellsX * scale, Wrap01(v) * cellsY * scale, cellsX * scale, cellsY * scale, seed + octave * 17) - 1);
            weight += amplitude;
            amplitude *= 0.5f;
        }
        return sum / weight;
    }

    private static float CellNoise(float x, float y, int periodX, int periodY, int seed)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        int ax = Modulo(x0, periodX), bx = Modulo(x0 + 1, periodX), ay = Modulo(y0, periodY), by = Modulo(y0 + 1, periodY);
        float top = CellHash(ax, ay, seed) + (CellHash(bx, ay, seed) - CellHash(ax, ay, seed)) * fx;
        float bottom = CellHash(ax, by, seed) + (CellHash(bx, by, seed) - CellHash(ax, by, seed)) * fx;
        return top + (bottom - top) * fy;
    }

    /// <summary>A repeatable number from 0 to 1 for a cell.</summary>
    private static float CellHash(int x, int y, int seed)
    {
        unchecked
        {
            uint hash = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            hash ^= hash >> 16;
            return (hash & 0xFFFFFF) / (float)0x1000000;
        }
    }

    private static int Modulo(int value, int period) => ((value % period) + period) % period;
    private static float Wrap01(float value) => value - MathF.Floor(value);
    /// <summary>The shortest signed distance on a tile that repeats: from -0.5 to 0.5.</summary>
    private static float Wrap(float delta) => delta - MathF.Round(delta);
    private static float Smooth(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
