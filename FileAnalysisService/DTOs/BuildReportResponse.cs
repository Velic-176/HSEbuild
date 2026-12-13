namespace FileAnalysisService.DTOs;

public class BuildReportResponse
{
    public Guid BuildReportId { get; set; }
    public bool IsBuildable { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<CheckResultResponse> Checks { get; set; } = new();
}