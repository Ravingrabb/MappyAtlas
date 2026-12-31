using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Lumina.Excel.Sheets;
using Stop = Mappy.Windows.TransportRoutes.Stop;

namespace Mappy.Windows;

internal sealed partial class AtlasView
{
    // Click navigation is independent from wheel reversal.
    private readonly List<View> history = new();
    internal void ClearHistory() => history.Clear();
    internal bool CanGoBack => history.Count != 0;

    private void SaveForBack()
    {
        var id = Selected();
        if (id == 0) return;
        if (history.Count >= 32) history.RemoveAt(0);
        history.Add(new View(id, MapRenderer.MapRenderer.Scale, System.MapRenderer.DrawOffset,
            System.SystemConfig.FollowPlayer));
    }

    internal void DrawBackButton()
    {
        if (!CanGoBack || !ImGui.Button(SettingsText.T("Back", "Назад") + "###AtlasBack")) return;
        var view = history[^1];
        history.RemoveAt(history.Count - 1);
        animate = false;
        back = default;
        layerId = arrivalMap = fromRegion = fitRegion = pressed = 0;
        resetOverview = false;
        stopDown = menuStop = null;
        questDown = null;
        if (Selected() != view.Map) System.IntegrationsController.OpenMap(view.Map);
        System.SystemConfig.FollowPlayer = view.Follow;
        System.MapRenderer.DrawOffset = view.Offset;
        MapRenderer.MapRenderer.Scale = view.Scale;
        previous = view.Map;
    }

    private TransportRoutes Network {
        get {
            if (transport != null) return transport;
            var maps = Service.DataManager.GetExcelSheet<Map>();
            var stands = Service.DataManager.GetExcelSheet<ChocoboTaxiStand>();
            return transport = new TransportRoutes(id => maps.GetRow(id),
                id => stands.TryGetRow(id, out var stand) ? stand : null);
        }
    }

    private static readonly Vector4[] Palette = [
        new(.03f,.83f,1,1), new(1,.38f,.04f,1), new(.54f,1,.20f,1), new(.91f,.34f,1,1),
        new(1,.87f,.04f,1), new(.25f,.42f,1,1), new(1,.14f,.38f,1), new(.02f,.95f,.65f,1)
    ];

    private uint RouteColor(Stop from, Stop to, float alpha = 1f)
    {
        var index = Network.ColorIndex(from,to);
        if (index < Palette.Length) return ImGui.GetColorU32(Palette[index] with { W = alpha });
        var hue = index * 2.4f;
        return ImGui.GetColorU32(new Vector4(.55f+.45f*MathF.Cos(hue),
            .55f+.45f*MathF.Cos(hue+2.1f),.55f+.45f*MathF.Cos(hue-2.1f),alpha));
    }

    private void RouteDot(Stop from, Stop to)
    {
        if (!System.SystemConfig.ShowTransportRoutes) return;
        var size = ImGui.GetTextLineHeight();
        var center = ImGui.GetCursorScreenPos() + new Vector2(size / 2);
        ImGui.GetWindowDrawList().AddCircleFilled(center, size * .26f, RouteColor(from,to));
        ImGui.Dummy(new Vector2(size));
        ImGui.SameLine();
    }

    private readonly RouteExits exits = new(id => {
        var result = new List<RouteExits.Exit>();
        if (!Service.DataManager.GetExcelSheet<Map>().TryGetRow(id,out var map) || map.MapMarkerRange == 0) return result;
        foreach (var m in Service.DataManager.GetSubrowExcelSheet<MapMarker>().GetRow(map.MapMarkerRange))
            if (m.DataType == 1 && m.DataKey.RowId != 0)
                result.Add(new(m.DataKey.RowId,new Vector2(m.X,m.Y),(uint)m.Icon));
        return result;
    });

    private string RouteLabel(Stop from, Stop to)
    {
        if (!System.SystemConfig.ShowTransportRoutes || from.Map == to.Map) return to.Label;
        var exit = exits.Find(from,to);
        if (exit == null) return to.Label + (UiLanguage.Russian ? " (за картой)" : " (off map)");
        if (exit.Value.Map == to.Map) return to.Label;
        var via = Service.DataManager.GetExcelSheet<Map>().GetRow(exit.Value.Map).PlaceName.Value.Name.ExtractText();
        return to.Label + (UiLanguage.Russian ? " · через " : " · via ") + via;
    }

