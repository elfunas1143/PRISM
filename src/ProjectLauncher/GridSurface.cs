using Godot;
using ProjectLauncher.Core;

/// <summary>
/// The Grid surface (R3). One focusable control that draws the free layout with reused <see cref="GridTile"/> nodes:
/// only the cells near the screen exist, so large libraries scroll as smoothly as small ones. Items are placed by
/// <see cref="GridPlan"/> (wide widgets, gaps kept on purpose) and scrolled horizontally, vertically or by pages that
/// slide sideways. The selection is a luminous outline that glides between cells; holding a direction repeats it.
/// A folder can open expanded inside the grid. While editing, empty cells can be chosen and items carried to them.
/// </summary>
public partial class GridSurface : Control
{
    public enum Side { Up, Down, Left, Right }

    /// <summary>
    /// A game, folder or widget cell. <paramref name="Image"/> marks widgets that show a picture; <paramref name="Faded"/>
    /// a game outside the collection shown while editing, so it can be put in.
    /// </summary>
    public sealed record Tile(long Id, string Title, bool Folder = false, bool Widget = false, bool Image = false, int Width = 1, int Height = 1,
        bool Faded = false)
    {
        public GridTileKind Kind => Folder ? GridTileKind.Folder : Widget ? GridTileKind.Widget : GridTileKind.Game;
    }

