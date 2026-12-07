using Godot;
using ProjectLauncher.Core;

/// <summary>
/// Grid cells in fixed columns (pages and vertical scrolling) or fixed rows (horizontal scrolling).
/// Gaps are kept as empty cells. Directional input moves cell by cell and reports when it leaves the grid.
/// </summary>
public partial class GridSurface : ScrollContainer
{
    public enum Side { Up, Down, Left, Right }

    /// <summary>A game cell, a folder cell or a widget cell; <paramref name="Image"/> marks widgets that show an image.</summary>
    public sealed record Tile(long Id, string Title, bool Folder = false, bool Widget = false, bool Image = false);

    private const int Separation = 8;
    private const int CaptionHeight = 40;
    private readonly GridContainer _cells = new() { Name = "GridCells" };
    private readonly List<GridTileButton> _buttons = [];
    private GridTileButton?[] _byIndex = [];
    private IReadOnlyList<Tile?> _slots = [];
    private GridShape _shape = GridShape.For(GridTileSize.Medium);
    private GridNavigation _mode;
    private GridTileSize _size;
    private int _firstSlot;
    private int _displayCount;
    private int _tileSide;
    private Func<long, Texture2D?> _icon = _ => null;
    private Texture2D? _fallback;
    private Texture2D? _folderIcon;
    private Func<long, (Texture2D[] Frames, float[] Delays)?> _widgetIcon = _ => null;

    public event Action<int>? Focused;
    public event Action<int>? Activated;
    public event Action<int, int>? MoveRequested;
    public event Action<Side>? EdgeReached;

    public bool Editing { get; private set; }
    /// <summary>The slot picked up for moving with the controller, if any.</summary>
    public int? Holding { get; private set; }
    public int TileCount => _buttons.Count(button => button.Occupied);
    public IReadOnlyList<string> TileTitles => _buttons.Where(button => button.Occupied)
        .OrderBy(button => button.Slot).Select(button => button.Text).ToArray();
    public int? FocusedSlot => _buttons.FirstOrDefault(button => button.HasFocus())?.Slot;
    public bool ContainsFocus => FocusedSlot is not null;

    public GridSurface()
    {
        FollowFocus = true;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cells.AddThemeConstantOverride("h_separation", Separation);
        _cells.AddThemeConstantOverride("v_separation", Separation);
        AddChild(_cells);
        Resized += UpdateTileSize;
        GetVScrollBar().ValueChanged += _ => LoadVisibleIcons();
        GetHScrollBar().ValueChanged += _ => LoadVisibleIcons();
    }

    /// <summary>Shows <paramref name="slots"/> starting at absolute slot <paramref name="firstSlot"/>; null entries are gaps.</summary>
    public void Configure(IReadOnlyList<Tile?> slots, int firstSlot, GridNavigation mode, GridTileSize size, bool editing,
        Func<long, Texture2D?> icon, Texture2D fallback, Texture2D? folderIcon = null,
        Func<long, (Texture2D[] Frames, float[] Delays)?>? widgetIcon = null)
    {
        _folderIcon = folderIcon;
        _widgetIcon = widgetIcon ?? (_ => null);
        _slots = slots;
        _firstSlot = firstSlot;
        _mode = mode;
        _size = size;
        _shape = GridShape.For(size);
        _icon = icon;
        _fallback = fallback;
        Editing = editing;
        Holding = null;
        // ShowNever instead of Disabled: a disabled axis would make the container demand the size of its cells,
        // and the cell size is computed from the container, which would feed back on itself.
        HorizontalScrollMode = mode == GridNavigation.Horizontal ? ScrollMode.Auto : ScrollMode.ShowNever;
        VerticalScrollMode = mode == GridNavigation.Vertical ? ScrollMode.Auto : ScrollMode.ShowNever;
        _tileSide = 0;
        Rebuild();
    }

    public void FocusSlot(int slot) => TileFor(slot)?.GrabFocus();

    /// <summary>The cell that would take focus for a slot: that one, or the first focusable cell.</summary>
    public Control? TileFor(int slot) => _buttons.FirstOrDefault(item => item.Slot == slot && Focusable(item))
        ?? _buttons.FirstOrDefault(Focusable);

    public long? GameAt(int slot) => _buttons.FirstOrDefault(button => button.Slot == slot)?.GameId;

    public long? FolderAt(int slot) => _buttons.FirstOrDefault(button => button.Slot == slot)?.FolderId;

    public long? WidgetAt(int slot) => _buttons.FirstOrDefault(button => button.Slot == slot)?.WidgetId;

