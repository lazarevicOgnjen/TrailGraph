using Neo4j.Driver;

namespace TrailGraph.Endpoints;

public static class RoutesEndpoints
{
    public static void MapRoutesEndpoints(this WebApplication app)
    {
        // ==================== KORISNICI ====================

        app.MapGet("/api/users", async (IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (u:User)
                OPTIONAL MATCH (u)-[:CREATED]->(r:Route)
                WITH u, count(DISTINCT r) AS routesCount
                OPTIONAL MATCH (u)-[rt:RATED]->(:Route)
                RETURN u.id AS id,
                       u.username AS username,
                       coalesce(u.displayName, u.name, u.username) AS displayName,
                       routesCount,
                       count(rt) AS ratingsCount
                ORDER BY u.username
                """);

            var users = await res.ToListAsync(r => new
            {
                id = r["id"].As<string>(),
                username = r["username"].As<string>(),
                displayName = r["displayName"].As<string>(),
                routesCount = r["routesCount"].As<long>(),
                ratingsCount = r["ratingsCount"].As<long>()
            });

            return Results.Ok(users);
        });

        app.MapGet("/api/users/{id}", async (string id, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (u:User {id: $id})
                OPTIONAL MATCH (u)-[:CREATED]->(r:Route)
                WITH u, collect(CASE WHEN r IS NULL THEN null ELSE {
                    id: r.id,
                    name: r.name,
                    mountain: coalesce(r.mountain, ''),
                    totalDistance: coalesce(toFloat(r.totalDistance), toFloat(r.distance), 0.0),
                    totalDurationMin: coalesce(toInteger(r.totalDurationMin), toInteger(r.durationMin), 0)
                } END) AS createdRoutes
                OPTIONAL MATCH (u)-[rt:RATED]->(rr:Route)
                RETURN u.id AS id,
                       u.username AS username,
                       coalesce(u.displayName, u.name, u.username) AS displayName,
                       createdRoutes,
                       collect(CASE WHEN rr IS NULL THEN null ELSE {
                           routeId: rr.id,
                           routeName: rr.name,
                           score: toInteger(coalesce(rt.score, rt.rating, 0)),
                           comment: coalesce(rt.comment, '')
                       } END) AS ratings
                """, new { id });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Korisnik nije pronađen." });

            var r = rows[0];
            return Results.Ok(new
            {
                id = r["id"].As<string>(),
                username = r["username"].As<string>(),
                displayName = r["displayName"].As<string>(),
                createdRoutes = r["createdRoutes"].As<List<object>>(),
                ratings = r["ratings"].As<List<object>>()
            });
        });

        // ==================== RUTE I FEED ====================

        app.MapGet("/api/routes", async (string? mountain, string? userId, string? sort, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var mFilter = string.IsNullOrWhiteSpace(mountain) ? null : mountain.Trim();
            var uFilter = string.IsNullOrWhiteSpace(userId) ? null : userId.Trim();
            var sortMode = string.Equals(sort, "rating", StringComparison.OrdinalIgnoreCase) ? "RATING" : "NEWEST";

            var res = await session.RunAsync("""
                MATCH (r:Route)
                OPTIONAL MATCH (u:User)-[:CREATED]->(r)
                OPTIONAL MATCH (r)-[v:VIA]->(p:Point)
                WITH r, u, v, p
                ORDER BY v.seq ASC
                WITH r, u,
                     collect(p.id) AS pointIds,
                     collect(p.mountain) AS pointMountains
                WITH r, u, pointIds,
                     coalesce(r.mountain, head([m IN pointMountains WHERE m IS NOT NULL]), '') AS mountain
                WHERE ($mountain IS NULL OR mountain = $mountain)
                  AND ($userId IS NULL OR u.id = $userId)
                OPTIONAL MATCH (:User)-[rt:RATED]->(r)
                WITH r, u, pointIds, mountain,
                     coalesce(round(avg(toFloat(coalesce(rt.score, rt.rating))), 2), 0.0) AS avgRating,
                     count(rt) AS ratingsCount
                OPTIONAL MATCH (r)-[v1:VIA]->(a:Point), (r)-[v2:VIA]->(b:Point), (a)-[t:TRAIL]-(b)
                WHERE v2.seq = v1.seq + 1 AND t.status = 'CLOSED'
                WITH r, u, pointIds, mountain, avgRating, ratingsCount,
                     count(DISTINCT t.id) AS closedTrailsCount
                RETURN r.id AS id,
                       r.name AS name,
                       coalesce(r.description, '') AS description,
                       mountain,
                       coalesce(toFloat(r.totalDistance), toFloat(r.distance), 0.0) AS totalDistance,
                       coalesce(toInteger(r.totalDurationMin), toInteger(r.durationMin), 0) AS totalDurationMin,
                       coalesce(toInteger(r.elevationGain), 0) AS elevationGain,
                       coalesce(toInteger(r.maxDifficulty), 0) AS maxDifficulty,
                       coalesce(toString(r.createdAt), '') AS createdAt,
                       CASE WHEN u IS NULL THEN null ELSE {
                           id: u.id,
                           username: u.username,
                           displayName: coalesce(u.displayName, u.name, u.username)
                       } END AS author,
                       pointIds,
                       avgRating,
                       ratingsCount,
                       closedTrailsCount > 0 AS hasClosedTrail,
                       closedTrailsCount
                ORDER BY CASE WHEN $sortMode = 'RATING' THEN avgRating ELSE 0.0 END DESC,
                         createdAt DESC,
                         r.name ASC
                """, new { mountain = mFilter, userId = uFilter, sortMode });

            return Results.Ok(await res.ToListAsync(MapRouteSummary));
        });

