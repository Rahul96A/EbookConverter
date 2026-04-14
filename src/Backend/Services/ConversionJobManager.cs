using System.Collections.Concurrent;
using EbookConverter.Models;

namespace EbookConverter.Services;

/// <summary>
/// Thread-safe in-memory job registry. Tracks all active conversion jobs
/// so endpoints can look up status, stream progress, and serve downloads.
///
/// Design choice: ConcurrentDictionary over a database because this is a
/// single-user desktop app — no persistence needed across restarts.
/// </summary>
public sealed class ConversionJobManager
{
    private readonly ConcurrentDictionary<string, ConversionJob> _jobs = new();

    public ConversionJob CreateJob(string fileName, long fileSize)
    {
        var job = new ConversionJob
        {
            OriginalFileName = fileName,
            FileSizeBytes = fileSize,
            WorkDir = Path.Combine(Path.GetTempPath(), "EbookConverter", "jobs", Guid.NewGuid().ToString("N"))
        };
        Directory.CreateDirectory(job.WorkDir);
        _jobs[job.Id] = job;
        return job;
    }

    public ConversionJob? GetJob(string jobId) =>
        _jobs.TryGetValue(jobId, out var job) ? job : null;

    public IEnumerable<ConversionJob> GetAllJobs() => _jobs.Values;

    public bool RemoveJob(string jobId) => _jobs.TryRemove(jobId, out _);

    /// <summary>
    /// Returns jobs older than the specified age that are either done+downloaded or errored.
    /// Used by the cleanup service.
    /// </summary>
    public IEnumerable<ConversionJob> GetStaleJobs(TimeSpan maxAge)
    {
        var cutoff = DateTime.UtcNow - maxAge;
        return _jobs.Values.Where(j =>
            j.CreatedAt < cutoff &&
            (j.Status == JobStatus.Error || j.Downloaded || j.Status == JobStatus.Done));
    }
}
