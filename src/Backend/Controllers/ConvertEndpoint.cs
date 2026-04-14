using EbookConverter.Models;
using EbookConverter.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EbookConverter.Controllers;

/// <summary>
/// POST /api/convert — accepts a multipart/form-data upload with an .epub file.
/// Creates a conversion job, kicks off background processing, and returns the job ID.
///
/// The actual conversion runs on Task.Run so the HTTP response returns immediately.
/// Clients poll /api/progress/{jobId} via SSE to track status.
/// </summary>
public static class ConvertEndpoint
{
    private const long MaxFileSize = 100 * 1024 * 1024; // 100 MB limit

    public static async Task Handle(HttpContext ctx)
    {
        var logger = ctx.RequestServices.GetRequiredService<ILogger<ConversionJobManager>>();
        var jobManager = ctx.RequestServices.GetRequiredService<ConversionJobManager>();

        // Validate request has a file
        if (!ctx.Request.HasFormContentType)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsJsonAsync(new { error = "Expected multipart/form-data" });
            return;
        }

        var form = await ctx.Request.ReadFormAsync();
        var file = form.Files.GetFile("file");

        if (file is null || file.Length == 0)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsJsonAsync(new { error = "No file uploaded. Use form field name 'file'." });
            return;
        }

        // Validate file extension
        if (!file.FileName.EndsWith(".epub", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsJsonAsync(new { error = "Only .epub files are supported." });
            return;
        }

        // Validate file size
        if (file.Length > MaxFileSize)
        {
            ctx.Response.StatusCode = 400;
            await ctx.Response.WriteAsJsonAsync(new { error = $"File too large. Max size: {MaxFileSize / 1024 / 1024} MB." });
            return;
        }

        // Create job and save uploaded file
        var job = jobManager.CreateJob(file.FileName, file.Length);
        var epubPath = Path.Combine(job.WorkDir, "input.epub");

        job.Status = JobStatus.Uploading;
        job.Message = "Saving uploaded file...";

        await using (var stream = File.Create(epubPath))
        {
            await file.CopyToAsync(stream);
        }

        logger.LogInformation("Job {JobId} created for {FileName} ({Size} bytes)",
            job.Id, file.FileName, file.Length);

        // Kick off conversion in background
        var parser = ctx.RequestServices.GetRequiredService<EpubParser>();
        var renderer = ctx.RequestServices.GetRequiredService<PdfRenderer>();

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await parser.ParseAsync(epubPath, job, job.Cts.Token);
                await renderer.RenderAsync(result, job, job.Cts.Token);
            }
            catch (OperationCanceledException)
            {
                job.Status = JobStatus.Error;
                job.ErrorMessage = "Conversion was cancelled.";
                job.Message = "Cancelled";
                logger.LogWarning("Job {JobId} was cancelled", job.Id);
            }
            catch (Exception ex)
            {
                job.Status = JobStatus.Error;
                job.ErrorMessage = ex.Message;
                job.Message = "Error: " + ex.Message;
                logger.LogError(ex, "Job {JobId} failed", job.Id);
            }
        }, job.Cts.Token);

        // Return job ID immediately
        ctx.Response.StatusCode = 202;
        await ctx.Response.WriteAsJsonAsync(new
        {
            jobId = job.Id,
            fileName = file.FileName,
            fileSize = file.Length
        });
    }
}