    /// <summary>Updates the text of a widget cell, such as the clock.</summary>
    public void SetWidgetText(long widget, string text)
    {
        foreach (var button in _buttons.Where(button => button.WidgetId == widget))
            button.Text = text;
    }

    public bool CancelHold()
    {
        if (Holding is null)
            return false;
        Holding = null;
        RefreshHighlight();
        return true;
    }

    public void RequestMove(int from, int to)
    {
        Holding = null;
        RefreshHighlight();
        if (from != to)
            MoveRequested?.Invoke(from, to);
    }

    public bool AnimatedAt(int slot) => _buttons.FirstOrDefault(button => button.Slot == slot)?.Animated == true;

    public Texture2D? TileIcon(int index) => _buttons.Where(button => button.Occupied).OrderBy(button => button.Slot)
        .ElementAtOrDefault(index)?.Icon;

    private void Rebuild()
    {
        foreach (var child in _cells.GetChildren())
        {
            _cells.RemoveChild(child);
            child.QueueFree();
        }
        _buttons.Clear();
        _displayCount = _slots.Count;
        if (Editing)
        {
            int unit = _mode == GridNavigation.Horizontal ? _shape.Rows : _shape.Columns;
            _displayCount = _mode == GridNavigation.Pages ? _shape.PageCapacity
                : (Math.Max(1, (int)Math.Ceiling(_slots.Count / (double)unit)) + 1) * unit;
        }
        _byIndex = new GridTileButton?[_displayCount];
        int lines = Lines();
        _cells.Columns = _mode == GridNavigation.Horizontal ? Math.Max(1, lines) : _shape.Columns;
        int childCount = _mode == GridNavigation.Horizontal ? lines * _shape.Rows : _displayCount;
        for (int child = 0; child < childCount; child++)
        {
            int index = _mode == GridNavigation.Horizontal ? child % lines * _shape.Rows + child / lines : child;
            if (index >= _displayCount)
            {
                _cells.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore });
                continue;
            }
            var tile = index < _slots.Count ? _slots[index] : null;
            var button = new GridTileButton
            {
                Surface = this, Slot = _firstSlot + index, GameId = tile is { Folder: false, Widget: false } ? tile.Id : null,
                FolderId = tile is { Folder: true } ? tile.Id : null, WidgetId = tile is { Widget: true } ? tile.Id : null,
                Text = tile?.Title ?? "", IconLoaded = tile is { Folder: true } or { Widget: true, Image: false },
                Flat = tile is null, ExpandIcon = true,
                Icon = tile is null || tile.Widget ? null : tile.Folder ? _folderIcon ?? _fallback : _fallback, IconAlignment = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top, ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                TooltipText = tile?.Title ?? "", Name = tile is null ? $"GridGap{_firstSlot + index}" : $"GridTile{_firstSlot + index}"
            };
            button.FocusMode = Focusable(button) ? FocusModeEnum.All : FocusModeEnum.None;
            if (tile is null)
                button.Modulate = new Color(1, 1, 1, Editing ? 0.35f : 0f);
            int display = index;
            button.FocusEntered += () => Focused?.Invoke(button.Slot);
            button.Pressed += () => Press(button);
            button.GuiInput += input => Navigate(display, input);
            _cells.AddChild(button);
            _buttons.Add(button);
            _byIndex[index] = button;
        }
        _tileSide = 0;
        UpdateTileSize();
        RefreshHighlight();
        CallDeferred(MethodName.LoadVisibleIcons);
    }

    private int Lines() => _mode == GridNavigation.Horizontal
        ? Math.Max(1, (int)Math.Ceiling(_displayCount / (double)_shape.Rows))
        : Math.Max(1, (int)Math.Ceiling(_displayCount / (double)_shape.Columns));

    private (int Column, int Row) CellOf(int index) => _mode == GridNavigation.Horizontal
        ? (index / _shape.Rows, index % _shape.Rows)
        : (index % _shape.Columns, index / _shape.Columns);

    private int Index(int column, int row) => _mode == GridNavigation.Horizontal
        ? column * _shape.Rows + row
        : row * _shape.Columns + column;

    private bool Focusable(GridTileButton button) => Editing || button.Occupied;

    private GridTileButton? At(int index) => index >= 0 && index < _byIndex.Length ? _byIndex[index] : null;

    private void Navigate(int index, InputEvent input)
    {
        Side? side = input.IsActionPressed("ui_left", allowEcho: true, exactMatch: true) ? Side.Left
            : input.IsActionPressed("ui_right", allowEcho: true, exactMatch: true) ? Side.Right
            : input.IsActionPressed("ui_up", allowEcho: true, exactMatch: true) ? Side.Up
            : input.IsActionPressed("ui_down", allowEcho: true, exactMatch: true) ? Side.Down : null;
        if (side is null)
            return;
        AcceptEvent();
        int target = Neighbor(index, side.Value);
        if (At(target) is { } next)
            next.GrabFocus();
        else
            EdgeReached?.Invoke(side.Value);
    }

    /// <summary>
    /// Along a line the next focusable cell is taken; across lines the closest focusable cell of the next line that has one.
    /// </summary>
    private int Neighbor(int index, Side side)
    {
        var (column, row) = CellOf(index);
        int columns = _mode == GridNavigation.Horizontal ? Lines() : _shape.Columns;
        int rows = _mode == GridNavigation.Horizontal ? _shape.Rows : Lines();
        bool alongRow = side is Side.Left or Side.Right;
        bool lineIsRow = _mode != GridNavigation.Horizontal;
        int step = side is Side.Left or Side.Up ? -1 : 1;
        if (alongRow == lineIsRow)
        {
            // Moving inside the current line.
            for (int c = column + (alongRow ? step : 0), r = row + (alongRow ? 0 : step);
                c >= 0 && c < columns && r >= 0 && r < rows; c += alongRow ? step : 0, r += alongRow ? 0 : step)
            {
                if (At(Index(c, r)) is { } button && Focusable(button))
                    return Index(c, r);
            }
            return -1;
        }
        // Crossing to another line: pick the closest focusable cell in the first line that has one.
        for (int line = (lineIsRow ? row : column) + step; line >= 0 && line < (lineIsRow ? rows : columns); line += step)
        {
            int origin = lineIsRow ? column : row;
            int length = lineIsRow ? columns : rows;
            var best = Enumerable.Range(0, length).Select(offset => lineIsRow ? Index(offset, line) : Index(line, offset))
                .Where(candidate => At(candidate) is { } button && Focusable(button))
                .OrderBy(candidate => Math.Abs((lineIsRow ? CellOf(candidate).Column : CellOf(candidate).Row) - origin))
                .Select(candidate => (int?)candidate).FirstOrDefault();
            if (best is int found)
                return found;
        }
        return -1;
    }

    private void Press(GridTileButton button)
    {
        if (!Editing)
        {
            if (button.Occupied)
                Activated?.Invoke(button.Slot);
            return;
        }
        if (Holding is int from)
            RequestMove(from, button.Slot);
        else if (button.Occupied)
        {
            Holding = button.Slot;
            RefreshHighlight();
        }
    }

    private void RefreshHighlight()
    {
        foreach (var button in _buttons)
        {
            if (button.Occupied)
                button.Modulate = button.Slot == Holding ? new Color(1f, 0.85f, 0.35f) : Colors.White;
        }
    }

    private void UpdateTileSize()
    {
        int maximum = _size switch { GridTileSize.Small => 96, GridTileSize.Large => 200, _ => 136 };
        float tile;
        if (_mode == GridNavigation.Horizontal)
            tile = (Size.Y - Separation * (_shape.Rows - 1) - 16) / _shape.Rows - CaptionHeight;
        else
        {
            tile = (Size.X - Separation * (_shape.Columns - 1) - 16) / _shape.Columns;
            if (_mode == GridNavigation.Pages)
                tile = Math.Min(tile, (Size.Y - Separation * (_shape.Rows - 1)) / _shape.Rows - CaptionHeight);
        }
        int side = (int)Math.Clamp(tile, 40, maximum);
        if (side == _tileSide)
            return;
        _tileSide = side;
        foreach (var button in _buttons)
            button.CustomMinimumSize = new Vector2(side, side + CaptionHeight);
        foreach (var filler in _cells.GetChildren().OfType<Control>().Where(child => child is not GridTileButton))
            filler.CustomMinimumSize = new Vector2(side, side + CaptionHeight);
        CallDeferred(MethodName.LoadVisibleIcons);
    }

    private void LoadVisibleIcons()
    {
        if (!IsInsideTree())
            return;
        var visible = GetGlobalRect().Grow(400);
        foreach (var button in _buttons)
        {
            if (button.IconLoaded || !visible.Intersects(button.GetGlobalRect()))
                continue;
            button.IconLoaded = true;
            if (button.GameId is { } id)
                button.Icon = _icon(id) ?? _fallback;
            else if (button.WidgetId is { } widget && _widgetIcon(widget) is { } media)
                button.Animate(media.Frames, media.Delays);
        }
    }
}
