using Neo4j.Driver;
using TrailGraph.Endpoints;

var builder = WebApplication.CreateBuilder(args);

var neo4j = builder.Configuration.GetSection("Neo4j");
builder.Services.AddSingleton<IDriver>(_ => GraphDatabase.Driver(
    neo4j["Uri"] ?? "bolt://localhost:7687",
    AuthTokens.Basic(neo4j["User"] ?? "neo4j", neo4j["Password"] ?? "trailgraph123")
));

var app = builder.Build();

app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();

await EnsureNeo4jReadyAsync(app.Services.GetRequiredService<IDriver>());

app.MapGet("/api/health", async (IDriver db) =>
{
    await using var session = db.AsyncSession();
    var res = await session.RunAsync("MATCH (p:Point) RETURN count(p) AS points");
    var rec = await res.SingleAsync();
    return Results.Ok(new { status = "ok", pointsCount = rec["points"].As<long>() });
});

app.MapPointsEndpoints();
// app.MapTrailsEndpoints();
// app.MapRoutesEndpoints();

app.Run();

static async Task EnsureNeo4jReadyAsync(IDriver driver)
{
    await driver.VerifyConnectivityAsync();

    var setupQueries = new[]
    {
        "CREATE CONSTRAINT point_id_unique IF NOT EXISTS FOR (p:Point) REQUIRE p.id IS UNIQUE",
        "CREATE CONSTRAINT user_id_unique IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE",
        "CREATE CONSTRAINT user_username_unique IF NOT EXISTS FOR (u:User) REQUIRE u.username IS UNIQUE",
        "CREATE CONSTRAINT route_id_unique IF NOT EXISTS FOR (r:Route) REQUIRE r.id IS UNIQUE",
        "CREATE INDEX point_name_idx IF NOT EXISTS FOR (p:Point) ON (p.name)",
        "CREATE INDEX point_mountain_idx IF NOT EXISTS FOR (p:Point) ON (p.mountain)",
        "CREATE POINT INDEX point_location_idx IF NOT EXISTS FOR (p:Point) ON (p.location)"
    };

    await using var session = driver.AsyncSession();
    foreach (var q in setupQueries)
        await session.RunAsync(q);
}