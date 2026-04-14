using System.Text.Json;
using EbookConverter.Models;
using EbookConverter.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace EbookConverter.Controllers;

/// <summary>
/// GET /api/progress/{jobId} — Server-Sent Events (SSE) stream.
///
/// SSE protocol:
///   - Content-Type: text/event-stream
///   - Each event is: "data: {json}\n\n"
///   - Stream closes when job reaches Done or Error state
///
/// The frontend uses EventSource to consume this stream and update the UI
/// in real-time without polling.
/// </summary>
public static class ProgressEndpoint
{
    public static async Task Handle(HttpContext ctx)
    {
        var jobId = ctx.Request.RouteValues["jobId"]?.ToString();
        var jobManager = ctx.RequestServices.GetRequiredService<ConversionJobManager>();

        if (string.IsNullOrEmpty(jobId))
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsJsonAsync(new { error = "Missing jobId" });
            return;
        }

        var job = jobManager.GetJob(jobId);
        if (job is null)
        {
            ctx.Response.StatusCode = 404;
            await ctx.Response.WriteAsJsonAsync(new { error = "Job not found" });
            return;
        }

        // Set up SSE headers
        ctx.Response.ContentType = "text/event-stream";
        ctx.Response.Headers.CacheControl = "no-cache";
        ctx.Response.Headers.Connection = "keep-alive";

        var ct = ctx.RequestAborted;

        try
        {
            // Stream progress updates until job completes or client disconnects
            while (!ct.IsCancellationRequested)
            {
                var data = JsonSerializer.Serialize(new
                {
                    percent = job.ProgressPercent,
                    status = job.Status.ToString().ToLowerInvariant(),
                    message = job.Message,
                    error = job.ErrorMessage
                });

                await ctx.Response.WriteAsync($"data: {data}\n\n", ct);
                await ctx.Response.Body.FlushAsync(ct);

                // Terminal states — send final update and close stream
                if (job.Status is JobStatus.Done or JobStatus.Error)
                    break;

                // Poll interval: 300ms gives smooth progress without hammering CPU
                await Task.Delay(300, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // Client disconnected — normal for SSE
        }
    }
}
