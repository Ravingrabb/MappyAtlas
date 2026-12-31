using System;
using FFXIVClientStructs.Interop;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Data.Files;
using Lumina.Excel.Sheets;

namespace Mappy.Windows;

internal sealed class AtlasView : IDisposable
{

    private static readonly Vector2 Half=new(1024);
    private float goal;
    private Vector2 cursor,mid;
    private uint previous,returnId;
    private bool animate;
    private static readonly Dictionary<uint,(uint Region,Vector2 Point,float Ratio)> links=new();
    private static readonly Dictionary<uint,string> regionPaths=new();
    private static bool indexed;
    private static void IndexRegions(){
        if(indexed)return;
        var maps=Service.DataManager.GetExcelSheet<Map>();
        var markers=Service.DataManager.GetSubrowExcelSheet<MapMarker>();
        foreach(var map in maps){
            if(map.MapMarkerRange==0 || map.MapType.RowId is not (3 or 4 or 5))continue;
            var path=map.Id.ToString();
            if(!path.StartsWith("region/",StringComparison.Ordinal))continue;
            regionPaths[map.RowId]=$"ui/map/{path}/{path.Replace("/","")}_m.tex";
            foreach(var m in markers.GetRow(map.MapMarkerRange)){
                uint key=m.DataKey.RowId;
                if(m.DataType!=1 || !Classes.DrawHelpers.IsRegionIcon((uint)m.Icon) ||
                    !maps.TryGetRow(key,out var local) || local.MapType.RowId!=1)continue;
                Vector2 pin=key switch{
                    2=>new(846,790),3=>new(846,676),19=>new(1019,680),30=>new(1013,457),
                    _=>new(m.X,m.Y)
                };
                links[key]=(map.RowId,pin,local.SizeFactor>=200?.28f:.42f);
            }
        }
        indexed=true;
    }
    private static uint Parent(uint id)=>links.TryGetValue(id,out var link)?link.Region:0;
    private static Vector2 Pin(uint id)=>links[id].Point;
    private static float Ratio(uint id)=>links[id].Ratio;
    private uint fitRegion;
    private bool resetOverview;
    private static float Overview(Vector2 size)=>Math.Clamp((Math.Min(size.X,size.Y)-8)/2048f,.05f,20);
    private static Vector2 Project(uint id,Vector2 pixel)=>Pin(id)+(pixel-Half)*Ratio(id);
    private static Vector2 Local(uint id,Vector2 region)=>Half+(region-Pin(id))/Ratio(id);
    private static uint Choose(uint region,Vector2 point,uint preferred){
        float best=310;
        uint result=0;
        foreach(var id in links.Keys){

            if(Parent(id)!=region)continue;
            var dist=Vector2.Distance(Pin(id),point);
            if(id==preferred) dist-=25;
            if(dist<best){best=dist;result=id;}
        }
        return result;
    }
    private readonly Dictionary<uint,(int W,int H,byte[] Alpha)> masks=new();
    private Vector2 hoverPoint,downPoint,arrival;
    private uint arrivalMap;
    private double arrivalTime;
    private static List<Vector2> Gates(Map map,uint other){
        var gates=new List<Vector2>();
        if(map.MapMarkerRange==0)return gates;
        foreach(var m in Service.DataManager.GetSubrowExcelSheet<MapMarker>().GetRow(map.MapMarkerRange)){
            if(m.DataType!=1 || m.DataKey.RowId!=other || m.Icon==0)continue;
            var point=new Vector2(m.X,m.Y);
            if(!gates.Contains(point))gates.Add(point);
        }
        return gates;
    }
    private static Vector2? MatchGate(List<Vector2> exits,List<Vector2> entries,Vector2 clicked){
        if(exits.Count==0 || entries.Count==0)return null;
        var nearest=exits[0];
        foreach(var p in exits)if(Vector2.DistanceSquared(clicked,p)<Vector2.DistanceSquared(clicked,nearest))nearest=p;
        if(Vector2.DistanceSquared(clicked,nearest)>48*48)return null;
        if(entries.Count==1)return entries[0];
        if(exits.Count!=entries.Count)return null;
        // Match parallel gates by their order along the shared border.
        var lo=exits[0];var hi=lo;
        foreach(var p in exits){lo=Vector2.Min(lo,p);hi=Vector2.Max(hi,p);}
        var horizontal=hi.X-lo.X>=hi.Y-lo.Y;
        int Compare(Vector2 a,Vector2 b)=>horizontal?a.X.CompareTo(b.X):a.Y.CompareTo(b.Y);
        exits.Sort(Compare);entries.Sort(Compare);
        return entries[exits.IndexOf(nearest)];
    }
    private Vector2? Arrival(uint source,Map dest){
        if(!System.SystemConfig.FocusEntrance || source==dest.RowId || dest.MapType.RowId!=1 ||
           !Service.DataManager.GetExcelSheet<Map>().TryGetRow(source,out var from) || from.MapType.RowId!=1)return null;
        return MatchGate(Gates(from,dest.RowId),Gates(dest,source),downPoint);
    }
    internal void HighlightEntrance(){
        if(arrivalMap==0)return;
        float age=(float)(ImGui.GetTime()-arrivalTime);
        if(Selected()!=arrivalMap || age>=3.2f || !System.SystemConfig.FocusEntrance){arrivalMap=0;return;}
        var p=ImGui.GetWindowPos()+System.MapRenderer.DrawPosition+arrival*MapRenderer.MapRenderer.Scale;
        var dl=ImGui.GetWindowDrawList();
        var unit=Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        float alpha=Math.Clamp((3.2f-age)*2,0,1);
        for(int i=0;i<2;i++){
            float phase=(age*1.12f+.5f*i)%1;
            var radius=(18+phase*31)*unit;
            var col=ImGui.GetColorU32(new Vector4(1,.83f,.22f,alpha*(1-phase)));
            dl.AddCircle(p,radius,ImGui.GetColorU32(new Vector4(.2f,.11f,.01f,.55f*alpha*(1-phase))),48,5*unit);
            dl.AddCircle(p,radius,col,48,2.5f*unit);
        }
    }
    private uint hover,pressed;
    private bool blocked;
    private Vector2 down;
    private readonly record struct QuestTarget(uint Map,Vector2 Pixel);
    private QuestTarget? questHover,questDown;
    private static Vector2 QuestPixel(Map row, Vector3 pos) =>
        Half+(new Vector2(pos.X,pos.Z)-new Vector2(row.OffsetX,row.OffsetY))*(row.SizeFactor*.01f);

