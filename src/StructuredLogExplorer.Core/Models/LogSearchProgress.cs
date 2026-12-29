namespace StructuredLogExplorer.Core.Models;

public class LogSearchProgress
{
    public int TotalFiles { get; set; }
    public int FilesProcessed { get; set; }
    public string CurrentFile { get; set; } = string.Empty;
    public int CurrentMatches { get; set; }
    public MatchedLogLine? LatestMatch { get; set; }
    public SkippedFileInfo? SkippedFile { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public bool IsCancelled { get; set; }
}