        app.MapGet("/api/routes/recommendations", async (string? userId, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var uFilter = string.IsNullOrWhiteSpace(userId) ? null : userId.Trim();

            var res = await session.RunAsync("""
                MATCH (r:Route)
                WHERE $userId IS NULL
                   OR NOT EXISTS { (:User {id: $userId})-[:CREATED|RATED]->(r) }
                OPTIONAL MATCH (r)-[v1:VIA]->(a:Point), (r)-[v2:VIA]->(b:Point), (a)-[t:TRAIL]-(b)
                WHERE v2.seq = v1.seq + 1 AND t.status = 'CLOSED'
                WITH r, count(DISTINCT t.id) AS closedTrailsCount
                WHERE closedTrailsCount = 0
                OPTIONAL MATCH (u:User)-[:CREATED]->(r)
                OPTIONAL MATCH (r)-[v:VIA]->(p:Point)
                WITH r, u, v, p
                ORDER BY v.seq ASC
                WITH r, u,
                     collect(p.id) AS pointIds,
                     coalesce(r.mountain, head([m IN collect(p.mountain) WHERE m IS NOT NULL]), '') AS mountain
                OPTIONAL MATCH (:User)-[rt:RATED]->(r)
                WITH r, u, pointIds, mountain,
                     coalesce(round(avg(toFloat(coalesce(rt.score, rt.rating))), 2), 0.0) AS avgRating,
                     count(rt) AS ratingsCount
                OPTIONAL MATCH (me:User {id: $userId})-[myR:RATED]->(shared:Route)<-[otherR:RATED]-(peer:User)-[peerR:RATED]->(r)
                WHERE coalesce(myR.score, myR.rating, 0) >= 4
                  AND coalesce(otherR.score, otherR.rating, 0) >= 4
                  AND coalesce(peerR.score, peerR.rating, 0) >= 4
                  AND peer <> me
                WITH r, u, pointIds, mountain, avgRating, ratingsCount,
                     count(DISTINCT peer) AS collaborativeScore
                RETURN r.id AS id,
                       r.name AS name,
                       coalesce(r.description, '') AS description,
                       mountain,
                       coalesce(toFloat(r.totalDistance), toFloat(r.distance), 0.0) AS totalDistance,
                       coalesce(toInteger(r.totalDurationMin), toInteger(r.durationMin), 0) AS totalDurationMin,
                       coalesce(toInteger(r.elevationGain), 0) AS elevationGain,
                       coalesce(toInteger(r.maxDifficulty), 0) AS maxDifficulty,
                       coalesce(toString(r.createdAt), '') AS createdAt,
                       CASE WHEN u IS NULL THEN null ELSE {
                           id: u.id,
                           username: u.username,
                           displayName: coalesce(u.displayName, u.name, u.username)
                       } END AS author,
                       pointIds,
                       avgRating,
                       ratingsCount,
                       false AS hasClosedTrail,
                       0 AS closedTrailsCount,
                       collaborativeScore
                ORDER BY collaborativeScore DESC, avgRating DESC, ratingsCount DESC
                LIMIT 5
                """, new { userId = uFilter });

            var recs = await res.ToListAsync(r => new
            {
                id = r["id"].As<string>(),
                name = r["name"].As<string>(),
                description = r["description"].As<string>(),
                mountain = r["mountain"].As<string>(),
                totalDistance = r["totalDistance"].As<double>(),
                totalDurationMin = r["totalDurationMin"].As<int>(),
                elevationGain = r["elevationGain"].As<int>(),
                maxDifficulty = r["maxDifficulty"].As<int>(),
                createdAt = r["createdAt"].As<string>(),
                author = r["author"],
                pointIds = r["pointIds"].As<List<string>>(),
                avgRating = r["avgRating"].As<double>(),
                ratingsCount = r["ratingsCount"].As<long>(),
                hasClosedTrail = false,
                reason = r["collaborativeScore"].As<long>() > 0
                    ? "Korisnici sa sličnim ukusom visoko su ocenili ovu rutu"
                    : "Najbolje ocenjena prohodna ruta"
            });

            return Results.Ok(recs);
        });

