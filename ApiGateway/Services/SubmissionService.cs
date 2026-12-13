using ApiGateway.Clients;
using ApiGateway.DTOs;
using ApiGateway.Exceptions;

namespace ApiGateway.Services;

public class SubmissionService : ISubmissionService
{
    private readonly IFileStoringClient _storingClient;
    private readonly IFileAnalysisClient _analysisClient;
    private readonly ILogger<SubmissionService> _logger;

    public SubmissionService(
        IFileStoringClient storingClient,
        IFileAnalysisClient analysisClient,
        ILogger<SubmissionService> logger)
    {
        _storingClient = storingClient;
        _analysisClient = analysisClient;
        _logger = logger;
    }

    public async Task<SubmissionResponse> SubmitAsync(
        SubmitWorkRequest request,
        CancellationToken cancellationToken = default)
    {
        var artifactId = await _storingClient.StoreArtifactAsync(request.File, cancellationToken);

        var analysisRequest = new CreateSubmissionRequest
        {
            StudentId = request.StudentId,
            AssignmentId = request.AssignmentId,
            ArtifactId = artifactId
        };

        try
        {
            return await _analysisClient.CreateSubmissionAsync(analysisRequest, cancellationToken);
        }
        catch (SubmissionNotCreatedException)
        {
            await CompensateAsync(artifactId);
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Submission creation could not be confirmed for artifact {ArtifactId}",
                artifactId);

            throw;
        }
    }

    public Task<SubmissionResponse?> GetByIdAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        return _analysisClient.GetSubmissionAsync(submissionId, cancellationToken);
    }

    public Task<List<SubmissionResponse>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return _analysisClient.GetReportsByAssignmentAsync(assignmentId, cancellationToken);
    }

    private async Task CompensateAsync(Guid artifactId)
    {
        try
        {
            await _storingClient.DeleteArtifactAsync(artifactId, CancellationToken.None);

            _logger.LogInformation(
                "Artifact {ArtifactId} removed or already absent",
                artifactId);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Failed to remove artifact {ArtifactId}",
                artifactId);
        }
    }
}