    internal unsafe void HoverQuest(Classes.MarkerInfo info){
        var game=FFXIVClientStructs.FFXIV.Client.Game.UI.Map.Instance();
        if(game==null)return;
        var current=Selected();
        var point=info.Position/info.Scale;
        var title=info.PrimaryText?.Invoke()??"";
        var sheet=Service.DataManager.GetExcelSheet<Map>();
        float best=float.MaxValue;
        QuestTarget? result=null;
        void Consider(uint objective,string name,uint mapId,Vector3 position,uint icon){
            bool sameId=objective!=0 && (info.ObjectiveId==objective || info.DataId==objective);
            bool named=name.Length>0 && title.EndsWith(name,StringComparison.OrdinalIgnoreCase);
            if(!sameId && !named && (icon!=info.IconId || mapId!=current))return;
            if(mapId==0 || !sheet.TryGetRow(mapId,out var row) || row.MapType.RowId!=1)return;
            var pixel=QuestPixel(row,position);
            float distance=mapId==current?Vector2.Distance(pixel,point):
                Parent(mapId)==current?Vector2.Distance(Project(mapId,pixel),point):1000;
            if(!sameId && !named && distance>4)return;
            float rank=distance+(named?0:sameId?3000:6000)+(icon==info.IconId?0:4);
            if(rank<best){best=rank;result=new QuestTarget(mapId,pixel);}
        }
        foreach(var q in game->QuestMarkers){
            if(q.ObjectiveId==0)continue;
            var label=q.Label.ToString();
            foreach(var m in q.MarkerData)Consider(q.ObjectiveId,label,m.MapId,m.Position,m.IconId);
        }
        foreach(var q in game->UnacceptedQuestMarkers){
            if(q.ObjectiveId==0)continue;
            var label=q.Label.ToString();
            foreach(var m in q.MarkerData)Consider(q.ObjectiveId,label,m.MapId,m.Position,m.IconId);
        }
        if(result.HasValue)questHover=result;
    }

