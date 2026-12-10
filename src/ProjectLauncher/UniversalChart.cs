using Godot;

/// <summary>
/// R14: charts of the universal style, drawn with Godot. Three forms: horizontal bars (a ranking), monthly columns (a
/// time line) and one stacked bar with its legend (a distribution). Thin marks with rounded data ends, a 2 px gap
/// between segments, recessive grid, text in the text inks and selective direct labels; every value is also in the
/// tooltip under the pointer. The categorical colours are the reference dark palette, validated on the universal
/// surface (adjacent CVD ΔE ≥ 10.1, contrast ≥ 3:1) and always given in this fixed order.
/// </summary>
public partial class UniversalChart : Control
{
    public enum ChartForm { Bars, Columns, Stack }

    public sealed record Entry(string Label, double Value, string ValueText, string? Detail = null);

    public static readonly Color[] Series =
    [
        new("#338ced"), new("#e76624"), new("#00a888"), new("#d28e05"),
        new("#e24d8b"), new("#0aac23"), new("#9887ef"), new("#eb6263")
    ];
    private static readonly Color Ink = new("#efefef");
    private static readonly Color SecondaryInk = new("#9c9c9c");
    private static readonly Color Grid = new("#303030");
    private static readonly Color Baseline = new("#474747");

    private readonly ChartForm _form;
    private readonly IReadOnlyList<Entry> _entries;
    private readonly float _unit;
    private readonly int _highlight;

    /// <param name="highlight">For columns: the entry whose value is written over it (by default the largest).</param>
    public UniversalChart(ChartForm form, IReadOnlyList<Entry> entries, float unit, int highlight = -1)
    {
        _form = form;
        _entries = entries;
        _unit = unit;
        _highlight = highlight >= 0 ? highlight : entries.Count == 0 ? -1
            : entries.Select((entry, index) => (entry.Value, index)).Max().index;
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(0, form switch
        {
            ChartForm.Bars => Row * Math.Max(1, entries.Count),
            ChartForm.Columns => Px(210),
            _ => Px(36) + Row * Math.Max(1, entries.Count)
        });
        // Read aloud and shown without a pointer: every value as text.
        AccessibilityName = string.Join(" · ", entries.Select(entry => $"{entry.Label}: {entry.ValueText}"));
    }

    public UniversalChart() : this(ChartForm.Bars, [], 1) { }

    private float Px(float value) => value * _unit;
    private float Row => Px(34);
    private Font ChartFont => GetThemeFont("font", "Label");
    private int FontSize => (int)Math.Round(Px(15));

    public override void _Draw()
    {
        if (_entries.Count == 0)
            return;
        switch (_form)
        {
            case ChartForm.Bars: DrawBars(); break;
            case ChartForm.Columns: DrawColumns(); break;
            default: DrawStack(); break;
        }
    }

    private void DrawBars()
    {
        float labelWidth = Math.Min(Size.X * 0.34f, Px(260));
        float valueWidth = Px(150);
        float plot = Math.Max(Px(40), Size.X - labelWidth - valueWidth);
        double maximum = Math.Max(1e-9, _entries.Max(entry => entry.Value));
        DrawLine(new Vector2(labelWidth, 0), new Vector2(labelWidth, Row * _entries.Count), Baseline, 1);
        for (int index = 0; index < _entries.Count; index++)
        {
            var entry = _entries[index];
            float top = index * Row;
            float middle = top + Row / 2;
            Text(Clip(entry.Label, labelWidth - Px(12)), new Vector2(0, middle), Ink);
            float length = (float)(entry.Value / maximum * plot);
            float thickness = Px(14);
            if (length > 0)
                Mark(new Rect2(labelWidth, middle - thickness / 2, Math.Max(Px(3), length), thickness), Series[0], right: true);
            Text(entry.ValueText, new Vector2(labelWidth + length + Px(8), middle), SecondaryInk);
        }
    }

    private void DrawColumns()
    {
        float axis = Px(54);
        float bottom = Size.Y - Px(26);
        float top = Px(24);
        double maximum = Math.Max(1e-9, _entries.Max(entry => entry.Value));
        // Three recessive gridlines with their values; the baseline is stronger.
        for (int step = 1; step <= 2; step++)
        {
            float y = bottom - (bottom - top) * step / 2f;
            DrawLine(new Vector2(axis, y), new Vector2(Size.X, y), Grid, 1);
        }
        Text(Scale(maximum), new Vector2(0, top), SecondaryInk);
        Text(Scale(maximum / 2), new Vector2(0, (top + bottom) / 2), SecondaryInk);
        DrawLine(new Vector2(axis, bottom), new Vector2(Size.X, bottom), Baseline, 1);
        float slot = (Size.X - axis) / _entries.Count;
        float width = Math.Min(Px(34), slot * 0.62f);
        for (int index = 0; index < _entries.Count; index++)
        {
            var entry = _entries[index];
            float center = axis + slot * (index + 0.5f);
            float height = (float)(entry.Value / maximum * (bottom - top));
            if (height > 0)
                Mark(new Rect2(center - width / 2, bottom - Math.Max(Px(3), height), width, Math.Max(Px(3), height)), Series[0], right: false);
            Text(entry.Label, new Vector2(center, bottom + Px(13)), SecondaryInk, centered: true);
            if (index == _highlight && entry.Value > 0)
                Text(entry.ValueText, new Vector2(center, bottom - height - Px(11)), Ink, centered: true);
        }

        string Scale(double value) => _entries.Count == 0 ? "" : ScaleText?.Invoke(value) ?? value.ToString("0");
    }

