namespace FileAnalysisService.Entities;

public enum AnalysisStatus
{
    Pending,
    Completed,
    Failed
}

public class Submission
{
    public Guid SubmissionId { get; set; }
    public Guid StudentId { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid ArtifactId { get; set; }

    public DateTime CreatedAt { get; set; }
    public AnalysisStatus AnalysisStatus { get; set; }
        = AnalysisStatus.Pending;

    public BuildReport? BuildReport { get; set; }
}