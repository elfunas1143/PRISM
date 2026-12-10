using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>The graphics profiles of R17; Custom when an individual option no longer matches a profile.</summary>
public enum GraphicsPreset { Low, Medium, High, Ultra, Custom }

/// <summary>Shadow quality: off, hard and small, soft, or soft and large.</summary>
public enum ShadowQuality { Off, Low, High, Ultra }

/// <summary>Edge smoothing of the 3D scenes: none, FXAA (a cheap screen filter) or MSAA with 2, 4 or 8 samples.</summary>
public enum AntiAliasing { Off, Fxaa, Msaa2, Msaa4, Msaa8 }

/// <summary>
/// The graphics settings of this computer (R17), shared by every profile: they depend on the hardware, not on the
/// person. «High» is the first-start default and reproduces the approved captures of R3 to R11. No profile turns on
/// HDR, FSR, dynamic resolution or bloom.
/// </summary>
public sealed record GraphicsPreferences
{
    public static readonly int[] Anisotropies = [1, 2, 4, 8, 16];
    public static readonly int[] TextureSizes = [960, 1440, 1920, 3840];
    public static readonly int[] CacheSizes = [256, 512, 1024, 2048, 4096];

    public GraphicsPreset Preset { get; init; } = GraphicsPreset.High;
    public ShadowQuality Shadows { get; init; } = ShadowQuality.High;
    public AntiAliasing AntiAliasing { get; init; } = AntiAliasing.Msaa4;
    public bool Reflections { get; init; } = true;
    public bool AmbientOcclusion { get; init; } = true;
    /// <summary>Anisotropic filtering of the textures seen at an angle: 1 (off) to 16 samples.</summary>
    public int Anisotropy { get; init; } = 8;
    /// <summary>The longest side, in pixels, of the artwork loaded for the 3D boxes and the covers.</summary>
    public int TextureMax { get; init; } = 1920;
    /// <summary>The most space the image cache (reduced copies of the artwork) may take, in megabytes.</summary>
    public int CacheMb { get; init; } = 1024;

    public static GraphicsPreferences Default { get; } = new();

    /// <summary>The settings of a profile; the cache size is not part of any profile and is kept.</summary>
    public static GraphicsPreferences For(GraphicsPreset preset, int cacheMb = 1024) => preset switch
    {
        GraphicsPreset.Low => new() { Preset = preset, Shadows = ShadowQuality.Off, AntiAliasing = AntiAliasing.Fxaa, Reflections = false,
            AmbientOcclusion = false, Anisotropy = 2, TextureMax = 960, CacheMb = cacheMb },
        GraphicsPreset.Medium => new() { Preset = preset, Shadows = ShadowQuality.Low, AntiAliasing = AntiAliasing.Msaa2, Reflections = false,
            AmbientOcclusion = true, Anisotropy = 4, TextureMax = 1440, CacheMb = cacheMb },
        GraphicsPreset.Ultra => new() { Preset = preset, Shadows = ShadowQuality.Ultra, AntiAliasing = AntiAliasing.Msaa8, Reflections = true,
            AmbientOcclusion = true, Anisotropy = 16, TextureMax = 3840, CacheMb = cacheMb },
        _ => new() { Preset = GraphicsPreset.High, CacheMb = cacheMb }
    };

    /// <summary>The profile these settings equal, or Custom.</summary>
    public GraphicsPreset Matching() =>
        new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra }
            .Cast<GraphicsPreset?>().FirstOrDefault(preset => For(preset!.Value, CacheMb) == this with { Preset = preset!.Value }) ?? GraphicsPreset.Custom;

    /// <summary>After an individual change: the profile is recomputed from the options.</summary>
    public GraphicsPreferences Recomputed() => this with { Preset = Matching() };

    /// <summary>The longest side of a spine: it is never seen bigger than about a third of the screen's height.</summary>
    public int SpineMax => Math.Min(TextureMax, TextureMax <= 960 ? 512 : 1024);

    public GraphicsPreferences Validated()
    {
        static T Defined<T>(T value, T fallback) where T : struct, Enum => Enum.IsDefined(value) ? value : fallback;
        var valid = this with
        {
            Preset = Defined(Preset, GraphicsPreset.High),
            Shadows = Defined(Shadows, ShadowQuality.High),
            AntiAliasing = Defined(AntiAliasing, AntiAliasing.Msaa4),
            Anisotropy = Anisotropies.Contains(Anisotropy) ? Anisotropy : 8,
            TextureMax = TextureSizes.Contains(TextureMax) ? TextureMax : 1920,
            CacheMb = CacheSizes.Contains(CacheMb) ? CacheMb : 1024
        };
        return valid.Preset == GraphicsPreset.Custom ? valid.Recomputed() : valid;
    }
}

public static class GraphicsPreferencesStore
{
    public static GraphicsPreferences GetGraphicsPreferences(this LauncherDatabase database)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT settings FROM graphics_preferences WHERE id=1;", connection);
        if (command.ExecuteScalar() is not string json)
            return GraphicsPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<GraphicsPreferences>(json) ?? GraphicsPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return GraphicsPreferences.Default;
        }
    }

    public static void SaveGraphicsPreferences(this LauncherDatabase database, GraphicsPreferences preferences)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO graphics_preferences(id, settings) VALUES(1, $settings)
            ON CONFLICT(id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(preferences.Validated()));
        command.ExecuteNonQuery();
    }
}
