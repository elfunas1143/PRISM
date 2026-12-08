namespace ProjectLauncher.Core;

/// <summary>A rectangle of Grid cells: column, row, width and height.</summary>
public readonly record struct GridRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public enum GridDirection { Left, Right, Up, Down }

/// <summary>
/// Places the free layout on the screen and moves the selection through it. Slots are linear: in rows for vertical
/// scrolling and pages, in columns for horizontal scrolling. An item takes the cell of its slot; when that cell is
/// taken (by a wider widget) or the item does not fit at the end of the line or the page, it and every later item move
/// forward, so gaps left on purpose keep their place relative to their neighbours.
/// </summary>
public sealed class GridPlan
{
    private readonly Dictionary<(int X, int Y), int> _owners = [];
    private readonly List<GridRect> _rects = [];

    /// <param name="spans">One entry per slot: null for a gap, otherwise the visual width and height of the item.</param>
    /// <param name="lineLength">Cells per line: columns when <paramref name="horizontal"/> is false, rows otherwise.</param>
    /// <param name="pageLines">Rows per page, or 0 when there are no pages.</param>
    public GridPlan(IReadOnlyList<(int Width, int Height)?> spans, int lineLength, bool horizontal, int pageLines = 0)
    {
        LineLength = Math.Max(1, lineLength);
        Horizontal = horizontal;
        PageLines = horizontal ? 0 : Math.Max(0, pageLines);
        var taken = new HashSet<(int Line, int Position)>();
        var slotOf = new List<int>();
        int shift = 0;
        int lines = 0;
        for (int slot = 0; slot < spans.Count; slot++)
        {
            if (spans[slot] is not { } span)
                continue;
            // Along the line and across lines; a span never exceeds a line or a page.
            int along = Math.Clamp(horizontal ? span.Height : span.Width, 1, LineLength);
            int across = Math.Max(1, horizontal ? span.Width : span.Height);
            if (PageLines > 0)
                across = Math.Min(across, PageLines);
            int cell = slot + shift;
            while (!Fits(cell, along, across))
            {
                cell++;
                shift++;
            }
            int line = cell / LineLength;
            int position = cell % LineLength;
            for (int l = line; l < line + across; l++)
                for (int p = position; p < position + along; p++)
                    taken.Add((l, p));
            var rect = horizontal ? new GridRect(line, position, across, along) : new GridRect(position, line, along, across);
            for (int x = rect.X; x < rect.Right; x++)
                for (int y = rect.Y; y < rect.Bottom; y++)
                    _owners[(x, y)] = _rects.Count;
            _rects.Add(rect);
            slotOf.Add(slot);
            lines = Math.Max(lines, line + across);
            // A gap after the last item still counts as a placed cell, so trailing gaps keep their line.
        }
        Slots = slotOf;
        Lines = lines;

        bool Fits(int cell, int along, int across)
        {
            int line = cell / LineLength;
            int position = cell % LineLength;
            if (position + along > LineLength)
                return false;
            if (PageLines > 0 && line % PageLines + across > PageLines)
                return false;
            for (int l = line; l < line + across; l++)
                for (int p = position; p < position + along; p++)
                    if (taken.Contains((l, p)))
                        return false;
            return true;
        }
    }

    public int LineLength { get; }
    public bool Horizontal { get; }
    public int PageLines { get; }
    /// <summary>Lines used by items: rows, or columns when horizontal.</summary>
    public int Lines { get; }
    /// <summary>The arrangement slot of each placed item, in placement order.</summary>
    public IReadOnlyList<int> Slots { get; }
    public IReadOnlyList<GridRect> Rects => _rects;
    public int Count => _rects.Count;
    public int Columns => Horizontal ? Lines : LineLength;
    public int Rows => Horizontal ? LineLength : Lines;
    public int Pages => PageLines > 0 ? Math.Max(1, (Lines + PageLines - 1) / PageLines) : 1;

    /// <summary>The item covering a cell, or -1.</summary>
    public int ItemAt(int x, int y) => _owners.TryGetValue((x, y), out int item) ? item : -1;

    /// <summary>The linear cell index of a visual cell (the slot an item there is saved in).</summary>
    public int CellIndex(int x, int y) => Horizontal ? x * LineLength + y : y * LineLength + x;

    public (int X, int Y) CellOf(int index) => Horizontal ? (index / LineLength, index % LineLength) : (index % LineLength, index / LineLength);

    public int PageOf(GridRect rect) => PageLines > 0 ? rect.Y / PageLines : 0;

    /// <summary>
    /// The next target from <paramref name="from"/> in a direction, among <paramref name="targets"/>. Along a line only
    /// targets that share part of the current line count; across lines the nearest line with a target wins, then the
    /// target closest to the current centre. Returns -1 at the edge.
    /// </summary>
    public static int Neighbor(GridRect from, GridDirection direction, IReadOnlyList<GridRect> targets, Func<GridRect, bool>? allowed = null)
    {
        int best = -1;
        (int Gap, int Offset, int Order) bestScore = (int.MaxValue, int.MaxValue, int.MaxValue);
        double centerX = from.X + from.Width / 2.0;
        double centerY = from.Y + from.Height / 2.0;
        for (int index = 0; index < targets.Count; index++)
        {
            var target = targets[index];
            if (target == from || allowed?.Invoke(target) == false)
                continue;
            int gap;
            bool overlap;
            double offset;
            switch (direction)
            {
                case GridDirection.Right:
                    gap = target.X - from.Right;
                    overlap = target.Y < from.Bottom && target.Bottom > from.Y;
                    offset = Math.Abs(target.Y + target.Height / 2.0 - centerY);
                    break;
                case GridDirection.Left:
                    gap = from.X - target.Right;
                    overlap = target.Y < from.Bottom && target.Bottom > from.Y;
                    offset = Math.Abs(target.Y + target.Height / 2.0 - centerY);
                    break;
                case GridDirection.Down:
                    gap = target.Y - from.Bottom;
                    overlap = target.X < from.Right && target.Right > from.X;
                    offset = Math.Abs(target.X + target.Width / 2.0 - centerX);
                    break;
                default:
                    gap = from.Y - target.Bottom;
                    overlap = target.X < from.Right && target.Right > from.X;
                    offset = Math.Abs(target.X + target.Width / 2.0 - centerX);
                    break;
            }
            if (gap < 0)
                continue;
            bool alongLine = direction is GridDirection.Left or GridDirection.Right;
            // Moving along a line never jumps to another one; across lines, the nearest line comes first.
            if (alongLine && !overlap)
                continue;
            var score = (gap, (int)Math.Round(offset * 2), index);
            if (score.CompareTo(bestScore) < 0)
            {
                bestScore = score;
                best = index;
            }
        }
        return best;
    }
}
