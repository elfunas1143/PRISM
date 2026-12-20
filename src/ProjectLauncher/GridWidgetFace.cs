using System.Globalization;
using Godot;
using ProjectLauncher.Core;

/// <summary>What a designed widget shows. Pictures arrive later, as they load; the functions read live state.</summary>
internal sealed class GridWidgetData
{
    public string Title = "";
    public string Subtitle = "";
    public string Platform = "";
    public string Empty = "";
    public Texture2D? Art, Cover, Spine, Disc, Logo, Icon, Screenshot;
    public Color Tint = new("7c6cf0");
    public DateTimeOffset? LastPlayed;
    public TimeSpan? LastSession;
    public TimeSpan Total;
    public int Sessions;
    public int Rank;
    public GameStatus Status;
    public int? Rating;
    public bool Favorite;
    public bool Cartridge;
    /// <summary>Hours played on each day of the current week, Monday first.</summary>
    public float[] Week = new float[7];
    public List<(string Title, Texture2D? Picture)> Recent = [];
    /// <summary>Random game: the number of games it chooses between and a few of their pictures for the reels.</summary>
    public int Pool;
    public List<Texture2D> Reel = [];
    public Func<bool> Rolling = () => false;
    public Func<Texture2D?> Picture = () => null;
    public Func<bool> Playing = () => false;
    public Func<float> Progress = () => 0;
    public Func<bool> Running = () => false;
    public List<string> Tracks = [];
    public List<(string Name, Texture2D? Icon)> Group = [];
    public bool Gif;
}

/// <summary>Live state of a designed widget: when to redraw and how its tile behaves. The designs are in <see cref="GridWidgetDesigns"/>.</summary>
internal sealed class GridWidgetFace(GridWidgetKind kind, GridWidgetLook look, GridWidgetData data, CultureInfo culture, bool reduceMotion)
{
    private long _frame;
    private bool _wasSelected;
    public GridWidgetData Data => data;
    public bool Selected { get; set; }

    /// <summary>The sticker and the glass let the Grid show around them.</summary>
    public bool Transparent => kind == GridWidgetKind.Image && look.Style == 5;
    public bool Glass => kind == GridWidgetKind.App && look.Style == 5;

    private bool Animated => !reduceMotion && (data.Rolling() || data.Playing() || kind switch
    {
        GridWidgetKind.LastGame => look.Style is 2 or 6 or 11 && Selected || look.Style == 11,
        GridWidgetKind.Image => look.Style == 3,
        GridWidgetKind.App => look.Style == 4,
        _ => false
    });

    public bool Tick()
    {
        bool changed = Selected != _wasSelected;
        _wasSelected = Selected;
        long frame = DateTime.Now.Ticks / (TimeSpan.TicksPerSecond / (Animated ? 30 : 1));
        if (frame == _frame && !changed)
            return false;
        _frame = frame;
        return true;
    }

    public void Draw(Control face, Rect2 area) =>
        new GridWidgetDesigns(kind, look, data, culture, DateTime.Now, reduceMotion, Selected).Draw(face, area);
}
