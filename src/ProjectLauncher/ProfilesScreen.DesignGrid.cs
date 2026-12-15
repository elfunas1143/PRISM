using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private IReadOnlyList<GridItem?> _designCells = [];
    private string _dragFolder = "";
    private string GridKey => _gridSurface?.SelectedSlot is int slot && slot>=0 && slot<_designCells.Count ? DesignGrid.Key(_designCells[slot]) : "-";
    private string[] CellKeys()=>_designCells.Select(DesignGrid.Key).ToArray();
    private string[] MoveCells(int from,int cell)
    {
        var keys=CellKeys();
        var key=keys[from];
        var selected=_marked.Contains(key)?_marked:new HashSet<string>{key};
        var plan=_gridSurface!.Plan;
        var (x,y)=plan.CellOf(cell);
        int other=plan.ItemAt(x,y);
        int destination=other>=0?plan.Slots[other]:cell;
        return DesignGrid.Move(keys,selected,destination,_design.On("swap"),id=>_design.On("lock."+id));
    }

    private void MoveDesignCell(int from,int cell,int target,bool longDrop)
    {
        string id=DesignGrid.Key(_designCells[from]);
        string to=target<0?"-":DesignGrid.Key(_designCells[target]);
        if(id==to || _design.On("lock."+id)||_design.On("lock."+to))return;
        if(id.StartsWith('g') && to.StartsWith('f') && _designCells[target]?.Folder is { Automatic:false })
        {
            ChangeDesign(T("Añadir a carpeta","Add to folder"),d=>{
                foreach(string member in _marked.Contains(id)?_marked:[id])
                    if(member.StartsWith('g')&&!d.On("lock."+member))d["folder."+member]=to;
            });
            _marked.Clear();
            return;
        }
        if(longDrop && id.StartsWith('g') && to.StartsWith('g') && id!=to)
        {
            _marked.Clear(); _marked.Add(id); _marked.Add(to);
            _dragFolder=to;
            _onCanvas=false; _section="organize"; _focusTool=1;
            DrawTools();
            return;
        }
        var keys=MoveCells(from,cell);
        ChangeDesign(T("Mover","Move"),d=>d["layout"]=string.Join('\n',keys));
        _marked.Clear();
        int slot=Array.IndexOf(keys,id);
        _pendingPreview=()=>{if(_interface is {} c){ShowGrid(c.Profile,slot:slot);DrawTools();}};
    }

    private void TakeOutOfDesignFolder(long folder,long game)
    {
        string key="folder.g"+game;
        if(_design.Text(key)!="f"+folder){if(folder>0)_database.GridLayouts.RemoveFromFolder(folder,game);return;}
        var next=new InterfaceDesign(_design);
        next.Remove(key);
        TryDesign(()=>{next.Save(_designPath);_design=next;});
    }

    private IReadOnlyList<GameEntry> DesignFolderGames(long profile,GridFolder folder)
    {
        var originals=folder.Id>0?_database.GridLayouts.FolderGames(profile,folder):[];
        string id="f"+folder.Id;
        if(!_design.ContainsValue(id))return originals;
        return originals.Concat(_database.Library.ListAll(profile).Where(g=>_design.Text("folder.g"+g.Id)==id)).DistinctBy(g=>g.Id).ToArray();
    }

    private string[] WidgetLabels()=>[T("Reloj digital","Digital clock"),T("Reloj analógico","Analogue clock"),T("Calendario","Calendar"),
        T("Último juego","Last game"),T("Recientes","Recent"),T("Aleatorio","Random"),T("Estadísticas","Statistics"),T("Música","Music"),
        T("Capturas","Screenshots"),T("Favoritos","Favourites"),T("Imagen","Picture"),T("Texto / separador","Text / divider"),T("Colección","Collection"),T("Carpeta de Windows","Windows folder")];

    private IEnumerable<GridWidget> ExtraWidgets()
    {
        foreach(string id in _design.ListOf("widgets").Distinct().Take(256))
        {
            if(!long.TryParse(id,out long number)||number>=0)continue;
            int kind=_design.Number("kind.w"+id,0,0,13);
            if(long.TryParse(_design.Text("app.w"+id),out long app))
            {yield return new GridWidget(number,GridWidgetKind.App,null,1,1,"app:"+app);continue;}
            yield return new GridWidget(number,kind switch {0=>GridWidgetKind.Clock,3=>GridWidgetKind.LastGame,6=>GridWidgetKind.PlayTime,
                7=>GridWidgetKind.Music,_=>GridWidgetKind.Image},null,2,1);
        }
    }

    private void DesignWidget(GridTile tile,GridWidget widget,LauncherProfile profile,IReadOnlyList<GameEntry> games)
    {
        string id="w"+widget.Id;
        int kind=_design.Number("kind."+id,0,0,13);
        tile.Lines=[WidgetLabels()[kind]];
        tile.Picture=null;
        if(kind==1)tile.Analogue=true;
        if(kind==2)tile.Lines=[DateTime.Today.ToString("dddd",PlayCulture()),DateTime.Today.ToString("dd MMM yyyy",PlayCulture())];
        if(kind==4)tile.Lines=_database.Sessions.History(profile.Id,limit:3).Select(s=>s.Title).ToArray();
        if(kind==7)tile.Lines=[_music.Track?.Title??T("Música","Music"),_music.Playing?"Ⅱ":"▶"];
        if(kind==13)
        {
            tile.Glyph=UniversalIcons.Get("folder",64);
            var folder=_design.Text("directory."+id);
            if(folder.Length>0)tile.Lines=[Path.GetFileName(folder)];
        }
        if(kind==10)tile.Picture=DesignImage(_design.Text("image."+id));
        if(kind==11)tile.Lines=[_design.Text("text."+id,"────────")];
        if(kind is 5 or 8 or 9 or 12)
        {
            var pool=kind==9?_database.Collections.List(profile.Id,new GameFilter{FavoritesOnly=true}):
                kind==12?games.Where(g=>g.Platform==_design.Text("platform."+id)).ToArray():games;
            if(pool.Count>0)
            {
                var chosen=pool[kind==5?Random.Shared.Next(pool.Count):(int)(Time.GetTicksMsec()/5000%(ulong)pool.Count)];
                tile.LinkedGame=chosen;
                tile.Lines=[WidgetLabels()[kind],chosen.Title];
                tile.Picture=LoadPresentationArt(chosen.Id,kind==8?ResourceKind.Screenshot:ResourceKind.FrontCover);
            }
        }
        if(tile.Picture!=null && kind==10)tile.Lines=[];
        tile.Refresh();
    }

    private void GridTools(InterfaceContext c)
    {
        if(c.Surface is not GridSurface surface)return;
        string key=GridKey;
        string prefix="tile."+key+".";
        var keys=CellKeys();
        var profile=c.Profile;
        var prefs=_database.Collections.GetGridPreferences(profile.Id);
        int page=surface.Page, capacity=Math.Max(1,surface.Plan.PageLines*surface.Plan.LineLength);
        string pageKey="page."+page+".";
        void AddWidget(int kind,long app=0)
        {
            long id=-DateTime.UtcNow.Ticks;
            string label=kind<0?"App":WidgetLabels()[kind];
            ChangeDesign(label,d=>{
                d["widgets"]=d.Text("widgets")+"\n"+id;
                d["kind.w"+id]=Math.Max(0,kind).ToString();
                if(app>0)d["app.w"+id]=app.ToString();
                d["layout"]=string.Join('\n',keys.Append("w"+id));
            });
            _pendingPreview=()=>{ShowGrid(profile,slot:keys.Length);DrawTools();};
        }
        switch(_section)
        {
            case "organize":
                Tool(T("Mover con mando o ratón","Move with controller or mouse"),()=>{_onCanvas=true;DrawTools();});
                if(key!="-")Tool((_marked.Contains(key)?"− ":"+ ")+T("Selección","Selection")+" · "+_marked.Count,()=>{
                    if(!_marked.Add(key))_marked.Remove(key);surface.RefreshAll();DrawTools();});
                Toggle("swap","Intercambiar en vez de insertar","Swap instead of inserting");
                if(key!="-")Toggle("lock."+key,"Bloquear posición","Lock position");
                if(_marked.Any(k=>k.StartsWith('g')))
                {
                    Field("",T("Nombre de carpeta","Folder name"),s=>_designName=s);
                    Tool(T("Crear carpeta con selección","Group selection in folder"),()=>{
                        long id=-DateTime.UtcNow.Ticks;
                        ChangeDesign(T("Carpeta","Folder"),d=>{
                            d["folders"]=d.Text("folders")+"\n"+id;
                            d["label.f"+id]=string.IsNullOrWhiteSpace(_designName)?T("Carpeta","Folder"):_designName;
                            foreach(string k in _marked.Where(k=>k.StartsWith('g')&&!d.On("lock."+k)))d["folder."+k]="f"+id;
                            var at=Array.IndexOf(keys,_dragFolder);
                            if(at<0)at=Array.FindIndex(keys,k=>_marked.Contains(k));
                            if(at>=0)keys[at]="f"+id;
                            d["layout"]=string.Join('\n',keys);
                        });
                        _marked.Clear();_designName=_dragFolder="";
                    });
                }
                if(key.StartsWith('f'))Tool(T("Sacar juegos agrupados","Ungroup added games"),()=>ChangeDesign(key,d=>{
                    foreach(var k in d.Keys.Where(k=>k.StartsWith("folder.")&&d[k]==key).ToArray())d.Remove(k);
                    d["folders"]=string.Join('\n',d.ListOf("folders").Where(id=>"f"+id!=key));
                }));
                Tool(T("Insertar hueco","Insert gap"),()=>ChangeDesign("＋",d=>{
                    var list=keys.ToList(); list.Insert(Math.Clamp(surface.SelectedSlot??0,0,list.Count),"-");
                    if(!keys.Skip(surface.SelectedSlot??0).Any(k=>d.On("lock."+k)))d["layout"]=string.Join('\n',list);
                }));
                if(key=="-" && surface.SelectedSlot is int gap && gap<keys.Length)
                    Tool(T("Quitar hueco","Remove gap"),()=>ChangeDesign("−",d=>{
                        if(!keys.Skip(gap).Any(k=>d.On("lock."+k)))d["layout"]=string.Join('\n',keys.Where((_,i)=>i!=gap));
                    }));
                Tool(T("Compactar","Compact"),()=>ChangeDesign(T("Compactar","Compact"),d=>{
                    var queue=new Queue<string>(keys.Where(k=>k!="-"&&!d.On("lock."+k)));
                    d["layout"]=string.Join('\n',keys.Select(k=>d.On("lock."+k)?k:queue.TryDequeue(out string? next)?next:"-")).TrimEnd('-','\n');
                }));
                ResetGroup("layout");
                break;
            case "pages":
                Toggle("overview","Vista general","Overview");
                if(surface.Mode==GridNavigation.Pages && _design.On("overview"))
                {
                    var gallery=new GridContainer {Columns=3,SizeFlagsHorizontal=SizeFlags.ExpandFill};
                    _toolList.AddChild(gallery);
                    int total=Math.Min(100,Math.Max(surface.Plan.Pages,_design.Number("pageCount",1,1,100)));
                    for(int i=0;i<total;i++)
                    {
                        int number=i;
                        var thumbnail=Tool(_design.Text("page."+i+".name",(i+1).ToString()),()=>{surface.SelectPage(number);DrawTools();},gallery);
                        thumbnail.CustomMinimumSize=new Vector2(0,76);
                        thumbnail.VerticalIconAlignment=VerticalAlignment.Top;
                        thumbnail.Icon=DesignImage(_design.Text("page."+i+".image"));
                        thumbnail.ExpandIcon=true;
                        thumbnail.Draw+=()=>{
                            float w=(thumbnail.Size.X-14)/surface.Plan.LineLength;
                            float h=36f/Math.Max(1,surface.Plan.PageLines);
                            foreach(var r in surface.Plan.Rects.Where(r=>surface.Plan.PageOf(r)==number))
                                thumbnail.DrawRect(new Rect2(7+r.X*w,5+(r.Y%surface.Plan.PageLines)*h,Math.Max(1,r.Width*w-1),Math.Max(1,r.Height*h-1)),
                                    number==page?new Color("57e7cf"):new Color("85a3bb"));
                        };
                        thumbnail.AddThemeConstantOverride("outline_size",3);
                    }
                }
                if(surface.Mode!=GridNavigation.Pages)
                {
                    Tool(T("Activar páginas","Enable pages"),()=>ChangeDesign("▦",d=>d["grid.mode"]="0"));
                    break;
                }
                Field(pageKey+"name",T("Nombre de página","Page name"));
                ImageTool(pageKey+"image",T("Fondo de página","Page background"));
                int count=Math.Max(surface.Plan.Pages,_design.Number("pageCount",1,1,100));
                Tool(T("Nueva página","New page"),()=>ChangeDesign("+",d=>{d["grid.mode"]="0";d["pageCount"]=(count+1).ToString();}));
                for(int i=0;i<Math.Min(100,count);i++)
                {
                    int number=i;
                    string name=_design.Text("page."+i+".name",T("Página ","Page ")+(i+1));
                    Tool("→  "+name,()=>{surface.SelectPage(number);DrawTools();});
                    if(key!="-" && number!=page) Tool(T("Mover a ","Move to ")+name,()=>MoveDesignCell(Array.IndexOf(keys,key),number*capacity,-1,false));
                    if(number!=page)Tool(T("Intercambiar con ","Swap with ")+name,()=>ChangeDesign(name,d=>{
                        var slots=keys.ToList();
                        while(slots.Count<capacity*(Math.Max(number,page)+1))slots.Add("-");
                        for(int j=0;j<capacity;j++)
                        {
                            int a=page*capacity+j,b=number*capacity+j;
                            if(!d.On("lock."+slots[a])&&!d.On("lock."+slots[b]))(slots[a],slots[b])=(slots[b],slots[a]);
                        }
                        d["layout"]=string.Join('\n',slots);
                        string other="page."+number+".";
                        d.CopyGroup(pageKey,_design,other); d.CopyGroup(other,_design,pageKey);
                    }));
                }
                break;
            case "tiles":
                if(key=="-")break;
                Number(prefix+"w","Ancho","Width",1,1,4); Number(prefix+"h","Alto","Height",1,1,4);
                Number(prefix+"radius","Redondeado","Corners",11,0,50);
                Number(prefix+"border","Borde","Border",3,0,12);
                Number(prefix+"shadow","Sombra","Shadow",10,0,32);
                Number(prefix+"logo","Logotipo","Logo",100,20,125,5);
                ColorTool(prefix+"fill",T("Color","Colour"),"254765");
                ColorTool(prefix+"frame",T("Marco","Frame"),"ffffff");
                ImageTool(prefix+"cover",T("Portada","Cover"));
                if(key.StartsWith('f'))
                {
                    Choice(prefix+"open","Apertura","Open", [T("Expandida","Inline"),T("Ventana","Window"),T("Completa","Full screen")]);
                    Number(prefix+"columns","Columnas interiores","Inner columns",2,1,4);
                    Choice(prefix+"animation","Animación","Animation",[T("Suave","Smooth"),T("Inmediata","Instant")]);
                }
                if(_advanced)
                {
                    ColorTool(prefix+"end",T("Degradado","Gradient"),"1d2537");
                    Toggle(prefix+"plain","Usar fondo personalizado","Use custom background");
                }
                if(_marked.Count>0)Tool(T("Aplicar a selección","Apply to selection"),()=>ChangeDesign(key,d=>{
                    foreach(var k in _marked)d.CopyGroup("tile."+k+".",_design,prefix);
                }));
                StyleTools(prefix);
                break;
            case "widgets":
                if(key.StartsWith("w-"))
                {
                    if(_design.Text("kind."+key)=="13")
                        Tool(T("Elegir carpeta","Choose folder"),()=>ShowFileBrowser("DesignDirectory",T("Carpeta","Folder"),
                            GetViewport().GuiGetFocusOwner(),FileBrowserMode.OpenFolder,[],null,null,path=>ChangeDesign(path,d=>d["directory."+key]=path)));
                    Field("text."+key,T("Texto","Text"));
                    ImageTool("image."+key,T("Imagen","Image"));
                    if(_design.Text("kind."+key)=="12")
                        foreach(var p in _database.Library.ListAll(profile.Id).Select(g=>g.Platform).Distinct())Tool(p,()=>ChangeDesign(p,d=>d["platform."+key]=p));
                    Tool(T("Quitar widget","Remove widget"),()=>ChangeDesign(key,d=>d["widgets"]=string.Join('\n',d.ListOf("widgets").Where(id=>"w"+id!=key))));
                }
                foreach(var (i,name) in WidgetLabels().Index())Tool("+  "+name,()=>AddWidget(i));
                foreach(var app in _database.Apps.List())Tool("+  "+app.Name,()=>AddWidget(-1,app.Id));
                break;
            case "grid":
                Choice("grid.mode","Navegación","Navigation",[T("Páginas","Pages"),"Horizontal","Vertical"],(int)prefs.Navigation);
                Choice("grid.size","Tamaño","Size",["XS","S","M","L","XL"],Array.IndexOf(GridTileSizes.Ordered,prefs.TileSize));
                Number("grid.gap","Separación","Spacing",17,2,45);
                Choice("grid.motion","Animación","Animation",[T("Suave","Smooth"),T("Instantánea","Instant"),T("Ampliar","Zoom")]);
                Toggle("grid.indicators","Indicadores","Indicators",prefs.Appearance.Indicators);
                ResetGroup("grid.");
                break;
            case "hero":
                Toggle("hero.full","Cuadrícula completa","Full grid",prefs.Appearance.Distribution==GridDistribution.Full);
                Number("hero.height","Altura","Height",prefs.Appearance.PresentationHeight,25,65);
                PositionTools("hero.details.",T("Información","Info"),4,16);
                PositionTools("hero.logo.","Logo",0,0);
                ResetGroup("hero.");
                break;
            case "background":
                Choice("bg.kind","Fondo","Background",[T("Color","Colour"),T("Degradado","Gradient"),T("Imagen","Image"),T("Juego","Game")],(int)prefs.Appearance.Background);
                ColorTool("bg.first",T("Principal","Primary"),prefs.Appearance.Color);
                ColorTool("bg.last",T("Secundario","Secondary"),prefs.Appearance.Color2);
                Toggle("bg.dots","Puntos","Dots",prefs.Appearance.Dots);
                ImageTool("bg.image",T("Imagen","Picture"));
                AutoPalette("bg.first","bg.last");
                ResetGroup("bg.");
                break;
        }
    }
}