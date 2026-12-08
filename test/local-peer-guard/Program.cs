using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

if (args.Length != 1) throw new ArgumentException("Pass the built server assembly path");
var assembly = Assembly.LoadFrom(Path.GetFullPath(args[0]));
var type = assembly.GetType("GameApi", throwOnError: true)!;
var isLocal = type.GetMethod("IsLocal", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new Exception("Missing direct-peer predicate");
void Check(string name, string? address, string? forwarded, bool expected)
{
    var context = new DefaultHttpContext();
    context.Connection.RemoteIpAddress = address == null ? null : IPAddress.Parse(address);
    if (forwarded != null) context.Request.Headers["X-Forwarded-For"] = forwarded;
    bool actual = (bool)isLocal.Invoke(null, new object[] { context })!;
    if (actual != expected) throw new Exception($"{name}: actual={actual} expected={expected}");
    Console.WriteLine($"PASS {name}");
}
Check("IPv4 localhost", "127.0.0.1", null, true);
Check("IPv4 loopback subnet", "127.0.0.2", null, true);
Check("IPv6 localhost", "::1", null, true);
Check("IPv4-mapped localhost", "::ffff:127.0.0.1", null, true);
Check("private direct peer", "10.0.0.15", null, false);
Check("public direct peer", "203.0.113.7", null, false);
Check("missing direct peer", null, null, false);
Check("spoofed forwarded loopback", "203.0.113.7", "127.0.0.1", false);
Check("loopback proxy remains allowed", "127.0.0.1", "203.0.113.7", true);
Console.WriteLine("PASS direct-peer guard is not public reverse proxy protection");

// Exercise the actual mapped endpoints with synthetic HttpContext objects. No
// app.Start()/Run() is called and no listener or socket is opened.
Environment.SetEnvironmentVariable("SNAKE_ENV", "development");
Environment.SetEnvironmentVariable("SNAKE_LOCAL_STRENGTH_EVAL", "1");
Environment.SetEnvironmentVariable("SNAKE_DATA_FILE", Path.Combine(Path.GetTempPath(), $"snake-peer-guard-{Guid.NewGuid():N}.json"));
Environment.SetEnvironmentVariable("SNAKE_SQLITE_FILE", null);
var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(new Microsoft.AspNetCore.Builder.WebApplicationOptions
{
    ApplicationName = assembly.GetName().Name,
    EnvironmentName = "Development"
});
builder.Logging.ClearProviders();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.IncludeFields = true);
await using var app = builder.Build();
var map = type.GetMethod("Map", BindingFlags.Public | BindingFlags.Static)
    ?? throw new Exception("Missing endpoint mapping");
map.Invoke(null, new object[] { app, Path.GetTempPath() });
var sources = ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)app).DataSources;
var endpoints = sources.SelectMany(source => source.Endpoints).OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>().ToArray();
foreach (var path in new[] { "/api/v3/internal/local-strength-pve/start", "/api/v3/internal/local-strength-pve/verify", "/api/v3/internal/local-strength-pve/v16/start", "/api/v3/internal/local-strength-pve/v16/verify", "/api/v3/internal/local-strength-pve/v17/start", "/api/v3/internal/local-strength-pve/v17/verify", "/api/v3/internal/local-strength-pve/growth/start", "/api/v3/internal/local-strength-pve/growth/verify" })
{
    var endpoint = endpoints.SingleOrDefault(item => item.RoutePattern.RawText == path)
        ?? throw new Exception("Endpoint not registered: " + path);
    async Task CheckRoute(string? address, string? forwarded, int expected)
    {
        var context = new DefaultHttpContext();
        context.RequestServices = app.Services;
        context.Connection.RemoteIpAddress = address == null ? null : IPAddress.Parse(address);
        context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpRequestBodyDetectionFeature>(new BodyDetection());
        context.Request.Method = "POST";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{}"));
        context.Request.ContentLength = 2;
        if (forwarded != null) context.Request.Headers["X-Forwarded-For"] = forwarded;
        context.Response.Body = new MemoryStream();
        await endpoint.RequestDelegate!(context);
        if (context.Response.StatusCode != expected)
            throw new Exception($"{path} peer={address} expected={expected} actual={context.Response.StatusCode}");
    }
    await CheckRoute("203.0.113.7", "127.0.0.1", 403);
    await CheckRoute(null, null, 403);
    await CheckRoute("127.0.0.1", "203.0.113.7", 401);
    await CheckRoute("::1", null, 401);
    Console.WriteLine($"PASS endpoint direct-peer guard {path}");
}

