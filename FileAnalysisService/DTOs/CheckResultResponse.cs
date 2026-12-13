using FileAnalysisService.Entities;

namespace FileAnalysisService.DTOs;

public class CheckResultResponse
{
    public string Name { get; set; } = string.Empty;
    public CheckStatus Status { get; set; }
    public string Details { get; set; } = string.Empty;
}