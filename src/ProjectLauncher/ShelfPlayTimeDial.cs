using Godot;

/// <summary>
/// The face of a time played counter on the Shelf (instrucción del usuario, 2026-12-17): the Grid's own face, drawn into
/// the texture the counter's window shows in the room.
/// </summary>
internal sealed partial class ShelfPlayTimeDial : Control
{
    private readonly GridPlayTimeFace? _face;
    private readonly Font _font;

    public ShelfPlayTimeDial() : this(null, ThemeDB.FallbackFont)
    {
    }

    public ShelfPlayTimeDial(GridPlayTimeFace? face, Font font)
    {
        _face = face;
        _font = font;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw() => _face?.Draw(this, new Rect2(Vector2.Zero, Size), _font);
}
