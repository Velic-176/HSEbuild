using ApiGateway.DTOs;

namespace ApiGateway.Clients;

public interface IFileAnalysisClient
{
    Task<SubmissionResponse> CreateSubmissionAsync(
        CreateSubmissionRequest request,
        CancellationToken cancellationToken = default);

    Task<SubmissionResponse?> GetSubmissionAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default);

    Task<List<SubmissionResponse>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);
}
