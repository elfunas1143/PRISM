namespace ProjectLauncher.Core;

/// <summary>
/// A game standing on a shelf. Millimetres from the inner left end of the shelf. Boxes stand spine out; a digital
/// booklet, only about a millimetre thick, stands face out so its cover shows.
/// </summary>
/// <param name="Thickness">Along the shelf: the spine width of a box, or the cover width of a booklet.</param>
/// <param name="Depth">Into the shelf: the cover width of a box, or the thickness of a booklet.</param>
public sealed record ShelfSlot(GameEntry Game, PhysicalAssignment Assignment, float X, float Thickness, float Height, float Depth, bool FaceOut = false, float Lift = 0, bool Stacked = false)
{
    public float Center => X + Thickness / 2;
}

public sealed record ShelfLine(ShelfRow Row, IReadOnlyList<ShelfSlot> Slots, float Length);

/// <summary>
/// The physical arrangement of every shelf: boxes keep the real outer size of their format, all shelves share the
/// width of the physically longest row and the height of the tallest box, and short rows leave the right end empty.
/// </summary>
public sealed record ShelfLayout(IReadOnlyList<ShelfLine> Lines, float Width, float RowHeight, float Depth)
{
    public const float Gap = 2, Margin = 40, MinimumWidth = 800, Clearance = 35, MinimumRowHeight = 190, MinimumDepth = 150, BackSpace = 30;

    public static ShelfLayout Build(IReadOnlyList<ShelfRow> rows, IReadOnlyDictionary<long, PhysicalAssignment> assignments, InterfaceDesign? design = null)
    {
        var lines = new List<ShelfLine>(rows.Count);
        float tallest = MinimumRowHeight, deepest = MinimumDepth, longest = 0;
        foreach (var row in rows)
        {
            var slots = new List<ShelfSlot>(row.Games.Count);
            float x = Margin;
            float stackHeight = 0, stackStart = 0;
            foreach (var game in row.Games)
            {
                var assignment = assignments[game.Id];
                var format = assignment.Format;
                int pose=design?.Number("pose."+game.Id,0,0,2)??0;
                bool faceOut = format.Template == PhysicalTemplate.CodeCard || pose==1;
                float gap=design?.Number("case.gap",2,0,50)??Gap;
                if(pose==2 && !faceOut)
                {
                    if(stackHeight==0 || stackHeight+format.Depth>MinimumRowHeight){stackHeight=0;stackStart=x;}
                    slots.Add(new ShelfSlot(game,assignment,stackStart,format.Height,format.Depth,format.Width,false,stackHeight,true));
                    stackHeight+=format.Depth+1;
                    x=Math.Max(x,stackStart+format.Height+gap);
                    deepest=Math.Max(deepest,format.Width);
                    continue;
                }
                stackHeight=0;
                var slot = faceOut
                    ? new ShelfSlot(game, assignment, x, format.Width, format.Height, format.Depth, true)
                    : new ShelfSlot(game, assignment, x, format.Depth, format.Height, format.Width);
                slots.Add(slot);
                x += slot.Thickness + gap;
                tallest = Math.Max(tallest, format.Height);
                deepest = Math.Max(deepest, slot.Depth);
            }
            float length = slots.Count == 0 ? 0 : x - Gap - Margin;
            longest = Math.Max(longest, length);
            lines.Add(new ShelfLine(row, slots, length));
        }
        return new ShelfLayout(lines, Math.Max(design?.Number("case.width",800,800,5000)??MinimumWidth, longest + 2 * Margin),
            tallest + (design?.Number("case.clearance",35,10,250)??Clearance), deepest + BackSpace);
    }

    /// <summary>The slot under <paramref name="x"/>, or the nearest one within <paramref name="tolerance"/>, or -1.</summary>
    public int SlotAt(int line, float x, float tolerance = Gap)
    {
        var slots = Lines[line].Slots;
        int index = LastStartingBefore(slots, x);
        int best = -1;
        float distance = tolerance;
        foreach (int candidate in new[] { index, index + 1 })
        {
            if (candidate < 0 || candidate >= slots.Count)
                continue;
            var slot = slots[candidate];
            float away = x < slot.X ? slot.X - x : x > slot.X + slot.Thickness ? x - slot.X - slot.Thickness : 0;
            if (away <= distance)
            {
                distance = away;
                best = candidate;
            }
        }
        return best;
    }

    /// <summary>The first and last slots that overlap the range, or (0, -1) when none does.</summary>
    public (int First, int Last) Visible(int line, float from, float to)
    {
        var slots = Lines[line].Slots;
        int first = Math.Max(0, LastStartingBefore(slots, from));
        if (first < slots.Count && slots[first].X + slots[first].Thickness < from)
            first++;
        int last = LastStartingBefore(slots, to);
        return first <= last ? (first, last) : (0, -1);
    }

    /// <summary>The slot whose centre is closest to <paramref name="x"/>, to keep the position when changing shelf.</summary>
    public int Nearest(int line, float x)
    {
        var slots = Lines[line].Slots;
        if (slots.Count == 0)
            return -1;
        int index = Math.Clamp(LastStartingBefore(slots, x), 0, slots.Count - 1);
        if (index + 1 < slots.Count && Math.Abs(slots[index + 1].Center - x) < Math.Abs(slots[index].Center - x))
            index++;
        return index;
    }

    private static int LastStartingBefore(IReadOnlyList<ShelfSlot> slots, float x)
    {
        int low = 0, high = slots.Count - 1, found = -1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (slots[middle].X <= x)
            {
                found = middle;
                low = middle + 1;
            }
            else
                high = middle - 1;
        }
        return found;
    }
}
