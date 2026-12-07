using Godot;

/// <summary>One Grid cell. While the layout is being edited it can be dragged onto another cell with the mouse.</summary>
public partial class GridTileButton : Button
{
    public GridSurface? Surface { get; set; }
    public int Slot { get; set; }
    public long? GameId { get; set; }
    public long? FolderId { get; set; }
    public bool Occupied => GameId is not null || FolderId is not null;
    public bool IconLoaded { get; set; }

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
