using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public class InterfaceDesignTests
{
    [Fact]
    public void InsertSwapGapsAndGroupsRespectLocks()
    {
        string[] source=["a","b","c","d","e","-"];
        string[] Move(int dest,bool swap,params string[] keys)=>DesignGrid.Move(source,keys.ToHashSet(),dest,swap,k=>k=="c");
        Assert.Equal(["b","d","c","a","e","-"],Move(3,false,"a"));
        Assert.Equal(["d","b","c","a","e","-"],Move(3,true,"a"));
        Assert.Equal(["-","b","c","d","e","a"],Move(5,false,"a"));
        Assert.Equal(["d","e","c","a","b","-"],Move(0,false,"d","e"));
        Assert.Equal(source,Move(2,false,"a"));
        Assert.Equal(source,Move(3,false,"c"));
    }

    [Fact]
    public void UndoAndBranchPreserveOriginalAndDiscardFuture()
    {
        var h=new DesignHistory(new InterfaceDesign {["x"]="1"});
        h.Change("two",d=>d["x"]="2");
        h.Select(0);
        h.Change("three",d=>d["x"]="3");
        Assert.Equal(2,h.Entries.Count);
        Assert.Equal("1",h.Entries[0].Data["x"]);
        Assert.Equal("3",h.Current["x"]);
    }

    [Fact]
    public void PropertiesRoundTripAndResetIndependently()
    {
        var temp=Directory.CreateTempSubdirectory();
        try
        {
            string path=InterfaceDesign.CurrentPath(temp.FullName,1,LauncherInterface.Grid);
            var d=new InterfaceDesign {["hero.x"]="900",["label"]="Niño",["hero.y"]="42"};
            d.Save(path);
            Assert.False(File.Exists(InterfaceDesign.CurrentPath(temp.FullName,2,LauncherInterface.Grid)));
            var read=InterfaceDesign.Read(path);
            Assert.Equal(100,read.Number("hero.x",1));
            read.CopyGroup("icon.",read,"hero.");
            read.ClearGroup("hero.");
            Assert.Equal("42",read["icon.y"]);
            string copy=Path.Combine(temp.FullName,"saved","copy.json");
            read.Save(copy);
            Assert.False(InterfaceDesign.Read(path).ContainsKey("icon.y"));
            Assert.True(InterfaceDesign.Read(copy).ContainsKey("icon.y"));
            Assert.Equal("Niño",read["label"]);
            Assert.False(read.ContainsKey("hero.y"));
        }
        finally {temp.Delete(true);}
    }
}