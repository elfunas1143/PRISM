using Godot;
using ProjectLauncher.Core;
using System.Text.Json;

public partial class ProfilesScreen
{
    private InterfaceDesign _design = new();
    private DesignHistory? _history;
    private string _designPath = "", _section = "", _designMessage = "", _designName = "";
    private CanvasLayer? _tools;
    private double _holdEdit = -1;
    private bool _advanced, _comparing, _onCanvas, _leftTools, _captureEdit;
    private int _focusTool;
    private InterfaceDesign _copiedStyle = new();
    private readonly HashSet<string> _marked = [];
    private Action? _pendingPreview;
    private Action? _beforeEditing;
    private List<Control> _toolRoute = [];
    private bool _cleanPreview;
    private bool _freeCamera;
    private bool _customSide;
    private bool _colourOpen;
    private int _moveOrigin=-1;
    private bool _moveRow;
    private Vector3 _cameraOffset, _cameraAngles;
    private readonly List<Color> _recentColours=[];
    private bool EditScene => Designing && !_comparing && !_cleanPreview;
    private Container _toolList = null!;
    private bool Designing => _history != null;

    private void LoadDesign(long id, LauncherInterface type)
    {
        string path = InterfaceDesign.CurrentPath(_dataDirectory,id,type);
        if (_designPath == path) return;
        _designPath = path;
        _design = new();
        if (File.Exists(path)) TryDesign(() => _design = InterfaceDesign.Read(path));
    }

