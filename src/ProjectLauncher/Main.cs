using Godot;

public partial class Main : Node3D
{
    private MeshInstance3D _box = null!;

    public override void _Ready()
    {
        _box = GetNode<MeshInstance3D>("Box");
        var arguments = OS.GetCmdlineUserArgs();
        if (arguments.Contains("--diagnostic"))
            return;
        if (!arguments.Contains("--engine-smoke"))
        {
            _box.Hide();
            GetNode<Label>("Caption").Hide();
            SetProcess(false);
            AddChild(new ProfilesScreen());
            return;
        }

        bool ready = _box.Mesh is BoxMesh && GetViewport().GetCamera3D()?.Current == true;
        if (ready && arguments.Contains("--check-clock-art"))
        {
            ready = GridClockCharacterArt.HasCompleteTransparentSet();
            if (ready)
                GD.Print("PROJECT_LAUNCHER_CLOCK_ART_OK");
        }
        if (ready)
            GD.Print("PROJECT_LAUNCHER_ENGINE_OK");
        GetTree().Quit(ready ? 0 : 1);
    }

    public override void _Process(double delta)
    {
        _box.RotateY((float)delta * 0.45f);
    }
}