    private const double RepeatDelay = 0.34;
    private const double RepeatStart = 0.085;
    private const double RepeatFastest = 0.045;
    private bool _heldFromStick;
    private readonly Control _content = new() { Name = "GridContent", MouseFilter = MouseFilterEnum.Ignore };
    private readonly Control _bandBack = new() { Name = "GridFolderBand", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly GridSelectionGlow _glow = new();
    private readonly Dictionary<int, GridTile> _active = [];
    private readonly Stack<GridTile> _free = new();
    private readonly Dictionary<int, List<int>> _byLine = [];
    private readonly Dictionary<int, int> _itemBySlot = [];
    private IReadOnlyList<Tile?> _slots = [];
    private GridPlan _plan = new([], 1, false);
    private GridNavigation _mode = GridNavigation.Pages;
    private GridTileSize _size = GridTileSize.Medium;
    private float _side = 160;
    private float _gap = 28;
    private Vector2 _pad = new(48, 28);
    private Vector2 _center;
    private int _pageLines;
    private float _scroll;
    private float _scrollTarget;
    private int _item = -1;
    private int _cell = -1;
    private bool _dirty = true;
    private string? _heldAction;
    private double _heldTime;
    private double _nextRepeat;
    private int _repeats;
    private Vector2? _pressAt;
    private Vector2 _dragPointer;
    private int _dragItem = -1;
    // The folder expanded inside the grid: its item, its contents and the selection among them.
    private int _bandFolder = -1;
    private IReadOnlyList<Tile> _band = [];
    private int _bandSelected = -1;
    private int _bandLine;
    private int _bandLines;
    // Edit mode (2026-12-15, as on a phone): where every item would go if the one held were dropped at the selection,
    // and the folder it would go into.
    private Dictionary<int, GridRect>? _preview;
    private int _hoverFolder = -1;
    private double _time;

    public event Action<int>? Focused;
    public event Action<int>? Activated;
    public event Action<int, int>? MoveRequested;
    public event Action<Side>? EdgeReached;
    public event Action<int>? PageChanged;
    /// <summary>A cell of the expanded folder was selected (its index) or activated.</summary>
    public event Action<int>? BandFocused;
    public event Action<int>? BandActivated;
    public event Action? BandClosed;

    /// <summary>Fills a tile with what it shows; called whenever a tile is (re)used for an item.</summary>
    public Action<GridTile, Tile>? Binder { get; set; }
    public Action<GridTile, Tile>? BandBinder { get; set; }
    public GridSounds? Sounds { get; set; }
    public bool ReduceMotion { get; set; }
    /// <summary>Icons grow with the window: 1 for a 1080-pixel-high window.</summary>
    public float IconScale { get; set; } = 1;
    public bool Indicators { get; set; } = true;
    public Font? TileFont { get; set; }
    /// <summary>Space between icons, 0.5 to 2 times the usual (Personalizar Cuadrícula, 2026-12-20).</summary>
    public float Spacing { get; set; } = 1;
    /// <summary>How much the selected icon grows: 1 keeps it as it is.</summary>
    public float SelectedScale { get; set; } = 1;
    public GridSelectionStyle SelectionStyle { get; set; } = GridSelectionStyle.Glow;
    public Color? SelectionColour { get; set; }
    public Color DotColor { get; set; } = new("3b4a66");

    public bool Editing { get; private set; }
    public bool Removing { get; private set; }

    public void SetRemoving(bool removing)
    {
        Removing = removing;
        foreach (var tile in _active.Values)
        {
            tile.RemoveBadge = removing;
            if (!removing)
                tile.Rotation = 0;
            tile.Refresh();
        }
    }
    /// <summary>The slot picked up for moving with the controller, if any.</summary>
    /// <summary>The item lifted in the edit mode; <see cref="HoldingChanged"/> tells when one is lifted or put down.</summary>
    public int? Holding
    {
        get => _holding;
        private set
        {
            if (_holding == value)
                return;
            _holding = value;
            HoldingChanged?.Invoke();
        }
    }
    private int? _holding;
    public event Action? HoldingChanged;
    public GridNavigation Mode => _mode;
    public GridPlan Plan
    {
        get
        {
            Relayout();
            return _plan;
        }
    }
    public int TileCount => Plan.Count;
    public IReadOnlyList<string> TileTitles => Enumerable.Range(0, Plan.Count).Select(item => _slots[_plan.Slots[item]]!.Title).ToArray();
    public int Page => _mode != GridNavigation.Pages ? 0 : _item >= 0 && _item < Plan.Count ? _plan.PageOf(_plan.Rects[_item]) : _pageOfCell;
    public int Pages => _mode == GridNavigation.Pages ? Math.Max(Plan.Pages, Editing ? _plan.Pages + (_plan.Lines % Math.Max(1, _pageLines) == 0 ? 1 : 0) : 1) : 1;
    public int PageTileCount => _mode == GridNavigation.Pages ? Plan.Rects.Count(rect => _plan.PageOf(rect) == Page) : TileCount;
    public int Columns => _mode == GridNavigation.Horizontal ? Math.Max(1, Plan.Lines) : Plan.LineLength;
    public int Rows => _mode == GridNavigation.Horizontal ? Plan.LineLength : _mode == GridNavigation.Pages ? _pageLines : Math.Max(1, Plan.Lines);
    public float TileSide
    {
        get
        {
            Relayout();
            return _side;
        }
    }
    public bool FolderExpanded => _bandFolder >= 0;
    public int? FocusedBand => _bandFolder >= 0 && HasFocus() ? _bandSelected : null;
    public int? FocusedSlot => HasFocus() && _bandFolder < 0 ? SelectedSlot : null;
    /// <summary>R15: where the selected tile is on screen (the tutorials highlight it), or null without a selection.</summary>
    public Rect2? SelectedScreenRect()
    {
        if (_item < 0 || _item >= _plan.Count)
            return null;
        var rect = CellRect(_plan.Rects[_item]);
        var transform = _content.GetGlobalTransformWithCanvas();
        return new Rect2(transform * rect.Position, rect.Size * transform.Scale);
    }

    /// <summary>The selected tile as it shows, grown by its selection, and how round it is.</summary>
    public (Rect2 Rect, float Radius)? SelectedShape()
    {
        if (SelectedScreenRect() is not { } cell || _item < 0 || !_active.TryGetValue(_item, out var tile))
            return null;
        var transform = tile.GetGlobalTransformWithCanvas();
        // The outline of the selection stands just outside the tile.
        return (new Rect2(transform * Vector2.Zero, tile.Size * transform.Scale).Grow(5), tile.Radius * transform.Scale.X + 5);
    }

    public int? SelectedSlot => _item >= 0 ? _plan.Slots[_item] : _cell >= 0 ? _cell : null;
    public bool ContainsFocus => HasFocus();
    public IEnumerable<GridTile> VisibleTiles => _active.Values;
    private int _pageOfCell => _cell >= 0 && _pageLines > 0 ? _plan.CellOf(_cell).Y / _pageLines : 0;

    public GridSurface()
    {
        FocusMode = FocusModeEnum.All;
        ClipContents = true;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(_content);
        _bandBack.Draw += DrawBand;
        _content.AddChild(_bandBack);
        _content.AddChild(_glow);
        Resized += () => _dirty = true;
        FocusEntered += () =>
        {
            _glow.Visible = true;
            PlaceGlow(false);
            Announce();
        };
        FocusExited += () => _glow.Visible = false;
    }

    /// <summary>Shows <paramref name="slots"/>; null entries are gaps.</summary>
    public void Configure(IReadOnlyList<Tile?> slots, GridNavigation mode, GridTileSize size, bool editing)
    {
        _slots = slots;
        _mode = mode;
        _size = size;
        Editing = editing;
        Holding = null;
        _preview = null;
        _hoverFolder = -1;
        _bandFolder = -1;
        _band = [];
        foreach (var tile in _active.Values)
            Release(tile);
        _active.Clear();
        _scroll = _scrollTarget = 0;
        _dirty = true;
        Relayout();
    }

    /// <summary>Selects the cell that holds <paramref name="slot"/>, or the first item.</summary>
    public void FocusSlot(int slot)
    {
        Select(slot);
        if (!HasFocus())
            GrabFocus();
        else
            Announce();
    }

    /// <summary>Edit mode: lifts the item in <paramref name="slot"/> as if Confirm had taken it (a new widget to place).</summary>
    public void Lift(int slot)
    {
        if (!Editing)
            return;
        Select(slot);
        if (_item < 0 || _plan.Slots[_item] != slot)
            return;
        Holding = slot;
        UpdatePreview();
    }

    /// <summary>Selects a slot without taking the focus; returns the control to focus.</summary>
    public Control? TileFor(int slot)
    {
        Select(slot);
        return _plan.Count > 0 || Editing ? this : null;
    }

    public void Select(int slot)
    {
        Relayout();
        int item = Enumerable.Range(0, _plan.Count).FirstOrDefault(index => _plan.Slots[index] == slot, -1);
        if (item < 0 && Editing && slot >= 0 && CellFree(slot))
            SetCursor(-1, slot, animate: false);
        else
            SetCursor(item >= 0 ? item : _plan.Count > 0 ? 0 : -1, item >= 0 || _plan.Count > 0 ? -1 : Editing ? 0 : -1, animate: false);
    }

    /// <summary>Selects the first item of a page (paged scrolling), or the first item.</summary>
    public void SelectPage(int page)
    {
        Relayout();
        if (PagedWidgetHeld)
        {
            if (page >= 0 && page < Pages)
                for (int row = page * _pageLines; row < (page + 1) * _pageLines; row++)
                    for (int column = 0; column < _plan.LineLength; column++)
                    {
                        int candidate = _plan.ItemAt(column, row);
                        if (candidate >= 0 && (_plan.Rects[candidate].X != column || _plan.Rects[candidate].Y != row))
                            continue;
                        if (SetCursor(candidate, _plan.CellIndex(column, row), animate: false))
                            return;
                    }
            return;
        }
        int item = Enumerable.Range(0, _plan.Count).FirstOrDefault(index => _mode == GridNavigation.Pages && _plan.PageOf(_plan.Rects[index]) == page, -1);
        SetCursor(item >= 0 ? item : _plan.Count > 0 ? 0 : -1, -1, animate: false);
    }

    public long? GameAt(int slot) => TileAt(slot) is { Kind: GridTileKind.Game } tile ? tile.Id : null;
    public long? FolderAt(int slot) => TileAt(slot) is { Folder: true } tile ? tile.Id : null;
    public long? WidgetAt(int slot) => TileAt(slot) is { Widget: true } tile ? tile.Id : null;
    public int? SlotOfWidget(long id)
    {
        for (int slot = 0; slot < _slots.Count; slot++)
            if (_slots[slot] is { Widget: true } tile && tile.Id == id)
                return slot;
        return null;
    }

    private Tile? TileAt(int slot) => slot >= 0 && slot < _slots.Count ? _slots[slot] : null;

    /// <summary>The slot an item id sits in, or -1.</summary>
    public int SlotOf(Func<Tile, bool> match)
    {
        for (int slot = 0; slot < _slots.Count; slot++)
            if (_slots[slot] is { } tile && match(tile))
                return slot;
        return -1;
    }

    public GridTile? TileNode(int slot) => _active.Values.FirstOrDefault(tile => tile.Item >= 0 && tile.Slot == slot && tile.Occupied);

    public bool AnimatedAt(int slot)
    {
        Relayout();
        int item = Enumerable.Range(0, _plan.Count).FirstOrDefault(index => _plan.Slots[index] == slot, -1);
        if (item < 0)
            return false;
        EnsureVisible(item);
        Sync();
        return _active.TryGetValue(item, out var tile) && tile.Animated;
    }

    public Texture2D? TileIcon(int index)
    {
        if (index < 0 || index >= _plan.Count)
            return null;
        EnsureVisible(index);
        Sync();
        return _active.TryGetValue(index, out var tile) ? tile.Icon : null;
    }

    /// <summary>Rebinds every visible tile (an icon or setting changed).</summary>
    public void RefreshAll()
    {
        foreach (var (key, tile) in _active)
            if (key >= 0 && key < _plan.Count)
                Bind(tile, key);
    }

    /// <summary>Where each item is shown, as (slot, cell): saving it keeps the layout exactly as seen.</summary>
    public IReadOnlyList<(int Slot, int Cell)> PlacedCells()
    {
        Relayout();
        return Enumerable.Range(0, _plan.Count).Select(item => (_plan.Slots[item], _plan.CellIndex(_plan.Rects[item].X, _plan.Rects[item].Y))).ToArray();
    }

    /// <summary>
    /// The placement after moving the item in <paramref name="fromSlot"/> to the cell <paramref name="toCell"/>. Over
    /// another item it is inserted there and the following items move along, as on a phone (2026-12-15); a free cell or
    /// a gap just takes it. Null when it does not fit.
    /// </summary>
    public IReadOnlyList<(int Slot, int Cell)>? PlacementAfterMove(int fromSlot, int toCell)
    {
        Relayout();
        int moving = Enumerable.Range(0, _plan.Count).FirstOrDefault(index => _plan.Slots[index] == fromSlot, -1);
        if (moving < 0 || toCell < 0)
            return null;
        var (tx, ty) = _plan.CellOf(toCell);
        int other = _plan.ItemAt(tx, ty);
        if (other == moving)
            return null;
        if (other >= 0)
            return InsertionPlan(fromSlot, _plan.Slots[other]) is { } inserted
                ? inserted.Select(pair => (pair.Key, CellIndexOf(pair.Value))).ToArray() : null;
        var footprint = _plan.Rects[moving] with { X = tx, Y = ty };
        return FitsEmpty(footprint, moving)
            ? PlacedCells().Select(cell => cell.Slot == fromSlot ? (fromSlot, toCell) : cell).ToArray()
            : null;
    }

    private bool FitsBounds(GridRect rect) => rect.X >= 0 && rect.Y >= 0
        && (_plan.Horizontal ? rect.Bottom <= _plan.LineLength : rect.Right <= _plan.LineLength)
        && (_pageLines == 0 || rect.Y / _pageLines == (rect.Bottom - 1) / _pageLines);

    private bool FitsEmpty(GridRect rect, int moving)
    {
        if (!FitsBounds(rect))
            return false;
        for (int x = rect.X; x < rect.Right; x++)
            for (int y = rect.Y; y < rect.Bottom; y++)
            {
                int owner = _plan.ItemAt(x, y);
                if (owner >= 0 && owner != moving)
                    return false;
            }
        return true;
    }

    private bool PagedWidgetHeld => _mode == GridNavigation.Pages && Holding is int slot
        && TileAt(slot) is { Widget: true } tile && (tile.Width > 1 || tile.Height > 1);

    private bool FitsWidgetAnchor(GridRect anchor, int moving)
    {
        var footprint = _plan.Rects[moving] with { X = anchor.X, Y = anchor.Y };
        return _plan.ItemAt(anchor.X, anchor.Y) < 0 ? FitsEmpty(footprint, moving) : FitsBounds(footprint);
    }

    private bool CanTargetHeldWidget(int item, int cell)
    {
        if (!PagedWidgetHeld)
            return true;
        if (cell < 0 && item < 0)
            return false;
        int held = Holding!.Value;
        int moving = _itemBySlot[held];
        if (item == moving)
            return true;
        var (x, y) = _plan.CellOf(item >= 0 ? CellOfItem(item) : cell);
        var anchor = new GridRect(x, y, 1, 1);
        if (!FitsWidgetAnchor(anchor, moving))
            return false;
        // An insertion can repack onto the following page even when the anchor itself fits.
        return item < 0 || InsertionPlan(held, _plan.Slots[item]) is { } layout
            && layout.TryGetValue(held, out var placed) && _plan.PageOf(placed) == _plan.PageOf(anchor);
    }

    private int CellIndexOf(GridRect rect) => _plan.CellIndex(rect.X, rect.Y);

    /// <summary>
    /// Where every item goes when the one in <paramref name="fromSlot"/> takes the place of the one in
    /// <paramref name="targetSlot"/> and the items between move one place along (gaps stay where they are).
    /// </summary>
    private Dictionary<int, GridRect>? InsertionPlan(int fromSlot, int targetSlot)
    {
        if (fromSlot == targetSlot)
            return null;
        // The order of the items; gaps keep their own positions.
        var entries = Enumerable.Range(0, _slots.Count).Select(slot => _slots[slot] is null ? -1 : slot).ToList();
        var items = entries.Where(entry => entry >= 0).ToList();
        int from = items.IndexOf(fromSlot), to = items.IndexOf(targetSlot);
        if (from < 0 || to < 0)
            return null;
        items.RemoveAt(from);
        items.Insert(to, fromSlot);
        int next = 0;
        for (int index = 0; index < entries.Count; index++)
            if (entries[index] >= 0)
                entries[index] = items[next++];
        var plan = new GridPlan(entries.Select(entry => entry < 0 ? ((int, int)?)null : (_slots[entry]!.Width, _slots[entry]!.Height)).ToArray(),
            _plan.LineLength, _mode == GridNavigation.Horizontal, _pageLines);
        var result = new Dictionary<int, GridRect>();
        for (int item = 0; item < plan.Count; item++)
            result[entries[plan.Slots[item]]] = plan.Rects[item];
        return result;
    }

    /// <summary>While an item is held, shows where the others would move, or the folder it would go into.</summary>
    private void UpdatePreview()
    {
        _preview = null;
        _hoverFolder = -1;
        if (Holding is int held && _item >= 0 && _plan.Slots[_item] != held)
        {
            var target = _slots[_plan.Slots[_item]];
            var carried = _slots[held];
            if (target is { Folder: true } && carried is { Kind: GridTileKind.Game })
                _hoverFolder = _item;
            else if (target is not null && carried is not null)
                _preview = InsertionPlan(held, _plan.Slots[_item]);
        }
        Sync();
        RefreshHeld();
        PlaceGlow(true);
    }

    public bool CancelHold()
    {
        if (Holding is null)
            return false;
        Holding = null;
        _dragItem = -1;
        UpdatePreview();
        Sounds?.Play(GridSounds.Cue.Back);
        return true;
    }

    public void RequestMove(int from, int to)
    {
        Holding = null;
        _preview = null;
        _hoverFolder = -1;
        RefreshHeld();
        if (from != to)
            MoveRequested?.Invoke(from, to);
    }

    /// <summary>Opens a folder inside the grid: its contents appear below it (beside it when scrolling sideways).</summary>
    public void ExpandFolder(int slot, IReadOnlyList<Tile> contents)
    {
        Relayout();
        int item = Enumerable.Range(0, _plan.Count).FirstOrDefault(index => _plan.Slots[index] == slot, -1);
        if (item < 0)
            return;
        _bandFolder = item;
        _band = contents;
        _bandSelected = contents.Count > 0 ? 0 : -1;
        var rect = _plan.Rects[item];
        _bandLine = (_mode == GridNavigation.Horizontal ? rect.Right : rect.Bottom);
        _bandLines = Math.Max(1, (contents.Count + _plan.LineLength - 1) / _plan.LineLength);
        _bandBack.Visible = true;
        foreach (var tile in _active.Values)
            Release(tile);
        _active.Clear();
        Sounds?.Play(GridSounds.Cue.Open);
        Sync();
        PlaceGlow(true);
        if (_bandSelected >= 0)
            BandFocused?.Invoke(_bandSelected);
    }

    public bool CollapseFolder()
    {
        if (_bandFolder < 0)
            return false;
        int folder = _bandFolder;
        _bandFolder = -1;
        _band = [];
        _bandBack.Visible = false;
        foreach (var tile in _active.Values)
            Release(tile);
        _active.Clear();
        SetCursor(folder, -1, animate: true);
        Sounds?.Play(GridSounds.Cue.Back);
        BandClosed?.Invoke();
        return true;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && IsVisibleInTree())
            _dirty = true;
    }

