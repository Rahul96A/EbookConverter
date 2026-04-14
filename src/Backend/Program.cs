using EbookConverter.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EbookConverter;

/// <summary>
/// Configures the embedded ASP.NET Core Minimal API server (Kestrel on port 5123).
/// This runs inside the WPF process — no separate web server needed.
///
/// Endpoints:
///   POST /api/convert         — upload .epub, returns {jobId}
///   GET  /api/progress/{id}   — SSE stream of conversion progress
///   GET  /api/download/{id}   — download the generated PDF
/// </summary>
public static class Program
{
    public const int ApiPort = 5123;

    public static IHostBuilder CreateHostBuilder()
    {
        return Host.CreateDefaultBuilder()
            .ConfigureWebHostDefaults(web =>
            {
                web.UseKestrel(opts => opts.ListenLocalhost(ApiPort));
                web.Configure((ctx, app) =>
                {
                    app.UseRouting();

                    // CORS: allow the Vite dev server (localhost:5173) to call our API.
                    // In production (WebView2), requests come from localhost:5123 or about:blank.
                    app.UseCors("DevCors");

                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapPost("/api/convert", ConvertEndpoint.Handle);
                        endpoints.MapGet("/api/progress/{jobId}", ProgressEndpoint.Handle);
                        endpoints.MapGet("/api/download/{jobId}", DownloadEndpoint.Handle);
                    });
                });
                web.ConfigureServices(services =>
                {
                    services.AddCors(opts =>
                    {
                        opts.AddPolicy("DevCors", policy =>
                        {
                            policy.WithOrigins("http://localhost:5173", "http://localhost:5123")
                                  .AllowAnyHeader()
                                  .AllowAnyMethod();
                        });
                    });
                    services.AddRouting();

                    // Register services
                    services.AddSingleton<ConversionJobManager>();
                    services.AddTransient<EpubParser>();
                    services.AddTransient<PdfRenderer>();

                    // Background cleanup service removes temp files after 10 minutes
                    services.AddHostedService<TempFileCleanupService>();
                });
            });
    }
}