    internal void FocusQuest(uint id,Vector3 position){
        if(id!=0 && Service.DataManager.GetExcelSheet<Map>().TryGetRow(id,out var row))
            FocusQuest(new QuestTarget(id,QuestPixel(row,position)));
    }
    private void FocusQuest(QuestTarget target){
        var same=Selected()==target.Map;
        var previousZoom=MapRenderer.MapRenderer.Scale;
        back=default;layerId=0;arrivalMap=0;fromRegion=0;
        System.SystemConfig.FollowPlayer=false;
        if(!same)System.IntegrationsController.OpenMap(target.Map);
        System.MapRenderer.DrawOffset=Half-target.Pixel;
        previous=target.Map;
        cursor=Vector2.Zero;
        goal=Math.Max(System.SystemConfig.QuestClickZoom,same?previousZoom:0);
        MapRenderer.MapRenderer.Scale=same?previousZoom:Math.Min(goal,.75f);
        animate=true;
    }
    private TransportRoutes? transport;
    private TransportRoutes.Stop? stopHover,stopDown,menuStop;
    private const string RoutesPopup="##MappyAtlasDestinations";
    internal bool TransportHover(uint icon,Vector2 pixel){
        if(icon is not (60311 or 60352 or 60339 or 60456))return false;
        if(transport==null){
            var maps=Service.DataManager.GetExcelSheet<Map>();
            var stands=Service.DataManager.GetExcelSheet<ChocoboTaxiStand>();
            transport=new TransportRoutes(id=>maps.GetRow(id),id=>stands.TryGetRow(id,out var s)?s:null);
        }
        var stop=transport.Find(Selected(),icon,pixel);
        if(stop==null)return false;
        BlockLink();
        stopHover=stop;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var routes=transport.Routes[stop];
        ImGui.SetTooltip((UiLanguage.Russian?"Показать на карте":"Preview on map")+"\n"+string.Join("\n",routes.ConvertAll(x=>"• "+x.Label)));
        return true;
    }
    private void Preview(TransportRoutes.Stop target){
        animate=false;layerId=0;back=default;fromRegion=0;
        System.SystemConfig.FollowPlayer=false;
        if(Selected()!=target.Map)System.IntegrationsController.OpenMap(target.Map);
        System.MapRenderer.DrawOffset=Half-target.Position;
        MapRenderer.MapRenderer.Scale=Math.Max(1f,System.SystemConfig.QuestClickZoom);
        arrival=target.Position;arrivalMap=target.Map;arrivalTime=ImGui.GetTime();
    }
    private void RoutePicker(bool toolbar){
        if(toolbar || !ImGui.IsWindowHovered())stopHover=null;
        if(ImGui.IsMouseClicked(ImGuiMouseButton.Left))stopDown=stopHover;
        if(Vector2.DistanceSquared(ImGui.GetMousePos(),down)>25)stopDown=null;
        if(ImGui.IsMouseReleased(ImGuiMouseButton.Left)){
            if(stopDown!=null && stopHover==stopDown && transport!=null){
                var choices=transport.Routes[stopDown];
                if(choices.Count==1)Preview(choices[0]);
                else{menuStop=stopDown;ImGui.OpenPopup(RoutesPopup);}
            }
            stopDown=null;
        }
        if(menuStop==null || transport==null || !ImGui.BeginPopup(RoutesPopup))return;
        try{
            ImGui.TextUnformatted(UiLanguage.Russian?"Показать место прибытия":"Preview arrival");
            ImGui.Separator();
            foreach(var target in transport.Routes[menuStop]){
                if(ImGui.Selectable($"{target.Label}##{target.Map}-{target.X}-{target.Y}")){
                    Preview(target);
                    ImGui.CloseCurrentPopup();
                    break;
                }
            }
        }finally{ImGui.EndPopup();}
    }
    internal void BlockLink(){blocked=true;questHover=null;stopHover=null;}
    internal void Link(uint destination,uint icon,Vector2 point){
        if(Classes.DrawHelpers.IsRegionIcon(icon)){
            if(!masks.TryGetValue(icon,out var mask)){
                try{
                    var path=Service.TextureProvider.GetIconPath(new GameIconLookup(icon));
                    var tex=Service.DataManager.GameData.GetFile<TexFile>(path);
                    if(tex!=null){
                        var rgba=tex.GetRgbaImageData();
                        var alpha=new byte[tex.Header.Width*tex.Header.Height];
                        for(int i=0;i<alpha.Length;i++)alpha[i]=rgba[4*i+3];
                        mask=(tex.Header.Width,tex.Header.Height,alpha);
                    }
                }catch(Exception e){Service.Log.Warning(e,"Region hit mask");}
                masks[icon]=mask;
            }
            if(mask.Alpha==null)return;
            var uv=(ImGui.GetMousePos()-ImGui.GetItemRectMin())/ImGui.GetItemRectSize();
            int x=(int)(uv.X*mask.W),y=(int)(uv.Y*mask.H);
            if(x<0||y<0||x>=mask.W||y>=mask.H||mask.Alpha[y*mask.W+x]<32)return;
        }
        hover=destination;hoverPoint=point;
    }
    internal void FinishLinks(bool toolbar){
        if(world)hover=hoveredWorldLabel;
        if(blocked || toolbar || !ImGui.IsWindowHovered())hover=0;
        var mouse=ImGui.GetMousePos();
        if(toolbar || !ImGui.IsWindowHovered())questHover=null;
        if(questHover.HasValue)ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if(ImGui.IsMouseClicked(ImGuiMouseButton.Left)){questDown=questHover;pressed=hover;down=mouse;downPoint=hoverPoint;}
        RoutePicker(toolbar);
        if(Vector2.DistanceSquared(mouse,down)>25){pressed=0;questDown=null;}
        if(hover!=0 && (!ImGui.IsMouseDown(ImGuiMouseButton.Left)||pressed!=0))
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if(ImGui.IsMouseReleased(ImGuiMouseButton.Left)){
            if(questDown is {} target && questHover==target)FocusQuest(target);
            questDown=null;
            if(pressed!=0 && pressed==hover && Service.DataManager.GetExcelSheet<Map>().TryGetRow(hover,out var row)){
                animate=false;
                System.SystemConfig.FollowPlayer=false;
                if(drawn.Map!=0)scales[drawn.Map]=drawn.Scale;
                back=default;
                var gate=Arrival(Selected(),row);
                System.IntegrationsController.OpenMap(hover);
                arrivalMap=0;
                System.MapRenderer.DrawOffset=Vector2.Zero;
                if(gate is {} point){
                    arrival=point;arrivalMap=hover;arrivalTime=ImGui.GetTime();
                    System.MapRenderer.DrawOffset=Half-point;
                }
                var config=System.SystemConfig;
                if(world && regionPaths.ContainsKey(hover)){
                    fitRegion=hover;resetOverview=true;fromRegion=0;
                    MapRenderer.MapRenderer.Scale=Overview(ImGui.GetWindowSize());
                }else MapRenderer.MapRenderer.Scale=config.AutoZoom?row.SizeFactor*.01f*config.AutoZoomScaleFactor:
                    Preferred(hover,regionPaths.ContainsKey(hover)?.55f:Math.Clamp(ImGui.GetWindowSize().Y/1300f,.6f,1.25f));
            }
            pressed=0;
        }
    }
    private bool world;
    private uint hoveredWorldLabel;
    private uint fromRegion;
    private float worldEntry;
    private readonly record struct View(uint Map,float Scale,Vector2 Offset,bool Follow);
    private View back;
    private uint expected;
    private int direction;
    private Vector2 lastPointer;
    private void Remember(View view,uint destination,float wheel){
        scales[view.Map]=view.Scale;
        back=view;
        expected=destination;
        direction=Math.Sign(wheel);
        lastPointer=ImGui.GetMousePos();
    }
    private bool ReturnView(View current,float wheel){
        var saved=back;
        back=default;
        if(!System.SystemConfig.ReverseWheel || saved.Map==0 || current.Map!=expected ||
           Math.Sign(wheel)==direction || (wheel>0 && Vector2.DistanceSquared(lastPointer,ImGui.GetMousePos())>144))return false;
        Remember(current,saved.Map,wheel);
        animate=false;
        previous=saved.Map;
        System.IntegrationsController.OpenMap(saved.Map);
        System.SystemConfig.FollowPlayer=saved.Follow;
        MapRenderer.MapRenderer.Scale=saved.Scale;
        System.MapRenderer.DrawOffset=saved.Offset;
        return true;
    }
    private readonly List<(Vector2 Anchor,string Name,int Side,uint Destination)> labels=new();
    private readonly List<(Vector2 Min,Vector2 Max)> occupied=new();
    private void ReadLabels(uint id){
        labels.Clear();
        if(id==0)return;
        var map=Service.DataManager.GetExcelSheet<Map>().GetRow(id);
        if(map.MapMarkerRange==0)return;
        var seen=new HashSet<(int,int)>();
        var placed=new HashSet<(Vector2,string)>();
        foreach(var m in Service.DataManager.GetSubrowExcelSheet<MapMarker>().GetRow(map.MapMarkerRange)){
            if(!world && !IsRegional){
                if(m.DataType!=1 || m.DataKey.RowId==0 || m.Icon==0)continue;
                var text=m.PlaceNameSubtext.Value.Name.ExtractText().Trim();
                if(text.Length==0 && Service.DataManager.GetExcelSheet<Map>().TryGetRow(m.DataKey.RowId,out var dest))
                    text=dest.PlaceName.Value.Name.ExtractText().Trim();
                if(text.Length>0 && seen.Add((m.X,m.Y)))labels.Add((new Vector2(m.X,m.Y),text,m.SubtextOrientation==0?2:(int)m.SubtextOrientation,m.DataKey.RowId));
                continue;
            }
            if(m.DataType!=1 || (world?m.Icon!=60442:!Classes.DrawHelpers.IsRegionIcon((uint)m.Icon)))continue;
            var name=m.PlaceNameSubtext.Value.Name.ExtractText().Trim();
            if(name.Length==0 || !seen.Add((m.X,m.Y)))continue;
            // Put names in open space bordering each zone. Stacked floors share one label.
            Vector2 point=id==89?m.DataKey.RowId switch{
                7=>new(491,468), 2 or 3=>new(928,581),
                5=>new(1499,650),4=>new(909,932),
                6=>new(1446,1619),82 or 193=>new(1356,981),
                _=>new(m.X,m.Y-120)
            }:id==87?m.DataKey.RowId switch{
                19=>new(1019,765),30=>new(1013,320),11 or 12 or 74=>new(815,1350),
                15=>new(1180,1090),16=>new(1210,1710),_=>new(m.X,m.Y-145)
            }:new(m.X,m.Y-120);
            var anchor=world?new Vector2(m.X,m.Y):point;
            if(!placed.Add((anchor,name)))continue;
            labels.Add(world?(new Vector2(m.X,m.Y),name,(int)m.SubtextOrientation,m.DataKey.RowId):(point,name,0,m.DataKey.RowId));
        }
    }