    public override void _Process(double delta)
    {
        Relayout();
        // Smooth scrolling that any new input can redirect.
        if (!Mathf.IsEqualApprox(_scroll, _scrollTarget))
        {
            float step = ReduceMotion ? 1 : Mathf.Min(1, (float)delta * 13);
            _scroll = Mathf.Abs(_scrollTarget - _scroll) < 0.6f ? _scrollTarget : Mathf.Lerp(_scroll, _scrollTarget, step);
            ApplyScroll();
        }
        RepeatHeld(delta);
        if (Editing || Removing)
            Glide(delta);
        if (_mode != GridNavigation.Pages)
            _glow.Visible = HasFocus() && (_bandFolder >= 0 ? _bandSelected >= 0 : SelectedSlot is not null)
                && FitsScrollView(_glow.GetRect().Grow(-_glow.Glow));
    }

    /// <summary>Edit mode: the tiles tremble softly, glide to where they would go, and the held one rises above the rest.</summary>
    private void Glide(double delta)
    {
        _time += delta;
        float step = ReduceMotion ? 1 : Mathf.Min(1, (float)delta * 14);
        bool snapWidget = PagedWidgetHeld;
        foreach (var (key, tile) in _active)
        {
            if (key < 0 || key >= _plan.Count || !tile.Occupied)
                continue;
            if (tile.Goal is { } goal && (key != _dragItem || snapWidget) && tile.Position != goal)
                tile.Position = tile.Position.DistanceTo(goal) < 0.5f ? goal : tile.Position.Lerp(goal, step);
            if (key == _dragItem && !snapWidget)
                tile.Position = _dragPointer - _content.Position - tile.Size / 2;
            tile.PivotOffset = tile.Size / 2;
            bool held = Holding == _plan.Slots[key];
            if (held && (_dragItem < 0 || snapWidget) && _mode == GridNavigation.Pages)
            {
                float left = _scroll + _pad.X;
                float right = Mathf.Max(left, _scroll + Size.X - _pad.X - tile.Size.X);
                tile.Position = new Vector2(Mathf.Clamp(tile.Position.X, left, right), tile.Position.Y);
            }
            tile.Rotation = ReduceMotion || held ? 0 : Mathf.Sin((float)_time * 7.5f + tile.Wobble) * 0.022f;
            float scale = held && !ReduceMotion && !snapWidget ? 1.12f : key == _hoverFolder ? 1.14f : 1;
            if (held && _mode != GridNavigation.Pages)
            {
                int axis = _mode == GridNavigation.Horizontal ? 0 : 1;
                scale = Mathf.Min(scale, Size[axis] / Mathf.Max(1, tile.Size[axis]));
            }
            tile.Scale = tile.Scale.Lerp(new Vector2(scale, scale), step);
            if (_mode != GridNavigation.Pages)
            {
                Rect2 painted = tile.GetTransform() * new Rect2(Vector2.Zero, tile.Size);
                if (held)
                {
                    int axis = _mode == GridNavigation.Horizontal ? 0 : 1;
                    float offset = _content.Position[axis];
                    float min = -painted.Position[axis] - offset;
                    float max = Size[axis] - painted.End[axis] - offset;
                    if (min <= max)
                    {
                        var correction = Vector2.Zero;
                        correction[axis] = Mathf.Clamp(0, min, max);
                        tile.Position += correction;
                        painted.Position += correction;
                    }
                }
                tile.Visible = FitsScrollView(painted);
            }
        }
    }