    private readonly HashSet<(Stop, Stop)> drawnRoutes = new();

    internal void DrawTransportRoutes()
    {
        if (!System.SystemConfig.ShowTransportRoutes || world) return;
        if (IsRegional && !System.SystemConfig.ShowRegionalTransportDots) return;
        drawnRoutes.Clear();
        var onlyHover = System.SystemConfig.RoutesOnHover;
        var active = ImGui.IsPopupOpen(RoutesPopup) ? menuStop : stopHover;
        if (onlyHover && !IsRegional && active == null) return;
        var id = Selected();
        if (id == 750) id = 697;
        var origin = ImGui.GetWindowPos() + System.MapRenderer.DrawPosition;
        var scale = MapRenderer.MapRenderer.Scale;
        var unit = ImGuiHelpers.GlobalScale;
        var dl = ImGui.GetWindowDrawList();
        var lineOutline = ImGui.GetColorU32(new Vector4(.09f,.055f,.025f,.38f));
        var outline = ImGui.GetColorU32(new Vector4(.09f,.055f,.025f,.86f));
        foreach (var (from,targets) in Network.Routes) {
            if (IsRegional ? Parent(from.Map) != id : from.Map != id) continue;
            if (System.IconConfig.IconSettingMap.TryGetValue(from.Icon,out var icon) && icon.Hide) continue;
            var start = origin + (IsRegional ? Project(from.Map,from.Position) : from.Position) * scale;
            if (onlyHover) {
                if (IsRegional) {
                    if (!ImGui.IsWindowHovered() || Vector2.Distance(start,ImGui.GetMousePos()) > 10*unit) continue;
                } else if (active != from) continue;
            }
            for (var i = 0; i < targets.Count; i++) {
                var to = targets[i];
                if (IsRegional && Parent(to.Map) != id) continue;
                var outside = !IsRegional && from.Map != to.Map;
                var exit = outside ? exits.Find(from,to) : null;
                if (outside && exit == null) continue;
                var destination = IsRegional ? Project(to.Map,to.Position)
                    : exit?.Point ?? to.Position;
                var end = origin + destination * scale;
                var delta = end - start;
                if (delta.LengthSquared() < 4) continue;
                // Do not double the opacity of round trips.
                if (drawnRoutes.Contains((to,from))) continue;
                drawnRoutes.Add((from,to));
                var color = RouteColor(from,to,.74f);
                // Keep routes sharing an exit separated by a consistent screen distance.
                var bend = outside ? (i - (targets.Count-1)*.5f) * Math.Min(.16f, 18*unit/delta.Length()) : 0;
                var control = (start+end)*.5f + new Vector2(-delta.Y,delta.X)*bend;
                var lineStart = start;
                if (!IsRegional && delta.Length() > 25*unit)
                    lineStart += Vector2.Normalize(control-start) * 13*unit;
                dl.AddBezierQuadratic(lineStart,control,end,lineOutline,4.6f*unit);
                dl.AddBezierQuadratic(lineStart,control,end,color,2.4f*unit);
                if (outside) {
                    dl.AddCircleFilled(end,5*unit,outline);
                    dl.AddCircleFilled(end,3.5f*unit,color);
                }
            }
        }
        // Draw stops last so direction colors never overwrite the transport type.
        if (!IsRegional) return;
        foreach (var stop in Network.Routes.Keys) {
            if (Parent(stop.Map) != id) continue;
            if (System.IconConfig.IconSettingMap.TryGetValue(stop.Icon,out var setting) && setting.Hide) continue;
            var point = origin + Project(stop.Map,stop.Position) * scale;
            var tint = stop.Icon switch {
                60311 => new Vector4(1,.83f,.24f,1),
                60352 => new Vector4(.82f,.47f,1,1),
                _ => new Vector4(.08f,.84f,1,1)
            };
            dl.AddCircleFilled(point,5.5f*unit,outline);
            dl.AddCircleFilled(point,3.8f*unit,ImGui.GetColorU32(tint));
        }
    }
}
