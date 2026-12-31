using System;
using System.Drawing;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using KamiLib.Classes;
using Mappy.Data;
using SeString = Dalamud.Game.Text.SeStringHandling.SeString;

namespace Mappy.Classes;

public class MarkerInfo
{
    public required Vector2 Position { get; set; }
    public required Vector2 Offset { get; set; }
    public required float Scale { get; set; }
    public uint? ObjectiveId { get; init; }
    public uint? DataId { get; set; }
    public MarkerType MarkerType { get; set; }
    public bool IsTeleport { get; init; }
    public uint MapLink { get; set; }
    public uint IconId { get; set; }
    public Func<string?>? PrimaryText { get; set; }
    public Func<string?>? SecondaryText { get; set; }
    public float? Radius { get; set; }
    public Vector4 RadiusColor { get; set; } = KnownColor.CornflowerBlue.Vector();
    public Vector4 RadiusOutlineColor { get; set; } = KnownColor.CornflowerBlue.Vector();
    public Action? OnRightClicked { get; set; }
    public Action? OnLeftClicked { get; set; }
    public bool IsDynamicMarker { get; init; }
}

public static class DrawHelpers
{
    private static bool DebugMode => System.SystemConfig.DebugMode;

    public const uint QuestionMarkIcon = 60071;

    /// <summary>
    /// Offset Vector of SelectedX, SelectedY, scaled with SelectedSizeFactor
    /// </summary>
    public static Vector2 GetMapOffsetVector() => GetRawMapOffsetVector() * GetMapScaleFactor();

    /// <summary>
    /// Unscaled Vector of SelectedX, SelectedY
    /// </summary>
    public static unsafe Vector2 GetRawMapOffsetVector() => new(AgentMap.Instance()->SelectedOffsetX, AgentMap.Instance()->SelectedOffsetY);

    /// <summary>
    /// Selected Scale Factor
    /// </summary>
    public static unsafe float GetMapScaleFactor() => AgentMap.Instance()->SelectedMapSizeFactorFloat;

    /// <summary>
    /// 1024 vector, center offset vector
    /// </summary>
    public static Vector2 GetMapCenterOffsetVector() => new(1024.0f, 1024.0f);

    /// <summary>
    /// Offset for the top left corner of the drawn map
    /// </summary>
    public static Vector2 GetCombinedOffsetVector() => -GetMapOffsetVector() + GetMapCenterOffsetVector();

    public static void DrawMapMarker(MarkerInfo markerInfo)
    {
        if (markerInfo.IconId is 0) return;

        // Don't draw markers that are positioned off the map texture
        if (markerInfo.Position.X < 0.0f || markerInfo.Position.X > 2048.0f * markerInfo.Scale || markerInfo.Position.Y < 0.0f ||
            markerInfo.Position.Y > 2048.0f * markerInfo.Scale)
            return;

        markerInfo.IconId = markerInfo.IconId switch
        {
            // Translate circle markers that don't have icons, into [?] icon
            >= 60483 and <= 60494 => QuestionMarkIcon,

            // Translate Gemstone Trader Icon into smaller version... why square, why.
            60091 => 61731,

            // Leave all other icons as they were
            _ => markerInfo.IconId,
        };

        if (DebugMode) {
            markerInfo.SecondaryText = markerInfo.PrimaryText;
            markerInfo.PrimaryText = () => $"[Debug] IconId: {markerInfo.IconId}";
        }

        // If this is the first time we have seen this iconId, save it
        if (System.IconConfig.IconSettingMap.TryAdd(markerInfo.IconId, new IconSetting { IconId = markerInfo.IconId, })) {
            System.IconConfig.Save();
        }

        // If this icon is disabled, don't even process it
        if (System.IconConfig.IconSettingMap[markerInfo.IconId] is { Hide: true }) {
            return;
        }

        // Only process modules for Dynamic Markers
        if (markerInfo.IsDynamicMarker) {
            foreach (var module in System.Modules) {
                if (module.ProcessMarker(markerInfo)) {
                    break;
                }
            }
        }

        bool search=markerInfo.Radius>1 && markerInfo.IconId==QuestionMarkIcon && markerInfo.MarkerType!=MarkerType.Fate;
        DrawRadiusUnderlay(markerInfo,search);
        if(search){
            DrawTooltip(markerInfo,true);
            return;
        }
        DrawIcon(markerInfo);
        if(ImGui.IsItemHovered() && System.IconConfig.IconSettingMap[markerInfo.IconId].AllowClick &&
           System.MapWindow.Atlas.TransportHover(markerInfo.IconId,markerInfo.Position/markerInfo.Scale))return;
        ProcessInteractions(markerInfo);
        DrawTooltip(markerInfo);
    }

