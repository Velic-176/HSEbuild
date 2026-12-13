using System.Net;
using ApiGateway.DTOs;

using System.Text.Json;
using ApiGateway.Exceptions;

namespace ApiGateway.Clients;

public class FileAnalysisClient : IFileAnalysisClient
{
    private readonly HttpClient _httpClient;

    public FileAnalysisClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<SubmissionResponse> CreateSubmissionAsync(
        CreateSubmissionRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "submissions", request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            using var problem = await response.Content
                .ReadFromJsonAsync<JsonDocument>(cancellationToken: cancellationToken);

            if (problem != null &&
                problem.RootElement.ValueKind == JsonValueKind.Object &&
                problem.RootElement.TryGetProperty("code", out var code) &&
                code.ValueKind == JsonValueKind.String &&
                code.GetString() == "SubmissionNotCreated")
            {
                throw new SubmissionNotCreatedException();
            }
        }

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadFromJsonAsync<SubmissionResponse>(
                cancellationToken: cancellationToken)
            ?? throw new HttpRequestException(
                "Invalid response from File Analysis Service");
    }

    public async Task<SubmissionResponse?> GetSubmissionAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(
            $"submissions/{submissionId}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadFromJsonAsync<SubmissionResponse>(
                cancellationToken: cancellationToken)
            ?? throw new HttpRequestException(
                "Invalid response from File Analysis Service");
    }

    public async Task<List<SubmissionResponse>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(
            $"assignments/{assignmentId}/reports", cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadFromJsonAsync<List<SubmissionResponse>>(
                cancellationToken: cancellationToken)
            ?? throw new HttpRequestException(
                "Invalid response from File Analysis Service");
    }
}