    private void ApplyScroll()
    {
        _content.Position = _mode == GridNavigation.Vertical ? new Vector2(0, -_scroll) : new Vector2(-_scroll, 0);
        Sync();
        QueueRedraw();
    }

    // ---- Geometry ----

    private void Relayout()
    {
        if (!_dirty)
            return;
        _dirty = false;
        float nominal = GridTileSizes.NominalSide(_size) * Mathf.Clamp(IconScale, 0.55f, 2.4f);
        _gap = Mathf.Round(nominal * 0.17f * Mathf.Clamp(Spacing, 0.5f, 2f));
        float glowRoom = Mathf.Clamp(nominal * 0.1f, 10, 30);
        _pad = new Vector2(Mathf.Round(Mathf.Max(glowRoom + 8, Size.X * 0.035f)), Mathf.Round(glowRoom + 6));
        bool horizontal = _mode == GridNavigation.Horizontal;
        bool paged = _mode == GridNavigation.Pages;
        if (_mode == GridNavigation.Pages)
            _pad.Y += Mathf.Round(Mathf.Max(18, nominal * 0.14f));
        float across = horizontal ? Size.Y - _pad.Y * 2 : Size.X - _pad.X * 2;
        int line = Math.Max(1, (int)((across + _gap) / (nominal + _gap)));
        _side = Mathf.Max(8, Mathf.Floor((across - _gap * (line - 1)) / line));
        if (horizontal)
            _side = Mathf.Min(_side, nominal * 1.2f);
        if (!paged)
        {
            int span = _slots.Where(tile => tile is not null).Select(tile => horizontal ? tile!.Width : tile!.Height).DefaultIfEmpty(1).Max();
            int axis = horizontal ? 0 : 1;
            float available = Size[axis] - (_pad[axis] * 2 + (span - 1) * _gap);
            _side = Mathf.Max(8, Mathf.Min(_side, Mathf.Floor(available / span)));
        }
        _pageLines = paged ? Math.Max(1, (int)Mathf.Max(1, (Size.Y - _pad.Y * 2 + _gap) / (_side + _gap))) : 0;
        if (paged && _pageLines == 1 && Size.Y - _pad.Y * 2 < _side)
            _side = Mathf.Max(40, Size.Y - _pad.Y * 2);
        int previousSlot = SelectedSlot ?? -1;
        _plan = new GridPlan(_slots.Select(tile => tile is null ? ((int, int)?)null : (tile.Width, tile.Height)).ToArray(), line, horizontal, _pageLines);
        _byLine.Clear();
        _itemBySlot.Clear();
        for (int item = 0; item < _plan.Count; item++)
        {
            _itemBySlot[_plan.Slots[item]] = item;
            var rect = _plan.Rects[item];
            int first = horizontal ? rect.X : rect.Y;
            int last = horizontal ? rect.Right : rect.Bottom;
            for (int l = first; l < last; l++)
            {
                if (!_byLine.TryGetValue(l, out var list))
                    _byLine[l] = list = [];
                list.Add(item);
            }
        }
        // Centre what does not fill the space: the rows of a page, or the rows when scrolling sideways.
        float used = horizontal ? line * _side + (line - 1) * _gap : paged ? _pageLines * _side + (_pageLines - 1) * _gap : 0;
        _center = horizontal ? new Vector2(0, Mathf.Max(0, (Size.Y - _pad.Y * 2 - used) / 2))
            : new Vector2(Mathf.Max(0, (Size.X - _pad.X * 2 - (line * _side + (line - 1) * _gap)) / 2),
                paged ? Mathf.Max(0, (Size.Y - _pad.Y * 2 - used) / 2) - Mathf.Max(9, nominal * 0.07f) : 0);
        // Whole pixels keep every icon the same size and sharp.
        _center = new Vector2(Mathf.Round(_center.X), Mathf.Round(_center.Y));
        foreach (var tile in _active.Values)
            Release(tile);
        _active.Clear();
        _glow.ReduceMotion = ReduceMotion;
        _glow.Configure(SelectionStyle, SelectionColour);
        if (previousSlot >= 0)
        {
            int item = Enumerable.Range(0, _plan.Count).FirstOrDefault(index => _plan.Slots[index] == previousSlot, -1);
            _item = item;
            _cell = item < 0 && Editing ? previousSlot : -1;
        }
        if (_item >= _plan.Count)
            _item = -1;
        if (_item < 0 && _cell < 0 && _plan.Count > 0)
            _item = 0;
        if (PagedWidgetHeld && !CanTargetHeldWidget(_item, _cell))
        {
            _item = _itemBySlot[Holding!.Value];
            _cell = -1;
        }
        if (_item >= 0)
            EnsureVisible(_item, instant: true);
        _scroll = _scrollTarget = Mathf.Clamp(_scrollTarget, 0, MaxScroll());
        _content.Position = _mode == GridNavigation.Vertical ? new Vector2(0, -_scroll) : new Vector2(-_scroll, 0);
        if (Holding is not null)
            UpdatePreview();
        else
            Sync();
        PlaceGlow(false);
        QueueRedraw();
    }

    private float Step => _side + _gap;

    /// <summary>Lines used by content, including the expanded folder and, while editing, one free line.</summary>
    private int ContentLines()
    {
        int lines = Math.Max(_plan.Lines, _cell >= 0 ? (_mode == GridNavigation.Horizontal ? _plan.CellOf(_cell).X : _plan.CellOf(_cell).Y) + 1 : 0);
        if (Editing)
            lines = _mode == GridNavigation.Pages ? Pages * _pageLines : lines + 1;
        if (_bandFolder >= 0 && _mode != GridNavigation.Pages)
            lines += _bandLines;
        return Math.Max(1, lines);
    }

