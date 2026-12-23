using Neo4j.Driver;
using TrailGraph.Endpoints;

var builder = WebApplication.CreateBuilder(args);

var neo4j = builder.Configuration.GetSection("Neo4j");
builder.Services.AddSingleton<IDriver>(_ => GraphDatabase.Driver(
    neo4j["Uri"] ?? "bolt://localhost:7687",
    AuthTokens.Basic(neo4j["User"] ?? "neo4j", neo4j["Password"] ?? "trailgraph123")
));

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "TrailGraph.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.IdleTimeout = TimeSpan.FromHours(8);
});

var app = builder.Build();

if (args is ["--set-password", var username])
{
    Environment.ExitCode = await UserAccounts.SetPasswordAsync(app.Services.GetRequiredService<IDriver>(), username);
    await app.DisposeAsync();
    return;
}

app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Greška pri obradi zahteva {Path}", ctx.Request.Path);
        if (ctx.Response.HasStarted) throw;
        ctx.Response.StatusCode = 500;
        await ctx.Response.WriteAsJsonAsync(new { error = "Greška na serveru. Pokušaj ponovo." });
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseSession();

await EnsureNeo4jReadyAsync(app.Services.GetRequiredService<IDriver>());

app.MapGet("/api/health", async (IDriver db) =>
{
    await using var session = db.AsyncSession();
    var res = await session.RunAsync("MATCH (p:Point) RETURN count(p) AS points");
    var rec = await res.SingleAsync();
    return Results.Ok(new { status = "ok", pointsCount = rec["points"].As<long>() });
});

app.MapPointsEndpoints();
app.MapTrailsEndpoints();
app.MapUserAccounts();
app.MapRoutesEndpoints();

app.Run();

static async Task EnsureNeo4jReadyAsync(IDriver driver)
{
    await driver.VerifyConnectivityAsync();

    var setupQueries = new[]
    {
        "CREATE CONSTRAINT point_id_unique IF NOT EXISTS FOR (p:Point) REQUIRE p.id IS UNIQUE",
        "CREATE CONSTRAINT user_id_unique IF NOT EXISTS FOR (u:User) REQUIRE u.id IS UNIQUE",
        "CREATE CONSTRAINT user_username_unique IF NOT EXISTS FOR (u:User) REQUIRE u.username IS UNIQUE",
        "CREATE CONSTRAINT user_username_key_unique IF NOT EXISTS FOR (u:User) REQUIRE u.usernameKey IS UNIQUE",
        "CREATE CONSTRAINT route_id_unique IF NOT EXISTS FOR (r:Route) REQUIRE r.id IS UNIQUE",
        "CREATE INDEX point_name_idx IF NOT EXISTS FOR (p:Point) ON (p.name)",
        "CREATE INDEX point_mountain_idx IF NOT EXISTS FOR (p:Point) ON (p.mountain)",
        "CREATE POINT INDEX point_location_idx IF NOT EXISTS FOR (p:Point) ON (p.location)"
    };

    await using var session = driver.AsyncSession();
    foreach (var q in setupQueries)
        await session.RunAsync(q);
}