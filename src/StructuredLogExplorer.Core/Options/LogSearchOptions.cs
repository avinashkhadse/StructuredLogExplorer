namespace StructuredLogExplorer.Core.Options;

public class LogSearchOptions
{
    public int MaxDegreeOfParallelism { get; set; } = 4;
    public string[] SupportedExtensions { get; set; } = new[] { ".txt", ".log" };
    public int BufferSize { get; set; } = 65536; // 64 KB
    public string[]? AllowedRootPaths { get; set; }
}
