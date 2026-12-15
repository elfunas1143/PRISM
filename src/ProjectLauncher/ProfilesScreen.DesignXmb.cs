using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private Func<ShelfRow?>? _designRow;
    private IReadOnlyList<ShelfRow> _designRows = [];
    private int _showScope;
    private static Texture2D? DesignImage(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || !File.Exists(path)
            || new FileInfo(path).Length>32_000_000 || Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".webp")) return null;
        using var image=Image.LoadFromFile(path);
        if(image==null || image.IsEmpty())return null;
        return ImageTexture.CreateFromImage(image);
    }
    private Color Tint(string key,string fallback) => Color.FromString(_design.Text(key),new Color(fallback));
    private void ColorTool(string key,string name,string fallback)
    {
        var row=new HBoxContainer();
        _toolList.AddChild(row);
        Tool(name,()=>ChangeDesign(name,d=>d.Remove(key)),row);
        var picker=new ColorPickerButton {Color=Tint(key,fallback),CustomMinimumSize=new Vector2(90,36),EditAlpha=true,AccessibilityName=name};
        row.AddChild(picker);
        TrackTool(picker);
        picker.ColorChanged+=color=>{
            if (_history==null) return;
            _history.Change(name,d=>d[key]=color.ToHtml());
            _design=_history.Current;
            _pendingPreview=()=>{ if(Designing)_interface?.ReturnToSelection()(); };
        };
        picker.Pressed+=()=>_colourOpen=true;
        picker.PickerCreated+=()=>{foreach(var colour in _recentColours)picker.GetPicker().AddPreset(colour);};
        picker.PopupClosed+=()=>{
            _colourOpen=false;
            if(!IsInstanceValid(picker))return;
            _recentColours.Remove(picker.Color);
            _recentColours.Insert(0,picker.Color);
            if(_recentColours.Count>12)_recentColours.RemoveAt(12);
            picker.GrabFocus();
        };
    }

    private void AutoPalette(string first,string second)
    {
        string name=T("Paleta de la portada","Cover palette");
        void Apply(Texture2D? texture)
        {
            if(texture==null) return;
            var p=PaletteOf(texture);
            ChangeDesign(name,d=>{ d[first]=ToColor(p.Accent,1).ToHtml(false);d[second]=ToColor(p.Deep,1).ToHtml(false); });
        }
        if(_interface?.SelectedGame() is {} game) Tool(name,()=>{using var cover=LoadPresentationArt(game.Id,ResourceKind.FrontCover);Apply(cover);});
        Tool(T("Paleta de una imagen…","Palette from image…"),()=>ShowFileBrowser("PaletteImage",name,GetViewport().GuiGetFocusOwner(),FileBrowserMode.OpenFile,
            [".jpg",".jpeg",".webp",".png"],null,null,p=>Apply(DesignImage(p))));
    }
    private void StyleTools(string prefix)
    {
        Tool(T("Copiar estilo","Copy style"),()=>{_copiedStyle.CopyGroup("",_design,prefix);DrawTools();});
        if(_copiedStyle.Count>0)Tool(T("Pegar estilo","Paste style"),()=>ChangeDesign(T("Estilo","Style"),d=>d.CopyGroup(prefix,_copiedStyle,"")));
        ResetGroup(prefix);
    }
    private void RowTools(ShelfRow row,GameEntry? game)
    {
        void Take(bool category)
        {
            _moveRow=category;
            _moveOrigin=_history!.Index;
            _onCanvas=true;
            _pendingPreview=PreviewDesign;
        }
        Tool(T("Mover · ","Move · ")+row.Name,()=>Take(true));
        if(game!=null)Tool(T("Mover · ","Move · ")+game.Title,()=>Take(false));
        void Move(string key,string name,IEnumerable<string> order,string id,int step) =>
            Tool(name,()=>ChangeDesign(name,d=>d.Shift(key,order,id,step)));
        foreach(int step in new[]{-1,1})
        {
            string arrow=step<0?"‹   ":"›   ";
            Move("rows",arrow+row.Name,_designRows.Select(r=>r.Key),row.Key,step);
            if(game!=null) Move("items."+row.Key,arrow+game.Title,row.Games.Select(g=>g.Id.ToString()),game.Id.ToString(),step);
        }
    }

    private IReadOnlyList<ShelfRow> DesignRows(IReadOnlyList<ShelfRow> rows,bool xmb)
    {
        var original=rows;
        if(xmb)
        {
            var games=rows.Where(r=>r.Key!=XmbMusicKey&&r.Key!=XmbVideosKey).SelectMany(r=>r.Games).Where(g=>g.Id>0).DistinctBy(g=>g.Id).ToDictionary(g=>g.Id.ToString());
            foreach(string id in _design.ListOf("custom").Distinct().Take(80))
                rows=[..rows,new ShelfRow(id,_design.Text("label."+id),null,
                    _design.ListOf("members."+id).Distinct().Where(games.ContainsKey).Select(k=>games[k]).ToArray())];
        }
        _designRows=_design.Ordered("rows",rows,r=>r.Key).Select(r=>r with
            { Games=_design.Ordered("items."+r.Key,r.Games,g=>g.Id.ToString()).ToArray() }).ToArray();
        var visible=_designRows.Where(r=>!_design.On("hidden."+r.Key)).ToArray();
        return visible.Length==0?original:visible;
    }

    private void PositionTools(string prefix,string name,int x,int y)
    {
        Number(prefix+"x",name+" X",name+" X",x,0,90,2);
        Number(prefix+"y",name+" Y",name+" Y",y,0,95,2);
        Number(prefix+"size",name+" · tamaño",name+" · size",100,25,200,5);
        Toggle(prefix+"hide","Ocultar "+name,"Hide "+name);
    }

    private void XmbTools(InterfaceContext c)
    {
        var row=_designRow?.Invoke();
        var game=c.SelectedGame();
        string category=row?.Key??"";
        switch(_section)
        {
            case "categories":
                if(row!=null)
                {
                    RowTools(row,game);
                    ImageTool("icon."+category,T("Icono de categoría","Category icon"));
                    if(game!=null)ImageTool("gameIcon."+game.Id,T("Icono de juego","Game icon"));
                    Toggle("hidden."+category,T("Ocultar ","Hide ")+row.Name,"Hide "+row.Name);
                }
                foreach(var hidden in _designRows.Where(r=>_design.On("hidden."+r.Key)))
                    Tool("+   "+hidden.Name,()=>ChangeDesign(hidden.Name,d=>d.Remove("hidden."+hidden.Key)));
                Field("",T("Nombre de categoría","Category name"),s=>_designName=s);
                Tool(T("Crear categoría","Create category"),()=>{
                    if(string.IsNullOrWhiteSpace(_designName))return;
                    string id="own-"+Guid.NewGuid().ToString("N");
                    ChangeDesign(_designName,d=>{d["custom"]=d.Text("custom")+"\n"+id;d["label."+id]=_designName;d["members."+id]=game?.Id.ToString()??"";});
                    _designName="";
                });
                foreach(var id in _design.ListOf("custom"))
                {
                    if(game!=null)
                    {
                        var ids=_design.ListOf("members."+id).ToList();
                        bool remove=ids.Contains(game.Id.ToString());
                        Tool((remove?"− ":"+ ")+_design.Text("label."+id),()=>ChangeDesign(game.Title,d=>{
                            if(remove)ids.Remove(game.Id.ToString());else ids.Add(game.Id.ToString());
                            d["members."+id]=string.Join('\n',ids);
                        }));
                    }
                    Tool(T("Eliminar categoría · ","Remove category · ")+_design.Text("label."+id),()=>ChangeDesign("×",d=>d["custom"]=string.Join('\n',d.ListOf("custom").Where(s=>s!=id))));
                }
                ResetGroup("hidden.");
                Tool(T("Restablecer orden","Reset order"),()=>ChangeDesign("↺",d=>{d.Remove("rows");d.ClearGroup("items.");}));
                break;
            case "bar":
                Number("bar.x","Eje X","Axis X",22,10,60);
                Number("bar.y","Eje Y","Axis Y",25,12,50);
                Number("bar.icons","Iconos","Icons",100,60,155,5);
                Number("bar.horizontal","Separación horizontal","Horizontal spacing",100,60,180,5);
                Number("bar.vertical","Separación vertical","Vertical spacing",100,70,180,5);
                Number("bar.speed","Velocidad","Speed",100,20,250,10);
                Number("bar.font","Texto","Text",100,70,150,5);
                Choice("bar.family","Fuente","Font",["M PLUS","Segoe UI","Georgia","Consolas"]);
                ColorTool("bar.text",T("Texto","Text"),"ffffff");
                ColorTool("bar.shadow",T("Sombra","Shadow"),"00000099");
                StyleTools("bar.");
                break;
            case "waves":
                string[] names=["PS3", "PS3 · 2006","PS3 Slim","PSP",T("Negro","Black"),T("Blanco","White"),T("Personalizado","Custom")];
                string[] wave=["5fc4e8","ccc4a7","9aafff","ffa75b","a8b2c4","cedffb","64decb"];
                string[] back=["0b1d2e","19150e","162141","512511","050608","a5b6c8","0b3736"];
                for(int i=0;i<names.Length;i++)
                {
                    int j=i;
                    Tool(names[i],()=>ChangeDesign(names[j],d=>{d["waves.tint"]=wave[j];d["waves.back"]=back[j];d["waves.count"]=(j==1?1:j==3?2:3).ToString();d["waves.density"]=j==1?"0":"100";}));
                }
                ColorTool("waves.tint",T("Ondas","Waves"),"5fc4e8");
                Number("waves.speed","Velocidad","Speed",100,0,300,10);
                Number("waves.count","Cantidad","Count",3,0,3);
                Number("waves.amplitude","Amplitud","Amplitude",100,0,300,10);
                Number("waves.width","Grosor","Thickness",100,10,250,10);
                Number("waves.alpha","Opacidad","Opacity",100,0,100,5);
                if(!_advanced)Tool(T("Más ajustes de partículas","More particle controls"),()=>{_advanced=true;DrawTools();});
                if(_advanced){
                Number("waves.density","Partículas","Particles",100,0,300,10);
                Number("waves.spark","Brillo","Brightness",100,0,300,10);
                Number("waves.radius","Tamaño","Size",100,20,300,10);
                Number("waves.drift","Velocidad de partículas","Particle speed",100,0,300,10);
                }
                StyleTools("waves.");
                break;
            case "background":
                ColorTool("waves.back",T("Fondo","Background"),"0b1d2e");
                ImageTool("bg.all",T("Imagen","Image"));
                ImageTool("bg."+category,T("Imagen de categoría","Category image"));
                ColorTool("bg.color."+category,T("Color de categoría","Category colour"),"0b1d2e");
                AutoPalette("waves.tint","waves.back");
                ResetGroup("bg.");
                break;
            case "clock":
                Toggle("clock.hide","Ocultar reloj","Hide clock");
                Toggle("clock.short","12 horas","12 hours");
                Toggle("clock.date","Fecha","Date",true);
                Number("clock.x","Reloj X","Clock X",60,0,63);
                Number("clock.y","Reloj Y","Clock Y",3,0,90);
                Number("clock.night","Brillo nocturno","Night brightness",100,10,150,5);
                Number("clock.day","Brillo diurno","Day brightness",100,10,150,5);
                ColorTool("clock.tint",T("Color nocturno","Night colour"),"495b98");
                if(_advanced)for(int m=1;m<=12;m++)ColorTool("clock.month"+m,new DateTime(2000,m,1).ToString("MMMM",System.Globalization.CultureInfo.GetCultureInfo(T("es","en"))),"5fc4e8");
                ResetGroup("clock.");
                break;
            case "show":
                string prefix=_showScope==1?"show."+category+".":_showScope==2&&game!=null?"show."+game.Id+".":"show.all.";
                Tool(new[]{T("General","Global"),row?.Name??"—",game?.Title??"—"}[_showScope],()=>{_showScope=(_showScope+1)%(game==null?2:3);DrawTools();});
                PositionTools(prefix+"logo.","Logo",62,8);
                PositionTools(prefix+"case.",T("Caja","Case"),60,34);
                PositionTools(prefix+"info.",T("Datos","Details"),58,79);
                Number(prefix+"angle","Inclinación","Tilt",0,-60,60,5);
                Number(prefix+"spin","Giro","Spin",100,0,250,10);
                Number(prefix+"delay","Espera (s)","Delay (s)",3,0,15);
                Number(prefix+"fade","Transición","Transition",50,0,200,10);
                Number(prefix+"image","Fondo","Background",55,0,100,5);
                Number(prefix+"blur","Desenfoque","Blur",0,0,10);
                StyleTools(prefix);
                break;
            case "visual":
                ColorTool("visual.tint",T("Color","Colour"),"5fc4e8");
                Number("visual.strength","Intensidad","Intensity",100,0,250,10);
                Number("visual.speed","Velocidad","Speed",100,0,250,10);
                ResetGroup("visual.");
                break;
        }
    }
}