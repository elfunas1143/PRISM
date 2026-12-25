using Godot;
using ProjectLauncher.Core;

/// <summary>
/// R15: a small drawing of an interface for the setup cards: the Grid's row of tiles under a large picture, the
/// Shelf's spines on shelves, the XMB's cross of categories and items. Drawn with Godot from shapes, no images.
/// </summary>
public partial class InterfaceSketch : Control
{
    private readonly LauncherInterface _type;
    private readonly Color _accent;

    public InterfaceSketch(LauncherInterface type, Color accent)
    {
        _type = type;
        _accent = accent;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public InterfaceSketch() : this(LauncherInterface.Grid, Colors.White) { }

    public override void _Draw()
    {
        var size = Size;
        var background = new StyleBoxFlat { BgColor = new Color("#0b1220") };
        background.SetCornerRadiusAll(10);
        DrawStyleBox(background, new Rect2(Vector2.Zero, size));
        var faint = new Color(1, 1, 1, 0.16f);
        var soft = new Color(1, 1, 1, 0.32f);
        switch (_type)
        {
            case LauncherInterface.Grid:
            {
                // The presentation of the selected game above a row of tiles, the first one selected.
                DrawRect(new Rect2(size.X * 0.06f, size.Y * 0.1f, size.X * 0.88f, size.Y * 0.42f), faint);
                DrawRect(new Rect2(size.X * 0.09f, size.Y * 0.36f, size.X * 0.3f, size.Y * 0.05f), soft);
                float tile = Math.Min(size.X * 0.15f, size.Y * 0.28f);
                float spacing = (size.X * 0.88f - tile * 5) / 4;
                for (int index = 0; index < 5; index++)
                {
                    var rect = new Rect2(size.X * 0.06f + index * (tile + spacing), size.Y * 0.62f, tile, tile);
                    DrawRect(rect, index == 0 ? _accent : faint);
                    if (index == 0)
                        DrawRect(rect.Grow(3), Colors.White, false, 2);
                }
                break;
            }
            case LauncherInterface.Shelf:
            {
                // Two shelves of spines of different heights, one pulled out.
                for (int shelf = 0; shelf < 2; shelf++)
                {
                    float floor = size.Y * (0.45f + shelf * 0.42f);
                    DrawRect(new Rect2(size.X * 0.05f, floor, size.X * 0.9f, size.Y * 0.04f), soft);
                    float x = size.X * 0.08f;
                    for (int spine = 0; spine < 14 && x < size.X * 0.9f; spine++)
                    {
                        float width = size.X * (0.035f + spine * 7 % 5 * 0.006f);
                        float height = size.Y * (0.26f + spine * 3 % 4 * 0.025f);
                        bool chosen = shelf == 0 && spine == 4;
                        DrawRect(new Rect2(x, floor - height - (chosen ? size.Y * 0.04f : 0), width - 2, height), chosen ? _accent : faint);
                        x += width;
                    }
                }
                break;
            }
            case LauncherInterface.Panel:
            {
                // The orb at the left and the four bars it feeds, the first one lit.
                var orb = new Vector2(size.X * 0.28f, size.Y * 0.5f);
                DrawCircle(orb, size.Y * 0.32f, faint);
                DrawCircle(orb, size.Y * 0.22f, new Color(_accent, 0.55f));
                for (int index = 0; index < 4; index++)
                    DrawRect(new Rect2(size.X * 0.52f, size.Y * (0.18f + index * 0.17f), size.X * 0.4f, size.Y * 0.1f), index == 0 ? _accent : faint);
                break;
            }
            case LauncherInterface.Spiral:
            {
                // The white strip, and the four floating choices around a small one.
                DrawRect(new Rect2(0, size.Y * 0.08f, size.X, size.Y * 0.09f), faint);
                foreach (var (x, y) in new[] { (0.3f, 0.38f), (0.7f, 0.38f), (0.3f, 0.74f), (0.7f, 0.74f), (0.5f, 0.56f) })
                {
                    float round = size.Y * (x == 0.5f ? 0.06f : 0.1f);
                    DrawCircle(new Vector2(size.X * x, size.Y * y), round, x < 0.5f && y < 0.5f ? _accent : faint);
                    DrawRect(new Rect2(size.X * x - round * 1.2f, size.Y * y + round * 1.25f, round * 2.4f, round * 0.45f), x < 0.5f && y < 0.5f ? _accent : faint);
                }
                break;
            }
            case LauncherInterface.Wii:
            {
                // The channels over the bar that dips in the middle.
                for (int index = 0; index < 12; index++)
                    DrawRect(new Rect2(size.X * (0.08f + index % 4 * 0.215f), size.Y * (0.08f + index / 4 * 0.2f), size.X * 0.195f, size.Y * 0.17f), index == 5 ? _accent : faint);
                DrawPolyline([new(0, size.Y * 0.74f), new(size.X * 0.18f, size.Y * 0.74f), new(size.X * 0.32f, size.Y * 0.86f), new(size.X * 0.68f, size.Y * 0.86f), new(size.X * 0.82f, size.Y * 0.74f), new(size.X, size.Y * 0.74f)],
                    _accent, Math.Max(1.5f, size.Y * 0.02f), true);
                foreach (float x in new[] { 0.08f, 0.92f })
                    DrawCircle(new Vector2(size.X * x, size.Y * 0.88f), size.Y * 0.07f, faint);
                break;
            }
            default:
            {
                // A row of categories crossing a column of items, the selected item bright.
                float row = size.Y * 0.3f;
                for (int index = 0; index < 6; index++)
                {
                    var center = new Vector2(size.X * (0.14f + index * 0.15f), row);
                    DrawCircle(center, size.Y * 0.07f, index == 2 ? Colors.White : faint);
                }
                float column = size.X * 0.44f;
                for (int index = 0; index < 4; index++)
                {
                    float y = size.Y * (0.48f + index * 0.12f);
                    DrawRect(new Rect2(column - size.Y * 0.05f, y, size.Y * 0.1f, size.Y * 0.08f), index == 0 ? _accent : faint);
                    DrawRect(new Rect2(column + size.Y * 0.09f, y + size.Y * 0.025f, size.X * (index == 0 ? 0.3f : 0.22f), size.Y * 0.03f),
                        index == 0 ? Colors.White : faint);
                }
                // The wave of the XMB background.
                var points = Enumerable.Range(0, 33).Select(step => new Vector2(size.X * step / 32f,
                    size.Y * (0.2f + 0.05f * Mathf.Sin(step / 32f * Mathf.Tau * 1.3f)))).ToArray();
                DrawPolyline(points, new Color(_accent, 0.5f), 2, true);
                break;
            }
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }
}