        app.MapGet("/api/routes/{id}", async (string id, IDriver db) =>
        {
            await using var session = db.AsyncSession();
            var routeRes = await session.RunAsync("""
                MATCH (r:Route {id: $id})
                OPTIONAL MATCH (u:User)-[:CREATED]->(r)
                OPTIONAL MATCH (r)-[v:VIA]->(p:Point)
                WITH r, u, v, p
                ORDER BY v.seq ASC
                WITH r, u,
                     collect(CASE WHEN p IS NULL THEN null ELSE {
                         id: p.id,
                         name: p.name,
                         type: p.type,
                         mountain: p.mountain,
                         lat: p.location.latitude,
                         lon: p.location.longitude,
                         elevation: p.elevation
                     } END) AS points,
                     collect(p.id) AS pointIds,
                     coalesce(r.mountain, head([m IN collect(p.mountain) WHERE m IS NOT NULL]), '') AS mountain
                OPTIONAL MATCH (rater:User)-[rt:RATED]->(r)
                WITH r, u, points, pointIds, mountain,
                     coalesce(round(avg(toFloat(coalesce(rt.score, rt.rating))), 2), 0.0) AS avgRating,
                     count(rt) AS ratingsCount,
                     collect(CASE WHEN rt IS NULL THEN null ELSE {
                         userId: rater.id,
                         username: rater.username,
                         displayName: coalesce(rater.displayName, rater.name, rater.username),
                         score: toInteger(coalesce(rt.score, rt.rating, 0)),
                         comment: coalesce(rt.comment, ''),
                         createdAt: coalesce(toString(rt.createdAt), '')
                     } END) AS ratings
                RETURN r.id AS id,
                       r.name AS name,
                       coalesce(r.description, '') AS description,
                       mountain,
                       coalesce(toFloat(r.totalDistance), toFloat(r.distance), 0.0) AS totalDistance,
                       coalesce(toInteger(r.totalDurationMin), toInteger(r.durationMin), 0) AS totalDurationMin,
                       coalesce(toInteger(r.elevationGain), 0) AS elevationGain,
                       coalesce(toInteger(r.maxDifficulty), 0) AS maxDifficulty,
                       coalesce(toString(r.createdAt), '') AS createdAt,
                       CASE WHEN u IS NULL THEN null ELSE {
                           id: u.id,
                           username: u.username,
                           displayName: coalesce(u.displayName, u.name, u.username)
                       } END AS author,
                       pointIds,
                       points,
                       avgRating,
                       ratingsCount,
                       ratings
                """, new { id });

            var rows = await routeRes.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Ruta nije pronađena." });

            var r = rows[0];
            var pointIds = r["pointIds"].As<List<string>>();

            var trails = new List<object>();
            var hasClosedTrail = false;

            if (pointIds.Count >= 2)
            {
                var trailsRes = await session.RunAsync("""
                    UNWIND range(0, size($pointIds) - 2) AS i
                    MATCH (a:Point {id: $pointIds[i]})-[t:TRAIL]-(b:Point {id: $pointIds[i + 1]})
                    RETURN t.id AS id, a.id AS fromId, b.id AS toId,
                           t.distance AS distance, t.durationMin AS durationMin,
                           t.difficulty AS difficulty, t.status AS status
                    ORDER BY i ASC
                    """, new { pointIds });

                var trailRows = await trailsRes.ToListAsync();
                hasClosedTrail = trailRows.Any(tr => tr["status"].As<string>() == "CLOSED");
                trails = trailRows.Select(tr => (object)new
                {
                    id = tr["id"].As<string>(),
                    fromId = tr["fromId"].As<string>(),
                    toId = tr["toId"].As<string>(),
                    distance = tr["distance"].As<double>(),
                    durationMin = tr["durationMin"].As<int>(),
                    difficulty = tr["difficulty"].As<int>(),
                    status = tr["status"].As<string>()
                }).ToList();
            }

            return Results.Ok(new
            {
                id = r["id"].As<string>(),
                name = r["name"].As<string>(),
                description = r["description"].As<string>(),
                mountain = r["mountain"].As<string>(),
                totalDistance = r["totalDistance"].As<double>(),
                totalDurationMin = r["totalDurationMin"].As<int>(),
                elevationGain = r["elevationGain"].As<int>(),
                maxDifficulty = r["maxDifficulty"].As<int>(),
                createdAt = r["createdAt"].As<string>(),
                author = r["author"],
                pointIds,
                points = r["points"].As<List<object>>(),
                trails,
                hasClosedTrail,
                avgRating = r["avgRating"].As<double>(),
                ratingsCount = r["ratingsCount"].As<long>(),
                ratings = r["ratings"].As<List<object>>()
            });
        });

