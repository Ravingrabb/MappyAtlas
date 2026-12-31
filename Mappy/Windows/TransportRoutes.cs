using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Lumina.Excel.Sheets;

namespace Mappy.Windows;

// Locations are 2048px map coordinates. Routes never initiate travel.
internal sealed class TransportRoutes
{
    internal sealed record Stop(uint Map, int X, int Y, uint Icon, string Label)
    {
        public Vector2 Position => new(X,Y);
    }
    internal readonly Dictionary<Stop,List<Stop>> Routes=new();
    // A return trip shares its color with the outward trip. Adjacent edges
    // must differ even when the reverse route appears in another order.
    private readonly Dictionary<(Stop,Stop),int> colors = new();
    internal int ColorIndex(Stop from, Stop to) => colors[(from,to)];

    private void AssignColors()
    {
        var used = new Dictionary<Stop,HashSet<int>>();
        foreach (var (from,targets) in Routes)
        foreach (var to in targets) {
            if (colors.ContainsKey((from,to))) continue;
            if (!used.TryGetValue(from,out var a)) used[from] = a = new();
            if (!used.TryGetValue(to,out var b)) used[to] = b = new();
            var index = 0;
            while (a.Contains(index) || b.Contains(index)) index++;
            a.Add(index);
            b.Add(index);
            colors[(from,to)] = colors[(to,from)] = index;
        }
    }

    private const uint StandBase=0x120000;
    private static readonly (uint Key,uint Map,int X,int Y)[] Porters=[
        (2, 2, 1085, 1160),
        (9, 4, 1045, 1107),
        (3, 5, 827, 1301),
        (4, 6, 820, 965),
        (5, 6, 1195, 977),
        (6, 6, 818, 1365),
        (7, 7, 1344, 950),
        (8, 7, 1024, 1262),
        (21, 12, 1124, 1004),
        (10, 13, 1134, 725),
        (22, 15, 1215, 828),
        (28, 16, 1526, 945),
        (27, 16, 1070, 1628),
        (29, 17, 1447, 1471),
        (25, 17, 1039, 1047),
        (23, 18, 1694, 1512),
        (24, 18, 1323, 1256),
        (26, 19, 1438, 1114),
        (13, 20, 778, 1398),
        (11, 20, 1088, 835),
        (12, 20, 611, 697),
        (14, 21, 1025, 868),
        (15, 22, 600, 1130),
        (19, 22, 495, 824),
        (16, 23, 844, 614),
        (17, 23, 716, 1444),
        (18, 24, 1080, 1470),
        (20, 24, 984, 966),
        (34, 25, 1084, 365),
        (35, 25, 1453, 561),
        (32, 53, 1222, 855),
        (31, 53, 1255, 1339),
        (33, 53, 550, 803),
        (37, 211, 1483, 1738),
        (38, 211, 771, 1039),
        (39, 212, 1546, 1090),
        (40, 212, 825, 1179),
        (41, 213, 976, 831),
        (42, 214, 1276, 1561),
        (43, 214, 976, 1163),
        (44, 214, 529, 1368),
        (46, 215, 425, 1484),
        (45, 215, 434, 721),
        (36, 218, 685, 1005),
        (57, 354, 1493, 947),
        (58, 354, 1300, 620),
        (47, 366, 1109, 1073),
        (48, 367, 421, 553),
        (49, 367, 1486, 1254),
        (50, 368, 1073, 295),
        (51, 368, 765, 1745),
        (52, 369, 514, 1045),
        (53, 369, 1660, 1693),
        (54, 370, 808, 892),
        (55, 371, 1068, 461),
        (56, 371, 1342, 816),
        (59, 372, 1593, 1294),
        (60, 372, 1525, 560),
        (61, 372, 1110, 987),
        (75, 491, 1687, 963),
        (74, 491, 434, 850),
        (62, 492, 611, 424),
        (64, 492, 1716, 1322),
        (63, 492, 787, 1370),
        (72, 493, 1305, 759),
        (71, 493, 531, 739),
        (76, 493, 1410, 1299),
        (68, 494, 591, 1573),
        (66, 494, 1074, 173),
        (67, 494, 1375, 376),
        (70, 495, 918, 1293),
        (69, 495, 1530, 756),
        (73, 497, 1139, 669),
        (65, 498, 810, 914),
        (84, 693, 937, 378),
        (77, 694, 1182, 1466),
        (85, 695, 1418, 524),
        (86, 695, 327, 1296),
        (83, 695, 994, 1041),
        (78, 696, 1156, 1629),
        (79, 696, 554, 1056),
        (80, 696, 1456, 814),
        (81, 697, 690, 1498),
        (82, 697, 1533, 610),
        (87, 855, 608, 1028),
        (88, 857, 1319, 557),
        (89, 857, 1510, 1678),
        (90, 858, 822, 619),
        (91, 858, 1515, 1216),
        (92, 858, 573, 1347),

    ];