    internal void DrawZoneNames(){
        hoveredWorldLabel=0;
        if(labels.Count==0 || (!world && !IsRegional && !System.SystemConfig.ShowTextLabels))return;
        var dl=ImGui.GetWindowDrawList();
        var origin=ImGui.GetWindowPos()+System.MapRenderer.DrawPosition;
        var start=ImGui.GetWindowPos();
        var end=start+ImGui.GetWindowSize();
        var shadow=ImGui.GetColorU32(new Vector4(.05f,.09f,.10f,.98f));
        var ink=ImGui.GetColorU32(new Vector4(.55f,.88f,.95f,1f));
        occupied.Clear();
        var font=ImGui.GetFont();
        var factor=world?Math.Clamp(.77f*MapRenderer.MapRenderer.Scale,1f,1.52f):Math.Clamp(2.15f*MapRenderer.MapRenderer.Scale,1f,1.52f);
        if(!world)factor*=Math.Clamp(System.SystemConfig.ZoneLabelScale,.45f,1.5f);
        var fontSize=ImGui.GetFontSize()*factor;
        foreach(var (anchor,name,side,destination) in labels){
            var size=ImGui.CalcTextSize(name)*factor;
            var p=origin+anchor*MapRenderer.MapRenderer.Scale-size/2;
            var gap=ImGui.GetFontSize()*(world?.85f:1.28f);
            p+=side switch{
                1=>new Vector2(-size.X/2-gap,0),2=>new Vector2(size.X/2+gap,0),
                3=>new Vector2(0,size.Y/2+gap),4=>new Vector2(0,-size.Y/2-gap),_=>Vector2.Zero};
            for(int i=0;i<5;i++){
                var pos=p+new Vector2(0,(i%2==0?1:-1)*((i+1)/2)*(size.Y+5));
                var lo=pos-new Vector2(4,2);
                var hi=pos+size+new Vector2(4,2);
                if(lo.X<start.X || hi.X>end.X || lo.Y<start.Y || hi.Y>end.Y)continue;
                bool overlap=false;
                foreach(var other in occupied)
                    if(lo.X<other.Max.X && hi.X>other.Min.X && lo.Y<other.Max.Y && hi.Y>other.Min.Y){overlap=true;break;}
                if(overlap)continue;
                occupied.Add((lo,hi));
                if(ImGui.IsMouseHoveringRect(lo,hi)){
                    hover=destination;hoverPoint=anchor;
                    if(world)hoveredWorldLabel=destination;
                }
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                    if(x!=0 || y!=0)dl.AddText(font,fontSize,pos+new Vector2(x,y),shadow,name);
                dl.AddText(font,fontSize,pos,ink,name);
                break;
            }
        }
    }
    private readonly Dictionary<uint,float> scales=new();
    private View drawn, outgoing;
    private IDalamudTextureWrap? kept;
    private readonly record struct Shape(uint Icon,Vector2 Pos,Vector2 Size,Vector4 Color);
    private List<Shape> shapes=new(),fadingShapes=new();
    internal void TrackShape(uint icon, Vector2 pos,Vector2 size,Vector4 color){
        shapes.Add(new Shape(icon,pos-mid,size,color));
    }
    private double lastDraw,fadeStart;
    private string drawnPath="",fadePath="";
    private Vector2 pivot;
    private float drift;
    private float Preferred(uint id,float fallback)=>System.SystemConfig.RememberMapZoom && scales.TryGetValue(id,out var value)?value:fallback;

