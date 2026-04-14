using EbookConverter.Models;
using Microsoft.Extensions.Logging;
using PuppeteerSharp;
using PuppeteerSharp.Media;

namespace EbookConverter.Services;

/// <summary>
/// Renders the merged HTML to a PDF using PuppeteerSharp (headless Chromium).
///
/// Why PuppeteerSharp over HtmlRenderer.PdfSharp?
///   - Full CSS3/HTML5 support (flexbox, grid, web fonts, SVG)
///   - Accurate page layout matching browser rendering
///   - Better handling of complex EPUB styles
///   - HtmlRenderer.PdfSharp is kept as a dependency for potential fallback,
///     but Chromium gives far superior output for real-world EPUBs.
///
/// First run downloads Chromium (~200MB). Subsequent runs use the cached binary.
/// </summary>
public sealed class PdfRenderer(ILogger<PdfRenderer> logger)
{
    private static bool _browserDownloaded;
    private static readonly SemaphoreSlim DownloadLock = new(1, 1);

    public async Task<string> RenderAsync(
        EpubParseResult parseResult,
        ConversionJob job,
        CancellationToken ct)
    {
        job.Status = JobStatus.Rendering;
        job.Message = "Preparing PDF renderer...";
        job.ProgressPercent = 55;

        // Ensure Chromium is downloaded (one-time)
        await EnsureBrowserAsync(job, ct);

        job.Message = "Launching renderer...";
        job.ProgressPercent = 65;

        // Write the merged HTML to a temp file for Chromium to load
        var htmlPath = Path.Combine(job.WorkDir, "merged.html");
        await File.WriteAllTextAsync(htmlPath, parseResult.MergedHtml, ct);

        var pdfPath = Path.Combine(job.WorkDir, SanitizeFileName(parseResult.Title) + ".pdf");

        // Launch headless Chromium and render
        await using var browser = await Puppeteer.LaunchAsync(new LaunchOptions
        {
            Headless = true,
            Args = ["--no-sandbox", "--disable-setuid-sandbox", "--disable-gpu"]
        });

        ct.ThrowIfCancellationRequested();
        job.Message = "Rendering PDF...";
        job.ProgressPercent = 70;

        await using var page = await browser.NewPageAsync();

        // Navigate to the local HTML file
        await page.GoToAsync($"file:///{htmlPath.Replace('\\', '/')}", new NavigationOptions
        {
            WaitUntil = [WaitUntilNavigation.Load, WaitUntilNavigation.NetworkIdle0],
            Timeout = 120_000
        });

        ct.ThrowIfCancellationRequested();
        job.ProgressPercent = 85;
        job.Message = "Generating PDF pages...";

        // Generate PDF with print-friendly settings
        await page.PdfAsync(pdfPath, new PdfOptions
        {
            Format = PaperFormat.A4,
            PrintBackground = true,
            MarginOptions = new MarginOptions
            {
                Top = "20mm",
                Bottom = "20mm",
                Left = "15mm",
                Right = "15mm"
            },
            DisplayHeaderFooter = true,
            // Subtle page numbers in footer
            FooterTemplate = """
                <div style="font-size:9px; color:#999; width:100%; text-align:center;">
                    <span class="pageNumber"></span> / <span class="totalPages"></span>
                </div>
                """,
            HeaderTemplate = "<div></div>"
        });

        ct.ThrowIfCancellationRequested();

        if (!File.Exists(pdfPath))
            throw new InvalidOperationException("PDF generation failed — output file not created.");

        var fileInfo = new FileInfo(pdfPath);
        logger.LogInformation("PDF generated: {Path} ({Size:N0} bytes)", pdfPath, fileInfo.Length);

        job.ProgressPercent = 100;
        job.Message = "Done!";
        job.Status = JobStatus.Done;
        job.OutputPdfPath = pdfPath;

        return pdfPath;
    }

    private async Task EnsureBrowserAsync(ConversionJob job, CancellationToken ct)
    {
        if (_browserDownloaded) return;

        await DownloadLock.WaitAsync(ct);
        try
        {
            if (_browserDownloaded) return;

            job.Message = "Downloading Chromium (first run only)...";
            logger.LogInformation("Downloading Chromium for PuppeteerSharp...");

            var browserFetcher = new BrowserFetcher();
            await browserFetcher.DownloadAsync();

            _browserDownloaded = true;
            logger.LogInformation("Chromium download complete.");
        }
        finally
        {
            DownloadLock.Release();
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return sanitized.Length > 100 ? sanitized[..100] : sanitized;
    }
}
