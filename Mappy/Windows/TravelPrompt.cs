using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Lumina.Excel.Sheets;

namespace Mappy.Windows;

internal sealed class TravelPrompt
{
    private const string Popup="###MappyAtlasTravel";
    private uint destination;
    private uint? quote;
    private string name="";
    private bool open;
    private uint? Price()=>Service.AetheryteList.FirstOrDefault(e=>e.AetheryteId==destination && e.SubIndex==0)?.GilCost;

    internal void Request(uint id){
        if(destination!=0 || id==0 || !Service.DataManager.GetExcelSheet<Aetheryte>().TryGetRow(id,out var row))return;
        name=row.PlaceName.Value.Name.ExtractText();
        if(string.IsNullOrWhiteSpace(name))return;
        destination=id;
        quote=Price();
        open=true;
    }
    internal void Cancel(){destination=0;open=false;quote=null;}

    private double openedAt;

    private static uint Tint(float r,float g,float b,float a=1) =>
        ImGui.GetColorU32(new Vector4(r,g,b,a));

    private static bool Choice(string label,Vector2 size,float unit)
    {
        var p=ImGui.GetCursorScreenPos();
        var dl=ImGui.GetWindowDrawList();
        var clicked=ImGui.InvisibleButton(label,size);
        var r=size.Y/2;
        var end=p+size;
        var shine=ImGui.IsItemActive()?-.07f:ImGui.IsItemHovered()?.12f:0;
        dl.AddRectFilled(p+new Vector2(0,2*unit),end+new Vector2(0,3*unit),Tint(0,0,0,.55f),r);
        dl.AddRectFilled(p,end,Tint(.09f,.08f,.08f),r);
        var inset=new Vector2(unit);
        dl.AddRectFilled(p+inset,end-inset,Tint(.26f+shine,.26f+shine,.26f+shine),r);
        dl.PushClipRect(p,p+new Vector2(size.X,r),true);
        dl.AddRectFilled(p+inset,end-inset,Tint(.34f+shine,.34f+shine,.34f+shine),r);
        dl.AddRect(p+inset,end-inset,Tint(.84f,.81f,.75f,.5f),r);
        dl.PopClipRect();
        var textPos=p+(size-ImGui.CalcTextSize(label))*.5f;
        dl.AddText(textPos+new Vector2(0,unit),Tint(0,0,0),label);
        dl.AddText(textPos,Tint(1,1,1),label);
        return clicked;
    }

