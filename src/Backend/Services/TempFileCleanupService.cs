using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EbookConverter.Services;

/// <summary>
/// Background service that periodically cleans up temp directories for
/// completed/errored jobs older than 10 minutes.
///
/// Runs every 2 minutes to check for stale jobs. When a job is stale:
///   1. Its working directory is recursively deleted.
///   2. The job is removed from the in-memory registry.
/// </summary>
public sealed class TempFileCleanupService(
    ConversionJobManager jobManager,
    ILogger<TempFileCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan MaxJobAge = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Temp file cleanup service started. Max age: {MaxAge}", MaxJobAge);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
                CleanupStaleJobs();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error during temp file cleanup");
            }
        }
    }

    private void CleanupStaleJobs()
    {
        var staleJobs = jobManager.GetStaleJobs(MaxJobAge).ToList();

        foreach (var job in staleJobs)
        {
            try
            {
                if (Directory.Exists(job.WorkDir))
                {
                    Directory.Delete(job.WorkDir, recursive: true);
                    logger.LogInformation("Cleaned up job {JobId} work dir: {Dir}", job.Id, job.WorkDir);
                }

                job.Cts.Dispose();
                jobManager.RemoveJob(job.Id);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to clean up job {JobId}", job.Id);
            }
        }

        if (staleJobs.Count > 0)
            logger.LogInformation("Cleaned up {Count} stale jobs", staleJobs.Count);
    }
}
