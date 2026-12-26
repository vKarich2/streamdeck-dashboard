using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Dashboard.Core;

/// <summary>Builds the web server: the panel's files, pairing and the WebSocket.</summary>
public static class DashboardServer
{
    private sealed record PairRequest(string? Code);

    /// <param name="panelFolder">Built panel files. May be missing: then a stub page is served.</param>
    public static WebApplication Build(
        Settings settings, Pairing pairing, IActionRunner runner, WeatherService weather, BrowserPlayer browser,
        string panelFolder)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Any, settings.Port);
            kestrel.Limits.MaxRequestBodySize = 4096;
        });
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(pairing);
        builder.Services.AddSingleton(runner);
        builder.Services.AddSingleton(weather);
        builder.Services.AddSingleton<PanelHub>();

        var app = builder.Build();
        app.Use((context, next) =>
        {
            if (LocalNetwork.Contains(context.Connection.RemoteIpAddress)) return next(context);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        });
        app.UseWebSockets();

        app.MapPost("/api/pair", (PairRequest request) => pairing.Redeem(request.Code) is { } token
            ? Results.Ok(new { token })
            : Results.Json(new { error = "Код не подошёл. Проверь его или создай новый на компьютере." },
                statusCode: StatusCodes.Status403Forbidden));

        app.Map("/ws", async (HttpContext context, PanelHub hub, IHostApplicationLifetime lifetime) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await hub.ServeAsync(socket, lifetime.ApplicationStopping);
        });

        // For the Chrome extension on this PC. No token: only it can send this origin, web pages cannot.
        app.Map("/browser", async (HttpContext context, IHostApplicationLifetime lifetime) =>
        {
            if (!context.WebSockets.IsWebSocketRequest || context.Request.Headers.Origin != BrowserPlayer.Origin
                || context.Connection.RemoteIpAddress is not { } from || !IPAddress.IsLoopback(from))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await browser.ServeAsync(socket, lifetime.ApplicationStopping);
        });

        if (File.Exists(Path.Combine(panelFolder, "index.html")))
        {
            app.UseFileServer(new FileServerOptions
            {
                FileProvider = new PhysicalFileProvider(Path.GetFullPath(panelFolder)),
                // Asset names carry a hash, but index.html must be rechecked or the tablet keeps an old panel.
                StaticFileOptions = { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" },
            });
        }
        else
        {
            app.MapGet("/", () => Results.Text("Dashboard работает. Файлы панели ещё не собраны.",
                "text/plain; charset=utf-8"));
        }
        return app;
    }
}
