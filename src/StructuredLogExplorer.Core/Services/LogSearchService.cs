using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using StructuredLogExplorer.Core.Models;
using StructuredLogExplorer.Core.Options;

namespace StructuredLogExplorer.Core.Services;

public class LogSearchService : ILogSearchService
{
    private readonly LogSearchOptions _options;

    public LogSearchService(LogSearchOptions options)
    {
        _options = options ?? new LogSearchOptions();
    }

    public LogSearchService(IOptions<LogSearchOptions>? options = null)
    {
        _options = options?.Value ?? new LogSearchOptions();
    }

    public async Task<LogSearchResult> SearchAsync(LogSearchRequest request, IProgress<LogSearchProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.FolderPath))
        {
            throw new ArgumentException("Folder path must not be empty.", nameof(request.FolderPath));
        }

        if (!Directory.Exists(request.FolderPath))
        {
            throw new DirectoryNotFoundException($"Folder does not exist or cannot be accessed: {request.FolderPath}");
        }

        if (_options.AllowedRootPaths != null && _options.AllowedRootPaths.Length > 0)
        {
            var fullRequestedPath = Path.GetFullPath(request.FolderPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            bool isAllowed = _options.AllowedRootPaths.Any(root =>
            {
                var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return fullRequestedPath.Equals(fullRoot, StringComparison.OrdinalIgnoreCase) ||
                       fullRequestedPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            });

            if (!isAllowed)
            {
                throw new UnauthorizedAccessException($"Access to folder '{request.FolderPath}' is not permitted by server AllowedRootPaths configuration.");
            }
        }

        if (string.IsNullOrEmpty(request.QueryId))
        {
            throw new ArgumentException("QueryId must not be empty.", nameof(request.QueryId));
        }

        var stopwatch = Stopwatch.StartNew();
        var result = new LogSearchResult
        {
            FolderPath = request.FolderPath,
            QueryId = request.QueryId
        };

        // 1. Discover all matching log files
        var dirInfo = new DirectoryInfo(request.FolderPath);
        var supportedExtensions = _options.SupportedExtensions;

        var allFiles = dirInfo.EnumerateFiles("*.*", SearchOption.TopDirectoryOnly)
            .Where(f => supportedExtensions.Any(ext => f.Extension.Equals(ext, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(f => f.Name)
            .ToList();

        result.FilesDiscovered = allFiles.Count;

        if (allFiles.Count == 0)
        {
            stopwatch.Stop();
            result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
            progress?.Report(new LogSearchProgress
            {
                TotalFiles = 0,
                FilesProcessed = 0,
                StatusMessage = "No supported log files found in directory.",
                IsCompleted = true
            });
            return result;
        }

        var matchedLines = new ConcurrentBag<MatchedLogLine>();
        var skippedFiles = new ConcurrentBag<SkippedFileInfo>();
        int filesProcessed = 0;
        int filesSearched = 0;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, _options.MaxDegreeOfParallelism),
            CancellationToken = cancellationToken
        };

        try
        {
            await Parallel.ForEachAsync(allFiles, parallelOptions, async (file, ct) =>
            {
                ct.ThrowIfCancellationRequested();

                bool fileHadError = false;
                try
                {
                    await SearchSingleFileAsync(file.FullName, file.Name, request.QueryId, (match) =>
                    {
                        matchedLines.Add(match);
                        progress?.Report(new LogSearchProgress
                        {
                            TotalFiles = allFiles.Count,
                            FilesProcessed = Volatile.Read(ref filesProcessed),
                            CurrentFile = file.Name,
                            CurrentMatches = matchedLines.Count,
                            LatestMatch = match
                        });
                    }, ct);

                    Interlocked.Increment(ref filesSearched);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    fileHadError = true;
                    var skipped = new SkippedFileInfo
                    {
                        FileName = file.Name,
                        FilePath = file.FullName,
                        Reason = ex.Message
                    };
                    skippedFiles.Add(skipped);

                    progress?.Report(new LogSearchProgress
                    {
                        TotalFiles = allFiles.Count,
                        FilesProcessed = Volatile.Read(ref filesProcessed),
                        CurrentFile = file.Name,
                        CurrentMatches = matchedLines.Count,
                        SkippedFile = skipped,
                        StatusMessage = $"Skipped {file.Name}: {ex.Message}"
                    });
                }
                finally
                {
                    int processed = Interlocked.Increment(ref filesProcessed);
                    if (!fileHadError)
                    {
                        progress?.Report(new LogSearchProgress
                        {
                            TotalFiles = allFiles.Count,
                            FilesProcessed = processed,
                            CurrentFile = file.Name,
                            CurrentMatches = matchedLines.Count,
                            StatusMessage = $"Searched {file.Name} ({processed}/{allFiles.Count})"
                        });
                    }
                }
            });
        }
        catch (OperationCanceledException)
        {
            result.IsCancelled = true;
        }

        stopwatch.Stop();
        result.ExecutionTimeMs = stopwatch.ElapsedMilliseconds;
        result.FilesSearched = filesSearched;
        result.FilesSkipped = skippedFiles.Count;
        result.SkippedFiles = skippedFiles.OrderBy(s => s.FileName).ToList();
        result.Results = matchedLines
            .OrderBy(r => r.FileName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.LineNumber)
            .ToList();

        progress?.Report(new LogSearchProgress
        {
            TotalFiles = allFiles.Count,
            FilesProcessed = filesProcessed,
            CurrentMatches = result.MatchCount,
            IsCompleted = true,
            IsCancelled = result.IsCancelled,
            StatusMessage = result.IsCancelled
                ? $"Search cancelled. Found {result.MatchCount} matches across {filesSearched} files."
                : $"Search completed in {result.ExecutionTimeMs}ms. Found {result.MatchCount} matches across {filesSearched} files."
        });

        return result;
    }

    public async IAsyncEnumerable<LogSearchProgress> StreamSearchAsync(LogSearchRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var channel = Channel.CreateUnbounded<LogSearchProgress>(new UnboundedChannelOptions
        {
            SingleWriter = false,
            SingleReader = true
        });

        var progress = new Progress<LogSearchProgress>(p =>
        {
            channel.Writer.TryWrite(p);
        });

        // Run search in background task, writing events to channel
        _ = Task.Run(async () =>
        {
            try
            {
                await SearchAsync(request, progress, cancellationToken);
            }
            catch (Exception ex)
            {
                channel.Writer.TryWrite(new LogSearchProgress
                {
                    StatusMessage = $"Error: {ex.Message}",
                    IsCompleted = true,
                    IsCancelled = ex is OperationCanceledException
                });
            }
            finally
            {
                channel.Writer.TryComplete();
            }
        }, CancellationToken.None);

        await foreach (var item in channel.Reader.ReadAllAsync(cancellationToken))
        {
            yield return item;
        }
    }

    private async Task SearchSingleFileAsync(string filePath, string fileName, string QueryId, Action<MatchedLogLine> onMatchFound, CancellationToken cancellationToken)
    {
        // Use FileShare.ReadWrite | FileShare.Delete to allow searching active log files currently written to.
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: _options.BufferSize, useAsync: true);

        using var reader = new StreamReader(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false),
            detectEncodingFromByteOrderMarks: true,
            bufferSize: _options.BufferSize);

        long lineNumber = 0;
        string? line;

        while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
        {
            lineNumber++;

            if (line.Contains(QueryId, StringComparison.Ordinal))
            {
                onMatchFound(new MatchedLogLine
                {
                    FileName = fileName,
                    FilePath = filePath,
                    LineNumber = lineNumber,
                    Line = line
                });
            }
        }
    }
}
