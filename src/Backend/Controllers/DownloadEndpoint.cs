using EbookConverter.Models;
using EbookConverter.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace EbookConverter.Controllers;

/// <summary>
/// GET /api/download/{jobId} — streams the generated PDF file.
///
/// Sets Content-Disposition to trigger a browser download with the original
/// filename (minus .epub, plus .pdf). Marks the job as downloaded so the
/// cleanup service knows it can reclaim disk space.
/// </summary>
public static class DownloadEndpoint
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

        if (job.Status != JobStatus.Done || string.IsNullOrEmpty(job.OutputPdfPath))
        {
            ctx.Response.StatusCode = 409; // Conflict — not ready yet
            await ctx.Response.WriteAsJsonAsync(new
            {
                error = "PDF not ready",
                status = job.Status.ToString().ToLowerInvariant()
            });
            return;
        }

        if (!File.Exists(job.OutputPdfPath))
        {
            ctx.Response.StatusCode = 410; // Gone — file was cleaned up
            await ctx.Response.WriteAsJsonAsync(new { error = "PDF file has been cleaned up. Please convert again." });
            return;
        }

        // Build download filename from original epub name
        var downloadName = Path.GetFileNameWithoutExtension(job.OriginalFileName) + ".pdf";

        ctx.Response.ContentType = "application/pdf";
        ctx.Response.Headers.ContentDisposition = $"attachment; filename=\"{downloadName}\"";

        await using var fileStream = File.OpenRead(job.OutputPdfPath);
        await fileStream.CopyToAsync(ctx.Response.Body, ctx.RequestAborted);

        // Mark as downloaded so cleanup service can reclaim space
        job.Downloaded = true;
    }
}
