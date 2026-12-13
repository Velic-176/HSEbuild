namespace FileAnalysisService.Entities;

public class BuildReport
{
    public Guid BuildReportId { get; set; }
    public Guid SubmissionId { get; set; }

    public bool IsBuildable { get; set; }
    public List<CheckResult> Checks { get; set; } = new();
    public DateTime CreatedAt { get; set; }

    public Submission Submission { get; set; } = null!;
}