    private static unsafe void DrawRadiusUnderlay(MarkerInfo markerInfo,bool search)
    {
        if (markerInfo is not { Radius: { } markerRadius and > 1.0f }) return;

        var center = markerInfo.Position + markerInfo.Offset + ImGui.GetWindowPos();
        var radius = markerRadius * markerInfo.Scale * AgentMap.Instance()->SelectedMapSizeFactorFloat;
        bool fate=markerInfo.MarkerType==MarkerType.Fate;
        if(search || fate || (markerInfo.IsDynamicMarker && IsQuest(markerInfo))){
            var color=fate?new Vector4(.02f,.76f,1f,1f):new Vector4(1f,.57f,.045f,1f);
            markerInfo.RadiusColor=color;
            markerInfo.RadiusOutlineColor=color;
        }
        var fillColor = ImGui.GetColorU32(markerInfo.RadiusColor with { W = System.SystemConfig.AreaColor.W });
        var radiusColor = ImGui.GetColorU32(markerInfo.RadiusOutlineColor with { W = System.SystemConfig.AreaOutlineColor.W });

        ImGui.GetWindowDrawList().AddCircleFilled(center, radius, fillColor);
        ImGui.GetWindowDrawList().AddCircle(center, radius, radiusColor, 0, 3.0f);
    }

    private static readonly global::System.Collections.Generic.HashSet<uint> QuestIcons=new();
    private static readonly global::System.Collections.Generic.HashSet<uint> QuestIds=new();
    private static int questFrame=-1;

    private static unsafe bool IsQuest(MarkerInfo info)
    {
        if(info.IconId is 0 or 60430 or 60453 or 60442 || IsRegionIcon(info.IconId))return false;
        int frame=ImGui.GetFrameCount();
        if(frame!=questFrame){
            questFrame=frame;
            QuestIcons.Clear();
            QuestIds.Clear();
            var map=FFXIVClientStructs.FFXIV.Client.Game.UI.Map.Instance();
            if(map==null)return false;
            foreach(var quest in map->QuestMarkers){
                if(quest.ObjectiveId==0)continue;
                QuestIds.Add(quest.ObjectiveId);
                foreach(var marker in quest.MarkerData)
                    if(marker.IconId!=0 && marker.IconId is not (>=60483 and <=60494))QuestIcons.Add(marker.IconId);
            }
            foreach(var quest in map->UnacceptedQuestMarkers){
                if(quest.ObjectiveId==0)continue;
                QuestIds.Add(quest.ObjectiveId);
                foreach(var marker in quest.MarkerData)
                    if(marker.IconId!=0 && marker.IconId is not (>=60483 and <=60494))QuestIcons.Add(marker.IconId);
            }
        }
        return QuestIcons.Contains(info.IconId) ||
            (info.MarkerType==MarkerType.Unknown && info.ObjectiveId is uint q && QuestIds.Contains(q));
    }

    private static void DrawQuestGlow(Vector2 center,float size)
    {
        if(size<4 || !ImGui.IsRectVisible(center-new Vector2(size),center+new Vector2(size)))return;
        var dl=ImGui.GetWindowDrawList();
        var phase=(float)(ImGui.GetTime()/1.65%1);
        var pulse=.5f-.5f*MathF.Cos(phase*MathF.Tau);
        float radius=size*(.50f+.13f*pulse);
        for(int i=8;i>0;i--){
            var tint=new Vector4(1f,.79f+.13f*pulse,.045f,(.044f+.047f*pulse)*(1.3f-i*.09f));
            dl.AddCircleFilled(center,radius*(.42f+i*.096f),ImGui.GetColorU32(tint),32);
        }
        dl.AddCircle(center,size*(.37f+.32f*phase),ImGui.GetColorU32(new Vector4(1f,.9f,.16f,.33f*pulse)),40,1.4f);
    }

