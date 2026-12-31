using Lumina.Excel.Sheets;
using Mappy.Windows;

if(args.Length!=1)throw new ArgumentException("Pass the path to game/sqpack.");
using var data=new Lumina.GameData(args[0],new Lumina.LuminaOptions { DefaultExcelLanguage=Lumina.Data.Language.English });
var maps=data.GetExcelSheet<Map>() ?? throw new Exception("Missing English sheet");
var markers=data.GetSubrowExcelSheet<MapMarker>() ?? throw new Exception("Missing English sheet");
var stands=data.GetExcelSheet<ChocoboTaxiStand>() ?? throw new Exception("Missing English sheet");
var graph=new TransportRoutes(id=>maps.GetRow(id),id=>stands.TryGetRow(id,out var s)?s:null);
if(maps.GetRow(89).PlaceName.Value.Name.ExtractText()!="The Black Shroud")throw new Exception("English data missing");
foreach(var group in graph.Routes.GroupBy(r=>r.Key.Icon)){
    Console.WriteLine($"{group.Key} stops={group.Count()} destinations={group.Sum(r=>r.Value.Count)}");
}
foreach(var stop in graph.Routes.Keys.Concat(graph.Routes.Values.SelectMany(x=>x)).Distinct()){
    if(!markers.GetRow(maps.GetRow(stop.Map).MapMarkerRange).Any(m=>m.X==stop.X && m.Y==stop.Y && m.Icon==stop.Icon))
        throw new Exception($"Missing marker {stop}");
    if(string.IsNullOrWhiteSpace(stop.Label)||stop.Label.Any(c=>c>=0x0400 && c<=0x04ff))throw new Exception(stop.Label);
    if(stop.Icon!=0 && graph.Find(stop.Map,stop.Icon,stop.Position)!=stop)throw new Exception("Hit test failed");
}
foreach (var (from,targets) in graph.Routes) {
    if(targets.Select(to=>graph.ColorIndex(from,to)).Distinct().Count()!=targets.Count)
        throw new Exception("Duplicate departure color");
    foreach(var to in targets)
        if(graph.ColorIndex(from,to)!=graph.ColorIndex(to,from))throw new Exception("Reverse color mismatch");
}
Console.WriteLine("Colors used: "+graph.Routes.Max(pair=>pair.Value.Max(to=>graph.ColorIndex(pair.Key,to))+1));
var pier=graph.Find(5,60456,new(446,1094))!;
if(graph.Routes[pier].Single().Map!=3)throw new Exception("Sweetbloom Pier");
foreach(var s in graph.Routes.Keys.Where(x=>x.Map is 2 or 5 or 3))
    Console.WriteLine(s.Label+" -> "+string.Join(", ",graph.Routes[s].Select(x=>x.Label)));


var exits = new RouteExits(id => markers.GetRow(maps.GetRow(id).MapMarkerRange)
    .Where(m=>m.DataType==1 && m.DataKey.RowId!=0)
    .Select(m=>new RouteExits.Exit(m.DataKey.RowId,new(m.X,m.Y),(uint)m.Icon)).ToList());
var east = graph.Find(5,60311,new(827,1301))!;
var grid = graph.Find(2,60311,new(1085,1160))!;
if (exits.Find(east,grid) is not { Map:4, Point.X:511, Point.Y:1314 }) throw new Exception("East Shroud exit");
if (exits.Find(grid,east) is not { Map:4 }) throw new Exception("New Gridania exit");
if (exits.Find(pier,graph.Routes[pier].Single()) is not {Map:3,Point.X:372}) throw new Exception("Pier label");
foreach(var (a,b) in new[]{(89u,88u),(88u,89u),(89u,90u),(90u,89u)})
    if(!markers.GetRow(maps.GetRow(a).MapMarkerRange).Any(m=>m.DataType==1&&m.DataKey.RowId==b&&m.Icon==0))
        throw new Exception("Neighbor label");
Console.WriteLine("Shroud exits and region links OK");
