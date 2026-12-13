using FileAnalysisService.Entities;

namespace FileAnalysisService.Services;

public interface ISubmissionService
{
    Task<Submission> CreateAsync(
        Guid studentId,
        Guid assignmentId,
        Guid artifactId,
        CancellationToken cancellationToken = default);

    Task<Submission?> GetByIdAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default);

    Task<List<Submission>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);
}
