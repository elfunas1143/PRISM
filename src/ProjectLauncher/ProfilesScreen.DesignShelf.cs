using Godot;
using ProjectLauncher.Core;

public partial class ProfilesScreen
{
    private string _objectId="";
    private string[] DecorNames()=>[T("Consola","Console"),T("Mando","Controller"),T("Figura","Figure"),T("Planta","Plant"),T("Lámpara","Lamp"),
        T("Libros","Books"),T("Auriculares","Headphones"),T("Altavoz","Speaker"),T("Póster","Poster"),T("Letrero","Neon sign"),T("Reloj","Clock"),
        T("Edición coleccionista","Collector's box"),T("Alfombra","Rug"),T("Sujetalibros","Bookend"),T("Separador","Divider")];

    private void ShelfTools(InterfaceContext c)
    {
        var row=_designRow?.Invoke();
        var game=c.SelectedGame();
        var shelf=_database.Shelves.GetPreferences(c.Profile.Id);
        void MaterialTool(string key,string name,string initial)
        {
            ColorTool(key,name,initial);
            if(!_advanced)return;
            Choice(key+".finish",name,name,[T("Mate","Matte"),T("Metal","Metal"),T("Laca","Lacquer"),T("Madera","Wood")]);
            ImageTool(key+".image",name+" · "+T("Textura","Texture"));
        }
        switch(_section)
        {
            case "books":
                if(row==null)break;
                RowTools(row,game);
                if(game!=null)Choice("pose."+game.Id,"Exposición","Display",[T("Lomo","Spine"),T("Portada","Front"),T("Apilado","Stacked")]);
                ResetGroup("pose.");
                break;
            case "case":
                Number("case.extra","Estantes extra","Extra shelves",0,0,12);
                Number("case.width","Ancho mínimo (mm)","Min. width (mm)",800,800,5000,100);
                Number("case.clearance","Altura libre (mm)","Clearance (mm)",35,10,250,5);
                Number("case.board","Grosor (mm)","Thickness (mm)",22,12,60,2);
                Number("case.gap","Separación (mm)","Spacing (mm)",2,0,50,2);
                MaterialTool("case.side",T("Laterales","Sides"),shelf.Furniture.Color);
                MaterialTool("case.boardColor",T("Baldas","Shelves"),shelf.Furniture.Color);
                MaterialTool("case.panel",T("Trasera","Back panel"),"312018");
                MaterialTool("case.plate",T("Placas","Plaques"),"d9b467");
                Number("case.plateScale","Altura de placa","Plate height",100,70,160,10);
                Choice("case.font","Fuente","Font",[T("Original","Original"),"Georgia","Segoe UI","Consolas"]);
                if(row!=null)ImageTool("case.logo."+row.Key,T("Logotipo del estante","Shelf logo"));
                StyleTools("case.");
                break;
            case "background":
                MaterialTool("room.walls",T("Paredes","Walls"),shelf.Walls.Color);
                MaterialTool("room.floor",T("Suelo","Floor"),shelf.Floor.Color);
                MaterialTool("room.rug",T("Alfombra","Rug"),shelf.Rug.Color);
                MaterialTool("room.trim",T("Molduras","Trim"),shelf.Trim.Color);
                MaterialTool("room.ceiling",T("Techo","Ceiling"),"e8e2d6");
                AutoPalette("room.walls","room.trim");
                StyleTools("room.");
                break;
            case "light":
                Number("light.main","Intensidad","Intensity",(int)(shelf.LightIntensity*100),20,200,10);
                Number("light.temperature","Temperatura (K)","Temperature (K)",shelf.LightTemperature,2700,6500,100);
                Toggle("light.shadows","Sombras","Shadows",shelf.Shadows);
                Toggle("light.led","Tiras LED","LED strips");
                ColorTool("light.color","LED","ffcc8a");
                Number("light.energy","Potencia LED","LED power",100,0,300,10);
                foreach(var (key,name) in new[]{("tv","TV"),("rack",T("Librero","Shelf")),("deck",T("Vinilos","Records"))})
                {
                    Number("light."+key,name,name,0,0,300,10);
                    ColorTool("light."+key+"Color",name,"ffe4c4");
                }
                StyleTools("light.");
                break;
            case "camera":
                Number("camera.distance","Distancia","Distance",100,50,220,5);
                Number("camera.x","Horizontal","Horizontal",0,-250,250,5);
                Number("camera.y","Altura","Height",0,-150,150,5);
                Number("camera.tilt","Inclinación","Tilt",0,-75,75,5);
                Number("camera.pan","Giro","Rotation",0,-90,90,5);
                Tool(T("Explorar habitación","Explore room"),()=>{_freeCamera=_onCanvas=true;_cameraAngles=_cameraOffset=Vector3.Zero;_pendingPreview=PreviewDesign;});
                ResetGroup("camera.");
                break;
            case "media":
                Choice("media.tv","Televisor","TV",["OLED","LCD","CRT 4:3",T("CRT con mueble","Cabinet CRT"),"CRT 16:9"],(int)_database.GetVideoPreferences(c.Profile.Id).Television);
                Choice("media.deck","Tornamesa","Turntable",[T("Clásica","Classic"),"DJ","Retro"],(int)_database.Music.GetPreferences(c.Profile.Id).Turntable);
                MaterialTool("media.stand",T("Mueble de TV","TV stand"),"5c3d24");
                MaterialTool("media.cabinet",T("Mueble de vinilos","Record cabinet"),"2f2a26");
                ResetGroup("media.");
                break;
            case "objects":
                var names=DecorNames();
                string prefix="object."+_objectId+".";
                void Add(int kind,bool duplicate)
                {
                    string id=Guid.NewGuid().ToString("N");
                    ChangeDesign(names[kind],d=>{
                        d["objects"]=d.Text("objects")+"\n"+id;
                        string p="object."+id+".";
                        if(duplicate)d.CopyGroup(p,_design,prefix);
                        d[p+"kind"]=kind.ToString();
                        d[p+"surface"]=duplicate?d.Text(p+"surface"):(kind is 8 or 9 or 10?"1":kind==12?"2":"0");
                        if(duplicate)d[p+"x"]=Math.Min(100,d.Number(p+"x",50)+10).ToString();
                    });
                    _objectId=id;_focusTool=1;
                }
                if(_design.ContainsKey(prefix+"kind"))
                {
                    int kind=_design.Number(prefix+"kind",0,0,names.Length-1);
                    if(!_design.On(prefix+"locked"))Tool(T("Colocar en la escena","Place in scene"),()=>{_onCanvas=true;_pendingPreview=PreviewDesign;});
                    Toggle(prefix+"locked","Bloquear · "+names[kind],"Lock · "+names[kind]);
                    if(!_design.On(prefix+"locked"))
                    {
                        Choice(prefix+"surface","Superficie","Surface",[T("Estante","Shelf"),T("Pared","Wall"),T("Suelo","Floor"),"TV",T("Vinilos","Records")]);
                        Number(prefix+"row","Estante","Shelf",1,1,Math.Max(1,_designRows.Count));
                        Number(prefix+"x","Horizontal","Horizontal",50,0,100,2);
                        Number(prefix+"y","Altura","Height",0,0,200,2);
                        Number(prefix+"z","Profundidad","Depth",50,0,100,2);
                        Number(prefix+"size","Escala","Scale",100,10,300,10);
                        Number(prefix+"rotation","Giro","Rotation",0,-180,180,5);
                        Number(prefix+"tilt","Inclinación","Tilt",0,-90,90,5);
                        MaterialTool(prefix+"colour",T("Material","Material"),"c8844d");
                        if(kind is 8 or 11)ImageTool(prefix+"art",T("Imagen","Picture"));
                        if(kind is 9 or 14)Field(prefix+"label",T("Texto","Text"));
                        Tool(T("Centrar y apoyar","Centre and align"),()=>ChangeDesign(names[kind],d=>{d[prefix+"x"]="50";d[prefix+"y"]="0";d[prefix+"z"]="50";}));
                        Tool(T("Eliminar","Delete"),()=>ChangeDesign(names[kind],d=>{d.ClearGroup(prefix);d["objects"]=string.Join('\n',d.ListOf("objects").Where(id=>id!=_objectId));}));
                    }
                    Tool(T("Duplicar","Duplicate"),()=>Add(kind,true));
                }
                foreach(var (i,id) in _design.ListOf("objects").Index())
                    Tool((i+1)+"  ·  "+names[_design.Number("object."+id+".kind",0,0,names.Length-1)],()=>{_objectId=id;_focusTool=1;DrawTools();});
                foreach(var (i,name) in names.Index())Tool("+  "+name,()=>Add(i,false));
                break;
        }
    }

