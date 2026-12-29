using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using StructuredLogExplorer.Core.Models;
using StructuredLogExplorer.Core.Services;

namespace StructuredLogExplorer.Web.Controllers;

[ApiController]
[Route("api/log-search")]
public class LogSearchController : ControllerBase
{
    private readonly ILogSearchService _searchService;
    private readonly ILogger<LogSearchController> _logger;

    public LogSearchController(ILogSearchService searchService, ILogger<LogSearchController> logger)
    {
        _searchService = searchService;
        _logger = logger;
    }

    [HttpPost("search")]
    public async Task<IActionResult> Search([FromBody] LogSearchRequest request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            return BadRequest(new { error = "Request payload is required." });
        }

        if (string.IsNullOrWhiteSpace(request.FolderPath))
        {
            return BadRequest(new { error = "Folder path is required." });
        }

        if (string.IsNullOrEmpty(request.QueryId))
        {
            return BadRequest(new { error = "QueryId is required." });
        }

        if (!Directory.Exists(request.FolderPath))
        {
            return BadRequest(new { error = $"Folder does not exist or cannot be accessed: {request.FolderPath}" });
        }

        try
        {
            var result = await _searchService.SearchAsync(request, cancellationToken: cancellationToken);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499, new { error = "Search was cancelled." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while searching logs in {FolderPath}", request.FolderPath);
            return StatusCode(500, new { error = $"Internal search error: {ex.Message}" });
        }
    }

    [HttpGet("stream")]
    public async Task Stream([FromQuery] string folderPath, [FromQuery] string QueryId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || string.IsNullOrEmpty(QueryId))
        {
            Response.StatusCode = 400;
            await Response.WriteAsync("Both folderPath and QueryId query parameters are required.", cancellationToken);
            return;
        }

        if (!Directory.Exists(folderPath))
        {
            Response.StatusCode = 400;
            await Response.WriteAsync($"Folder does not exist or cannot be accessed: {folderPath}", cancellationToken);
            return;
        }

        Response.ContentType = "text/event-stream";
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        var request = new LogSearchRequest
        {
            FolderPath = folderPath,
            QueryId = QueryId
        };

        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        try
        {
            await foreach (var progress in _searchService.StreamSearchAsync(request, cancellationToken))
            {
                var json = JsonSerializer.Serialize(progress, jsonOptions);
                var ssePayload = $"data: {json}\n\n";
                await Response.Body.WriteAsync(Encoding.UTF8.GetBytes(ssePayload), cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Client cancelled or disconnected
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred during SSE stream search");
            var errorPayload = $"data: {{\"statusMessage\": \"Error: {ex.Message}\", \"isCompleted\": true}}\n\n";
            await Response.Body.WriteAsync(Encoding.UTF8.GetBytes(errorPayload), CancellationToken.None);
            await Response.Body.FlushAsync(CancellationToken.None);
        }
    }

    [HttpPost("download")]
    public IActionResult Download([FromBody] LogSearchResult result)
    {
        if (result == null)
        {
            return BadRequest("Result data is required.");
        }

        var sb = new StringBuilder();
        sb.AppendLine("Search Report - Structured Log Explorer");
        sb.AppendLine("==================================");
        sb.AppendLine($"Folder: {result.FolderPath}");
        sb.AppendLine($"QueryId: {result.QueryId}");
        sb.AppendLine($"Files Discovered: {result.FilesDiscovered}");
        sb.AppendLine($"Files Scanned: {result.FilesSearched}");
        sb.AppendLine($"Files Skipped: {result.FilesSkipped}");
        sb.AppendLine($"Matching Lines: {result.Results.Count}");
        sb.AppendLine($"Execution Time: {result.ExecutionTimeMs} ms");

        if (result.SkippedFiles.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Skipped Files:");
            foreach (var sf in result.SkippedFiles)
            {
                sb.AppendLine($"  - {sf.FileName}: {sf.Reason}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        foreach (var match in result.Results)
        {
            sb.AppendLine(match.Line);
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var fileName = $"LogSearchResults_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
        return File(bytes, "text/plain", fileName);
    }
}
