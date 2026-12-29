namespace StructuredLogExplorer.Core.Models;

public class MatchedLogLine
{
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long LineNumber { get; set; }
    public string Line { get; set; } = string.Empty;
}