    internal unsafe bool Draw(){
        if(open){
            ImGui.OpenPopup(Popup);
            open=false;
            openedAt=ImGui.GetTime();
            FFXIVClientStructs.FFXIV.Client.UI.UIGlobals.PlaySoundEffect(23);
        }
        if(!ImGui.IsPopupOpen(Popup)){Cancel();return false;}
        bool ru=UiLanguage.Russian;
        var unit=ImGuiHelpers.GlobalScale;
        var t=global::System.Math.Clamp((float)(ImGui.GetTime()-openedAt)/.19f,0f,1f);
        var ease=1-(1-t)*(1-t)*(1-t);
        var center=ImGui.GetWindowPos()+ImGui.GetWindowSize()*.5f+new Vector2(0,24*unit*(1-ease));
        var width=global::System.Math.Min(532*unit,ImGui.GetIO().DisplaySize.X-20*unit);
        var pad=32*unit;
        var body=width-2*pad;
        using var fade=ImRaii.PushStyle(ImGuiStyleVar.Alpha,ImGui.GetStyle().Alpha*global::System.Math.Max(.001f,ease));
        using var padding=ImRaii.PushStyle(ImGuiStyleVar.WindowPadding,new Vector2(pad,24*unit));
        using var rounding=ImRaii.PushStyle(ImGuiStyleVar.PopupRounding,13f*unit);
        using var border=ImRaii.PushColor(ImGuiCol.Border,Vector4.Zero);
        using var bg=ImRaii.PushColor(ImGuiCol.PopupBg,new Vector4(.18f,.18f,.19f,.99f));
        using var text=ImRaii.PushColor(ImGuiCol.Text,Vector4.One);
        ImGui.SetNextWindowPos(center,ImGuiCond.Always,new Vector2(.5f,.5f));
        ImGui.SetNextWindowSize(new Vector2(width,0));
        if(!ImGui.BeginPopup(Popup,ImGuiWindowFlags.AlwaysAutoResize|ImGuiWindowFlags.NoTitleBar|ImGuiWindowFlags.NoSavedSettings|ImGuiWindowFlags.NoMove))return true;
        try{
            if(destination==0){ImGui.CloseCurrentPopup();return true;}
            var dl=ImGui.GetWindowDrawList();
            var pos=ImGui.GetWindowPos();
            var end=pos+ImGui.GetWindowSize();
            dl.PushClipRect(pos,end,false);
            var inset=new Vector2(unit);
            dl.AddRect(pos+inset,end-inset,Tint(.1f,.07f,.04f),13*unit,ImDrawFlags.None,2*unit);
            dl.AddRect(pos+2*inset,end-2*inset,Tint(.91f,.8f,.55f),12*unit,ImDrawFlags.None,1.8f*unit);
            dl.AddRect(pos+3.6f*inset,end-3.6f*inset,Tint(.35f,.25f,.14f),11*unit,ImDrawFlags.None,unit);
            dl.AddRect(pos+5*inset,end-5*inset,Tint(.05f,.04f,.035f),10*unit,ImDrawFlags.None,unit);
            var cross=pos+new Vector2(width-23*unit,22*unit);
            var hit=ImGui.IsMouseHoveringRect(cross-13*inset,cross+13*inset,false);
            var close=hit && ImGui.IsMouseClicked(ImGuiMouseButton.Left);
            dl.AddCircleFilled(cross,12*unit,Tint(.07f,.07f,.08f));
            var gold=hit?Tint(1,.96f,.75f):Tint(.83f,.73f,.55f);
            dl.AddCircle(cross,11*unit,gold,32,unit);
            for(int sign=-1;sign<=1;sign+=2){
                var arm=new Vector2(5,5*sign)*unit;
                dl.AddLine(cross-arm,cross+arm,gold,2.4f*unit);
            }
            dl.PopClipRect();
            ImGui.PushTextWrapPos(width-pad-6*unit);
            ImGui.TextUnformatted(!ru ? (quote.HasValue ? $"Teleport to {name} for {quote.Value:N0} gil?" : $"Teleport to {name} is unavailable.") : quote.HasValue?$"Телепортироваться в локацию «{name}» за {quote.Value} гил?":$"Телепортация в «{name}» недоступна.");
            if(quote>0)ImGui.TextUnformatted(ru ? "※Билет на эфирит отменяет плату." : "An aetheryte ticket waives the fee.");
            ImGui.PopTextWrapPos();
            ImGui.Dummy(new Vector2(0,8*unit));
            var gap=22*unit;
            var size=new Vector2(global::System.Math.Min(130*unit,(body-gap)*.5f),global::System.Math.Max(30*unit,ImGui.GetTextLineHeight()+6*unit));
            bool confirm=false;
            if(quote.HasValue){
                ImGui.SetCursorPosX((width-2*size.X-gap)*.5f);
                confirm=Choice(ru?"Да":"Yes",size,unit);
                ImGui.SameLine(0,gap);
            }else{
                ImGui.SetCursorPosX((width-size.X)*.5f);
            }
            var dismiss=quote.HasValue ? (ru?"Нет":"No") : "OK";
            if(Choice(dismiss,size,unit)||close||ImGui.IsKeyPressed(ImGuiKey.Escape)){
                Cancel();ImGui.CloseCurrentPopup();
            }else if(confirm && quote.HasValue){
                var live=Price();
                if(live!=quote){quote=live;return true;}
                var target=destination;
                Cancel();ImGui.CloseCurrentPopup();
                System.Teleporter.Teleport(target);
            }
        }finally{ImGui.EndPopup();}
        return true;
    }
}
