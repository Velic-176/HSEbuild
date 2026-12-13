namespace FileAnalysisService.DTOs;

public class CreateSubmissionRequest
{
    public Guid StudentId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid ArtifactId { get; set; }
}