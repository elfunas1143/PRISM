using Godot;

/// <summary>The lit stage and motion shared by the Grid and XMB presentations.</summary>
public sealed partial class PresentationTurntable : SubViewportContainer
{
    private const float SpinDegreesPerSecond = 14;
    private readonly Camera3D _camera = new() { Fov = 32, Current = true };
    private Tween? _entrance;
    public Node3D Pivot { get; } = new();

    public PresentationTurntable(string prefix)
    {
        Name = prefix + "Presentation";
        Stretch = true;
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        var viewport = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible
        };
        AddChild(viewport);
        var scene = new Node3D { Name = prefix + "Scene" };
        viewport.AddChild(scene);
        _camera.Name = prefix + "Camera";
        scene.AddChild(_camera);
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-38, -28, 0), LightEnergy = 1.1f });
        scene.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, 150, 0), LightEnergy = 0.35f });
        using var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("e8edf5"), AmbientLightEnergy = 0.6f
        };
        scene.AddChild(new WorldEnvironment { Environment = environment });
        Pivot.Name = prefix + "Turntable";
        scene.AddChild(Pivot);
    }

    public override void _Ready() => SetProcess(false);

    public void ShowModel(Vector3 size, bool reduceMotion)
    {
        float distance = Math.Max(size.X, size.Y) * 2.1f + size.Z;
        _camera.Position = new Vector3(0, 0, distance);
        Visible = true;
        var facing = new Vector3(0, -20, 0);
        if (reduceMotion)
        {
            Pivot.Position = Vector3.Zero;
            Pivot.RotationDegrees = facing;
            return;
        }
        Pivot.Position = new Vector3(distance * 0.55f, 0, 0);
        Pivot.RotationDegrees = new Vector3(0, -110, 0);
        _entrance = CreateTween().SetParallel();
        _entrance.TweenProperty(Pivot, "position", Vector3.Zero, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _entrance.TweenProperty(Pivot, "rotation_degrees", facing, 0.9).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _entrance.Chain().TweenCallback(Callable.From(() => SetProcess(true)));
    }

    public void ClearModel()
    {
        _entrance?.Kill();
        _entrance = null;
        SetProcess(false);
        foreach (var node in Pivot.GetChildren())
        {
            Pivot.RemoveChild(node);
            node.QueueFree();
        }
        Pivot.Position = Vector3.Zero;
        Pivot.Rotation = Vector3.Zero;
        Hide();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
            Pivot.RotateY(Mathf.DegToRad(SpinDegreesPerSecond) * (float)delta);
    }
}
