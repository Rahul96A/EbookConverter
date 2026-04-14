using System.Collections.Concurrent;

namespace EbookConverter.Models;

public enum JobStatus
{
    Queued,
    Uploading,
    Parsing,
    Rendering,
    Done,
    Error
}

/// <summary>
/// Tracks the lifecycle of a single EPUB → PDF conversion.
/// Thread-safe: status/progress are updated from background tasks
/// and read from SSE endpoints concurrently.
/// </summary>
public sealed class ConversionJob
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string OriginalFileName { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAt { get; } = DateTime.UtcNow;

    public volatile JobStatus Status = JobStatus.Queued;
    public volatile int ProgressPercent;
    public volatile string Message = "Waiting...";
    public string? ErrorMessage;

    /// <summary>Path to the working directory for this job under temp.</summary>
    public string WorkDir { get; set; } = "";

    /// <summary>Path to the generated PDF file (set when Status == Done).</summary>
    public string? OutputPdfPath;

    /// <summary>Set when the PDF has been downloaded so cleanup can proceed.</summary>
    public volatile bool Downloaded;

    public CancellationTokenSource Cts { get; } = new();
}
