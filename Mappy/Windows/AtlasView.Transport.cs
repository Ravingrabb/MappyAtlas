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

    private uint RouteColor(Stop from, Stop to)
    {
        var index = Network.ColorIndex(from,to);
        if (index < Palette.Length) return ImGui.GetColorU32(Palette[index]);
        var hue = index * 2.4f;
        return ImGui.GetColorU32(new Vector4(.55f+.45f*MathF.Cos(hue),
            .55f+.45f*MathF.Cos(hue+2.1f),.55f+.45f*MathF.Cos(hue-2.1f),1));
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

    private readonly Dictionary<(uint,uint),List<Vector2>> routeGates = new();
    private Vector2 OutsideEndpoint(Stop from, Stop to, int index, int count)
    {
        if (!routeGates.TryGetValue((from.Map,to.Map),out var exits)) {
            var map = Service.DataManager.GetExcelSheet<Map>().GetRow(from.Map);
            routeGates[(from.Map,to.Map)] = exits = Gates(map,to.Map);
        }
        if (from.Icon == 60311 && exits.Count != 0) {
            var nearest = exits[0];
            foreach (var gate in exits)
                if (Vector2.DistanceSquared(from.Position,gate) < Vector2.DistanceSquared(from.Position,nearest))
                    nearest = gate;
            if (Vector2.DistanceSquared(from.Position,nearest) > 80*80) return nearest;
        }
        // Destinations on other maps have no local pixel. Use a short fan,
        // never interpret the destination's coordinates as local coordinates.
        var angle = -MathF.PI / 2 + (index - (count - 1) / 2f) * .59f;
        return from.Position + new Vector2(MathF.Cos(angle),MathF.Sin(angle)) * 116;
    }

    internal void DrawTransportRoutes()
    {
        if (!System.SystemConfig.ShowTransportRoutes || world) return;
        var id = Selected();
        if (id == 750) id = 697;
        var origin = ImGui.GetWindowPos() + System.MapRenderer.DrawPosition;
        var scale = MapRenderer.MapRenderer.Scale;
        var unit = ImGuiHelpers.GlobalScale;
        var dl = ImGui.GetWindowDrawList();
        var outline = ImGui.GetColorU32(new Vector4(.09f,.055f,.025f,.86f));
        foreach (var (from,targets) in Network.Routes) {
            if (IsRegional ? Parent(from.Map) != id : from.Map != id) continue;
            if (System.IconConfig.IconSettingMap.TryGetValue(from.Icon,out var icon) && icon.Hide) continue;
            var start = origin + (IsRegional ? Project(from.Map,from.Position) : from.Position) * scale;
            for (var i = 0; i < targets.Count; i++) {
                var to = targets[i];
                if (IsRegional && Parent(to.Map) != id) continue;
                var outside = !IsRegional && from.Map != to.Map;
                var destination = IsRegional ? Project(to.Map,to.Position)
                    : outside ? OutsideEndpoint(from,to,i,targets.Count) : to.Position;
                var end = origin + destination * scale;
                var delta = end - start;
                if (delta.LengthSquared() < 4) continue;
                var color = RouteColor(from,to);
                var bend = outside ? (i - (targets.Count-1)*.5f)*.16f : 0;
                var control = (start+end)*.5f + new Vector2(-delta.Y,delta.X)*bend;
                dl.AddBezierQuadratic(start,control,end,outline,4.6f*unit);
                dl.AddBezierQuadratic(start,control,end,color,2.4f*unit);
                if (outside || IsRegional) {
                    dl.AddCircleFilled(end,5*unit,outline);
                    dl.AddCircleFilled(end,3.5f*unit,color);
                }
            }
        }
    }
}