    private static void DrawIcon(MarkerInfo markerInfo)
    {
        var texture = Service.TextureProvider.GetFromGameIcon(markerInfo.IconId).GetWrapOrEmpty();
        var config=System.SystemConfig;
        var regional=System.MapWindow.Atlas.IsRegional;
        var id=markerInfo.IconId;
        // Keep ordinary symbols readable without enlarging geographic overlays or radius rings.
        var priority=id is 60453 or 60430 or 60401 or 60402 or 60071 or 61731
            or >=71000 and <=71999 or >=60001 and <=60049
            || (markerInfo.IsDynamicMarker && markerInfo.MarkerType==MarkerType.Unknown);
        var scale=config.ScaleWithZoom?Math.Clamp(MathF.Pow(markerInfo.Scale,.38f),.65f,1.65f):1f;
        if(regional && priority){
            var boost=Math.Clamp(config.RegionPriorityScale,1f,2f);
            scale=boost*(config.ScaleWithZoom?1f+.18f*Math.Clamp(1f-markerInfo.Scale,0f,1f):1f);
        }
        if(id is 60401 or 60402)scale*=2;
        var iconScale=config.IconScale;
        if(IsRegionIcon(id)){
            scale=markerInfo.Scale;
            iconScale=.42f;
        }
        var iconSize=texture.Size*scale*iconScale*System.IconConfig.IconSettingMap[id].Scale;
        ImGui.SetCursorPos(markerInfo.Position+markerInfo.Offset-iconSize/2);
        var cursorScreenPos=ImGui.GetCursorScreenPos();

        if(IsRegionIcon(id))System.MapWindow.Atlas.TrackShape(id,cursorScreenPos,iconSize,System.IconConfig.IconSettingMap[id].Color);
        if(config.QuestGlow && IsQuest(markerInfo))
            DrawQuestGlow(cursorScreenPos+iconSize/2,Math.Max(iconSize.X,iconSize.Y));
        ImGui.Image(texture.Handle, iconSize, Vector2.Zero, Vector2.One, System.IconConfig.IconSettingMap[markerInfo.IconId].Color);

        if (DebugMode) {
            foreach (var x in Enumerable.Range(-1, 3)) {
                foreach (var y in Enumerable.Range(-1, 3)) {
                    ImGui.GetWindowDrawList().AddRect(cursorScreenPos + new Vector2(x, y), cursorScreenPos + iconSize, ImGui.GetColorU32(KnownColor.White.Vector()), 3.0f);
                }
            }

            ImGui.GetWindowDrawList().AddRect(cursorScreenPos, cursorScreenPos + iconSize, ImGui.GetColorU32(KnownColor.Red.Vector()), 3.0f);
        }
    }

    public static void DrawText(MarkerInfo markerInfo, SeString text) => DrawText(markerInfo, text.ToString());

    public static void DrawText(MarkerInfo markerInfo, string text)
    {
        using var largeFont = System.LargeAxisFontHandle.Push();
        ImGui.SetWindowFontScale(markerInfo.Scale);

        var textSize = ImGui.CalcTextSize(text);
        var drawPosition = markerInfo.Position + markerInfo.Offset + ImGui.GetWindowPos() - textSize / 2.0f;

        drawPosition = new Vector2(MathF.Round(drawPosition.X), MathF.Round(drawPosition.Y));

        if (System.SystemConfig.DebugMode) {
            ImGui.GetWindowDrawList().AddCircleFilled(markerInfo.Position + markerInfo.Offset + ImGui.GetWindowPos(), 5.0f, ImGui.GetColorU32(KnownColor.Red.Vector()));
            ImGui.GetWindowDrawList().AddRect(drawPosition, drawPosition + textSize, ImGui.GetColorU32(KnownColor.Green.Vector()), 3.0f);
        }

        foreach (var x in Enumerable.Range(-1, 3)) {
            foreach (var y in Enumerable.Range(-1, 3)) {
                if (x is 0 && y is 0) continue;

                ImGui.SetCursorScreenPos(drawPosition + new Vector2(x, y));
                ImGui.TextColored(KnownColor.Black.Vector(), text);
            }
        }

        ImGui.SetCursorScreenPos(drawPosition);
        ImGui.TextColored(KnownColor.White.Vector(), text);

        ImGui.SetWindowFontScale(1.0f);
    }