    private unsafe void StartBlend(uint id){
        kept?.Dispose();kept=null;
        var now=ImGui.GetTime();
        if(Parent(id)==drawn.Map || Parent(drawn.Map)==id || id==drawn.Map || id==0 || drawn.Map==0 || now-lastDraw>.45 || !System.SystemConfig.TimedMapFade || System.SystemConfig.MapFadeSeconds<=0){
            outgoing=default;
            return;
        }
        kept=System.MapRenderer.KeepBackground();
        (shapes,fadingShapes)=(fadingShapes,shapes);
        outgoing=drawn;
        fadePath=drawnPath;
        fadeStart=now;
        pivot=ImGui.IsWindowHovered()?ImGui.GetMousePos()-mid:Vector2.Zero;
        drift=direction>=0?.10f:-.10f;
    }

    internal unsafe void Blend(){
        uint id=Selected();
        var now=ImGui.GetTime();
        if(id!=classified)return;
        if(drawn.Map!=id || drawnPath.Length==0){
            var path=AgentMap.Instance()->SelectedMapPath.ToString();
            drawnPath=string.IsNullOrEmpty(path)?"":path+".tex";
        }
        drawn=new View(id,MapRenderer.MapRenderer.Scale,System.MapRenderer.DrawOffset,System.SystemConfig.FollowPlayer);
        lastDraw=now;

        var duration=System.SystemConfig.TimedMapFade?System.SystemConfig.MapFadeSeconds:0f;
        if(outgoing.Map==0)return;
        if(duration<=0 || fadePath.Length==0){kept?.Dispose();kept=null;outgoing=default;return;}
        float t=Math.Clamp((float)(now-fadeStart)/duration,0,1);
        if(t>=1 || ImGui.IsMouseDragging(ImGuiMouseButton.Left)){kept?.Dispose();kept=null;outgoing=default;return;}
        var wrap=kept??Service.TextureProvider.GetFromGame(fadePath).GetWrapOrDefault();
        if(wrap==null)return;
        float smooth=t*t*(3-2*t);
        float opacity=1-smooth;
        float k=1+drift*smooth;
        float s=outgoing.Scale*k;
        var pos=mid+pivot*(1-k)+(outgoing.Offset-Half)*s;
        var dl=ImGui.GetWindowDrawList();
        var tint=ImGui.GetColorU32(new Vector4(1,1,1,opacity));
        dl.AddImage(wrap.Handle,pos,pos+new Vector2(2048*s),Vector2.Zero,Vector2.One,tint);
        foreach(var shape in fadingShapes){
            var tex=Service.TextureProvider.GetFromGameIcon(shape.Icon).GetWrapOrDefault();
            if(tex==null)continue;
            var corner=mid+pivot*(1-k)+shape.Pos*k;
            var color=shape.Color;
            color.W*=opacity;
            dl.AddImage(tex.Handle,corner,corner+shape.Size*k,Vector2.Zero,Vector2.One,ImGui.GetColorU32(color));
        }
    }
    private uint layerId;
    private float bottom,top;
    private readonly List<Shape> regionShapes=new();
    private void Enter(uint id,Vector2 focus,float scale,float dest){
        var ratio=Ratio(id);
        var cfg=System.SystemConfig;
        layerId=id;
        bottom=scale*ratio;
        top=Math.Max(cfg.LocalExit,cfg.RegionEnter*ratio);
        top=Math.Max(top,bottom*(1+Math.Clamp(cfg.ZoomBlendWidth,.10f,.75f)));
        regionShapes.Clear();
        var origin=System.MapRenderer.DrawOffset-Half;
        foreach(var shape in shapes)
            regionShapes.Add(new Shape(shape.Icon,shape.Pos/scale-origin,shape.Size/scale,shape.Color));
        var local=Local(id,focus);
        Change(id,local,scale*ratio,dest);
        goal=Math.Max(dest,bottom+(top-bottom)*.45f);
    }
    internal float DrawRegionBehind(){
        if(layerId==0 || Selected()!=layerId)return 1;
        float scale=MapRenderer.MapRenderer.Scale;
        float opacity=Mix(scale,bottom,top,1-bottom/top);
        if(opacity>=1)return 1;
        if(!regionPaths.TryGetValue(Parent(layerId),out var path))return 1;
        var bg=Service.TextureProvider.GetFromGame(path).GetWrapOrDefault();
        if(bg==null)return 1;
        var dl=ImGui.GetWindowDrawList();
        var s=scale/Ratio(layerId);
        var pos=mid+System.MapRenderer.DrawOffset*scale-Pin(layerId)*s;
        dl.AddImage(bg.Handle,pos,pos+new Vector2(2048*s));
        foreach(var sh in regionShapes){
            var tex=Service.TextureProvider.GetFromGameIcon(sh.Icon).GetWrapOrDefault();
            if(tex==null)continue;
            var p=pos+sh.Pos*s;
            var color=sh.Color;
            color.W*=Math.Clamp(1-opacity*2.8f,0,1);
            dl.AddImage(tex.Handle,p,p+sh.Size*s,Vector2.Zero,Vector2.One,ImGui.GetColorU32(color));
        }
        return opacity;
    }

