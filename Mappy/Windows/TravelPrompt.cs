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

    internal bool Draw(){
        if(open){ImGui.OpenPopup(Popup);open=false;}
        if(!ImGui.IsPopupOpen(Popup)){Cancel();return false;}
        bool ru=UiLanguage.Russian;
        var unit=ImGuiHelpers.GlobalScale;
        using var rounding=ImRaii.PushStyle(ImGuiStyleVar.WindowRounding,10f*unit);
        using var border=ImRaii.PushColor(ImGuiCol.Border,new Vector4(.79f,.67f,.42f,1));
        using var bg=ImRaii.PushColor(ImGuiCol.PopupBg,new Vector4(.14f,.14f,.15f,.99f));
        // A regular popup blocks pointer input behind it without the global modal backdrop.
        ImGui.SetNextWindowPos(ImGui.GetWindowPos()+ImGui.GetWindowSize()*.5f,ImGuiCond.Appearing,new Vector2(.5f,.5f));
        if(!ImGui.BeginPopup(Popup,ImGuiWindowFlags.AlwaysAutoResize|ImGuiWindowFlags.NoTitleBar|ImGuiWindowFlags.NoSavedSettings))return true;
        try{
            if(destination==0){ImGui.CloseCurrentPopup();return true;}
            ImGui.Dummy(new Vector2(430,5)*unit);
            ImGui.PushTextWrapPos(425*unit);
            ImGui.TextUnformatted(!ru ? (quote.HasValue ? $"Teleport to {name} for {quote.Value:N0} gil?" : $"Teleport to {name} is unavailable.") : quote.HasValue?$"Телепортироваться в локацию «{name}» за {quote.Value} гил?":$"Телепортация в «{name}» недоступна.");
            if(quote>0)ImGui.TextUnformatted(!ru ? "An aetheryte ticket waives the fee." : "При использовании билета на эфирит плата не взимается.");
            ImGui.PopTextWrapPos();
            ImGui.Spacing();
            var size=new Vector2(148,32)*unit;
            ImGui.SetCursorPosX(58*unit);
            bool confirm;
            using(var disabled=ImRaii.Disabled(!quote.HasValue))
                confirm=ImGui.Button(ru?"Да":"Yes",size);
            ImGui.SameLine();
            if(ImGui.Button(ru?"Нет":"No",size)||ImGui.IsKeyPressed(ImGuiKey.Escape)){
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