    private float MaxScroll()
    {
        if (_mode == GridNavigation.Pages)
            return (Pages - 1) * Size.X;
        float content = _pad.Y * 2 + ContentLines() * Step - _gap;
        if (_mode == GridNavigation.Horizontal)
            content = _pad.X * 2 + ContentLines() * Step - _gap;
        return Mathf.Max(0, content - (_mode == GridNavigation.Horizontal ? Size.X : Size.Y));
    }

    /// <summary>The line a plan line is shown on, after the lines of an expanded folder.</summary>
    private int VisualLine(int line) => _bandFolder >= 0 && _mode != GridNavigation.Pages && line >= _bandLine ? line + _bandLines : line;

    /// <summary>A rectangle of cells in content coordinates.</summary>
    private Rect2 CellRect(GridRect rect)
    {
        var size = new Vector2(rect.Width * Step - _gap, rect.Height * Step - _gap);
        switch (_mode)
        {
            case GridNavigation.Horizontal:
                return new Rect2(new Vector2(_pad.X + VisualLine(rect.X) * Step, _pad.Y + _center.Y + rect.Y * Step), size);
            case GridNavigation.Pages:
                int page = _pageLines > 0 ? rect.Y / _pageLines : 0;
                return new Rect2(new Vector2(page * Size.X + _pad.X + _center.X + rect.X * Step, _pad.Y + _center.Y + (rect.Y - page * _pageLines) * Step), size);
            default:
                return new Rect2(new Vector2(_pad.X + _center.X + rect.X * Step, _pad.Y + VisualLine(rect.Y) * Step), size);
        }
    }

    private GridRect BandRect(int index)
    {
        int line = _bandLine + index / _plan.LineLength;
        int position = index % _plan.LineLength;
        if (_mode == GridNavigation.Pages)
        {
            // Pages have no room to push rows: the folder opens over the rows below it on the same page.
            var folder = _plan.Rects[_bandFolder];
            int page = folder.Y / Math.Max(1, _pageLines);
            int start = folder.Bottom;
            if ((start - page * _pageLines) + _bandLines > _pageLines)
                start = Math.Max(page * _pageLines, folder.Y - _bandLines);
            line = start + index / _plan.LineLength;
        }
        return _mode == GridNavigation.Horizontal ? new GridRect(line, position, 1, 1) : new GridRect(position, line, 1, 1);
    }

    private Rect2 BandCellRect(int index)
    {
        var rect = BandRect(index);
        var size = new Vector2(_side, _side);
        return _mode switch
        {
            GridNavigation.Horizontal => new Rect2(new Vector2(_pad.X + rect.X * Step, _pad.Y + _center.Y + rect.Y * Step), size),
            GridNavigation.Pages => new Rect2(new Vector2(_plan.PageOf(_plan.Rects[_bandFolder]) * Size.X + _pad.X + _center.X + rect.X * Step,
                _pad.Y + _center.Y + (rect.Y - _plan.PageOf(_plan.Rects[_bandFolder]) * _pageLines) * Step), size),
            _ => new Rect2(new Vector2(_pad.X + _center.X + rect.X * Step, _pad.Y + rect.Y * Step), size)
        };
    }

    // ---- Tiles ----

    private GridRect DisplayRect(int item)
    {
        int slot = _plan.Slots[item];
        if (_preview is not null && _preview.TryGetValue(slot, out var moved))
            return moved;
        var original = _plan.Rects[item];
        if (Holding != slot)
            return original;
        var cursor = CurrentRect();
        return original with { X = cursor.X, Y = cursor.Y };
    }

    private bool FitsScrollView(Rect2 rect)
    {
        if (_mode == GridNavigation.Pages)
            return true;
        int axis = _mode == GridNavigation.Horizontal ? 0 : 1;
        float offset = _content.Position[axis];
        return rect.Position[axis] + offset >= -0.01f && rect.End[axis] + offset <= Size[axis] + 0.01f;
    }

    /// <summary>Creates tiles for what is on screen and frees the rest.</summary>
    private void Sync()
    {
        if (Size.X < 8)
            return;
        var wanted = new HashSet<int>();
        float margin = Step;
        var view = _mode == GridNavigation.Vertical ? new Rect2(0, _scroll - margin, Size.X, Size.Y + margin * 2)
            : new Rect2(_scroll - margin, 0, Size.X + margin * 2, Size.Y);
        if (_bandFolder >= 0)
        {
            for (int index = 0; index < _band.Count; index++)
                if (view.Intersects(BandCellRect(index)))
                    wanted.Add(-1000000 - index);
            UpdateBandBack();
        }
        int firstLine;
        int lastLine;
        if (_mode == GridNavigation.Pages)
        {
            int page = (int)Mathf.Round(_scroll / Mathf.Max(1, Size.X));
            firstLine = Math.Max(0, (page - 1) * _pageLines);
            lastLine = (page + 2) * _pageLines;
        }
        else
        {
            float start = (_mode == GridNavigation.Horizontal ? view.Position.X - _pad.X : view.Position.Y - _pad.Y) / Step;
            float end = (_mode == GridNavigation.Horizontal ? view.End.X - _pad.X : view.End.Y - _pad.Y) / Step;
            firstLine = Math.Max(0, (int)Mathf.Floor(start) - 3 - (_bandFolder >= 0 ? _bandLines : 0));
            lastLine = (int)Mathf.Ceil(end) + 1;
        }
        for (int line = firstLine; line <= lastLine; line++)
            if (_byLine.TryGetValue(line, out var items))
                foreach (int item in items)
                    if (view.Intersects(CellRect(_plan.Rects[item])) || view.Intersects(CellRect(DisplayRect(item))))
                        wanted.Add(item);
        if (_preview is not null)
            foreach (var (slot, rect) in _preview)
                if (_itemBySlot.TryGetValue(slot, out int item) && rect != _plan.Rects[item] && view.Intersects(CellRect(rect)))
                    wanted.Add(item);
        if (Holding is int held && _itemBySlot.TryGetValue(held, out int heldItem))
            wanted.Add(heldItem);
        var previewOccupied = new HashSet<(int X, int Y)>();
        if (Holding is not null)
            foreach (int item in wanted.Where(item => item >= 0))
            {
                var rect = DisplayRect(item);
                for (int x = rect.X; x < rect.Right; x++)
                    for (int y = rect.Y; y < rect.Bottom; y++)
                        previewOccupied.Add((x, y));
            }
        if (Editing)
            for (int line = firstLine; line <= lastLine && line < ContentLines(); line++)
                for (int position = 0; position < _plan.LineLength; position++)
                {
                    var (x, y) = _mode == GridNavigation.Horizontal ? (line, position) : (position, line);
                    if (_plan.ItemAt(x, y) < 0 && view.Intersects(CellRect(new GridRect(x, y, 1, 1))))
                        wanted.Add(-1 - _plan.CellIndex(x, y));
                }
        foreach (var key in _active.Keys.Where(key => !wanted.Contains(key)).ToList())
        {
            Release(_active[key]);
            _active.Remove(key);
        }
        foreach (int key in wanted)
        {
            if (!_active.TryGetValue(key, out var tile))
            {
                tile = _free.Count > 0 ? _free.Pop() : new GridTile();
                tile.Surface = this;
                if (tile.GetParent() is null)
                    _content.AddChild(tile);
                tile.Visible = true;
                _active[key] = tile;
                if (key >= 0)
                    Bind(tile, key);
                else if (key <= -1000000)
                    BindBand(tile, -1000000 - key);
                else
                {
                    tile.Bind(-1, -1 - key, GridTileKind.Gap, 0, "");
                    tile.Editing = true;
                }
            }
            var rect = key >= 0 ? CellRect(DisplayRect(key)) : key <= -1000000 ? BandCellRect(-1000000 - key)
                : CellRect(new GridRect(_plan.CellOf(-1 - key).X, _plan.CellOf(-1 - key).Y, 1, 1));
            bool coveredGap = key is < 0 and > -1000000 && previewOccupied.Contains(_plan.CellOf(-1 - key));
            tile.Visible = !coveredGap && FitsScrollView(rect);
            if (Editing && key >= 0)
            {
                int slot = _plan.Slots[key];
                bool fresh = tile.Goal is null;
                tile.Goal = rect.Position;
                tile.Size = rect.Size;
                if (fresh)
                {
                    tile.Position = rect.Position;
                    tile.Wobble = slot * 1.7f;
                }
            }
            else if (tile.Position != rect.Position || tile.Size != rect.Size)
            {
                tile.Position = rect.Position;
                tile.Size = rect.Size;
            }
            bool covered = _bandFolder >= 0 && _mode == GridNavigation.Pages && key >= 0 && key != _bandFolder;
            bool faded = key >= 0 && _slots[_plan.Slots[key]] is { Faded: true };
            tile.Modulate = _bandFolder >= 0 && key >= 0 && key != _bandFolder ? new Color(1, 1, 1, covered ? 0.12f : 0.45f)
                : faded && Holding != _plan.Slots[key] ? new Color(1, 1, 1, 0.38f) : Colors.White;
        }
        _content.MoveChild(_bandBack, 0);
        foreach (var key in _active.Keys.Where(key => key <= -1000000))
            _content.MoveChild(_active[key], -1);
        _content.MoveChild(_glow, -1);
        if (Holding is int lifted && _active.Values.FirstOrDefault(tile => tile.Item >= 0 && tile.Slot == lifted && tile.Occupied) is { } up)
            _content.MoveChild(up, -1);
        if (_dragItem >= 0 && _active.TryGetValue(_dragItem, out var dragged))
            _content.MoveChild(dragged, -1);
    }