    private StandardMaterial3D DesignMaterial(string prefix,string colour)
    {
        int finish=_design.Number(prefix+".finish",0,0,3);
        return new StandardMaterial3D {AlbedoColor=Tint(prefix,colour),Metallic=finish==1?0.75f:0,Roughness=finish is 1 or 2?0.22f:0.8f,
            AlbedoTexture=DesignImage(_design.Text(prefix+".image"))??(finish==3?ShelfPatternTexture(ShelfPattern.Grain):null)};
    }
    private void DressRoom(Node3D room,ShelfRoomFrame frame,Func<int,float> rest,int rows,float board,bool highContrast)
    {
        var materials=new Dictionary<string,StandardMaterial3D>();
        foreach(var mesh in FindChildrenIn<MeshInstance3D>(room))
        {
            string name=mesh.Name.ToString();
            string key=name switch {
                "ShelfBackWall" or "ShelfLeftWall" or "ShelfRightWall"=>"room.walls","ShelfFloor"=>"room.floor","ShelfCeiling"=>"room.ceiling",
                "ShelfLeftSide" or "ShelfRightSide"=>"case.side","ShelfBackPanel"=>"case.panel","ShelfWainscot" or "ShelfChairRail" or "ShelfSkirting"=>"room.trim",
                _ when name.StartsWith("ShelfBoard") || name=="ShelfTop"=>"case.boardColor",
                _ when name.StartsWith("ShelfName")=>"case.plate",_ when name.Contains("Rug")=>"room.rug",_=>""};
            if(key=="")continue;
            if(key=="case.boardColor")mesh.Scale=new Vector3(1,board/ShelfBoard,1);
            if(key=="case.plate")
            {
                mesh.Scale=new Vector3(1,_design.Scale("case.plateScale"),1);
                int font=_design.Number("case.font",0,0,3);
                if(font!=0 && mesh.GetNodeOrNull<Label3D>("ShelfPlaqueText") is {} text)
                    text.Font=new SystemFont { FontNames=[new[]{"","Georgia","Segoe UI","Consolas"}[font]] };
            }
            if(highContrast)continue;
            if(!_design.ContainsKey(key)&&!_design.ContainsKey(key+".image")&&!_design.ContainsKey(key+".finish"))continue;
            if(!materials.TryGetValue(key,out var mat))materials[key]=mat=DesignMaterial(key,"ffffff");
            mesh.MaterialOverride=mat;
        }
        if(!highContrast)foreach(var (key,x) in new[]{("tv",-ShelfTvZone),("rack",frame.Width/2),("deck",frame.Width+5)})
            if(_design.Number("light."+key,0)>0)room.AddChild(new OmniLight3D {Position=new Vector3(x,8,5),LightColor=Tint("light."+key+"Color","ffe4c4"),
                LightEnergy=_design.Scale("light."+key,0),OmniRange=17});
        if(_design.On("light.led"))
        {
            var colour=highContrast?Colors.White:Tint("light.color","ffcc8a");
            var led=new StandardMaterial3D {EmissionEnabled=true,Emission=colour,EmissionEnergyMultiplier=_design.Scale("light.energy")*2,AlbedoColor=colour};
            for(int i=0;i<rows;i++)
            {
                var p=new Vector3(frame.Width/2,(i==0?frame.Top:rest(i-1))-board-0.05f,frame.Front-0.08f);
                ShelfBox(room,"LED"+i,new Vector3(frame.Width,0.08f,0.08f),p,led);
                if(i<8 && !highContrast)room.AddChild(new OmniLight3D {Position=p,LightColor=colour,LightEnergy=_design.Scale("light.energy"),OmniRange=5});
            }
        }
        foreach(string id in _design.ListOf("objects").Distinct().Take(128))
        {
            string p="object."+id+".";
            float u=_design.Scale(p+"x",50),v=_design.Scale(p+"z",50),lift=_design.Number(p+"y",0,0,200)/10f;
            int row=_design.Number(p+"row",1,1,Math.Max(1,rows))-1;
            int place=_design.Number(p+"surface",0,0,4);
            var point=place switch {
                1=>new Vector3(Mathf.Lerp(frame.Left,frame.Right,u),lift+frame.Top*0.75f,frame.Back+0.2f),
                2=>new Vector3(Mathf.Lerp(frame.Left,frame.Right,u),lift,frame.Front+v*12),
                3=>new Vector3(-ShelfTvZone+(u-0.5f)*7,lift+4,frame.Back+v*4),
                4=>new Vector3(frame.Width+1+u*8,lift+9,frame.Back+v*4),
                _=>new Vector3(u*frame.Width,rest(row)+lift,(v-0.5f)*frame.Depth)};
            var node=new Node3D {Name="Decor"+id,Position=point,Scale=Vector3.One*Math.Max(0.1f,_design.Scale(p+"size")),
                RotationDegrees=new Vector3(_design.Number(p+"tilt",0,-90,90),_design.Number(p+"rotation",0,-180,180),0)};
            room.AddChild(node);
            DecorModel(node,p,_design.Number(p+"kind",0,0,14));
        }
    }

