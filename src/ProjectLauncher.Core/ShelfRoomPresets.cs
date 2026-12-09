namespace ProjectLauncher.Core;

/// <summary>
/// A ready-made room for the Shelf (R5): the surfaces of the shelf, walls, floor, rug and trim, and the room light. The
/// user can apply one and then change any surface.
/// </summary>
public sealed record ShelfRoomPreset(string Key, string NameEs, string NameEn, ShelfSurface Furniture, ShelfSurface Walls, ShelfSurface Floor,
    ShelfSurface Rug, ShelfSurface Trim, float LightIntensity, int LightTemperature, ShelfDayCycle DayCycle)
{
    public string Name(LauncherLanguage language) => language == LauncherLanguage.Spanish ? NameEs : NameEn;
}

public static class ShelfRoomPresets
{
    /// <summary>
    /// The default: a collector's study with a dark walnut shelf, bottle-green walls over a dark wainscot, oak boards and a
    /// burgundy rug, in warm afternoon light.
    /// </summary>
    public static ShelfRoomPreset Default { get; } = new("study", "Estudio del coleccionista", "Collector's study",
        new("3b2618", ShelfMaterial.Wood), new("4d6656", ShelfMaterial.Painted), new("8a6440", ShelfMaterial.Wood),
        new("6e2a2a", ShelfMaterial.Fabric), new("2e1d12", ShelfMaterial.Wood), 1f, 3500, ShelfDayCycle.Off);

    public static IReadOnlyList<ShelfRoomPreset> All { get; } =
    [
        Default,
        // A 90s living room: warm cream walls, honey pine and a teal rug, in daylight.
        new("living", "Salón de los noventa", "Nineties living room",
            new("4a3020", ShelfMaterial.Wood), new("d8c9a8", ShelfMaterial.Painted), new("a77b4f", ShelfMaterial.Wood),
            new("2f6a6a", ShelfMaterial.Fabric), new("6b4a2f", ShelfMaterial.Wood), 1.1f, 4200, ShelfDayCycle.Day),
        // An attic with exposed brick-red walls, dark stained shelf and a mustard rug.
        new("attic", "Ático de ladrillo", "Brick attic",
            new("2b1b12", ShelfMaterial.Wood), new("8c4b36", ShelfMaterial.Stone), new("5b4334", ShelfMaterial.Wood),
            new("b08a2e", ShelfMaterial.Fabric), new("1f1510", ShelfMaterial.Wood), 1f, 3000, ShelfDayCycle.Off),
        // A late-night game room: deep navy walls, black lacquer shelf, dark floor and lamps lit.
        new("night", "Sala de juegos nocturna", "Late-night game room",
            new("1c1a1d", ShelfMaterial.Lacquer), new("1f2a44", ShelfMaterial.Painted), new("3a2c24", ShelfMaterial.Wood),
            new("4a2a5c", ShelfMaterial.Fabric), new("121318", ShelfMaterial.Lacquer), 1.1f, 2700, ShelfDayCycle.Night)
    ];

    public static ShelfRoomPreset? Find(string? key) => All.FirstOrDefault(preset => preset.Key == key);
}
