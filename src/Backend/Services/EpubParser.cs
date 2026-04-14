using System.Text;
using System.Text.RegularExpressions;
using EbookConverter.Models;
using Microsoft.Extensions.Logging;
using VersOne.Epub;

namespace EbookConverter.Services;

/// <summary>
/// Extracts EPUB contents into a flat HTML document suitable for PDF rendering.
///
/// Strategy:
///   1. Use VersOne.Epub to read the .epub archive (handles OPF/spine parsing).
///   2. Extract all XHTML content files in spine order.
///   3. Inline CSS stylesheets.
///   4. Convert images to base64 data URIs (avoids file path resolution issues).
///   5. Merge everything into a single HTML document.
///
/// Trade-off: base64 images increase memory usage ~33%, but eliminate the need
/// for a temp web server to serve image assets during rendering.
/// </summary>
public sealed partial class EpubParser(ILogger<EpubParser> logger)
{
    /// <summary>
    /// Parses the EPUB file and returns a single merged HTML string
    /// with all content in reading order, CSS inlined, images embedded.
    /// </summary>
    public async Task<EpubParseResult> ParseAsync(string epubFilePath, ConversionJob job, CancellationToken ct)
    {
        job.Status = JobStatus.Parsing;
        job.Message = "Opening EPUB...";
        job.ProgressPercent = 5;

        EpubBook book;
        try
        {
            book = await EpubReader.ReadBookAsync(epubFilePath);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to read EPUB: {ex.Message}", ex);
        }

        ct.ThrowIfCancellationRequested();

        var title = book.Title ?? Path.GetFileNameWithoutExtension(epubFilePath);
        logger.LogInformation("Parsing EPUB: {Title}, {Count} reading order items",
            title, book.ReadingOrder.Count);

        job.Message = $"Parsing \"{title}\"...";
        job.ProgressPercent = 10;

        // Collect all CSS
        var cssBuilder = new StringBuilder();
        if (book.Content.Css?.Local is { Count: > 0 } cssFiles)
        {
            foreach (var css in cssFiles)
            {
                cssBuilder.AppendLine($"/* {css.Key} */");
                cssBuilder.AppendLine(css.Content);
            }
        }

        // Build image lookup: relative path → base64 data URI
        var imageMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (book.Content.Images?.Local is { Count: > 0 } images)
        {
            foreach (var img in images)
            {
                ct.ThrowIfCancellationRequested();
                var mime = GuessMimeType(img.Key);
                var b64 = Convert.ToBase64String(img.Content);
                // Store with multiple key variants for flexible matching
                imageMap[img.Key] = $"data:{mime};base64,{b64}";
                imageMap[Path.GetFileName(img.Key)] = $"data:{mime};base64,{b64}";
            }
        }

        job.ProgressPercent = 20;
        job.Message = "Merging content...";

        // Merge XHTML content in spine/reading order
        var bodyParts = new StringBuilder();
        var total = book.ReadingOrder.Count;

        for (var i = 0; i < total; i++)
        {
            ct.ThrowIfCancellationRequested();
            var item = book.ReadingOrder[i];
            var html = item.Content ?? "";

            // Extract just the <body> content
            var bodyContent = ExtractBodyContent(html);

            // Replace image src references with base64 data URIs
            bodyContent = ResolveImages(bodyContent, imageMap);

            bodyParts.AppendLine($"<div class=\"epub-chapter\" id=\"chapter-{i}\">");
            bodyParts.AppendLine(bodyContent);
            bodyParts.AppendLine("</div>");

            // Update progress: parsing phase is 10-50%
            job.ProgressPercent = 20 + (int)(30.0 * (i + 1) / total);
        }

        // Build the final merged HTML document
        var mergedHtml = $$"""
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset="utf-8" />
                <title>{{title}}</title>
                <style>
                    /* Reset & base styles for PDF rendering */
                    body {
                        font-family: 'Segoe UI', 'Georgia', serif;
                        font-size: 12pt;
                        line-height: 1.6;
                        color: #1a1a1a;
                        max-width: 100%;
                        margin: 0;
                        padding: 20px;
                    }
                    img {
                        max-width: 100%;
                        height: auto;
                    }
                    .epub-chapter {
                        page-break-after: always;
                        margin-bottom: 2em;
                    }
                    h1, h2, h3 { page-break-after: avoid; }
                    /* Original EPUB styles */
                    {{cssBuilder}}
                </style>
            </head>
            <body>
                {{bodyParts}}
            </body>
            </html>
            """;

        job.ProgressPercent = 50;
        job.Message = "Content parsed successfully";

        return new EpubParseResult
        {
            Title = title,
            MergedHtml = mergedHtml,
            ChapterCount = total
        };
    }

    /// <summary>Extracts content between body tags, or returns the full string if no body found.</summary>
    private static string ExtractBodyContent(string html)
    {
        var bodyMatch = BodyRegex().Match(html);
        return bodyMatch.Success ? bodyMatch.Groups[1].Value : html;
    }

    /// <summary>Replaces src="..." attributes with base64 data URIs where possible.</summary>
    private static string ResolveImages(string html, Dictionary<string, string> imageMap)
    {
        return SrcRegex().Replace(html, match =>
        {
            var originalSrc = match.Groups[1].Value;
            // Try exact match, then filename-only match
            if (imageMap.TryGetValue(originalSrc, out var dataUri) ||
                imageMap.TryGetValue(Path.GetFileName(originalSrc), out dataUri))
            {
                return $"src=\"{dataUri}\"";
            }
            return match.Value; // Keep original if not found
        });
    }

    private static string GuessMimeType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".svg" => "image/svg+xml",
        ".webp" => "image/webp",
        _ => "application/octet-stream"
    };

    [GeneratedRegex(@"<body[^>]*>(.*)</body>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex BodyRegex();

    [GeneratedRegex(@"src=""([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex SrcRegex();
}

public sealed class EpubParseResult
{
    public required string Title { get; init; }
    public required string MergedHtml { get; init; }
    public required int ChapterCount { get; init; }
}