    private void DecorModel(Node3D parent,string p,int kind)
    {
        var main=DesignMaterial(p+"colour","c8844d");
        var dark=PhysicalMaterial(new Color("181e25"),false,0.45f);
        var pale=PhysicalMaterial(new Color("e9e3cf"),false,0.5f);
        void Box(float x,float y,float z,float w,float h,float d,Material? mat=null)=>ShelfBox(parent,"Part",new Vector3(w,h,d),new Vector3(x,y,z),mat??main);
        void Ball(float x,float y,float z,float w,float h,float d,Material? mat=null)=>parent.AddChild(new MeshInstance3D{Mesh=new SphereMesh(),
            Scale=new Vector3(w,h,d),Position=new Vector3(x,y,z),MaterialOverride=mat??main});
        void Label(string text,float y,float z)=>parent.AddChild(new Label3D{Text=text,Position=new Vector3(0,y,z),PixelSize=0.006f,FontSize=48,OutlineSize=3});
        switch(kind)
        {
            case 0:
                Box(0,0.22f,0,2.5f,0.44f,1.65f); Box(0,0.24f,0.83f,1.8f,0.055f,0.04f,dark); Ball(1,0.13f,0.84f,0.09f,0.09f,0.04f,pale);break;
            case 1:
                Ball(0,0.48f,0,1.6f,0.63f,0.5f);
                foreach(int s in new[]{-1,1}){Ball(s*0.62f,0.38f,0,0.48f,0.76f,0.52f);Ball(s*0.28f,0.38f,0.23f,0.18f,0.18f,0.12f,dark);}
                Box(-0.53f,0.59f,0.25f,0.25f,0.07f,0.03f,dark);Box(-0.53f,0.59f,0.25f,0.07f,0.25f,0.03f,dark);
                for(int i=0;i<4;i++)Ball(0.52f+0.1f*MathF.Cos(i*1.57f),0.59f+0.1f*MathF.Sin(i*1.57f),0.26f,0.08f,0.08f,0.08f,pale);break;
            case 2:
                Ball(0,1.3f,0,0.96f,0.88f,0.82f);Ball(0,0.64f,0,0.6f,0.8f,0.48f,pale);
                foreach(int s in new[]{-1,1}){Ball(s*0.19f,1.32f,0.38f,0.09f,0.16f,0.08f,dark);Ball(s*0.2f,0.18f,0,0.34f,0.36f,0.45f,dark);Ball(s*0.34f,0.61f,0,0.2f,0.48f,0.22f);}break;
            case 3: case 4:
                if(_interfaceBrowser?.FindChild("ShelfRoom",true,false)?.GetNodeOrNull<Node3D>(kind==3?"ShelfPlant":"ShelfFloorLamp")?.Duplicate() is Node3D copy)
                {copy.Position=Vector3.Zero;copy.Scale=Vector3.One*(kind==3?0.18f:0.11f);parent.AddChild(copy);}
                else {Ball(0,0.4f,0,0.7f,0.8f,0.7f);Ball(0,1,0,0.9f,0.8f,0.9f,pale);}break;
            case 5:
                for(int i=0;i<5;i++){float h=1.45f+i%3*0.24f;Box(i*0.24f-0.48f,h/2,0,0.23f,h,1,i%2==0?main:dark);Box(i*0.24f-0.48f,0.36f,0.51f,0.22f,0.07f,0.02f,pale);}break;
            case 6:
                for(int i=0;i<=20;i++)Ball(MathF.Cos(i*Mathf.Pi/20)*0.65f,0.55f+MathF.Sin(i*Mathf.Pi/20)*0.87f,0,0.16f,0.18f,0.25f,dark);
                foreach(int s in new[]{-1,1})Ball(s*0.59f,0.38f,0,0.38f,0.76f,0.65f);break;
            case 7: Box(0,0.88f,0,1,1.76f,0.9f);Ball(0,0.56f,0.45f,0.82f,0.82f,0.12f,dark);Ball(0,1.36f,0.45f,0.45f,0.45f,0.12f,dark);break;
            case 8: case 11:
                float depth=kind==8?0.12f:0.84f;
                Box(0,1,0,1.55f,2,depth);
                Box(0,1,depth/2,1.39f,1.84f,0.03f,new StandardMaterial3D{AlbedoTexture=DesignImage(_design.Text(p+"art"))??ShelfArtTexture(1)});break;
            case 9: main.EmissionEnabled=true;main.Emission=main.AlbedoColor;Box(0,0.36f,0,2.8f,0.72f,0.13f);Label(_design.Text(p+"label","PLAY"),0.36f,0.08f);break;
            case 10: Ball(0,1,0,2,2,0.16f);Label(DateTime.Now.ToString("HH:mm"),1,0.1f);break;
            case 12: Box(0,0.025f,0,7,0.05f,4);Box(0,0.055f,0,6.6f,0.02f,3.6f,dark);Box(0,0.075f,0,6.4f,0.02f,3.4f);break;
            default: Box(0,0.78f,0,0.12f,1.56f,1.3f);Box(0.36f,0.06f,0,0.8f,0.12f,1.3f);if(kind==14)Label(_design.Text(p+"label","A"),1.2f,0.68f);break;
        }
    }
}