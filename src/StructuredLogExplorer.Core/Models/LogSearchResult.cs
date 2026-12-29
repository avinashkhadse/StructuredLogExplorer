namespace StructuredLogExplorer.Core.Models;

public class LogSearchResult
{
    public string FolderPath { get; set; } = string.Empty;
    public string QueryId { get; set; } = string.Empty;
    public int FilesDiscovered { get; set; }
    public int FilesSearched { get; set; }
    public int FilesSkipped { get; set; }
    public int MatchCount => Results.Count;
    public long ExecutionTimeMs { get; set; }
    public List<MatchedLogLine> Results { get; set; } = new();
    public List<SkippedFileInfo> SkippedFiles { get; set; } = new();
    public bool IsCancelled { get; set; }
}
