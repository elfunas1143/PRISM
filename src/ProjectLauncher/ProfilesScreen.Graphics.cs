using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The graphics profiles of R17: low, medium, high and ultra, and their individual options (shadows, edge smoothing,
/// reflections, ambient occlusion, anisotropic filtering and texture size). They apply at once, without restarting,
/// to every 3D scene: the ones already open are updated and the ones built later take them as they are added.
/// Native resolution (up to 4K) is kept: no FSR or other upscaling, no dynamic resolution, no HDR and no bloom.
/// </summary>
public partial class ProfilesScreen
{
    /// <summary>The settings in force, for the scenes built from static code (the Shelf's lighting).</summary>
    private static GraphicsPreferences CurrentGraphics = GraphicsPreferences.Default;
    private const string WantedShadow = "graphics_shadow";
    private const string WantedOcclusion = "graphics_ssao";
    private bool _graphicsConnected;
    private static int _shadowAtlas = 4096;
    private static RenderingServer.ShadowQuality _shadowFilter = RenderingServer.ShadowQuality.SoftLow;

    private void InitializeGraphics()
    {
        CurrentGraphics = _database.GetGraphicsPreferences();
        GetTree().NodeAdded += GraphicsNodeAdded;
        _graphicsConnected = true;
        ApplyGraphics();
        // The image cache keeps to its limit from the start, away from the main thread.
        var cache = _database.Presentation;
        long limit = CurrentGraphics.CacheMb * 1024L * 1024;
        _ = Task.Run(() =>
        {
            try { cache.Trim(limit); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        });
    }


    private void SaveGraphics(GraphicsPreferences preferences)
    {
        bool smallerCache = preferences.CacheMb < CurrentGraphics.CacheMb;
        _database.SaveGraphicsPreferences(preferences);
        CurrentGraphics = _database.GetGraphicsPreferences();
        ApplyGraphics();
        if (smallerCache)
            _database.Presentation.Trim(CurrentGraphics.CacheMb * 1024L * 1024);
    }

    /// <summary>Applies the settings to the window and to every 3D scene open now.</summary>
    private void ApplyGraphics()
    {
        var graphics = CurrentGraphics;
        ApplyViewport(GetViewport());
        // The engine's own values (4096, soft low) are «high»: they are only changed for another quality, because
        // setting the atlas allocates it even where no light casts a shadow (measured: 40-70 MB in the Grid and XMB).
        int atlas = graphics.Shadows switch { ShadowQuality.Low => 2048, ShadowQuality.Ultra => 8192, _ => 4096 };
        var quality = graphics.Shadows switch
        {
            ShadowQuality.Low => RenderingServer.ShadowQuality.Hard,
            ShadowQuality.Ultra => RenderingServer.ShadowQuality.SoftHigh,
            _ => RenderingServer.ShadowQuality.SoftLow
        };
        if (atlas != _shadowAtlas)
        {
            RenderingServer.DirectionalShadowAtlasSetSize(atlas, true);
            _shadowAtlas = atlas;
        }
        if (quality != _shadowFilter)
        {
            RenderingServer.DirectionalSoftShadowFilterSetQuality(quality);
            RenderingServer.PositionalSoftShadowFilterSetQuality(quality);
            _shadowFilter = quality;
        }
        foreach (var node in AllNodes(this))
            ApplyGraphicsTo(node);
    }

    private static IEnumerable<Node> AllNodes(Node root)
    {
        var pending = new Stack<Node>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            yield return node;
            foreach (var child in node.GetChildren())
                pending.Push(child);
        }
    }

    private void GraphicsNodeAdded(Node node)
    {
        if (node is SubViewport or Light3D or WorldEnvironment or ReflectionProbe)
            ApplyGraphicsTo(node);
    }

    private static void ApplyGraphicsTo(Node node)
    {
        var graphics = CurrentGraphics;
        switch (node)
        {
            case SubViewport viewport:
                ApplyViewport(viewport);
                break;
            case Light3D light:
                // What the scene wants (a light built with shadows, or the Shelf's own switch) is remembered once.
                if (!light.HasMeta(WantedShadow))
                    light.SetMeta(WantedShadow, light.ShadowEnabled);
                light.ShadowEnabled = (bool)light.GetMeta(WantedShadow) && graphics.Shadows != ShadowQuality.Off;
                break;
            case WorldEnvironment { Environment: { } environment } world:
                if (!world.HasMeta(WantedOcclusion))
                    world.SetMeta(WantedOcclusion, environment.SsaoEnabled);
                environment.SsaoEnabled = (bool)world.GetMeta(WantedOcclusion) && graphics.AmbientOcclusion;
                // R17: no bloom in any scene.
                environment.GlowEnabled = false;
                break;
            case ReflectionProbe probe:
                probe.Visible = graphics.Reflections;
                break;
        }
    }

    private static void ApplyViewport(Viewport viewport)
    {
        var graphics = CurrentGraphics;
        // The root window draws only 2D; its edge smoothing would cost without showing.
        bool scene = viewport is SubViewport;
        viewport.Msaa3D = !scene ? Viewport.Msaa.Disabled : graphics.AntiAliasing switch
        {
            AntiAliasing.Msaa2 => Viewport.Msaa.Msaa2X,
            AntiAliasing.Msaa4 => Viewport.Msaa.Msaa4X,
            AntiAliasing.Msaa8 => Viewport.Msaa.Msaa8X,
            _ => Viewport.Msaa.Disabled
        };
        viewport.ScreenSpaceAA = scene && graphics.AntiAliasing == AntiAliasing.Fxaa ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        viewport.AnisotropicFilteringLevel = graphics.Anisotropy switch
        {
            1 => Viewport.AnisotropicFiltering.Disabled,
            2 => Viewport.AnisotropicFiltering.Anisotropy2X,
            4 => Viewport.AnisotropicFiltering.Anisotropy4X,
            16 => Viewport.AnisotropicFiltering.Anisotropy16X,
            _ => Viewport.AnisotropicFiltering.Anisotropy8X
        };
        // The positional shadow atlas keeps each viewport's default: no scene has omni or spot lights with shadows.
        // Native resolution always: no upscaling, no temporal smoothing and no HDR.
        viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
        viewport.Scaling3DScale = 1;
        viewport.UseTaa = false;
        viewport.UseHdr2D = false;
    }

    /// <summary>For the Shelf's lighting, whose shadows also follow its own option.</summary>
    private static void WantShadow(Light3D light, bool wanted)
    {
        light.SetMeta(WantedShadow, wanted);
        light.ShadowEnabled = wanted && CurrentGraphics.Shadows != ShadowQuality.Off;
    }

    private static void WantOcclusion(WorldEnvironment world, bool wanted)
    {
        world.SetMeta(WantedOcclusion, wanted);
        if (world.Environment is { } environment)
            environment.SsaoEnabled = wanted && CurrentGraphics.AmbientOcclusion;
    }

    private string GraphicsPresetName(GraphicsPreset preset) => preset switch
    {
        GraphicsPreset.Low => T("Bajo", "Low"),
        GraphicsPreset.Medium => T("Medio", "Medium"),
        GraphicsPreset.High => T("Alto", "High"),
        GraphicsPreset.Ultra => T("Ultra", "Ultra"),
        _ => T("Personalizado", "Custom")
    };

    private string ShadowQualityName(ShadowQuality quality) => quality switch
    {
        ShadowQuality.Off => T("Desactivadas", "Off"),
        ShadowQuality.Low => T("Bajas", "Low"),
        ShadowQuality.Ultra => T("Ultra", "Ultra"),
        _ => T("Altas", "High")
    };

    private string AntiAliasingName(AntiAliasing smoothing) => smoothing switch
    {
        AntiAliasing.Off => T("Desactivado", "Off"),
        AntiAliasing.Fxaa => "FXAA",
        AntiAliasing.Msaa2 => "MSAA 2×",
        AntiAliasing.Msaa8 => "MSAA 8×",
        _ => "MSAA 4×"
    };

    private static string TextureSizeName(int size) => size >= 3840 ? "3840 px (4K)" : $"{size} px";

    private static readonly GraphicsPreset[] GraphicsPresets = [GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra];

    private static GraphicsPreferences NextGraphicsPreset(GraphicsPreferences current) =>
        GraphicsPreferences.For(current.Preset == GraphicsPreset.Custom ? GraphicsPreset.High : NextOf(GraphicsPresets, current.Preset), current.CacheMb);
}
