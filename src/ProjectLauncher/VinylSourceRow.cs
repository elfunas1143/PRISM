using Godot;

/// <summary>
/// One record source in Settings › Image providers: a row that can be dragged onto another to take its place (the
/// ▲ ▼ buttons do the same with the keyboard or a controller).
/// </summary>
public sealed partial class VinylSourceRow : HBoxContainer
{
    public string SourceId { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>The source dragged, and the one it was dropped on.</summary>
    public Action<string, string>? Moved { get; set; }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(new Label { Text = "≡ " + Title });
        return SourceId;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        data.VariantType == Variant.Type.String && data.AsString() != SourceId;

    public override void _DropData(Vector2 atPosition, Variant data) => Moved?.Invoke(data.AsString(), SourceId);
}