        var writes = app.MapGroup("/api/routes").AddEndpointFilter(UserAccounts.RequireUser);

        writes.MapPost("", async (CreateRouteReq req, HttpContext context, IDriver db) =>
        {
            var userId = context.SignedInId();
            if (req.UserId is not null && req.UserId != userId) return WrongUser();
            if (string.IsNullOrWhiteSpace(req.Name))
                return Results.BadRequest(new { error = "Naziv rute je obavezan." });

            if (req.PointIds is null || req.PointIds.Count < 2)
                return Results.BadRequest(new { error = "Ruta mora sadržati najmanje dve tačke." });

            await using var session = db.AsyncSession();

            // Zaključaj deonice po ID-u pre provere statusa i zadrži zaključavanje do upisa.
            await using var tx = await session.BeginTransactionAsync();
            var segRes = await tx.RunAsync("""
                UNWIND range(0, size($pointIds) - 2) AS i
                MATCH (a:Point {id: $pointIds[i]})-[t:TRAIL]-(b:Point {id: $pointIds[i + 1]})
                WITH i, a, b, t ORDER BY t.id
                SET t.status = t.status
                RETURN i,
                       a.mountain AS mountain,
                       t.status AS status,
                       coalesce(t.distance, 0.0) AS distance,
                       coalesce(t.durationMin, 0) AS durationMin,
                       coalesce(t.difficulty, 0) AS difficulty,
                       CASE WHEN a IS NOT NULL AND b IS NOT NULL AND b.elevation > a.elevation
                            THEN b.elevation - a.elevation ELSE 0 END AS elevGain
                ORDER BY i ASC
                """, new { pointIds = req.PointIds });

            var segRows = await segRes.ToListAsync();
            if (segRows.Count != req.PointIds.Count - 1 || segRows.Select(row => row["i"].As<int>()).Distinct().Count() != segRows.Count)
                return Results.BadRequest(new { error = "Između svake dve uzastopne tačke u ruti mora postojati staza." });

            if (segRows.Any(row => row["status"] as string != "OPEN"))
                return Results.Conflict(new { error = "Ruta sadrži zatvorenu stazu. Izračunaj novu putanju." });

            var totalDistance = Math.Round(segRows.Sum(row => row["distance"].As<double>()), 2);
            var totalDurationMin = segRows.Sum(row => row["durationMin"].As<int>());
            var elevationGain = segRows.Sum(row => row["elevGain"].As<int>());
            var maxDifficulty = segRows.Max(row => row["difficulty"].As<int>());
            var mountain = !string.IsNullOrWhiteSpace(req.Mountain)
                ? req.Mountain.Trim()
                : (segRows[0]["mountain"]?.As<string>() ?? "");

            var id = $"r-{Guid.NewGuid().ToString("N")[..8]}";
            var createRes = await tx.RunAsync("""
                MATCH (u:User {id: $userId})
                CREATE (r:Route {
                    id: $id,
                    name: $name,
                    description: $description,
                    mountain: $mountain,
                    totalDistance: $totalDistance,
                    totalDurationMin: $totalDurationMin,
                    elevationGain: $elevationGain,
                    maxDifficulty: $maxDifficulty,
                    createdAt: datetime()
                })
                CREATE (u)-[:CREATED]->(r)
                WITH r, u
                UNWIND range(0, size($pointIds) - 1) AS i
                MATCH (p:Point {id: $pointIds[i]})
                CREATE (r)-[:VIA {seq: i}]->(p)
                WITH DISTINCT r, u
                RETURN r.id AS id,
                       r.name AS name,
                       r.description AS description,
                       r.mountain AS mountain,
                       r.totalDistance AS totalDistance,
                       r.totalDurationMin AS totalDurationMin,
                       r.elevationGain AS elevationGain,
                       r.maxDifficulty AS maxDifficulty,
                       toString(r.createdAt) AS createdAt,
                       {
                           id: u.id,
                           username: u.username,
                           displayName: coalesce(u.displayName, u.name, u.username)
                       } AS author
                """, new
            {
                id,
                userId,
                name = req.Name.Trim(),
                description = req.Description?.Trim() ?? "",
                mountain,
                totalDistance,
                totalDurationMin,
                elevationGain,
                maxDifficulty,
                pointIds = req.PointIds
            });

            var rec = await createRes.SingleAsync();
            await tx.CommitAsync();
            var created = new
            {
                id = rec["id"].As<string>(),
                name = rec["name"].As<string>(),
                description = rec["description"].As<string>(),
                mountain = rec["mountain"].As<string>(),
                totalDistance = rec["totalDistance"].As<double>(),
                totalDurationMin = rec["totalDurationMin"].As<int>(),
                elevationGain = rec["elevationGain"].As<int>(),
                maxDifficulty = rec["maxDifficulty"].As<int>(),
                createdAt = rec["createdAt"].As<string>(),
                author = rec["author"],
                pointIds = req.PointIds,
                avgRating = 0.0,
                ratingsCount = 0L,
                hasClosedTrail = false
            };

            return Results.Created($"/api/routes/{id}", created);
        });