    private void Bind(GridTile tile, int item)
    {
        var data = _slots[_plan.Slots[item]]!;
        tile.Bind(item, _plan.Slots[item], data.Kind, data.Id, data.Title);
        tile.Editing = Editing;
        tile.RemoveBadge = Removing;
        tile.Wobble = tile.Slot * 1.7f;
        tile.ShowIndicators = Indicators;
        tile.Font = TileFont;
        tile.Held = Holding == _plan.Slots[item];
        Binder?.Invoke(tile, data);
        tile.Refresh();
    }

    private void BindBand(GridTile tile, int index)
    {
        var data = _band[index];
        tile.Bind(-1, -1, data.Kind, data.Id, data.Title);
        tile.Name = $"GridBandTile{index}";
        tile.ShowIndicators = Indicators;
        tile.Font = TileFont;
        (BandBinder ?? Binder)?.Invoke(tile, data);
        tile.Refresh();
    }

    private void Release(GridTile tile)
    {
        tile.Visible = false;
        tile.Item = -1;
        tile.Held = false;
        tile.Goal = null;
        tile.Rotation = 0;
        tile.Scale = Vector2.One;
        _free.Push(tile);
    }

    private void RefreshHeld()
    {
        foreach (var tile in _active.Values.Where(tile => tile.Item >= 0))
        {
            tile.Held = Holding == tile.Slot;
            if (!Editing)
                tile.Scale = Vector2.One;
            tile.PivotOffset = tile.Size / 2;
            tile.Refresh();
        }
    }

    private void UpdateBandBack()
    {
        if (_band.Count == 0 && _bandFolder < 0)
            return;
        var first = _band.Count > 0 ? BandCellRect(0) : CellRect(_plan.Rects[_bandFolder]);
        var area = first;
        for (int index = 1; index < _band.Count; index++)
            area = area.Merge(BandCellRect(index));
        if (_band.Count == 0)
            area = new Rect2(first.Position + new Vector2(0, Step), new Vector2(_side, _side));
        var grown = area.Grow(_gap * 0.55f);
        if (_mode == GridNavigation.Horizontal)
            grown = new Rect2(grown.Position.X, _pad.Y * 0.4f, grown.Size.X, Size.Y - _pad.Y * 0.8f);
        else
            grown = new Rect2(_pad.X * 0.5f, grown.Position.Y, Size.X - _pad.X + (_mode == GridNavigation.Pages ? 0 : 0), grown.Size.Y);
        if (_mode == GridNavigation.Pages)
            grown.Position = new Vector2(_plan.PageOf(_plan.Rects[_bandFolder]) * Size.X + _pad.X * 0.5f, grown.Position.Y);
        _bandBack.Position = grown.Position;
        _bandBack.Size = grown.Size;
        _bandBack.QueueRedraw();
    }

    private void DrawBand()
    {
        var box = new StyleBoxFlat { BgColor = new Color(0.86f, 0.9f, 0.96f, 0.94f), ShadowColor = new Color(0.1f, 0.15f, 0.3f, 0.12f), ShadowSize = 12 };
        box.SetCornerRadiusAll((int)Mathf.Clamp(_side * 0.16f, 10, 40));
        _bandBack.DrawStyleBox(box, new Rect2(Vector2.Zero, _bandBack.Size));
    }

    // ---- Selection ----

    private bool SetCursor(int item, int cell, bool animate)
    {
        if (!CanTargetHeldWidget(item, cell))
            return false;
        bool changed = item != _item || cell != _cell;
        _item = item;
        _cell = item >= 0 ? -1 : cell;
        if (_item >= 0)
            EnsureVisible(_item, instant: !animate);
        else if (_cell >= 0)
            EnsureVisibleRect(CellRect(new GridRect(_plan.CellOf(_cell).X, _plan.CellOf(_cell).Y, 1, 1)), !animate);
        if (Holding is not null)
            UpdatePreview();
        else
            Sync();
        PlaceGlow(animate);
        if (changed && HasFocus())
            Announce();
        return true;
    }

    private void Announce()
    {
        if (_bandFolder >= 0)
        {
            if (_bandSelected >= 0)
                BandFocused?.Invoke(_bandSelected);
            return;
        }
        if (SelectedSlot is int slot)
            Focused?.Invoke(slot);
    }

    private void PlaceGlow(bool animate)
    {
        Rect2? rect = Holding is int held && _hoverFolder < 0 && _itemBySlot.TryGetValue(held, out int item) ? CellRect(DisplayRect(item))
            : _bandFolder >= 0 ? _bandSelected >= 0 ? BandCellRect(_bandSelected) : null
            : _item >= 0 && _item < _plan.Count ? CellRect(_plan.Rects[_item])
            : _cell >= 0 ? CellRect(new GridRect(_plan.CellOf(_cell).X, _plan.CellOf(_cell).Y, 1, 1)) : null;
        _glow.Visible = rect is not null && HasFocus();
        if (rect is { } target)
            _glow.Follow(target, animate);
        RaiseSelected(animate);
    }

