using Microsoft.AspNetCore.Identity;
using Neo4j.Driver;
using System.Text;

namespace TrailGraph.Endpoints;

public static class UserAccounts
{
    private const string UserIdKey = "userId";
    private const string VersionKey = "authVersion";
    private static readonly PasswordHasher<string> Hasher = new();
    private record Registration(string Username, string? DisplayName, string Password);
    private record Login(string Username, string Password);
    private record Profile(string Id, string Username, string DisplayName);

    private static bool ValidPassword(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length is >= 8 and <= 128;

    public static void MapUserAccounts(this WebApplication app)
    {
        app.MapPost("/api/users", async (Registration req, HttpContext context, IDriver db) =>
        {
            var username = req.Username?.Trim() ?? "";
            if (username.Length is < 3 or > 60)
                return Results.BadRequest(new { error = "Korisničko ime mora imati od 3 do 60 znakova." });
            if (!ValidPassword(req.Password))
                return Results.BadRequest(new { error = "Lozinka mora imati od 8 do 128 znakova." });

            var displayName = string.IsNullOrWhiteSpace(req.DisplayName) ? username : req.DisplayName.Trim();
            var user = new Profile($"u-{Guid.NewGuid():N}", username, displayName);
            var version = Guid.NewGuid().ToString("N");
            await using var session = db.AsyncSession();
            try
            {
                var result = await session.RunAsync("""
                    WITH toLower($username) AS key
                    WHERE NOT EXISTS { MATCH (u:User) WHERE toLower(u.username) = key }
                    CREATE (u:User {id: $id, username: $username, usernameKey: key,
                        displayName: $displayName, passwordHash: $hash, authVersion: $version,
                        createdAt: datetime()})
                    RETURN u.id AS id
                    """, new { id = user.Id, username, displayName, hash = Hasher.HashPassword(user.Id, req.Password), version });
                if ((await result.ToListAsync()).Count == 0)
                    return Results.Conflict(new { error = "Korisničko ime je već zauzeto." });
            }
            catch (ClientException ex) when (ex.Code == "Neo.ClientError.Schema.ConstraintValidationFailed")
            {
                return Results.Conflict(new { error = "Korisničko ime je već zauzeto." });
            }

            StartSession(context, user.Id, version);
            return Results.Created($"/api/users/{user.Id}", user);
        });

        app.MapPost("/api/users/login", async (Login req, HttpContext context, IDriver db) =>
        {
            var username = req.Username?.Trim() ?? "";
            await using var session = db.AsyncSession();
            var result = await session.RunAsync("""
                MATCH (u:User)
                WHERE toLower(u.username) = toLower($username)
                RETURN u.id AS id, u.username AS username, coalesce(u.displayName, u.name, u.username) AS displayName,
                       u.passwordHash AS hash, u.authVersion AS version
                """, new { username });
            var rows = await result.ToListAsync();
            if (!ValidPassword(req.Password) || rows.Count != 1 || rows[0]["hash"] is not string hash ||
                rows[0]["version"] is not string version ||
                Hasher.VerifyHashedPassword(rows[0]["id"].As<string>(), hash, req.Password) == PasswordVerificationResult.Failed)
                return Results.Json(new { error = "Pogrešno korisničko ime ili lozinka." }, statusCode: 401);

            var user = ReadProfile(rows[0]);
            StartSession(context, user.Id, version);
            return Results.Ok(user);
        });

        app.MapGet("/api/users/session", async (HttpContext context, IDriver db) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var user = await CurrentUser(context, db);
            return user is null ? Results.NoContent() : Results.Ok(user);
        });

        app.MapPost("/api/users/logout", (HttpContext context) =>
        {
            context.Session.Clear();
            context.Response.Cookies.Delete("TrailGraph.Session");
            return Results.NoContent();
        });
    }

    private static Profile ReadProfile(IRecord row) =>
        new(row["id"].As<string>(), row["username"].As<string>(), row["displayName"].As<string>());

    private static void StartSession(HttpContext context, string id, string version)
    {
        context.Session.Clear();
        context.Session.SetString(UserIdKey, id);
        context.Session.SetString(VersionKey, version);
    }

    private static async Task<Profile?> CurrentUser(HttpContext context, IDriver db)
    {
        if (context.Session.GetString(UserIdKey) is not string id ||
            context.Session.GetString(VersionKey) is not string version) return null;
        await using var session = db.AsyncSession();
        var result = await session.RunAsync("""
            MATCH (u:User {id: $id, authVersion: $version})
            RETURN u.id AS id, u.username AS username, coalesce(u.displayName, u.name, u.username) AS displayName
            """, new { id, version });
        return (await result.ToListAsync(ReadProfile)).SingleOrDefault();
    }

    // Samo za operacije upisa. Identitet dolazi iz sesije na serveru.
    public static async ValueTask<object?> RequireUser(EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        var context = call.HttpContext;
        var user = await CurrentUser(context, context.RequestServices.GetRequiredService<IDriver>());
        if (user is null)
            return Results.Json(new { error = "Prijavi se da nastaviš." }, statusCode: 401);
        return await next(call);
    }

    public static string SignedInId(this HttpContext context) => context.Session.GetString(UserIdKey)!;

    // Stari nalozi nemaju proverljivu lozinku. Samo operater servera može da je postavi.
    public static async Task<int> SetPasswordAsync(IDriver db, string username)
    {
        await using var session = db.AsyncSession();
        var users = await session.RunAsync("MATCH (u:User {username: $username}) RETURN u.id AS id", new { username });
        var id = (await users.ToListAsync(r => r["id"].As<string>())).SingleOrDefault();
        if (id is null)
        {
            Console.Error.WriteLine("Korisnik nije pronađen.");
            return 1;
        }

        Console.Write("Nova lozinka (8–128 znakova): ");
        var password = ReadPassword();
        Console.Write("Ponovi lozinku: ");
        if (ReadPassword() != password || !ValidPassword(password))
        {
            Console.Error.WriteLine("Lozinke se razlikuju ili dužina nije odgovarajuća.");
            return 1;
        }

        var result = await session.RunAsync("""
            MATCH (u:User {id: $id})
            SET u.passwordHash = $hash, u.authVersion = randomUUID()
            REMOVE u.password
            """, new { id, hash = Hasher.HashPassword(id, password) });
        await result.ConsumeAsync();
        Console.WriteLine("Lozinka je postavljena.");
        return 0;
    }

    private static string ReadPassword()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace && value.Length > 0) value.Length--;
            else if (!char.IsControl(key.KeyChar)) value.Append(key.KeyChar);
        }
        Console.WriteLine();
        return value.ToString();
    }
}
