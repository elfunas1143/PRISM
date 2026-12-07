using Godot;

/// <summary>One Grid cell. While the layout is being edited it can be dragged onto another cell with the mouse.</summary>
public partial class GridTileButton : Button
{
    public GridSurface? Surface { get; set; }
    public int Slot { get; set; }
    public long? GameId { get; set; }
    public long? FolderId { get; set; }
    public long? WidgetId { get; set; }
    public bool Occupied => GameId is not null || FolderId is not null || WidgetId is not null;
    public bool IconLoaded { get; set; }
    private Texture2D[] _frames = [];
    private float[] _delays = [];
    private int _frame;
    private double _elapsed;

    public bool Animated => _frames.Length > 1;

    /// <summary>Shows an animation by swapping the icon with the timing of each frame.</summary>
    public void Animate(Texture2D[] frames, float[] delays)
    {
        _frames = frames;
        _delays = delays;
        _frame = 0;
        _elapsed = 0;
        Icon = frames.Length > 0 ? frames[0] : null;
        SetProcess(frames.Length > 1);
    }

    public override void _Ready() => SetProcess(_frames.Length > 1);

    public override void _Process(double delta)
    {
        if (_frames.Length < 2)
            return;
        _elapsed += delta;
        while (_elapsed >= _delays[_frame])
        {
            _elapsed -= _delays[_frame];
            _frame = (_frame + 1) % _frames.Length;
        }
        Icon = _frames[_frame];
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Surface is not { Editing: true } || !Occupied)
            return default;
        SetDragPreview(new Label { Text = Text });
        return Slot;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        Surface is { Editing: true } && data.VariantType == Variant.Type.Int && data.AsInt32() != Slot;

    public override void _DropData(Vector2 atPosition, Variant data) => Surface?.RequestMove(data.AsInt32(), Slot);
}
