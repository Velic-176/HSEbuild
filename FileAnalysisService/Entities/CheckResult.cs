namespace FileAnalysisService.Entities;

public enum CheckStatus
{
    Passed,
    Failed,
    Skipped
}

public class CheckResult
{
    public string Name { get; set; } = string.Empty;
    public CheckStatus Status { get; set; }
    public string Details { get; set; } = string.Empty;
}