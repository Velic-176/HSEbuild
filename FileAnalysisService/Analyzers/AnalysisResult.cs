using FileAnalysisService.Entities;

namespace FileAnalysisService.Analyzers;

public class AnalysisResult
{
    public bool IsBuildable { get; set; }
    public List<CheckResult> Checks { get; set; } = [];
}
