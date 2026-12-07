using System.Security.Cryptography;
using System.Text;
using System.Net.Sockets;
using TvRemote.Web;
using UniversalTvRemote;

namespace TvRemote.Web;

public static class WebServer
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var accessToken = Environment.GetEnvironmentVariable("TVREMOTE_ACCESS_TOKEN");
        if (string.IsNullOrWhiteSpace(accessToken) || accessToken.Length < 32 || accessToken.StartsWith("replace-"))
            throw new InvalidOperationException("Set TVREMOTE_ACCESS_TOKEN to a random secret of at least 32 characters.");
        var tokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(accessToken));
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 8192);
        builder.Services.AddSingleton<ProfileStore>();
        builder.Services.AddSingleton<PairingService>();
        builder.Services.AddSingleton<GoogleTvTransport>();
        builder.Services.AddSingleton<DeviceOperations>();
        configure?.Invoke(builder);
        var app = builder.Build();
        // Initialize persisted state before reporting readiness.
        _ = app.Services.GetRequiredService<ProfileStore>();

        var discovery = new SemaphoreSlim(1);
        app.Lifetime.ApplicationStopped.Register(() => discovery.Dispose());
        app.Use(async (context, next) =>
        {
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            // Quasar uses inline styles for component layout; scripts and assets remain local-only.
            context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.Headers.CacheControl = "no-store";
                var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(context.Request.Headers["X-Remote-Token"].ToString()));
                if (!CryptographicOperations.FixedTimeEquals(tokenHash, supplied))
                {
                    context.Response.StatusCode = 401;
                    await context.Response.WriteAsJsonAsync(new { error = "Потрібен правильний ключ доступу." });
                    return;
                }
                // No CORS; reject browser requests from another origin even with credentials.
                if (context.Request.Headers.Origin.Count > 0 &&
                    context.Request.Headers.Origin.ToString() != $"{context.Request.Scheme}://{context.Request.Host}")
                {
                    context.Response.StatusCode = 403;
                    await context.Response.WriteAsJsonAsync(new { error = "Запит з іншого сайту заблоковано." });
                    return;
                }
            }
            try { await next(context); }
            catch (Exception e) when (e is ArgumentException or KeyNotFoundException or InvalidOperationException or IOException or SocketException or OperationCanceledException or System.Security.Authentication.AuthenticationException or CryptographicException)
            {
                var (status, message) = e switch
                {
                    ArgumentException => (400, e.Message),
                    KeyNotFoundException => (404, "Профіль або сесію спарювання не знайдено."),
                    InvalidOperationException => (409, e.Message),
                    OperationCanceledException => (504, "Час очікування ТВ минув або дію скасовано."),
                    TvTextFieldRequiredException => (409, "Спочатку відкрий текстове поле на телевізорі."),
                    AppLaunchUnconfirmedException => (502, "ТВ не підтвердив запуск застосунку."),
                    TvPowerUnconfirmedException => (502, "ТВ не підтвердив стан живлення."),
                    _ => (502, "Не вдалося підключитися до Google TV. Перевір адресу, мережу та спарювання.")
                };
                app.Logger.LogWarning("Request failed: {Type}", e.GetType().Name);
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = status;
                    await context.Response.WriteAsJsonAsync(new { error = message });
                }
            }
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/api/tvs", (ProfileStore store) => store.List());
        app.MapPut("/api/tvs/{id:guid}", (Guid id, ProfileRequest request, ProfileStore store, DeviceOperations operations) =>
        {
            _ = store.Get(id);
            return operations.RunAsync(id, () => Task.FromResult(store.Update(id, request.Name, request.Address, request.MacAddress)));
        });
        app.MapDelete("/api/tvs/{id:guid}", (Guid id, ProfileStore store, DeviceOperations operations) =>
        {
            _ = store.Get(id);
            return operations.RunAsync(id, () => { store.Delete(id); return Task.FromResult(Results.NoContent()); });
        });
        app.MapPost("/api/discovery", async (HttpContext context) =>
        {
                if (!await discovery.WaitAsync(0)) return Results.Conflict(new { error = "Пошук уже триває." });
            try { return Results.Ok(await GoogleTvDiscovery.FindAsync(context.RequestAborted)); }
            finally { discovery.Release(); }
        });
        app.MapPost("/api/pairings", (PairRequest request, PairingService pairing, HttpContext context) => pairing.StartAsync(request.Name, request.Address, context.RequestAborted));
        app.MapPost("/api/pairings/{id:guid}/code", (Guid id, CodeRequest request, PairingService pairing) => pairing.CompleteAsync(id, request.Code));
        app.MapDelete("/api/pairings/{id:guid}", async (Guid id, PairingService pairing) => { await pairing.CancelAsync(id); return Results.NoContent(); });
        app.MapPost("/api/tvs/{id:guid}/commands", (Guid id, CommandRequest request, ProfileStore store,
            GoogleTvTransport transport, DeviceOperations operations, HttpContext context) =>
        {
            _ = store.Get(id);
            return operations.RunAsync(id, () => transport.CommandAsync(store.Get(id), request, context.RequestAborted));
        });
        // Browser-history routes return the SPA shell, never an HTML fallback for an API typo.
        app.Map("/api/{**path}", () => Results.NotFound(new { error = "API маршрут не знайдено." }));
        app.MapFallbackToFile("index.html");
        return app;
    }
}
