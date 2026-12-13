using ApiGateway.DTOs;

namespace ApiGateway.Services;

public interface ISubmissionService
{
    Task<SubmissionResponse> SubmitAsync(
        SubmitWorkRequest request,
        CancellationToken cancellationToken = default);

    Task<SubmissionResponse?> GetByIdAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default);

    Task<List<SubmissionResponse>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);
}