    private static void ProcessInteractions(MarkerInfo markerInfo)
    {
        if(ImGui.IsItemHovered()){
            if(markerInfo.MapLink!=0 && markerInfo.IconId!=60091){
                if(System.IconConfig.IconSettingMap[markerInfo.IconId].AllowClick)
                    System.MapWindow.Atlas.Link(markerInfo.MapLink,markerInfo.IconId,markerInfo.Position/markerInfo.Scale);
            }else if(!IsRegionIcon(markerInfo.IconId)){
                var atlas=System.MapWindow.Atlas;
                atlas.BlockLink();
                if(System.IconConfig.IconSettingMap[markerInfo.IconId].AllowClick){
                    if(markerInfo.IsTeleport)ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                    else if(markerInfo.MarkerType==MarkerType.Unknown && (IsQuest(markerInfo) || markerInfo.IsDynamicMarker))
                        atlas.HoverQuest(markerInfo);
                }
            }
        }
        if(markerInfo.MapLink!=0)return;
        if (System.IconConfig.IconSettingMap[markerInfo.IconId] is not { AllowClick: true }) return;

        if (markerInfo is { OnRightClicked: { } rightClickAction } && ImGui.IsItemClicked(ImGuiMouseButton.Right)) {
            rightClickAction.Invoke();
        }

        if (markerInfo is { OnLeftClicked: { } leftClickAction } && ImGui.IsItemClicked(ImGuiMouseButton.Left)) {
            leftClickAction.Invoke();
        }
    }

    private static unsafe void DrawTooltip(MarkerInfo markerInfo,bool areaOnly=false)
    {
        if (System.IconConfig.IconSettingMap[markerInfo.IconId] is { AllowTooltip: false } && !DebugMode) {
            return;
        }

        var isActivatedViaRadius = false;

        if (markerInfo is { Radius: { } sameRadius and > 1.0f }) {
            var center = markerInfo.Position + markerInfo.Offset + ImGui.GetWindowPos();
            var radius = sameRadius * markerInfo.Scale * AgentMap.Instance()->SelectedMapSizeFactorFloat;

            if (Vector2.Distance(ImGui.GetMousePos() - System.MapWindow.MapDrawOffset + ImGui.GetWindowPos(), center) <= radius && System.MapWindow.HoveredFlags.Any()) {
                isActivatedViaRadius = true;
            }
        }

        if (isActivatedViaRadius || (!areaOnly && ImGui.IsItemHovered())) {
            if (markerInfo.PrimaryText?.Invoke() is { Length: > 0 } primaryText) {
                using var tooltip = ImRaii.Tooltip();
                if(areaOnly){ImGui.TextUnformatted(primaryText);return;}

                ImGui.Image(Service.TextureProvider.GetFromGameIcon(markerInfo.IconId).GetWrapOrEmpty().Handle, ImGuiHelpers.ScaledVector2(32.0f, 32.0f));

                ImGui.SameLine();
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 7.5f * ImGuiHelpers.GlobalScale);
                var cursorPosition = ImGui.GetCursorPos();
                ImGui.Text(primaryText);

                if (markerInfo.SecondaryText?.Invoke() is { Length: > 0 } secondaryText) {
                    ImGui.SameLine();
                    ImGui.SetCursorPos(cursorPosition);
                    ImGuiTweaks.TextColoredUnformatted(KnownColor.Gray.Vector(), $"\n{secondaryText}");
                }
            }
        }
    }

    public static bool IsDisallowedIcon(uint iconId) =>
        iconId switch
        {
            60091 => true,
            _ when IsRegionIcon(iconId) => true,
            _ => false,
        };

    public static bool IsRegionIcon(uint iconId) =>
        iconId switch
        {
            >= 63200 and < 63900 => true,
            >= 62620 and < 62800 => true,
            _ => false,
        };
}








