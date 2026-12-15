namespace ProjectLauncher.Core;

public static class DesignGrid
{
    public static string Key(GridItem? item) => item?.Game is {} g ? "g"+g.Id : item?.Folder is {} f ? "f"+f.Id : item?.Widget is {} w ? "w"+w.Id : "-";

    public static GridItem?[] Arrange(InterfaceDesign design,IReadOnlyList<GridItem?> original)
    {
        if (!design.ContainsKey("layout")) return original.ToArray();
        var map=original.OfType<GridItem>().ToDictionary(Key);
        var output=new List<GridItem?>();
        foreach(string id in design.ListOf("layout"))
            output.Add(map.Remove(id,out var item)?item:null);
        output.AddRange(map.Values);
        return output.ToArray();
    }

    public static string[] Move(string[] source,IReadOnlySet<string> selected,int destination,bool swap,Func<string,bool> locked)
    {
        if(destination<0 || destination>GridLayouts.SlotLimit || selected.Count==0) return source;
        var moving=source.Where(k=>k!="-" && selected.Contains(k)).ToArray();
        if(moving.Length==0 || moving.Any(locked))return source;
        var result=source.ToList();
        while(result.Count<=destination)result.Add("-");
        if(locked(result[destination]) || selected.Contains(result[destination]))return source;
        int from=result.IndexOf(moving[0]);
        if(moving.Length==1 && (swap || result[destination]=="-"))
        {
            (result[from],result[destination])=(result[destination],result[from]);
            return result.ToArray();
        }
        for(int i=0;i<result.Count;i++) if(selected.Contains(result[i]))result[i]="-";
        var free=Enumerable.Range(0,result.Count).Where(i=>!locked(result[i])).ToList();
        int start=free.IndexOf(destination);
        if(from<destination && moving.Length==1)
        {
            int first=free.IndexOf(from);
            for(int i=first;i<start;i++)result[free[i]]=result[free[i+1]];
            result[destination]=moving[0];
        }
        else
        {
            var queue=new Queue<string>(moving);
            for(int i=start;queue.Count>0;i++)
            {
                if(i>=free.Count){result.Add(queue.Dequeue());continue;}
                int at=free[i];
                if(result[at]!="-")queue.Enqueue(result[at]);
                result[at]=queue.Dequeue();
            }
        }
        return result.ToArray();
    }
}