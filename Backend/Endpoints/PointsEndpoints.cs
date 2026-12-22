using Neo4j.Driver;

namespace TrailGraph.Endpoints;

public static class PointsEndpoints
{
    private static readonly HashSet<string> ValidTypes =
        ["SUMMIT", "HUT", "SPRING", "JUNCTION", "SADDLE", "OTHER"];

    public static void MapPointsEndpoints(this WebApplication app)
    {
        app.MapGet("/api/network", async (string? mountain, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var filter = string.IsNullOrWhiteSpace(mountain) ? null : mountain.Trim();

            var pointsRes = await session.RunAsync("""
                MATCH (p:Point)
                WHERE $mountain IS NULL OR p.mountain = $mountain
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation
                ORDER BY p.name
                """, new { mountain = filter });

            var points = await pointsRes.ToListAsync(MapPoint);

            var trailsRes = await session.RunAsync("""
                MATCH (a:Point)-[t:TRAIL]->(b:Point)
                WHERE $mountain IS NULL OR (a.mountain = $mountain AND b.mountain = $mountain)
                RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                       t.distance AS distance, t.durationMin AS durationMin,
                       t.difficulty AS difficulty, t.status AS status
                """, new { mountain = filter });

            var trails = await trailsRes.ToListAsync(MapTrail);

            return Results.Ok(new { points, trails });
        });

        app.MapGet("/api/points", async (string? mountain, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var filter = string.IsNullOrWhiteSpace(mountain) ? null : mountain.Trim();

            var res = await session.RunAsync("""
                MATCH (p:Point)
                WHERE $mountain IS NULL OR p.mountain = $mountain
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation
                ORDER BY p.name
                """, new { mountain = filter });

            return Results.Ok(await res.ToListAsync(MapPoint));
        });

        app.MapGet("/api/points/search", async (string? q, IDriver db) =>
        {
            if (string.IsNullOrWhiteSpace(q))
                return Results.Ok(Array.Empty<object>());

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (p:Point)
                WHERE toLower(p.name) CONTAINS toLower($q)
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation
                ORDER BY p.name
                LIMIT 10
                """, new { q = q.Trim() });

            return Results.Ok(await res.ToListAsync(MapPoint));
        });

        app.MapGet("/api/points/nearest", async (double? lat, double? lon, IDriver db) =>
        {
            if (!lat.HasValue || !lon.HasValue)
                return Results.BadRequest(new { error = "Parametri lat i lon su obavezni." });

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (p:Point)
                WITH p, point.distance(p.location, point({latitude: $lat, longitude: $lon})) AS dist
                ORDER BY dist ASC
                LIMIT 1
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation,
                       toInteger(round(dist)) AS distanceMeters
                """, new { lat = lat.Value, lon = lon.Value });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Nema tačaka u bazi." });

            var r = rows[0];
            return Results.Ok(new
            {
                id = r["id"].As<string>(),
                name = r["name"].As<string>(),
                type = r["type"].As<string>(),
                mountain = r["mountain"].As<string>(),
                lat = r["lat"].As<double>(),
                lon = r["lon"].As<double>(),
                elevation = r["elevation"].As<int>(),
                distanceMeters = r["distanceMeters"].As<long>()
            });
        });

        app.MapGet("/api/points/{id}", async (string id, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (p:Point {id: $id})
                OPTIONAL MATCH (p)-[t:TRAIL]-(n:Point)
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation,
                       collect(CASE WHEN t IS NULL THEN null ELSE {
                           point: {
                               id: n.id, name: n.name, type: n.type, mountain: n.mountain,
                               lat: n.location.latitude, lon: n.location.longitude, elevation: n.elevation
                           },
                           trail: {
                               id: t.id, fromId: startNode(t).id, toId: endNode(t).id,
                               distance: t.distance, durationMin: t.durationMin,
                               difficulty: t.difficulty, status: t.status
                           }
                       } END) AS neighbors
                """, new { id });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Tačka nije pronađena." });

            var r = rows[0];
            return Results.Ok(new
            {
                id = r["id"].As<string>(),
                name = r["name"].As<string>(),
                type = r["type"].As<string>(),
                mountain = r["mountain"].As<string>(),
                lat = r["lat"].As<double>(),
                lon = r["lon"].As<double>(),
                elevation = r["elevation"].As<int>(),
                neighbors = r["neighbors"].As<List<object>>()
            });
        });

        app.MapPost("/api/points", async (CreatePointReq req, IDriver db) =>
        {
            var type = req.Type?.Trim().ToUpperInvariant() ?? "";
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Mountain) || !ValidTypes.Contains(type))
                return Results.BadRequest(new { error = "Neispravan naziv, planina ili tip tačke." });

            if (req.Lat is < -90 or > 90 || req.Lon is < -180 or > 180)
                return Results.BadRequest(new { error = "Koordinate su van dozvoljenog opsega." });

            var id = Guid.NewGuid().ToString();
            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                CREATE (p:Point {
                    id: $id,
                    name: $name,
                    type: $type,
                    mountain: $mountain,
                    location: point({longitude: $lon, latitude: $lat}),
                    elevation: $elevation
                })
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation
                """, new
            {
                id,
                name = req.Name.Trim(),
                type,
                mountain = req.Mountain.Trim(),
                lat = req.Lat,
                lon = req.Lon,
                elevation = req.Elevation
            });

            var point = MapPoint(await res.SingleAsync());
            return Results.Created($"/api/points/{id}", point);
        });

        app.MapPut("/api/points/{id}", async (string id, UpdatePointReq req, IDriver db) =>
        {
            var type = req.Type?.Trim().ToUpperInvariant() ?? "";
            if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Mountain) || !ValidTypes.Contains(type))
                return Results.BadRequest(new { error = "Neispravan naziv, planina ili tip tačke." });

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (p:Point {id: $id})
                SET p.name = $name,
                    p.type = $type,
                    p.mountain = $mountain,
                    p.elevation = $elevation
                RETURN p.id AS id, p.name AS name, p.type AS type, p.mountain AS mountain,
                       p.location.latitude AS lat, p.location.longitude AS lon, p.elevation AS elevation
                """, new
            {
                id,
                name = req.Name.Trim(),
                type,
                mountain = req.Mountain.Trim(),
                elevation = req.Elevation
            });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Tačka nije pronađena." });

            return Results.Ok(MapPoint(rows[0]));
        });

        app.MapDelete("/api/points/{id}", async (string id, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var check = await session.RunAsync("""
                MATCH (p:Point {id: $id})
                RETURN EXISTS { (:Route)-[:VIA]->(p) } AS inRoute
                """, new { id });

            var rows = await check.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Tačka nije pronađena." });

            if (rows[0]["inRoute"].As<bool>())
                return Results.Conflict(new { error = "Tačka je deo postojeće rute i ne može biti obrisana." });

            await session.RunAsync("MATCH (p:Point {id: $id}) DETACH DELETE p", new { id });
            return Results.NoContent();
        });
    }

    private static object MapPoint(IRecord r) => new
    {
        id = r["id"].As<string>(),
        name = r["name"].As<string>(),
        type = r["type"].As<string>(),
        mountain = r["mountain"].As<string>(),
        lat = r["lat"].As<double>(),
        lon = r["lon"].As<double>(),
        elevation = r["elevation"].As<int>()
    };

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

    private record CreatePointReq(string Name, string Type, string Mountain, double Lat, double Lon, int Elevation);
    private record UpdatePointReq(string Name, string Type, string Mountain, int Elevation);
}