    private static float Mix(float scale,float min,float end,float width){
        float start=Math.Min(end-.001f,Math.Max(min,end*(1-width)));
        float u=Math.Clamp((scale-start)/(end-start),0f,1f);
        return u*u*(3-2*u);
    }
    private void LeaveLayer(uint child,Vector2 local,float target){
        returnId=child;
        var start=MapRenderer.MapRenderer.Scale/Ratio(child);
        layerId=0;
        Change(Parent(child),Project(child,local),start,target);
        goal=Math.Min(target,System.SystemConfig.RegionEnter);
    }
    private uint classified;
    internal bool IsRegional { get; private set; }
    internal float Minimum { get; private set; }=.18f;
    internal unsafe void Frame(){
        IndexRegions();
        hover=0;blocked=false;questHover=null;stopHover=null;
        var id=AgentMap.Instance()->SelectedMapId;
        if(back.Map!=0 && (ImGui.IsMouseDragging(ImGuiMouseButton.Left) || (expected!=0 && expected!=id && back.Map!=id)))back=default;
        var size=ImGui.GetContentRegionAvail();
        mid=ImGui.GetCursorScreenPos()+size/2;
        if(classified!=id){
            if(layerId!=id)layerId=0;
            StartBlend(id);
            classified=id;
            IsRegional=regionPaths.ContainsKey(id);
            if(id!=fitRegion){fitRegion=0;resetOverview=false;}
            world=id!=0 && Service.DataManager.GetExcelSheet<Map>().GetRow(id).MapType.RowId==2;
            ReadLabels(id);
            if(world && fromRegion!=0){
                expected=id;
                foreach(var label in labels){
                    if(label.Destination!=fromRegion)continue;
                    var wide=id is 918 or 919;
                    worldEntry=Math.Clamp(Math.Min(size.X/600f,size.Y/450f)*(wide?1.5f:1f),.65f,3.8f);
                    worldEntry=Preferred(id,worldEntry);
                    var center=fromRegion is 87 or 88 or 89 or 90 or 91 or 258 or 259 or 385
                        ?(wide?new Vector2(809,978):new Vector2(440,1180)):label.Anchor;
                    System.MapRenderer.DrawOffset=Half-center;
                    MapRenderer.MapRenderer.Scale=worldEntry*1.12f;
                    goal=worldEntry;cursor=Vector2.Zero;animate=true;previous=id;
                    break;
                }
            }else worldEntry=0;
            fromRegion=0;
        }
        shapes.Clear();
        var fit=Math.Min(size.X,size.Y)/2048f;
        if(resetOverview && fitRegion==id){
            resetOverview=false;animate=false;
            System.MapRenderer.DrawOffset=Vector2.Zero;
            MapRenderer.MapRenderer.Scale=Overview(size);
        }
        Minimum=IsRegional && fitRegion==id?Overview(size):IsRegional?Math.Clamp(fit*Math.Clamp(System.SystemConfig.RegionFit,.9f,1.5f),.18f,.95f)
            :layerId!=0 && layerId==id?bottom:Parent(id)!=0?System.SystemConfig.LocalExit:Math.Clamp(fit,.16f,.6f);
        MapRenderer.MapRenderer.Scale=Math.Max(Minimum,MapRenderer.MapRenderer.Scale);
        if(animate)goal=Math.Max(goal,Minimum);
        if(previous!=id){animate=false;previous=id;}
        if(!animate)return;
        if(System.SystemConfig.ZoomLocked || ImGui.IsMouseDragging(ImGuiMouseButton.Left)){animate=false;return;}
        var old=MapRenderer.MapRenderer.Scale;
        var next=old+(goal-old)*(1-MathF.Exp(-19*ImGui.GetIO().DeltaTime));
        if(MathF.Abs(goal-next)<.001f){next=goal;animate=false;}
        if(!System.SystemConfig.FollowPlayer && !System.SystemConfig.LockCenterOnMap)
            System.MapRenderer.DrawOffset+=cursor*(1/next-1/old);
        MapRenderer.MapRenderer.Scale=next;
        if(IsRegional && goal<=Minimum+.001f){
            var limit=Vector2.Max(Vector2.Zero,Half-ImGui.GetContentRegionAvail()/(2*next));
            var pos=System.MapRenderer.DrawOffset;
            System.MapRenderer.DrawOffset=Vector2.Lerp(pos,Vector2.Clamp(pos,-limit,limit),animate?1-MathF.Exp(-16*ImGui.GetIO().DeltaTime):1);
        }
    }
    internal unsafe bool Scroll(float wheel){
        var agent=AgentMap.Instance();
        var id=agent->SelectedMapId;
        var parent=Parent(id);
        if(parent==0 && !IsRegional && !world)return false;
        var scale=MapRenderer.MapRenderer.Scale;
        cursor=ImGui.GetMousePos()-mid;
        var offset=System.MapRenderer.DrawOffset;
        var config=System.SystemConfig;
        var basis=animate?goal:scale;
        if(world){
            back=default;
            goal=Math.Clamp(config.UseLinearZoom?basis+config.ZoomSpeed*wheel:basis*MathF.Pow(1+config.ZoomSpeed,wheel),Minimum,20);
            animate=true;
            return true;
        }
        var view=new View(id,basis,config.FollowPlayer||config.LockCenterOnMap?offset:offset+cursor*(1/basis-1/scale),config.FollowPlayer);
        if(parent!=0 && wheel<0 && config.ReverseWheel && back.Map==parent && expected==id && direction>0){
            var saved=back;
            Remember(view,parent,wheel);
            var point=Half-offset+cursor/scale;
            LeaveLayer(id,point,saved.Scale);
            return true;
        }
        if(parent==0 && Parent(back.Map)==id && wheel>0 && expected==id && config.ReverseWheel && Vector2.DistanceSquared(lastPointer,ImGui.GetMousePos())<=144){
            var saved=back;
            Remember(view,saved.Map,wheel);
            Enter(saved.Map,Half-offset+cursor/scale,scale,saved.Scale);
            return true;
        }
        if(ReturnView(view,wheel))return true;
        float delta=config.ZoomSpeed*wheel;
        goal=Math.Clamp(config.UseLinearZoom?basis+delta:basis*MathF.Pow(1+config.ZoomSpeed,wheel),.05f,20);
        if(parent==0){
            goal=Math.Max(goal,Minimum);
            if(wheel<0 && goal<=Minimum && basis<=Minimum+.001f){
                animate=false;
                if(IsRegional){
                    Remember(view,0,wheel);
                    fromRegion=id;
                    config.FollowPlayer=false;
                    using var args=new RentedAtkValues(1);
                    args[0].SetInt(5);
                    using var result=new RentedAtkValues(1);
                    agent->ReceiveEvent(result,args,1,0);
                }
                return true;
            }
        }
        animate=true;
        var focus=Half-offset+cursor/scale;
        if(parent!=0 && wheel<0 && goal<=Minimum){
            Remember(view,parent,wheel);
            if(config.FollowPlayer || config.LockCenterOnMap){focus=Half-offset;cursor=Vector2.Zero;}
            LeaveLayer(id,focus,Preferred(parent,config.RegionEnter/(1+config.ZoomSpeed)));
        }else if(IsRegional && wheel>0 && goal>=config.RegionEnter){
            var child=Choose(id,focus,Parent(returnId)==id?returnId:agent->CurrentMapId);
            if(!blocked && Parent(hover)==id)child=hover;
            if(child!=0){
                Remember(view,child,wheel);
                Enter(child,focus,scale,goal*Ratio(child));
            }else goal=Math.Min(goal,config.RegionEnter);
        }
        return true;
    }
    private void Change(uint id,Vector2 point,float start,float target){
        System.SystemConfig.FollowPlayer=false;
        System.IntegrationsController.OpenMap(id);
        previous=id;
        MapRenderer.MapRenderer.Scale=start;
        System.MapRenderer.DrawOffset=Half-point+cursor/start;
        goal=Preferred(id,target);animate=true;
    }
    internal unsafe void Player(){
        var agent=AgentMap.Instance();
        var id=agent->CurrentMapId;
        if(Parent(id)==0 || agent->SelectedMapId!=Parent(id) || Service.ObjectTable.LocalPlayer is not {} obj)return;
        var pixel=Half+new Vector2(obj.Position.X,obj.Position.Z)*(id is 2 or 3 or 11 or 12?2:1);
        var p=ImGui.GetWindowPos()+System.MapRenderer.DrawPosition+Project(id,pixel)*MapRenderer.MapRenderer.Scale;
        var dl=ImGui.GetWindowDrawList();
        dl.AddCircleFilled(p,9,0xFF412B10);
        dl.AddCircleFilled(p,7,0xFFFFFFFF);
        dl.AddCircleFilled(p,5,0xFFFF8624);
    }
    private static unsafe uint Selected()=>AgentMap.Instance()->SelectedMapId;
    public void Dispose(){kept?.Dispose();kept=null;}
}