// Exercise real login and existing bearer sessions against both storage implementations.
foreach (bool sqlite in new[] { false, true })
{
    string dir = Path.Combine(Path.GetTempPath(), "snake-identity-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try
    {
        string Hash(string value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value))).ToLowerInvariant()[..24];
        string guest = Hash("douyin:test:guest"), alice = Hash("douyin:test:alice"), bob = Hash("douyin:test:bob"), old = Hash("douyin:test:old");
        string file = Path.Combine(dir, "legacy.json");
        File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(new {
            players = new Dictionary<string, object> { [guest] = new { playerId = guest, coins = 77 }, [old] = new { playerId = old, coins = 55 } },
            identityLinks = new Dictionary<string, string> { [guest] = guest, [old] = guest }
        }));
        Environment.SetEnvironmentVariable("SNAKE_DATA_FILE", file);
        Environment.SetEnvironmentVariable("SNAKE_SQLITE_FILE", sqlite ? Path.Combine(dir, "store.sqlite") : null);
        var service = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { dir }, null)!;
        var login = type.GetMethod("Login", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var sign = type.GetMethod("Sign", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var withPlayer = type.GetMethod("WithPlayer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        async Task<(int, System.Text.Json.JsonElement)> InvokeLogin(string identity)
        {
            var context = new DefaultHttpContext { RequestServices = app.Services };
            context.Response.Body = new MemoryStream();
            var result = (IResult)login.Invoke(service, new object[] { context, identity, true })!;
            await result.ExecuteAsync(context);
            context.Response.Body.Position = 0;
            using var json = await System.Text.Json.JsonDocument.ParseAsync(context.Response.Body);
            return (context.Response.StatusCode, json.RootElement.Clone());
        }
        var a = await InvokeLogin("douyin:test:alice");
        var b = await InvokeLogin("douyin:test:bob");
        if (a.Item1 != 200 || b.Item1 != 200 || a.Item2.GetProperty("profile").GetProperty("playerId").GetString() != alice || b.Item2.GetProperty("profile").GetProperty("playerId").GetString() != bob || a.Item2.GetProperty("profile").GetProperty("coins").GetInt32() == 77)
            throw new Exception("Registered identities incorrectly shared guest progress");
        if ((await InvokeLogin("douyin:test:old")).Item1 != 409 || (await InvokeLogin("douyin:test:guest")).Item1 != 409)
            throw new Exception("Legacy alias was not blocked at login");
        var oldContext = new DefaultHttpContext { RequestServices = app.Services };
        oldContext.Response.Body = new MemoryStream();
        string token = (string)sign.Invoke(service, new object[] { guest + ":" + DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds() })!;
        oldContext.Request.Headers.Authorization = "Bearer " + token;
        var delegateType = withPlayer.GetParameters()[1].ParameterType;
        var neverCalled = typeof(IdentityGuardHelper).GetMethod(nameof(IdentityGuardHelper.NeverCalled))!.MakeGenericMethod(delegateType.GenericTypeArguments[0]);
        var action = Delegate.CreateDelegate(delegateType, neverCalled);
        var oldResult = (IResult)withPlayer.Invoke(service, new object?[] { oldContext, action, null, false, null, null, false })!;
        await oldResult.ExecuteAsync(oldContext);
        if (oldContext.Response.StatusCode != 409) throw new Exception("Unexpired aliased session was not blocked");
        Console.WriteLine("PASS identity isolation and legacy session guard " + (sqlite ? "SQLite" : "JSON"));
    }
    finally { Directory.Delete(dir, true); }
}

static class IdentityGuardHelper
{
    public static IResult NeverCalled<T>(T player, DateTimeOffset now) => throw new Exception("Aliased player was accessed");
}

sealed class BodyDetection : Microsoft.AspNetCore.Http.Features.IHttpRequestBodyDetectionFeature
{
    public bool CanHaveBody => true;
}
