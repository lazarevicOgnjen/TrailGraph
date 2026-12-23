using Neo4j.Driver;

namespace TrailGraph.Endpoints;

public static class TrailsEndpoints
{
    private static readonly HashSet<string> ValidStatuses = ["OPEN", "CLOSED"];
    private static readonly HashSet<string> ValidCriteria = ["FASTEST", "SHORTEST", "EASIEST"];

    public static void MapTrailsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/trails", async (string? mountain, string? status, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var mFilter = string.IsNullOrWhiteSpace(mountain) ? null : mountain.Trim();
            var sFilter = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();

            var res = await session.RunAsync("""
                MATCH (a:Point)-[t:TRAIL]->(b:Point)
                WHERE ($mountain IS NULL OR (a.mountain = $mountain AND b.mountain = $mountain))
                  AND ($status IS NULL OR t.status = $status)
                RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                       t.distance AS distance, t.durationMin AS durationMin,
                       t.difficulty AS difficulty, t.status AS status
                ORDER BY t.id
                """, new { mountain = mFilter, status = sFilter });

            return Results.Ok(await res.ToListAsync(MapTrail));
        });

        app.MapPost("/api/trails", async (CreateTrailReq req, IDriver db) =>
        {
            if (string.IsNullOrWhiteSpace(req.FromId) || string.IsNullOrWhiteSpace(req.ToId) || req.FromId == req.ToId)
                return Results.BadRequest(new { error = "Početna i krajnja tačka moraju biti različite i popunjene." });

            var status = string.IsNullOrWhiteSpace(req.Status) ? "OPEN" : req.Status.Trim().ToUpperInvariant();
            if (req.Distance is < 0 || req.DurationMin is < 0)
                return Results.BadRequest(new { error = "Dužina i trajanje ne mogu biti negativni." });
            if (req.Difficulty is < 1 or > 5 || !ValidStatuses.Contains(status))
                return Results.BadRequest(new { error = "Težina mora biti od 1 do 5, a status OPEN ili CLOSED." });

            await using var session = db.AsyncSession();
            var check = await session.RunAsync("""
                MATCH (a:Point {id: $fromId}), (b:Point {id: $toId})
                RETURN EXISTS { (a)-[:TRAIL]-(b) } AS exists
                """, new { fromId = req.FromId, toId = req.ToId });

            var checkRows = await check.ToListAsync();
            if (checkRows.Count == 0)
                return Results.NotFound(new { error = "Jedna ili obe tačke nisu pronađene." });

            if (checkRows[0]["exists"].As<bool>())
                return Results.Conflict(new { error = "Staza između ove dve tačke već postoji." });

            var id = $"t-{Guid.NewGuid().ToString("N")[..8]}";
            var res = await session.RunAsync("""
                MATCH (a:Point {id: $fromId}), (b:Point {id: $toId})
                WITH a, b,
                     coalesce($distance, round(point.distance(a.location, b.location) / 1000.0, 2)) AS dist
                CREATE (a)-[t:TRAIL {
                    id: $id,
                    distance: dist,
                    durationMin: coalesce($durationMin, toInteger(round(dist * 15.0 + abs(a.elevation - b.elevation) / 10.0))),
                    difficulty: $difficulty,
                    status: $status
                }]->(b)
                RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                       t.distance AS distance, t.durationMin AS durationMin,
                       t.difficulty AS difficulty, t.status AS status
                """, new
            {
                id,
                fromId = req.FromId,
                toId = req.ToId,
                distance = req.Distance,
                durationMin = req.DurationMin,
                difficulty = req.Difficulty,
                status
            });

            var trail = MapTrail(await res.SingleAsync());
            return Results.Created($"/api/trails/{id}", trail);
        });

        app.MapPut("/api/trails/{id}", async (string id, UpdateTrailReq req, IDriver db) =>
        {
            var status = req.Status?.Trim().ToUpperInvariant() ?? "";
            if (req.Distance is < 0 || req.DurationMin is < 0)
                return Results.BadRequest(new { error = "Dužina i trajanje ne mogu biti negativni." });
            if (req.Difficulty is < 1 or > 5 || !ValidStatuses.Contains(status))
                return Results.BadRequest(new { error = "Težina mora biti od 1 do 5, a status OPEN ili CLOSED." });

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (a:Point)-[t:TRAIL {id: $id}]->(b:Point)
                SET t.difficulty = $difficulty,
                    t.status = $status,
                    t.distance = coalesce($distance, t.distance),
                    t.durationMin = coalesce($durationMin, t.durationMin)
                RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                       t.distance AS distance, t.durationMin AS durationMin,
                       t.difficulty AS difficulty, t.status AS status
                """, new
            {
                id,
                difficulty = req.Difficulty,
                status,
                distance = req.Distance,
                durationMin = req.DurationMin
            });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Staza nije pronađena." });

            return Results.Ok(MapTrail(rows[0]));
        });

        app.MapPatch("/api/trails/{id}/status", async (string id, UpdateTrailStatusReq req, IDriver db) =>
        {
            var status = req.Status?.Trim().ToUpperInvariant() ?? "";
            if (!ValidStatuses.Contains(status))
                return Results.BadRequest(new { error = "Status mora biti OPEN ili CLOSED." });

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (a:Point)-[t:TRAIL {id: $id}]->(b:Point)
                SET t.status = $status
                WITH a, b, t
                OPTIONAL MATCH (r:Route)-[v1:VIA]->(a), (r)-[v2:VIA]->(b)
                WHERE abs(v1.seq - v2.seq) = 1
                RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                       t.distance AS distance, t.durationMin AS durationMin,
                       t.difficulty AS difficulty, t.status AS status,
                       collect(DISTINCT CASE WHEN r IS NULL THEN null ELSE {id: r.id, name: r.name} END) AS affectedRoutes
                """, new { id, status });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Staza nije pronađena." });

            var row = rows[0];
            return Results.Ok(new
            {
                trail = MapTrail(row),
                affectedRoutes = row["affectedRoutes"].As<List<object>>()
            });
        });

        app.MapDelete("/api/trails/{id}", async (string id, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var check = await session.RunAsync("""
                MATCH (a:Point)-[t:TRAIL {id: $id}]->(b:Point)
                RETURN EXISTS {
                    MATCH (r:Route)-[v1:VIA]->(a), (r)-[v2:VIA]->(b)
                    WHERE abs(v1.seq - v2.seq) = 1
                } AS inRoute
                """, new { id });

            var rows = await check.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Staza nije pronađena." });

            if (rows[0]["inRoute"].As<bool>())
                return Results.Conflict(new { error = "Staza je deo objavljene rute i ne može biti obrisana." });

            await session.RunAsync("MATCH ()-[t:TRAIL {id: $id}]->() DELETE t", new { id });
            return Results.NoContent();
        });

        app.MapPost("/api/plan/path", async (PlanPathReq req, IDriver db) =>
        {
            var criteria = string.IsNullOrWhiteSpace(req.Criteria) ? "FASTEST" : req.Criteria.Trim().ToUpperInvariant();
            if (!ValidCriteria.Contains(criteria))
                return Results.BadRequest(new { error = "Kriterijum mora biti FASTEST, SHORTEST ili EASIEST." });

            var waypoints = req.WaypointIds is { Count: >= 2 }
                ? req.WaypointIds
                : (!string.IsNullOrWhiteSpace(req.FromId) && !string.IsNullOrWhiteSpace(req.ToId)
                    ? [req.FromId, req.ToId]
                    : new List<string>());

            if (waypoints.Count < 2)
                return Results.BadRequest(new { error = "Potrebne su najmanje dve tačke (početak i cilj)." });

            await using var session = db.AsyncSession();
            var pointNames = await GetPointNamesAsync(session, waypoints);
            if (pointNames is null)
                return Results.NotFound(new { error = "Jedna ili više zadatih tačaka ne postoji." });

            var fullPath = new List<string>();
            var graphName = $"tg-{Guid.NewGuid():N}";

            try
            {
                var projected = await ProjectTrailGraphAsync(session, graphName, criteria, req.MaxDifficulty, []);
                if (!projected)
                    return Results.UnprocessableEntity(new { error = "Nema prohodnih staza za zadate uslove." });

                for (var i = 0; i < waypoints.Count - 1; i++)
                {
                    if (waypoints[i] == waypoints[i + 1])
                        continue;

                    var segment = await RunDijkstraAsync(session, graphName, waypoints[i], waypoints[i + 1]);
                    if (segment is null)
                    {
                        var fromName = pointNames[waypoints[i]];
                        var toName = pointNames[waypoints[i + 1]];
                        return Results.UnprocessableEntity(new
                        {
                            error = $"Ne postoji prohodna putanja između tačaka '{fromName}' i '{toName}'."
                        });
                    }

                    if (fullPath.Count == 0)
                        fullPath.AddRange(segment.Value.PointIds);
                    else
                        fullPath.AddRange(segment.Value.PointIds.Skip(1));
                }
            }
            finally
            {
                await DropGraphSafeAsync(session, graphName);
            }

            if (fullPath.Count < 2)
                return Results.BadRequest(new { error = "Početna i krajnja tačka ne mogu biti iste." });

            return await BuildPathResponseAsync(session, fullPath, waypoints, criteria);
        });

        app.MapPost("/api/plan/circular", async (PlanCircularReq req, IDriver db) =>
        {
            if (string.IsNullOrWhiteSpace(req.StartPointId))
                return Results.BadRequest(new { error = "Početna tačka (startPointId) je obavezna." });

            var criteria = string.IsNullOrWhiteSpace(req.Criteria) ? "FASTEST" : req.Criteria.Trim().ToUpperInvariant();
            if (!ValidCriteria.Contains(criteria))
                return Results.BadRequest(new { error = "Kriterijum mora biti FASTEST, SHORTEST ili EASIEST." });

            var pointsToCheck = string.IsNullOrWhiteSpace(req.ViaPointId)
                ? new List<string> { req.StartPointId }
                : new List<string> { req.StartPointId, req.ViaPointId };

            await using var session = db.AsyncSession();
            var pointNames = await GetPointNamesAsync(session, pointsToCheck);
            if (pointNames is null)
                return Results.NotFound(new { error = "Zadata tačka nije pronađena." });

            var startName = pointNames[req.StartPointId];

            // Varijanta A: Kružna tura od starta do zadatog cilja (viaPointId) i povratak drugom putanjom
            if (!string.IsNullOrWhiteSpace(req.ViaPointId))
            {
                if (req.ViaPointId == req.StartPointId)
                    return Results.BadRequest(new { error = "Odredišna tačka (viaPointId) mora biti različita od početne." });

                var edges = await session.RunAsync("""
                    MATCH (a:Point)-[t:TRAIL]->(b:Point)
                    WHERE t.status = 'OPEN' AND ($maxDifficulty IS NULL OR t.difficulty <= $maxDifficulty)
                      AND t.distance >= 0 AND t.durationMin >= 0
                    RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                           CASE $criteria
                               WHEN 'SHORTEST' THEN toFloat(t.distance)
                               WHEN 'EASIEST' THEN toFloat(t.durationMin * t.difficulty * t.difficulty)
                               ELSE toFloat(t.durationMin)
                           END AS cost
                    ORDER BY t.id
                    """, new { maxDifficulty = req.MaxDifficulty, criteria });

                var trails = await edges.ToListAsync(r => new LoopPlanner.Edge(
                    r["id"].As<string>(), r["fromId"].As<string>(), r["toId"].As<string>(),
                    (decimal)r["cost"].As<double>()));
                var loop = LoopPlanner.Find(trails, req.StartPointId, req.ViaPointId);
                if (loop is null)
                    return Results.UnprocessableEntity(new
                    {
                        error = $"Nema prohodne kružne ture od '{startName}' preko '{pointNames[req.ViaPointId]}' bez ponavljanja staza."
                    });

                return await BuildPathResponseAsync(session, loop, pointsToCheck, criteria);
            }

            // Varijanta B: Automatska kružna tura sa polaskom i povratkom u startPointId
            var neighborsRes = await session.RunAsync("""
                MATCH (s:Point {id: $startId})-[t:TRAIL]-(n:Point)
                WHERE t.status = 'OPEN' AND ($maxDifficulty IS NULL OR t.difficulty <= $maxDifficulty)
                RETURN n.id AS neighborId, t.id AS trailId,
                       CASE $criteria
                           WHEN 'SHORTEST' THEN toFloat(t.distance)
                           WHEN 'EASIEST'  THEN toFloat(t.durationMin * t.difficulty * t.difficulty)
                           ELSE toFloat(t.durationMin)
                       END AS edgeCost
                """, new { startId = req.StartPointId, maxDifficulty = req.MaxDifficulty, criteria });

            var neighbors = await neighborsRes.ToListAsync();
            if (neighbors.Count < 2)
                return Results.UnprocessableEntity(new
                {
                    error = $"Iz tačke '{startName}' nije moguće formirati kružnu turu (slepi krak ili manje od dve otvorene staze)."
                });

            List<string>? bestLoop = null;
            var bestCost = double.MaxValue;

            foreach (var n in neighbors)
            {
                var neighborId = n["neighborId"].As<string>();
                var trailId = n["trailId"].As<string>();
                var edgeCost = n["edgeCost"].As<double>();

                var back = await FindPathOnceAsync(session, neighborId, req.StartPointId, criteria, req.MaxDifficulty, [trailId]);
                if (back is null)
                    continue;

                var totalCost = edgeCost + back.Value.Cost;
                if (totalCost < bestCost)
                {
                    bestCost = totalCost;
                    bestLoop = [req.StartPointId, .. back.Value.PointIds];
                }
            }

            if (bestLoop is null)
                return Results.UnprocessableEntity(new
                {
                    error = "Nije pronađena kružna tura bez ponavljanja staza iz ove tačke."
                });

            return await BuildPathResponseAsync(session, bestLoop, [req.StartPointId], criteria);
        });
    }

    private static async Task<Dictionary<string, string>?> GetPointNamesAsync(IAsyncSession session, IEnumerable<string> ids)
    {
        var distinctIds = ids.Distinct().ToList();
        var res = await session.RunAsync(
            "MATCH (p:Point) WHERE p.id IN $ids RETURN p.id AS id, p.name AS name",
            new { ids = distinctIds });

        var rows = await res.ToListAsync();
        if (rows.Count != distinctIds.Count)
            return null;

        return rows.ToDictionary(r => r["id"].As<string>(), r => r["name"].As<string>());
    }

    private static async Task<bool> ProjectTrailGraphAsync(
        IAsyncSession session,
        string graphName,
        string criteria,
        int? maxDifficulty,
        List<string> excludedTrailIds)
    {
        var res = await session.RunAsync("""
            MATCH (a:Point)-[t:TRAIL]-(b:Point)
            WHERE t.status = 'OPEN'
              AND ($maxDifficulty IS NULL OR t.difficulty <= $maxDifficulty)
              AND NOT t.id IN $excludedTrailIds
            WITH gds.graph.project(
                $graphName,
                a,
                b,
                {
                    relationshipProperties: {
                        cost: CASE $criteria
                            WHEN 'SHORTEST' THEN toFloat(t.distance)
                            WHEN 'EASIEST'  THEN toFloat(t.durationMin * t.difficulty * t.difficulty)
                            ELSE toFloat(t.durationMin)
                        END
                    }
                }
            ) AS g
            RETURN g.nodeCount AS nodeCount
            """, new
        {
            graphName,
            criteria,
            maxDifficulty,
            excludedTrailIds
        });

        var rows = await res.ToListAsync();
        return rows.Count > 0 && rows[0]["nodeCount"].As<long>() > 0;
    }

    private static async Task<(List<string> PointIds, double Cost)?> RunDijkstraAsync(
        IAsyncSession session,
        string graphName,
        string fromId,
        string toId)
    {
        try
        {
            var res = await session.RunAsync("""
                MATCH (source:Point {id: $fromId}), (target:Point {id: $toId})
                CALL gds.shortestPath.dijkstra.stream($graphName, {
                    sourceNode: source,
                    targetNode: target,
                    relationshipWeightProperty: 'cost'
                })
                YIELD nodeIds, totalCost
                RETURN [nid IN nodeIds | gds.util.asNode(nid).id] AS pointIds, totalCost
                """, new { graphName, fromId, toId });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return null;

            return (
                rows[0]["pointIds"].As<List<string>>(),
                rows[0]["totalCost"].As<double>()
            );
        }
        catch (Neo4jException ex) when (
        ex.Message.Contains("do not exist", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase)){
            return null;
        }
    }

    private static async Task<(List<string> PointIds, double Cost)?> FindPathOnceAsync(
        IAsyncSession session,
        string fromId,
        string toId,
        string criteria,
        int? maxDifficulty,
        List<string> excludedTrailIds)
    {
        var graphName = $"tg-{Guid.NewGuid():N}";
        try
        {
            var projected = await ProjectTrailGraphAsync(session, graphName, criteria, maxDifficulty, excludedTrailIds);
            if (!projected)
                return null;

            return await RunDijkstraAsync(session, graphName, fromId, toId);
        }
        finally
        {
            await DropGraphSafeAsync(session, graphName);
        }
    }

    private static async Task DropGraphSafeAsync(IAsyncSession session, string graphName)
    {
        try
        {
            await session.RunAsync("CALL gds.graph.drop($graphName, false) YIELD graphName RETURN graphName", new { graphName });
        }
        catch
        {
            // Ignoriši ako graf nije ni bio projektovan
        }
    }

    private static async Task<IResult> BuildPathResponseAsync(
        IAsyncSession session,
        List<string> pointIds,
        List<string> waypointIds,
        string criteria)
    {
        var pointsRes = await session.RunAsync("""
            UNWIND range(0, size($pointIds) - 1) AS i
            MATCH (p:Point {id: $pointIds[i]})
            RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                   p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation
            ORDER BY i ASC
            """, new { pointIds });

        var points = await pointsRes.ToListAsync(r => new
        {
            id = r["id"].As<string>(),
            name = r["name"].As<string>(),
            type = r["type"].As<string>(),
            mountain = r["mountain"].As<string>(),
            lat = r["lat"].As<double>(),
            lon = r["lon"].As<double>(),
            elevation = r["elevation"].As<int>()
        });

        var trailsRes = await session.RunAsync("""
            UNWIND range(0, size($pointIds) - 2) AS i
            MATCH (a:Point {id: $pointIds[i]})-[t:TRAIL]-(b:Point {id: $pointIds[i + 1]})
            WHERE t.status = 'OPEN'
            RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                   t.distance AS distance, t.durationMin AS durationMin,
                   t.difficulty AS difficulty, t.status AS status,
                   CASE WHEN b.elevation > a.elevation THEN b.elevation - a.elevation ELSE 0 END AS elevGain
            ORDER BY i ASC
            """, new { pointIds });

        var trailRecords = await trailsRes.ToListAsync();
        if (trailRecords.Count != pointIds.Count - 1 || points.Count != pointIds.Count)
            return Results.Conflict(new { error = "Mreža se promenila. Izračunaj rutu ponovo." });

        var trails = trailRecords.Select(MapTrail).ToList();

        var totalDistance = Math.Round(trailRecords.Sum(r => r["distance"].As<double>()), 2);
        var totalDurationMin = trailRecords.Sum(r => r["durationMin"].As<int>());
        var elevationGain = trailRecords.Sum(r => r["elevGain"].As<int>());
        var maxDifficulty = trailRecords.Count > 0 ? trailRecords.Max(r => r["difficulty"].As<int>()) : 0;

        return Results.Ok(new
        {
            criteria,
            pointIds,
            waypointIds,
            totalDistance,
            totalDurationMin,
            elevationGain,
            maxDifficulty,
            points,
            trails
        });
    }

    private static object MapTrail(IRecord r) => new
    {
        id = r["id"].As<string>(),
        fromId = r["fromId"].As<string>(),
        toId = r["toId"].As<string>(),
        distance = r["distance"].As<double>(),
        durationMin = r["durationMin"].As<int>(),
        difficulty = r["difficulty"].As<int>(),
        status = r["status"].As<string>()
    };

    private record CreateTrailReq(string FromId, string ToId, int Difficulty, string? Status, double? Distance, int? DurationMin);
    private record UpdateTrailReq(int Difficulty, string Status, double? Distance, int? DurationMin);
    private record UpdateTrailStatusReq(string Status);
    private record PlanPathReq(string? FromId, string? ToId, List<string>? WaypointIds, string? Criteria, int? MaxDifficulty);
    private record PlanCircularReq(string StartPointId, string? ViaPointId, string? Criteria, int? MaxDifficulty);
}