    /// <summary>The selected icon grows (its size option, or a lift without outline); the others return to their size.</summary>
    private void RaiseSelected(bool animate)
    {
        if (Editing || Removing)
            return;
        float grow = SelectionStyle == GridSelectionStyle.Lift ? Mathf.Max(1.08f, SelectedScale) : SelectedScale;
        foreach (var (key, tile) in _active)
        {
            float scale = HasFocus() && key == _item && grow > 1.001f ? grow : 1;
            if (Mathf.IsEqualApprox(tile.Scale.X, scale))
                continue;
            tile.PivotOffset = tile.Size / 2;
            if (!animate || ReduceMotion)
                tile.Scale = new Vector2(scale, scale);
            else
                tile.CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out)
                    .TweenProperty(tile, "scale", new Vector2(scale, scale), UniversalMotion.Selection);
            if (scale > 1)
                _content.MoveChild(tile, _glow.GetIndex());
        }
    }

    private void EnsureVisible(int item, bool instant = false) => EnsureVisibleRect(CellRect(_plan.Rects[item]), instant);

    private void EnsureVisibleRect(Rect2 rect, bool instant)
    {
        float before = _scrollTarget;
        if (_mode == GridNavigation.Pages)
        {
            int page = (int)(rect.Position.X / Mathf.Max(1, Size.X));
            _scrollTarget = page * Size.X;
            if (page != (int)Mathf.Round(before / Mathf.Max(1, Size.X)))
                PageChanged?.Invoke(page);
        }
        else
        {
            bool vertical = _mode == GridNavigation.Vertical;
            float start = vertical ? rect.Position.Y : rect.Position.X;
            float end = vertical ? rect.End.Y : rect.End.X;
            float view = vertical ? Size.Y : Size.X;
            // Keep a little of the next line in sight, so the selection never sits on the edge.
            float margin = Mathf.Min(Step * 0.45f, view * 0.2f) + (vertical ? _pad.Y : _pad.X);
            if (start - margin < _scrollTarget)
                _scrollTarget = start - margin;
            else if (end + margin > _scrollTarget + view)
                _scrollTarget = end + margin - view;
            _scrollTarget = Mathf.Clamp(_scrollTarget, 0, MaxScroll());
        }
        if (instant || ReduceMotion)
        {
            _scroll = _scrollTarget;
            _content.Position = _mode == GridNavigation.Vertical ? new Vector2(0, -_scroll) : new Vector2(-_scroll, 0);
        }
    }

    private bool CellFree(int cell)
    {
        var (x, y) = _plan.CellOf(cell);
        return _plan.ItemAt(x, y) < 0;
    }

    private GridRect CurrentRect() => _item >= 0 ? _plan.Rects[_item]
        : _cell >= 0 ? new GridRect(_plan.CellOf(_cell).X, _plan.CellOf(_cell).Y, 1, 1) : new GridRect(0, 0, 1, 1);

    /// <summary>Moves the selection; returns false at an edge.</summary>
    public bool Move(Side side)
    {
        Relayout();
        var direction = side switch
        {
            Side.Left => GridDirection.Left,
            Side.Right => GridDirection.Right,
            Side.Up => GridDirection.Up,
            _ => GridDirection.Down
        };
        if (_bandFolder >= 0)
            return MoveInBand(direction);
        var cursor = CurrentRect();
        bool largeWidget = PagedWidgetHeld;
        int moving = largeWidget ? _itemBySlot[Holding!.Value] : -1;
        if (largeWidget)
            cursor = cursor with { Width = 1, Height = 1 };
        int page = _mode == GridNavigation.Pages && _pageLines > 0 ? cursor.Y / _pageLines : -1;
        var targets = new List<GridRect>(_plan.Rects);
        var keys = Enumerable.Range(0, _plan.Count).ToList();
        if (Editing)
        {
            // Every free cell can be chosen while editing.
            int lines = ContentLines();
            for (int line = 0; line < lines; line++)
                for (int position = 0; position < _plan.LineLength; position++)
                {
                    var (x, y) = _mode == GridNavigation.Horizontal ? (line, position) : (position, line);
                    if (_plan.ItemAt(x, y) < 0)
                    {
                        targets.Add(new GridRect(x, y, 1, 1));
                        keys.Add(-1 - _plan.CellIndex(x, y));
                    }
                }
        }
        if (largeWidget)
            for (int index = 0; index < targets.Count; index++)
                targets[index] = targets[index] with { Width = 1, Height = 1 };

        int FindNeighbor(GridRect origin, GridDirection heading, int searchPage)
        {
            var rejected = new HashSet<GridRect>();
            while (true)
            {
                int candidate = GridPlan.Neighbor(origin, heading, targets, rect =>
                    (searchPage < 0 || _plan.PageOf(rect) == searchPage)
                    && (!largeWidget || !rejected.Contains(rect) && FitsWidgetAnchor(rect, moving)));
                if (candidate < 0 || !largeWidget)
                    return candidate;
                int key = keys[candidate];
                if (CanTargetHeldWidget(key >= 0 ? key : -1, key < 0 ? -1 - key : -1))
                    return candidate;
                rejected.Add(targets[candidate]);
            }
        }

        int found = FindNeighbor(cursor, direction, page);
        if (found < 0 && _mode == GridNavigation.Pages && side is Side.Left or Side.Right)
        {
            // Turn the page and take the nearest cell on the same row.
            int delta = side == Side.Right ? 1 : -1;
            for (int next = page + delta; next >= 0 && next < Pages; next += delta)
            {
                int row = cursor.Y - page * _pageLines;
                var origin = new GridRect(side == Side.Right ? -1 : _plan.LineLength, next * _pageLines + row, 1, 1);
                found = FindNeighbor(origin, direction, next);
                if (found < 0 && largeWidget)
                    for (int offset = 1; offset < _pageLines && found < 0; offset++)
                    {
                        if (row >= offset)
                            found = FindNeighbor(origin with { Y = origin.Y - offset }, direction, next);
                        if (found < 0 && row + offset < _pageLines)
                            found = FindNeighbor(origin with { Y = origin.Y + offset }, direction, next);
                    }
                else if (found < 0)
                    found = FindNeighbor(origin with { Y = next * _pageLines }, GridDirection.Down, next);
                if (found >= 0)
                {
                    Sounds?.Play(GridSounds.Cue.Page);
                    break;
                }
                if (!largeWidget)
                    break;
            }
        }
        if (found < 0)
        {
            EdgeReached?.Invoke(side);
            return false;
        }
        int key = keys[found];
        if (key >= 0)
            SetCursor(key, -1, animate: true);
        else
            SetCursor(-1, -1 - key, animate: true);
        Sounds?.Play(GridSounds.Cue.Move);
        return true;
    }

    private bool MoveInBand(GridDirection direction)
    {
        if (_band.Count == 0)
            return false;
        var targets = Enumerable.Range(0, _band.Count).Select(BandRect).ToList();
        int found = GridPlan.Neighbor(BandRect(Math.Max(0, _bandSelected)), direction, targets);
        if (found < 0)
            return false;
        _bandSelected = found;
        EnsureVisibleRect(BandCellRect(found), false);
        Sync();
        PlaceGlow(true);
        Sounds?.Play(GridSounds.Cue.Move);
        BandFocused?.Invoke(found);
        return true;
    }

    /// <summary>Confirms the selection: plays, opens, or while editing picks up and drops.</summary>
    public void Activate()
    {
        if (_bandFolder >= 0)
        {
            if (_bandSelected >= 0)
                BandActivated?.Invoke(_bandSelected);
            return;
        }
        int? slot = SelectedSlot;
        if (slot is null)
            return;
        if (!Editing)
        {
            if (_item >= 0)
                Activated?.Invoke(slot.Value);
            return;
        }
        if (Holding is int from)
        {
            if (!CanTargetHeldWidget(_item, _cell))
                return;
            Sounds?.Play(GridSounds.Cue.Confirm);
            RequestMove(from, _item >= 0 ? CellOfItem(_item) : _cell);
        }
        else if (_item >= 0)
        {
            Holding = slot;
            UpdatePreview();
            Sounds?.Play(GridSounds.Cue.Confirm);
        }
    }

    /// <summary>The cell index of an item's anchor.</summary>
    public int CellOfItem(int item) => _plan.CellIndex(_plan.Rects[item].X, _plan.Rects[item].Y);

    /// <summary>The cell index currently selected (an item's anchor or an empty cell).</summary>
    public int? SelectedCell => _item >= 0 ? CellOfItem(_item) : _cell >= 0 ? _cell : null;

    // ---- Input ----

    public override void _GuiInput(InputEvent input)
    {
        foreach (string action in new[] { "ui_left", "ui_right", "ui_up", "ui_down" })
        {
            if (input.IsActionPressed(action, allowEcho: true, exactMatch: true))
            {
                AcceptEvent();
                // The grid repeats a held direction itself, at its own pace.
                if (LauncherInput.IsRepeat(input))
                    return;
                Move(SideOf(action));
                _heldAction = action;
                _heldTime = 0;
                _heldFromStick = LauncherInput.FromStick(input);
                _nextRepeat = _heldFromStick ? LauncherInput.StickRepeatDelay : RepeatDelay;
                _repeats = 0;
                return;
            }
        }
        if (input.IsActionPressed("ui_accept", allowEcho: false, exactMatch: true))
        {
            AcceptEvent();
            Activate();
            return;
        }
        switch (input)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown or MouseButton.WheelUp or MouseButton.WheelLeft or MouseButton.WheelRight } wheel:
                AcceptEvent();
                Wheel(wheel.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelRight ? 1 : -1);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                AcceptEvent();
                GrabFocus();
                _pressAt = press.Position;
                Click(press.Position, press.DoubleClick);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release:
                AcceptEvent();
                if (_dragItem >= 0)
                    Drop(release.Position);
                _pressAt = null;
                break;
            case InputEventMouseMotion motion when _pressAt is { } start && Editing && _dragItem < 0 && _item >= 0
                && motion.Position.DistanceTo(start) > 8:
                // Dragging a cell while editing carries it with the pointer; the others make room where it hovers.
                _dragItem = _item;
                _dragPointer = motion.Position;
                Holding = _plan.Slots[_item];
                UpdatePreview();
                break;
            case InputEventMouseMotion motion when _dragItem >= 0 && _active.TryGetValue(_dragItem, out var dragged):
                _dragPointer = motion.Position;
                if (!PagedWidgetHeld)
                    dragged.Position = motion.Position - _content.Position - dragged.Size / 2;
                _content.MoveChild(dragged, -1);
                var (hovered, hoveredCell, _) = HitTest(motion.Position);
                if (hovered >= 0 ? hovered != _item : hoveredCell >= 0 && hoveredCell != _cell)
                    SetCursor(hovered, hoveredCell, animate: true);
                break;
        }
    }

    private static Side SideOf(string action) => action switch
    {
        "ui_left" => Side.Left,
        "ui_right" => Side.Right,
        "ui_up" => Side.Up,
        _ => Side.Down
    };

    /// <summary>Holding a direction repeats it, faster the longer it is held (evenly on a stick); a release stops it at once.</summary>
    private void RepeatHeld(double delta)
    {
        if (_heldAction is null)
            return;
        if (!HasFocus() || ProfilesScreen.ControllerHeldBack || !Input.IsActionPressed(_heldAction))
        {
            _heldAction = null;
            return;
        }
        _heldTime += delta;
        if (_heldTime < _nextRepeat)
            return;
        _repeats++;
        // A stick repeats at an even pace; the D-pad and the keys speed up.
        _nextRepeat = _heldTime + (_heldFromStick ? LauncherInput.StickRepeatEvery : Math.Max(RepeatFastest, RepeatStart - _repeats * 0.004));
        if (!Move(SideOf(_heldAction)))
            _heldAction = null;
    }

    private void Wheel(int direction)
    {
        if (_mode == GridNavigation.Pages)
        {
            Move(direction > 0 ? Side.Right : Side.Left);
            return;
        }
        _scrollTarget = Mathf.Clamp(_scrollTarget + direction * Step * 0.75f, 0, MaxScroll());
    }

    private (int Item, int Cell, int Band) HitTest(Vector2 position)
    {
        var point = position - _content.Position;
        if (_bandFolder >= 0)
            for (int index = 0; index < _band.Count; index++)
            {
                var bounds = BandCellRect(index);
                if (bounds.HasPoint(point) && FitsScrollView(bounds))
                    return (-1, -1, index);
            }
        foreach (var (key, tile) in _active)
            if (key >= 0 && key < _plan.Count && tile.Visible && CellRect(_plan.Rects[key]).HasPoint(point))
                return (key, -1, -1);
        if (Editing)
            foreach (var (key, _) in _active)
                if (key < 0 && key > -1000000)
                {
                    int cell = -1 - key;
                    var (x, y) = _plan.CellOf(cell);
                    var bounds = CellRect(new GridRect(x, y, 1, 1));
                    if (bounds.HasPoint(point) && FitsScrollView(bounds))
                        return (-1, cell, -1);
                }
        return (-1, -1, -1);
    }

    private void Click(Vector2 position, bool twice)
    {
        var (item, cell, band) = HitTest(position);
        if (band >= 0)
        {
            bool already = band == _bandSelected;
            _bandSelected = band;
            PlaceGlow(true);
            BandFocused?.Invoke(band);
            if (already || twice)
                BandActivated?.Invoke(band);
            return;
        }
        if (_bandFolder >= 0)
        {
            CollapseFolder();
            return;
        }
        if (item < 0 && cell < 0)
            return;
        bool same = item >= 0 ? item == _item : cell == _cell;
        if (Editing && Holding is int from)
        {
            if (SetCursor(item, cell, animate: true))
                RequestMove(from, item >= 0 ? CellOfItem(item) : cell);
            return;
        }
        SetCursor(item, cell, animate: true);
        Sounds?.Play(GridSounds.Cue.Move);
        if (!Editing && item >= 0 && (Removing || same || twice))
            Activated?.Invoke(_plan.Slots[item]);
    }

    private void Drop(Vector2 position)
    {
        int from = _dragItem;
        _dragItem = -1;
        var (item, cell, _) = HitTest(position);
        int fromSlot = _plan.Slots[from];
        if (!CanTargetHeldWidget(item, cell))
        {
            CancelHold();
            return;
        }
        Holding = null;
        _dirty = true;
        if (item == from || (item < 0 && cell < 0))
        {
            Relayout();
            return;
        }
        MoveRequested?.Invoke(fromSlot, item >= 0 ? CellOfItem(item) : cell);
    }

    // ---- Page dots ----

    public override void _Draw()
    {
        if (_mode != GridNavigation.Pages || Pages < 2)
            return;
        // Page dots in a small pill at the foot, as in iiSU.
        int pages = Math.Min(Pages, 24);
        float dot = Mathf.Clamp(_side * 0.05f, 6, 14);
        float spacing = dot * 1.9f;
        var pill = new Vector2(pages * spacing + dot * 1.6f, dot * 2.6f);
        var at = new Vector2((Size.X - pill.X) / 2, Size.Y - pill.Y - Mathf.Max(6, _pad.Y * 0.25f));
        var back = new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.85f), ShadowColor = new Color(0, 0, 0, 0.08f), ShadowSize = 6 };
        back.SetCornerRadiusAll((int)(pill.Y / 2));
        DrawStyleBox(back, new Rect2(at, pill));
        int current = (int)Mathf.Round(_scrollTarget / Mathf.Max(1, Size.X));
        for (int page = 0; page < pages; page++)
            DrawCircle(at + new Vector2(dot * 0.8f + spacing * page + spacing / 2, pill.Y / 2), dot / 2,
                page == current ? new Color("38c8f0") : new Color(DotColor, 0.3f));
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => false;
}