    /// <summary>For columns: how a value on the vertical scale is written (for example as hours).</summary>
    public Func<double, string>? ScaleText { get; init; }

    private void DrawStack()
    {
        float height = Px(22);
        double total = Math.Max(1e-9, _entries.Sum(entry => entry.Value));
        float x = 0;
        float gap = 2;
        for (int index = 0; index < _entries.Count; index++)
        {
            float width = (float)(_entries[index].Value / total * Size.X);
            if (width <= 0)
                continue;
            var color = Series[Math.Min(index, Series.Length - 1)];
            float drawn = Math.Max(1, width - (index < _entries.Count - 1 ? gap : 0));
            var box = new StyleBoxFlat { BgColor = color };
            int radius = (int)Px(4);
            if (index == 0) box.CornerRadiusTopLeft = box.CornerRadiusBottomLeft = radius;
            if (index == _entries.Count - 1) box.CornerRadiusTopRight = box.CornerRadiusBottomRight = radius;
            DrawStyleBox(box, new Rect2(x, 0, drawn, height));
            x += width;
        }
        // The legend names every segment, so identity is never colour alone.
        for (int index = 0; index < _entries.Count; index++)
        {
            var entry = _entries[index];
            float middle = Px(36) + index * Row + Row / 2;
            float swatch = Px(12);
            DrawRect(new Rect2(0, middle - swatch / 2, swatch, swatch), Series[Math.Min(index, Series.Length - 1)]);
            Text(Clip(entry.Label, Size.X * 0.5f), new Vector2(swatch + Px(10), middle), Ink);
            string value = entry.ValueText + (entry.Detail is { Length: > 0 } detail ? " · " + detail : "");
            float valueWidth = ChartFont.GetStringSize(value, HorizontalAlignment.Left, -1, FontSize).X;
            Text(value, new Vector2(Size.X - valueWidth, middle), SecondaryInk);
        }
    }

    /// <summary>A data mark: square at the baseline, 4 px rounded at its data end.</summary>
    private void Mark(Rect2 rect, Color color, bool right)
    {
        int radius = (int)Math.Min(Px(4), Math.Min(rect.Size.X, rect.Size.Y) / 2);
        var box = new StyleBoxFlat { BgColor = color };
        if (right)
            box.CornerRadiusTopRight = box.CornerRadiusBottomRight = radius;
        else
            box.CornerRadiusTopLeft = box.CornerRadiusTopRight = radius;
        DrawStyleBox(box, rect);
    }

    private void Text(string text, Vector2 at, Color color, bool centered = false)
    {
        var font = ChartFont;
        var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize);
        float x = centered ? at.X - size.X / 2 : at.X;
        float baseline = at.Y + (font.GetAscent(FontSize) - font.GetDescent(FontSize)) / 2;
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1, FontSize, color);
    }

    private string Clip(string text, float width)
    {
        var font = ChartFont;
        if (font.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize).X <= width)
            return text;
        while (text.Length > 1 && font.GetStringSize(text + "…", HorizontalAlignment.Left, -1, FontSize).X > width)
            text = text[..^1];
        return text.TrimEnd() + "…";
    }

    /// <summary>Hover layer: the entry under the pointer with its value and detail.</summary>
    public override string _GetTooltip(Vector2 atPosition)
    {
        int index = _form switch
        {
            ChartForm.Bars => (int)(atPosition.Y / Row),
            ChartForm.Columns => (int)((atPosition.X - Px(54)) / ((Size.X - Px(54)) / Math.Max(1, _entries.Count))),
            _ => atPosition.Y < Px(30) ? StackIndex(atPosition.X) : (int)((atPosition.Y - Px(36)) / Row)
        };
        if (index < 0 || index >= _entries.Count)
            return "";
        var entry = _entries[index];
        return $"{entry.Label}\n{entry.ValueText}" + (entry.Detail is { Length: > 0 } detail ? "\n" + detail : "");
    }

    private int StackIndex(float x)
    {
        double total = Math.Max(1e-9, _entries.Sum(entry => entry.Value));
        double edge = 0;
        for (int index = 0; index < _entries.Count; index++)
        {
            edge += _entries[index].Value / total * Size.X;
            if (x <= edge)
                return index;
        }
        return _entries.Count - 1;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    // Kept for tooltips to show without a static text.
    public override void _Ready() => TooltipText = " ";
}
