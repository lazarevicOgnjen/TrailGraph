namespace TrailGraph.Endpoints;

// Dve putanje od početka do cilja moraju deliti kapacitet iste staze u oba smera.
internal static class LoopPlanner
{
    internal sealed record Edge(string Id, string From, string To, decimal Cost)
    {
        public Edge Reverse() => this with { From = To, To = From };
    }

    internal static List<string>? Find(List<Edge> trails, string start, string via)
    {
        var arcs = trails.SelectMany(t => new[] { t, t.Reverse() }).ToList();
        var first = ShortestPath(arcs, start, via);
        if (first is null) return null;

        // Rezidualni graf dopušta poništavanje dela prvog puta uz povraćaj cene.
        // Tako prva najkraća putanja ne može da blokira jedini mogući povratak.
        var flow = first.ToDictionary(e => e.Id);
        var residual = arcs.Where(e => !flow.ContainsKey(e.Id)).ToList();
        residual.AddRange(first.Select(e => e.Reverse() with { Cost = -e.Cost }));

        var second = ShortestPath(residual, start, via);
        if (second is null) return null;
        foreach (var edge in second)
        {
            if (!flow.Remove(edge.Id))
                flow.Add(edge.Id, edge);
        }

        // Rastavi tok na dva puta i obrni drugi za povratak.
        var outbound = ShortestPath(flow.Values.ToList(), start, via)!;
        foreach (var edge in outbound) flow.Remove(edge.Id);
        var inbound = ShortestPath(flow.Values.ToList(), start, via)!;
        return [start, .. outbound.Select(e => e.To), .. inbound.AsEnumerable().Reverse().Select(e => e.From)];
    }

    // Bellman–Ford podržava negativne cene povratnih grana u rezidualnom grafu.
    private static List<Edge>? ShortestPath(List<Edge> arcs, string start, string via)
    {
        var vertexCount = arcs.Select(e => e.From).Union(arcs.Select(e => e.To)).Count();
        var distance = new Dictionary<string, decimal> { [start] = 0 };
        var previous = new Dictionary<string, Edge>();
        for (int i = 1; i < vertexCount; i++)
        {
            var changed = false;
            foreach (var edge in arcs)
            {
                if (!distance.TryGetValue(edge.From, out var cost)) continue;
                var candidate = cost + edge.Cost;
                if (distance.TryGetValue(edge.To, out var best) && best <= candidate) continue;
                distance[edge.To] = candidate;
                previous[edge.To] = edge;
                changed = true;
            }
            if (!changed) break;
        }

        if (!previous.ContainsKey(via)) return null;
        var path = new List<Edge>();
        for (var current = via; current != start; current = previous[current].From)
            path.Add(previous[current]);
        path.Reverse();
        return path;
    }
}
