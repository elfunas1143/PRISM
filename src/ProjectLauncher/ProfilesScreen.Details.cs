using Godot;
using ProjectLauncher.Core;
using System.IO;

public partial class ProfilesScreen
{
    /// <summary>
    /// The game's 3D box beside its details (R13-05): the physical model of the inspection (R4), turning slowly, still
    /// with reduced motion. Selecting it opens the inspection. When the model cannot be built, the front cover.
    /// </summary>
    private void BuildDetailsModel(Container stage, LauncherProfile profile, GameEntry game, GameDetails details, float wide = 2.9f, float tall = 1.4f)
    {
        var view = new SubViewportContainer
        {
            Name = "DetailsModel", Stretch = true, MouseFilter = MouseFilterEnum.Stop, SizeFlagsVertical = SizeFlags.ExpandFill,
            TooltipText = T("Inspeccionar", "Inspect")
        };
        stage.AddChild(view);
        var viewport = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible
        };
        view.AddChild(viewport);
        var scene = new Node3D { Name = "DetailsScene" };
        viewport.AddChild(scene);
        // The panel is tall and narrow: the camera keeps its width, so the whole box fits across.
        var camera = new Camera3D { Name = "DetailsCamera", Fov = 30, Current = true, KeepAspect = Camera3D.KeepAspectEnum.Width };
        scene.AddChild(camera);
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-38, -28, 0), LightEnergy = 1.1f });
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, 150, 0), LightEnergy = 0.35f });
        var environment = new WorldEnvironment();
        using (var settings = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("e8edf5"), AmbientLightEnergy = 0.6f
        })
            environment.Environment = settings;
        scene.AddChild(environment);
        var turntable = new Node3D { Name = "DetailsTurntable" };
        scene.AddChild(turntable);
        try
        {
            var built = BuildPhysicalModel(turntable, "DetailsBox", profile, game, _database.PhysicalFormats.Assign(game), details);
            float distance = Math.Max(built.Size.X * wide, built.Size.Y * tall) + built.Size.Z;
            camera.Position = new Vector3(0, 0, distance);
            turntable.RotationDegrees = new Vector3(0, -20, 0);
            if (!_display.ReduceMotion)
            {
                var turn = turntable.CreateTween().SetLoops();
                turn.TweenProperty(turntable, "rotation_degrees:y", 25f, 6).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                turn.TweenProperty(turntable, "rotation_degrees:y", -45f, 6).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            }
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or IOException or KeyNotFoundException)
        {
            GD.PushWarning($"Details model unavailable ({error.GetType().Name}).");
            view.Visible = false;
            var cover = new TextureRect
            {
                Name = "DetailsCover", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ExpandFill, Texture = LoadPresentationArt(game.Id, ResourceKind.FrontCover)
            };
            stage.AddChild(cover);
            return;
        }
        view.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                view.AcceptEvent();
                if (FindChildrenOfDetails<Button>("InspectGame") is { } inspect)
                    ShowInspection(profile, game, inspect);
            }
        };
    }

    private T? FindChildrenOfDetails<T>(string name) where T : Node =>
        _interfaceBrowser is { } browser && IsInstanceValid(browser) ? browser.FindChild(name, true, false) as T : null;
}
