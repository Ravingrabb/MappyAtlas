using System;
using System.Collections.Generic;
using System.Numerics;
using Stop = Mappy.Windows.TransportRoutes.Stop;

namespace Mappy.Windows;

// Local maps have independent coordinate systems. Never draw another map's
// pixels here. A land connection is a suggestion, not a recorded taxi path.
internal sealed class RouteExits(Func<uint,List<RouteExits.Exit>> read)
{
    internal readonly record struct Exit(uint Map, Vector2 Point, uint Icon);
    private readonly Dictionary<uint,List<Exit>> maps = new();
    private readonly Dictionary<(Stop,Stop),Exit?> cache = new();

    private List<Exit> Exits(uint map)
    {
        if (!maps.TryGetValue(map,out var exits)) maps[map] = exits = read(map);
        return exits;
    }

    internal Exit? Find(Stop from, Stop to)
    {
        if (!cache.TryGetValue((from,to),out var result))
            cache[(from,to)] = result = Resolve(from,to);
        return result;
    }

    private Exit? Resolve(Stop from, Stop to)
    {
        if (from.Map == to.Map) return new Exit(to.Map,to.Position,to.Icon);
        var exits = new List<Exit>(Exits(from.Map));
        float Distance(Exit e) => Vector2.DistanceSquared(from.Position,e.Point);
        exits.Sort((a,b) => Distance(a).CompareTo(Distance(b)));
        if (from.Icon != 60311) {
            // A pier may have several nearby destination labels with icon 0.
            foreach (var e in exits)
                if (e.Map == to.Map && (e.Icon == 0 || e.Icon == from.Icon) && Distance(e) <= 144*144)
                    return e;
            return null;
        }

        // Breadth first, breaking ties by proximity to the departure stand.
        var seen = new HashSet<uint> {from.Map};
        var queue = new Queue<(Exit First,uint Map,int Depth)>();
        foreach (var e in exits) {
            if (e.Icon != 60441 || !seen.Add(e.Map)) continue;
            if (e.Map == to.Map) return e;
            queue.Enqueue((e,e.Map,1));
        }
        while (queue.TryDequeue(out var item)) {
            if (item.Depth >= 4) continue;
            foreach (var e in Exits(item.Map)) {
                if (e.Icon != 60441 || !seen.Add(e.Map)) continue;
                if (e.Map == to.Map) return item.First;
                queue.Enqueue((item.First,e.Map,item.Depth+1));
            }
        }
        return null;
    }
}
