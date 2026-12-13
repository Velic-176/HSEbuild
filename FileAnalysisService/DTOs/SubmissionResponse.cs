using FileAnalysisService.Entities;

namespace FileAnalysisService.DTOs;

public class SubmissionResponse
{
    public Guid SubmissionId { get; set; }
    public Guid StudentId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid ArtifactId { get; set; }
    public DateTime CreatedAt { get; set; }
    public AnalysisStatus AnalysisStatus { get; set; }
    public BuildReportResponse? BuildReport { get; set; }
}