    internal TransportRoutes(global::System.Func<uint,Map> map, global::System.Func<uint,ChocoboTaxiStand?> stand)
    {
        string Name(uint id)=>map(id).PlaceName.Value.Name.ExtractText();
        void Add(Stop a,Stop b){
            if(!Routes.TryGetValue(a,out var links))Routes[a]=links=new();
            if(!links.Contains(b))links.Add(b);
        }
        void Pair(Stop a,Stop b){Add(a,b);Add(b,a);}
        var stops=new Dictionary<uint,Stop>();
        foreach(var p in Porters){
            if(stand(StandBase+p.Key) is not {} row)continue;
            stops[row.RowId]=new(p.Map,p.X,p.Y,60311,row.PlaceName.ExtractText()+" · "+Name(p.Map));
        }
        foreach(var (id,source) in stops){
            if(stand(id) is not {} row)continue;
            foreach(var route in row.TargetLocations)
                if(route.RowId!=0 && route.IsValid && stops.TryGetValue(route.Value.Location.RowId,out var dest))
                    Add(source,dest);
        }
        Stop Dock(uint id,int x,int y,uint icon=60456)=>new(id,x,y,icon,Name(id));
        var grid=Dock(3,1389,543);
        Pair(grid,Dock(5,446,1094));
        Pair(grid,Dock(82,1047,1435));
        Pair(Dock(4,1242,1349),Dock(82,1047,1435));
        Add(Dock(193,607,1046),grid);
        Add(Dock(193,607,1046),Dock(4,1242,1349));
        var limsa=Dock(12,646,1446);
        var aleport=Dock(18,1338,1373);
        Pair(limsa,Dock(17,1631,1412));
        Pair(limsa,aleport);
        Add(limsa,Dock(72,899,1263,0));
        Pair(aleport,Dock(16,979,1871));
        Pair(aleport,Dock(18,733,1430));
        Pair(Dock(16,1292,1738),Dock(51,1112,1170));
        Pair(Dock(17,1369,1115),Dock(17,1046,1246));
        Pair(Dock(19,1242,1281),Dock(19,682,1137));
        Pair(Dock(20,697,930),Dock(20,722,1328));
        var ocean=Dock(12,238,1116,60339);
        Pair(ocean,Dock(20,522,695,60339));
        Pair(ocean,Dock(370,822,892,60339));
        Pair(ocean,Dock(693,1343,1382,60339));
        Pair(Dock(370,791,946),Dock(364,782,1334));
        Add(Dock(365,714,782),Dock(370,791,946));
        Pair(Dock(855,1337,1152),Dock(693,1295,1466,60339));
        Pair(Dock(855,1415,1192),Dock(858,1783,1589));
        Pair(Dock(855,342,873,60352),Dock(859,1052,357,60352));
        Stop[] cities=[Dock(2,1035,1280,60352),Dock(70,974,1031,60352),Dock(74,973,1015,60352)];
        foreach(var city in cities){
            foreach(var other in cities)if(city!=other)Add(city,other);
            Pair(city,Dock(196,881,1424,60352));
            Pair(city,Dock(219,1320,1006,60352));
        }
        Pair(Dock(219,1320,1006,60352),Dock(196,881,1424,60352));
        AssignColors();
    }
    internal Stop? Find(uint map,uint icon,Vector2 point){
        if(map==750)map=697;
        foreach(var stop in Routes.Keys)
            if(stop.Map==map && stop.Icon==icon && Vector2.DistanceSquared(point,stop.Position)<16)return stop;
        return null;
    }
}

