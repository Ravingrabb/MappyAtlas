using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Lumina.Excel.Sheets;

namespace Mappy.Windows;

internal sealed partial class AtlasView
{
    internal bool IsNeighbor(uint destination) =>
        IsRegional && destination != classified && regionPaths.ContainsKey(destination);

    private uint connectionMap;
    private double connectionTime;
    private Vector2 border, inside;

    private void StartConnection(uint source, Map destination)
    {
        connectionMap = 0;
        var markers = Service.DataManager.GetSubrowExcelSheet<MapMarker>();
        var candidates = new global::System.Collections.Generic.List<Vector2>();
        var origins = new global::System.Collections.Generic.List<Vector2>();
        foreach (var m in markers.GetRow(destination.MapMarkerRange))
            if (m.DataType == 1 && m.DataKey.RowId == source && m.Icon == 0)
                candidates.Add(new(m.X,m.Y));
        foreach (var item in labels)
            if (item.Destination == destination.RowId) origins.Add(item.Anchor);
        if (candidates.Count == 0) return;
        border = MatchGate(origins,candidates,downPoint) ?? candidates[0];
        // Trace the short connection from the border label toward the
        // nearest mapped zone, preferring a zone with a reciprocal gate.
        var best = float.MaxValue;
        inside = border;
        foreach (var (id,link) in links) {
            if (link.Region != destination.RowId) continue;
            var map = Service.DataManager.GetExcelSheet<Map>().GetRow(id);
            if (map.MapMarkerRange == 0) continue;
            foreach (var m in markers.GetRow(map.MapMarkerRange)) {
                if (m.DataType != 1 || Parent(m.DataKey.RowId) != source) continue;
                var point = Project(id,new Vector2(m.X,m.Y));
                var distance = Vector2.DistanceSquared(point,border);
                if (distance < best) { best = distance; inside = point; }
            }
        }
        connectionMap = destination.RowId;
        connectionTime = ImGui.GetTime();
    }

    private void DrawConnection()
    {
        if (connectionMap == 0) return;
        var elapsed = (float)(ImGui.GetTime()-connectionTime);
        if (Selected() != connectionMap || elapsed >= 4) { connectionMap = 0; return; }
        var scale = MapRenderer.MapRenderer.Scale;
        var origin = ImGui.GetWindowPos()+System.MapRenderer.DrawPosition;
        var a = origin + border*scale;
        var b = origin + inside*scale;
        var unit = ImGuiHelpers.GlobalScale;
        var dl = ImGui.GetWindowDrawList();
        var phase = elapsed % 1;
        var gold = ImGui.GetColorU32(new Vector4(1,.8f,.14f,1));
        if (Vector2.DistanceSquared(a,b)>1) {
            dl.AddLine(a,b,ImGui.GetColorU32(new Vector4(.2f,.09f,.02f,.9f)),6*unit);
            dl.AddLine(a,b,gold,3*unit);
            dl.AddCircleFilled(Vector2.Lerp(a,b,phase),5*unit,ImGui.GetColorU32(Vector4.One));
        }
        dl.AddCircle(a,(11+phase*21)*unit,gold,48,3*unit);
    }
}
