namespace ApiGateway.DTOs;

public class SubmissionResponse
{
    public Guid SubmissionId { get; set; }
    public Guid StudentId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid ArtifactId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string AnalysisStatus { get; set; } = string.Empty;
    public BuildReportResponse? BuildReport { get; set; }
}