    private void TryDesign(Action operation)
    {
        try { operation(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            _designMessage = T("No se pudo leer o guardar el diseño.","Could not read or save design.");
            GD.Print(e.Message);
            if (Designing) DrawTools();
        }
    }

    private long EditKey => _design.Number("editKey",(int)Key.F4,1,int.MaxValue);
    private string EditHint => _lastInput == InputKind.Controller
        ? HintKey(ShortcutAction.ViewOptions) + "…" : LauncherInput.KeyName((Key)EditKey);

    private void BeginDesign()
    {
        if (Designing || FrontInterface() is not { } c || _windowLayer.Count > 0) return;
        _beforeEditing=c.ReturnToSelection();
        _history = new(_design);
        _marked.Clear();
        _designMessage = _section = _designName = "";
        _focusTool = 0;
        _customSide = _colourOpen = _leftTools = _cleanPreview = _freeCamera = false;
        _cameraOffset=_cameraAngles=Vector3.Zero;
        _designMessage="";
        _moveOrigin=-1;
        _objectId=_dragFolder="";
        _showScope=0;
        _advanced = _onCanvas = _comparing = false;
        _gridEditing = c.Type == LauncherInterface.Grid;
        _tools = new CanvasLayer { Name = "DesignTools", Layer = 15 };
        AddChild(_tools);
        PreviewDesign();
    }

    private void FinishDesign(bool save)
    {
        if (_history is null || _interface is null) return;
        var result = save ? _history.Current : _history.Entries[0].Data;
        if (save)
        {
            bool written = false;
            TryDesign(() => { result.Save(_designPath); written = true; });
            if (!written) return;
        }
        _pendingPreview = null;
        _design = result;
        _history = null;
        _tools!.Visible = false;
        _tools.QueueFree();
        _tools = null;
        _colourOpen = _onCanvas = _gridEditing = _captureEdit = _comparing = false;
        _marked.Clear();
        _freeCamera=false;
        var restore=_beforeEditing;
        _beforeEditing=null;
        if(restore!=null && (!save || _interface.Type==LauncherInterface.Grid))restore();
        else _interface.ReturnToSelection()();
    }

    private void PreviewDesign()
    {
        if (_history == null || _interface == null) return;
        _design = _comparing ? _history.Entries[0].Data : _history.Current;
        if(_interface.Surface is GridSurface g && g.SelectedSlot is int slot && _gridEditing)
            ShowGrid(_interface.Profile,slot:slot);
        else _interface.ReturnToSelection()();
        DrawTools();
    }

    private void ChangeDesign(string label, Action<InterfaceDesign> edit)
    {
        _history!.Change(label,edit);
        _design = _history.Current;
        _designMessage = "";
        _pendingPreview = PreviewDesign;
    }

    private void PollDesign(double delta)
    {
        if (_holdEdit >= 0 && (_holdEdit += delta) >= 0.55)
        {
            _holdEdit = -1;
            BeginDesign();
        }
        var pending = _pendingPreview;
        _pendingPreview = null;
        pending?.Invoke();
    }

    private bool DesignInput(InputEvent input)
    {
        if (_colourOpen || _windowLayer.Count > 0 || FrontInterface() is not { } c || MiniPlayerFocused) { _holdEdit = -1; return false; }
        if (_cleanPreview)
        {
            if(input is InputEventKey {Pressed:true} or InputEventJoypadButton {Pressed:true} or InputEventMouseButton {Pressed:true})
            {
                _cleanPreview=false; _pendingPreview=PreviewDesign;
            }
            return true;
        }
        if (_freeCamera && (input.IsActionPressed("ui_cancel") || input.IsActionPressed("ui_accept") || input.IsActionPressed("launcher_view_options")
            || input is InputEventKey {Pressed:true,Keycode:Key.F4}))
        {
            _freeCamera=false;
            _onCanvas=false;
            _pendingPreview=PreviewDesign;
            return true;
        }
        if(_moveOrigin>=0 && _onCanvas && _designRow?.Invoke() is {} currentRow)
        {
            if(input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel"))
            {
                if(input.IsActionPressed("ui_cancel"))_history!.Select(_moveOrigin);
                _moveOrigin=-1;
                _onCanvas=false;
                _pendingPreview=PreviewDesign;
                return true;
            }
            bool horizontal=c.Type==LauncherInterface.Xmb?_moveRow:!_moveRow;
            int direction=input.IsActionPressed(horizontal?"ui_left":"ui_up",true)?-1:
                input.IsActionPressed(horizontal?"ui_right":"ui_down",true)?1:0;
            if(input is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.WheelDown or MouseButton.WheelUp} wheel)
                direction=wheel.ButtonIndex==MouseButton.WheelDown?1:-1;
            if(direction!=0)
            {
                if(_moveRow)ChangeDesign(currentRow.Name,d=>d.Shift("rows",_designRows.Select(r=>r.Key),currentRow.Key,direction));
                else if(c.SelectedGame() is {} game)ChangeDesign(game.Title,d=>d.Shift("items."+currentRow.Key,currentRow.Games.Select(g=>g.Id.ToString()),game.Id.ToString(),direction));
            }
            if(input is InputEventMouseButton {Pressed:true} && _hintBar.GetGlobalRect().HasPoint(GetViewport().GetMousePosition()))return false;
            if(input is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left})
            {
                _moveOrigin=-1;
                _onCanvas=false;
                _pendingPreview=PreviewDesign;
            }
            return true;
        }
        if (_captureEdit && input is InputEventKey {Pressed:true, Echo:false} next)
        {
            _captureEdit = false;
            if (LauncherInput.ShortcutKey(next) is long key && !ControlShortcuts.KeyReserved(key)
                && !LauncherInput.Shortcuts.Values.Any(v => v.Key == key))
                ChangeDesign(T("Atajo","Shortcut"), d => d["editKey"] = key.ToString());
            else { _designMessage = T("Atajo reservado","Reserved shortcut"); DrawTools(); }
            return true;
        }
        if (input is InputEventJoypadButton pad && pad.ButtonIndex == LauncherInput.Button(ShortcutAction.ViewOptions))
        {
            if (!Designing)
            {
                if (pad.Pressed) _holdEdit = 0;
                else if (_holdEdit >= 0) { _holdEdit = -1; _viewOptions?.Invoke(GetViewport().GuiGetFocusOwner()); }
                return true;
            }
            if (pad.Pressed) { _onCanvas = !_onCanvas; DrawTools(); }
            return true;
        }
        if (input is InputEventKey { Pressed:true, Echo:false } press && LauncherInput.ShortcutKey(press) == EditKey
            && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            if (!Designing) BeginDesign();
            else { _onCanvas = !_onCanvas; DrawTools(); }
            return true;
        }
        if (!Designing) return false;
        if (input.IsActionPressed("ui_cancel"))
        {
            if (_comparing){_comparing=false;_pendingPreview=PreviewDesign;return true;}
            if (_onCanvas && c.Surface is GridSurface grid && grid.CancelHold()) return true;
            _captureEdit = _comparing = false;
            if (_onCanvas) _onCanvas = false;
            else if (_section.Length > 0) _section = "";
            else _section = "save";
            _focusTool = 0;
            _pendingPreview = PreviewDesign;
            return true;
        }
        if (GetViewport().GuiGetFocusOwner() is LineEdit && !_onCanvas) return false;
        if (input.IsActionPressed("launcher_inspect") || _comparing && input.IsActionReleased("launcher_inspect"))
        {
            _comparing = input.IsActionPressed("launcher_inspect");
            _pendingPreview = PreviewDesign;
            return true;
        }
        if (input.IsActionPressed("launcher_view_options")) { _onCanvas = !_onCanvas; DrawTools(); return true; }
        if (input is InputEventKey {Pressed:true,CtrlPressed:true} k && (k.Keycode is Key.Z or Key.Y))
        {
            HistoryStep(k.Keycode == Key.Z ? -1 : 1);
            return true;
        }
        if (!_onCanvas && input.IsActionPressed("launcher_music")) return true;
        if (_onCanvas && c.Surface is GridSurface selectedGrid && input.IsActionPressed("launcher_music"))
        {
            if(GridKey!="-" && !_marked.Add(GridKey))_marked.Remove(GridKey);
            selectedGrid.RefreshAll();
            return true;
        }
        if (_comparing) return input is not InputEventMouse;
        if (_onCanvas && c.Type != LauncherInterface.Grid && input.IsActionPressed("ui_accept"))
        { _onCanvas = false; DrawTools(); return true; }
        if (!_onCanvas && input is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left} && _tools!.GetChildCount()>0
            && !_tools.GetChild<Control>(0).GetGlobalRect().HasPoint(GetViewport().GetMousePosition()))
        {
            if (_hintBar.GetGlobalRect().HasPoint(GetViewport().GetMousePosition()))return false;
            if(c.Surface.GetGlobalRect().HasPoint(GetViewport().GetMousePosition()))
            {
                _onCanvas=true;
                DrawTools();
                return false;
            }
            return true;
        }
        return false;
    }

    private void HistoryStep(int step)
    {
        _history!.Select(_history.Index+step);
        _pendingPreview = PreviewDesign;
    }

    private void DrawTools()
    {
        if (_tools == null || _history == null || _interface is not { } c) return;
        foreach (var old in _tools.GetChildren()) { _tools.RemoveChild(old); old.QueueFree(); }
        _toolRoute = [];
        RefreshInputHints();
        if (_onCanvas || _comparing || _cleanPreview)
        {
            RestoreFocus(c.Surface);
            return;
        }
        var panel = new PanelContainer {Name="Editor"};
        _tools.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(_leftTools ? LayoutPreset.LeftWide : LayoutPreset.RightWide);
        var viewport=GetViewportRect().Size;
        bool bar=_section.Length==0 && viewport.X>=960 && viewport.Y>=580;
        float width = Math.Clamp(viewport.X-32,80,404);
        panel.OffsetLeft = _leftTools ? 16 : -width-16;
        panel.OffsetRight = _leftTools ? width+16 : -16;
        panel.OffsetTop = 24;
        panel.OffsetBottom = -68;
        if(bar)
        {
            float margin=Math.Max(26,(viewport.X-1440)/2);
            panel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
            panel.OffsetLeft=margin;panel.OffsetRight=-margin;
            panel.OffsetTop=-399;panel.OffsetBottom=-62;
        }
        var accent = new Color(c.Type switch {LauncherInterface.Grid=>"63e7d3",LauncherInterface.Shelf=>"ffd08a",_=>"98d8ff"});
        var style = new StyleBoxFlat { BgColor = new Color(c.Type switch {LauncherInterface.Grid=>"112336f5",LauncherInterface.Shelf=>"261f1cf2",_=>"081628df"}),
            BorderColor=accent,BorderWidthTop=3 };
        style.SetCornerRadiusAll(c.Type == LauncherInterface.Xmb ? 4 : 18);
        style.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel",style);
        var stack = new VBoxContainer();
        panel.AddChild(stack);
        stack.AddThemeConstantOverride("separation",10);
        var title = new Label {Text=T("Editar  ·  ","Edit  ·  ")+InterfaceName(c.Type)};
        title.AddThemeFontSizeOverride("font_size",23);
        title.AddThemeColorOverride("font_color",accent);
        stack.AddChild(title);
        if(_section.Length>0)
        {
            var target=c.SelectedGame()?.Title;
            if(c.Type==LauncherInterface.Grid && GridKey!="-" && c.Surface is GridSurface grid && grid.SelectedSlot is int sel)target=_designCells.ElementAtOrDefault(sel)?.Title;
            if(!string.IsNullOrEmpty(target))stack.AddChild(new Label {Text=target,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis,Modulate=new Color("d3deed")});
        }
        var scroll = new ScrollContainer {SizeFlagsVertical=SizeFlags.ExpandFill, FollowFocus=true, HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};
        stack.AddChild(scroll);
        _toolList = bar?new GridContainer {Columns=viewport.X>1260?5:4,SizeFlagsHorizontal=SizeFlags.ExpandFill}
            :new VBoxContainer {SizeFlagsHorizontal=SizeFlags.ExpandFill};
        scroll.AddChild(_toolList);
        _toolList.AddThemeConstantOverride("separation",5);
        void Tab(string id,string es,string en) => Tool(T(es,en)+(id==""?"":"    ›"),()=> {
            _section=id; _focusTool=0;
            _designMessage="";
            if(c.Type==LauncherInterface.Xmb && !_customSide)_leftTools=id is "show" or "clock";
            if(c.Type==LauncherInterface.Shelf || id=="show")_pendingPreview=PreviewDesign;
            DrawTools(); });
        if (_section != "") Tab("", "‹  Herramientas","‹  Tools");
        if (_section == "")
        {
            Tool(T("Seleccionar en la escena","Select in scene")+"    "+EditHint,()=>{_onCanvas=true; DrawTools();});
            if (c.Type == LauncherInterface.Grid)
            {
                Tab("organize","Organizar","Organize"); Tab("pages","Páginas","Pages"); Tab("tiles","Iconos y carpetas","Icons and folders");
                Tab("widgets","Widgets y separadores","Widgets and dividers"); Tab("grid","Distribución","Layout"); Tab("hero","Presentación","Presentation");
            }
            if (c.Type == LauncherInterface.Xmb)
            {
                Tab("categories","Categorías y juegos","Categories and games"); Tab("bar","Iconos y textos","Icons and text");
                Tab("waves","Tema y ondas","Theme and waves"); Tab("clock","Reloj y calendario","Clock and calendar");
                Tab("show","Presentación","Presentation"); Tab("visual","Visualizadores","Visualizers");
            }
            if (c.Type == LauncherInterface.Shelf)
            {
                Tab("books","Organizar","Organize"); Tab("case","Librero y placas","Bookcase and plaques"); Tab("light","Iluminación","Lighting");
                Tab("objects","Decoración","Decorations"); Tab("camera","Cámara","Camera"); Tab("media","Televisor y vinilos","TV and records");
            }
            Tab("background", c.Type == LauncherInterface.Shelf ? "Habitación" : "Fondo", c.Type == LauncherInterface.Shelf ? "Room" : "Background");
            Tab("files","Mis diseños","My designs"); Tab("history","Historial","History");
            Tool(_advanced?T("Ver opciones básicas","Show basic options"):T("Ver opciones avanzadas","Show advanced options"),()=>{_advanced=!_advanced;DrawTools();});
            Tool(_leftTools?T("Panel a la derecha","Panel on right"):T("Panel a la izquierda","Panel on left"),()=>{_customSide=true;_leftTools=!_leftTools;DrawTools();});
            Tool(T("Cambiar tecla","Change key")+"    "+LauncherInput.KeyName((Key)EditKey),()=>{_captureEdit=true;_designMessage=T("Pulsa una tecla","Press a key");DrawTools();});
        }
        else if (_section=="files") DesignFiles();
        else if (_section=="history")
        {
            for(int i=_history.Entries.Count-1;i>=0;i--)
            {
                int at=i;
                Tool((i==_history.Index?"•  ":"")+ (i==0?T("Antes de editar","Before editing"):_history.Entries[i].Name),()=>{_history.Select(at);_pendingPreview=PreviewDesign;});
            }
        }
        else if (_section!="save")
        {
            if (c.Type==LauncherInterface.Grid) GridTools(c);
            if (c.Type==LauncherInterface.Xmb) XmbTools(c);
            if (c.Type==LauncherInterface.Shelf) ShelfTools(c);
        }
        _toolList=stack;
        if (_designMessage.Length>0) stack.AddChild(new Label { Text=_designMessage, AutowrapMode=TextServer.AutowrapMode.WordSmart });
        var row = new HBoxContainer();
        stack.AddChild(row);
        Tool(T("Deshacer","Undo"),()=>HistoryStep(-1),row);
        Tool(T("Rehacer","Redo"),()=>HistoryStep(1),row);
        Tool(T("Vista limpia","Preview"),()=>{_cleanPreview=true;_pendingPreview=PreviewDesign;},row);
        var end = new HBoxContainer();
        stack.AddChild(end);
        var saveButton=Tool(T("Guardar","Save"),()=>FinishDesign(true),end);
        var saveStyle=new StyleBoxFlat {BgColor=accent.Darkened(0.64f)};
        saveStyle.SetCornerRadiusAll(8);
        saveButton.AddThemeStyleboxOverride("normal",saveStyle);
        Tool(T("Descartar","Discard"),()=>FinishDesign(false),end);
        if(!bar)
        {
            int contentHeight=215+_toolRoute.Count*42;
            panel.OffsetTop=Math.Max(24,viewport.Y-68-contentHeight);
        }
        SetFocusCycle(_toolRoute);
        _toolRoute[Math.Clamp(_focusTool,0,_toolRoute.Count-1)].GrabFocus();
        if((_section is "hero" or "show") && _advanced)
        {
            var guides=new Control {MouseFilter=MouseFilterEnum.Ignore};
            _tools.AddChild(guides);
            guides.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            guides.Draw+=()=>{
                for(int i=1;i<4;i++)
                {
                    var q=guides.Size*(i*0.25f);
                    guides.DrawLine(new(q.X,0),new(q.X,guides.Size.Y),new Color(1,1,1,0.32f));
                    guides.DrawLine(new(0,q.Y),new(guides.Size.X,q.Y),new Color(1,1,1,0.32f));
                }
            };
        }
    }

    private Button Tool(string label,Action run,Container? row=null)
    {
        var b = new Button { Text=label, Flat=row==null, ClipText=true, TooltipText=label,
            CustomMinimumSize=new Vector2(0,37), SizeFlagsHorizontal=SizeFlags.ExpandFill,
            Alignment=row==null?HorizontalAlignment.Left:HorizontalAlignment.Center };
        var active=new StyleBoxFlat {BgColor=new Color("ffffff26"),BorderWidthLeft=3,BorderColor=new Color("a7e8ff")};
        active.SetCornerRadiusAll(6);
        b.AddThemeStyleboxOverride("focus",active);
        if(_toolList is GridContainer && row==null)
        {
            b.Flat=false;
            var dark=new StyleBoxFlat {BgColor=new Color("ffffff0e")};
            dark.SetCornerRadiusAll(6); dark.ContentMarginLeft=10;
            b.AddThemeStyleboxOverride("normal",dark);
        }
        (row??_toolList).AddChild(b);
        b.Pressed+=run;
        TrackTool(b);
        return b;
    }

    private void TrackTool(Control control)
    {
        int index=_toolRoute.Count;
        _toolRoute.Add(control);
        control.FocusEntered+=()=>_focusTool=index;
    }

    private void Number(string key,string es,string en,int value,int min,int max,int step=1)
    {
        var row=new HBoxContainer();
        _toolList.AddChild(row);
        string name=T(es,en);
        int n=_design.Number(key,value,min,max);
        void Adjust(int amount)=>ChangeDesign(name,d=>d[key]=Math.Clamp(n+amount,min,max).ToString());
        var label=Tool(name+"   "+n,()=>ChangeDesign(name,d=>d.Remove(key)),row);
        label.SizeFlagsStretchRatio=5;
        label.TooltipText=T("Restablecer ","Reset ")+name;
        Tool("−",()=>Adjust(-step),row);
        Tool("+",()=>Adjust(step),row);
    }
    private void Toggle(string key,string es,string en,bool initial=false)
    {
        string name=T(es,en);
        Tool((_design.On(key,initial)?"●   ":"○   ")+name,()=>ChangeDesign(name,d=>d[key]=d.On(key,initial)?"0":"1"));
    }
    private void Choice(string key,string es,string en,string[] options,int initial=0)
    {
        int index=_design.Number(key,initial,0,options.Length-1);
        string name=T(es,en);
        Tool(name+"    ·    "+options[index],()=>ChangeDesign(name,d=>d[key]=((index+1)%options.Length).ToString()));
    }
    private void Field(string key,string caption,Action<string>? changed=null)
    {
        var input=new LineEdit {PlaceholderText=caption,Text=changed==null?_design.Text(key):_designName,CustomMinimumSize=new Vector2(0,38),AccessibilityName=caption};
        _toolList.AddChild(input);
        TrackTool(input);
        Tool(T("Teclado","Keyboard"),()=>OpenKeyboard(input,input));
        input.TextChanged+=text=>{if(changed!=null)changed(text);};
        input.TextSubmitted+=text=>{if(changed==null)ChangeDesign(caption,d=>d[key]=text);else changed(text);};
        if(changed==null)Tool(T("Aplicar ","Apply ")+caption,()=>ChangeDesign(caption,d=>d[key]=input.Text));
    }
    private void ImageTool(string key,string caption)
    {
        Tool(caption,()=>ShowFileBrowser("DesignImage",caption,GetViewport().GuiGetFocusOwner(),FileBrowserMode.OpenFile,
            [".png",".jpg",".jpeg",".webp"],null,null,path=>ChangeDesign(caption,d=>{d[key]=path;if(key=="bg.image")d["bg.kind"]="2";})));
        if (_design.ContainsKey(key)) Tool("×   "+Path.GetFileName(_design[key]),()=>ChangeDesign(caption,d=>d.Remove(key)));
    }

    private void ResetGroup(string prefix)
    {
        string name=T("Restablecer sección","Reset section");
        Tool(name,()=>ChangeDesign(name,d=>d.ClearGroup(prefix)));
    }

    private void DesignFiles()
    {
        string dir=Path.Combine(Path.GetDirectoryName(_designPath)!,"saved");
        Field("",T("Nombre de la copia","Copy name"),s=>_designName=s);
        Tool(T("Guardar copia","Save copy"),()=>TryDesign(()=>{
            string name=_designName.Trim();
            if (name.Length==0 || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0) throw new ArgumentException();
            string path=Path.Combine(dir,name+".json");
            if(File.Exists(path)) throw new IOException();
            _design.Save(path);
            _designName="";
            DrawTools();
        }));
        void Load(string path)=>TryDesign(()=>{
            var loaded=InterfaceDesign.Read(path);
            ChangeDesign(Path.GetFileName(path),d=>d.CopyGroup("",loaded,""));
        });
        Tool(T("Importar…","Import…"),()=>ShowFileBrowser("ImportDesign",T("Importar","Import"),GetViewport().GuiGetFocusOwner(),FileBrowserMode.OpenFile,[".json"],dir,null,Load));
        Tool(T("Exportar…","Export…"),()=>ShowFileBrowser("ExportDesign",T("Exportar","Export"),GetViewport().GuiGetFocusOwner(),FileBrowserMode.SaveFile,[".json"],dir,"design.json",p=>TryDesign(()=>_design.Save(p))));
        if(Directory.Exists(dir))
            foreach(string path in Directory.EnumerateFiles(dir,"*.json").Order())Tool(Path.GetFileNameWithoutExtension(path),()=>Load(path));
    }
}