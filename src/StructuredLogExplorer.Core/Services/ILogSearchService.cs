using StructuredLogExplorer.Core.Models;

namespace StructuredLogExplorer.Core.Services;

public interface ILogSearchService
{
    Task<LogSearchResult> SearchAsync(LogSearchRequest request, IProgress<LogSearchProgress>? progress = null, CancellationToken cancellationToken = default);

    IAsyncEnumerable<LogSearchProgress> StreamSearchAsync(LogSearchRequest request, CancellationToken cancellationToken = default);
}