        writes.MapPut("/{id}", async (string id, UpdateRouteReq req, HttpContext context, IDriver db) =>
        {
            var userId = context.SignedInId();
            if (req.UserId is not null && req.UserId != userId) return WrongUser();
            if (string.IsNullOrWhiteSpace(req.Name))
                return Results.BadRequest(new { error = "Naziv rute je obavezan." });

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (r:Route {id: $id})
                WITH r, EXISTS { (:User {id: $userId})-[:CREATED]->(r) } AS owned
                FOREACH (_ IN CASE WHEN owned THEN [1] ELSE [] END |
                    SET r.name = $name, r.description = $description)
                RETURN owned, r.name AS name, r.description AS description
                """, new { id, userId, name = req.Name.Trim(), description = req.Description?.Trim() ?? "" });

            var row = (await res.ToListAsync()).SingleOrDefault();
            if (row is null) return Results.NotFound(new { error = "Ruta nije pronađena." });
            if (!row["owned"].As<bool>()) return WrongUser();
            return Results.Ok(new { id, name = row["name"].As<string>(), description = row["description"].As<string>() });
        });

        writes.MapDelete("/{id}", async (string id, string? userId, HttpContext context, IDriver db) =>
        {
            var currentId = context.SignedInId();
            if (userId is not null && userId != currentId) return WrongUser();

            await using var session = db.AsyncSession();
            var result = await session.RunAsync("""
                MATCH (r:Route {id: $id})
                WITH r, EXISTS { (:User {id: $currentId})-[:CREATED]->(r) } AS owned
                FOREACH (_ IN CASE WHEN owned THEN [1] ELSE [] END | DETACH DELETE r)
                RETURN owned
                """, new { id, currentId });
            var row = (await result.ToListAsync()).SingleOrDefault();
            if (row is null) return Results.NotFound(new { error = "Ruta nije pronađena." });
            if (!row["owned"].As<bool>()) return WrongUser();
            return Results.NoContent();
        });

        // ==================== OCENJIVANJE ====================

        writes.MapPost("/{id}/ratings", async (string id, RateRouteReq req, HttpContext context, IDriver db) =>
        {
            var userId = context.SignedInId();
            if (req.UserId is not null && req.UserId != userId) return WrongUser();
            if (req.Score is < 1 or > 5)
                return Results.BadRequest(new { error = "Ocena mora biti između 1 i 5." });

            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (u:User {id: $userId}), (r:Route {id: $routeId})
                MERGE (u)-[rt:RATED]->(r)
                SET rt.score = $score,
                    rt.comment = $comment,
                    rt.createdAt = datetime()
                WITH u, r, rt
                OPTIONAL MATCH (:User)-[allRt:RATED]->(r)
                RETURN u.id AS userId,
                       u.username AS username,
                       coalesce(u.displayName, u.name, u.username) AS displayName,
                       rt.score AS score,
                       rt.comment AS comment,
                       toString(rt.createdAt) AS createdAt,
                       round(avg(toFloat(coalesce(allRt.score, allRt.rating))), 2) AS avgRating,
                       count(allRt) AS ratingsCount
                """, new
            {
                userId,
                routeId = id,
                score = req.Score,
                comment = req.Comment?.Trim() ?? ""
            });

            var rows = await res.ToListAsync();
            if (rows.Count == 0)
                return Results.NotFound(new { error = "Korisnik ili ruta nisu pronađeni." });

            var rec = rows[0];
            return Results.Ok(new
            {
                rating = new
                {
                    userId = rec["userId"].As<string>(),
                    username = rec["username"].As<string>(),
                    displayName = rec["displayName"].As<string>(),
                    score = rec["score"].As<int>(),
                    comment = rec["comment"].As<string>(),
                    createdAt = rec["createdAt"].As<string>()
                },
                avgRating = rec["avgRating"].As<double>(),
                ratingsCount = rec["ratingsCount"].As<long>()
            });
        });

        writes.MapDelete("/{id}/ratings/{userId}", async (string id, string userId, HttpContext context, IDriver db) =>
        {
            if (userId != context.SignedInId()) return WrongUser();
            await using var session = db.AsyncSession();
            var res = await session.RunAsync("""
                MATCH (:User {id: $userId})-[rt:RATED]->(:Route {id: $routeId})
                DELETE rt
                RETURN count(rt) AS deleted
                """, new { userId, routeId = id });

            var rec = await res.SingleAsync();
            if (rec["deleted"].As<long>() == 0)
                return Results.NotFound(new { error = "Ocena nije pronađena." });

            return Results.NoContent();
        });
    }

    private static object MapRouteSummary(IRecord r) => new
    {
        id = r["id"].As<string>(),
        name = r["name"].As<string>(),
        description = r["description"].As<string>(),
        mountain = r["mountain"].As<string>(),
        totalDistance = r["totalDistance"].As<double>(),
        totalDurationMin = r["totalDurationMin"].As<int>(),
        elevationGain = r["elevationGain"].As<int>(),
        maxDifficulty = r["maxDifficulty"].As<int>(),
        createdAt = r["createdAt"].As<string>(),
        author = r["author"],
        pointIds = r["pointIds"].As<List<string>>(),
        avgRating = r["avgRating"].As<double>(),
        ratingsCount = r["ratingsCount"].As<long>(),
        hasClosedTrail = r["hasClosedTrail"].As<bool>(),
        closedTrailsCount = r["closedTrailsCount"].As<long>()
    };

    private static IResult WrongUser() =>
        Results.Json(new { error = "Možeš menjati samo svoje rute i ocene." }, statusCode: 403);

    private record CreateRouteReq(string? UserId, string Name, string? Description, string? Mountain, List<string> PointIds);
    private record UpdateRouteReq(string? UserId, string Name, string? Description);
    private record RateRouteReq(string? UserId, int Score, string? Comment);
}