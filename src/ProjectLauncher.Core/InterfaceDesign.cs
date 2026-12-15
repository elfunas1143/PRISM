using System.Globalization;
using System.Text.Json;

namespace ProjectLauncher.Core;

/// <summary>Overrides only. Missing properties inherit the profile's current interface settings.</summary>
public sealed class InterfaceDesign : Dictionary<string,string>
{
    public InterfaceDesign() { }
    public InterfaceDesign(InterfaceDesign other) : base(other) { }
    public string Text(string key, string fallback = "") => this.GetValueOrDefault(key, fallback);
    public int Number(string key, int fallback, int min = 0, int max = 100) =>
        int.TryParse(Text(key), CultureInfo.InvariantCulture, out int n) ? Math.Clamp(n,min,max) : fallback;
    public float Scale(string key, int fallback = 100, int max = 300) => Number(key,fallback,0,max)/100f;
    public bool On(string key, bool fallback = false) => Text(key, fallback ? "1" : "0") == "1";
    public void ClearGroup(string prefix)
    {
        foreach (var key in Keys.Where(k => k.StartsWith(prefix,StringComparison.Ordinal)).ToArray()) Remove(key);
    }
    public void CopyGroup(string prefix, InterfaceDesign source, string from)
    {
        var items = source.Where(p => p.Key.StartsWith(from,StringComparison.Ordinal)).ToArray();
        ClearGroup(prefix);
        foreach (var pair in items) this[prefix + pair.Key[from.Length..]] = pair.Value;
    }
    public string[] ListOf(string key) => Text(key).Split('\n',StringSplitOptions.RemoveEmptyEntries);
    public void Shift(string key, IEnumerable<string> order, string id, int step)
    {
        var list = order.Distinct().ToList();
        int i = list.IndexOf(id);
        if (i < 0 || list.Count < 2) return;
        list.RemoveAt(i);
        list.Insert(Math.Clamp(i + step, 0, list.Count), id);
        this[key] = string.Join('\n',list);
    }
    public IEnumerable<T> Ordered<T>(string key, IEnumerable<T> items, Func<T,string> id)
    {
        var order = ListOf(key).Distinct().Index().ToDictionary(p => p.Item, p => p.Index);
        return items.OrderBy(item => order.GetValueOrDefault(id(item), int.MaxValue));
    }
    public static InterfaceDesign Read(string path)
    {
        if (new FileInfo(path).Length > 4_000_000) throw new InvalidDataException();
        var design = JsonSerializer.Deserialize<InterfaceDesign>(File.ReadAllText(path));
        if (design is null || design.Any(p => p.Key.Length > 512 || p.Value is null || p.Value.Length > 500000))
            throw new InvalidDataException();
        return design;
    }
    public static string CurrentPath(string dataDirectory, long id, LauncherInterface type) =>
        Path.Combine(dataDirectory, "designs", id.ToString(), type.ToString(), "current.json");

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp,JsonSerializer.Serialize(this));
        try { _ = Read(temp); File.Move(temp,path,true); }
        finally { File.Delete(temp); }
    }
}

public sealed class DesignHistory(InterfaceDesign initial)
{
    private readonly List<(string Name, InterfaceDesign Data)> _entries = [("",new(initial))];
    public int Index { get; private set; }
    public IReadOnlyList<(string Name, InterfaceDesign Data)> Entries => _entries;
    public InterfaceDesign Current => _entries[Index].Data;
    public void Select(int index) => Index = Math.Clamp(index,0,_entries.Count-1);
    public void Change(string name, Action<InterfaceDesign> edit)
    {
        var next = new InterfaceDesign(Current);
        edit(next);
        if (next.Count == Current.Count && next.All(p => Current.TryGetValue(p.Key,out var v) && v == p.Value)) return;
        _entries.RemoveRange(Index+1,_entries.Count-Index-1);
        if (_entries.Count >= 100) _entries.RemoveAt(1);
        _entries.Add((name,next));
        Index = _entries.Count-1;
    }
}
