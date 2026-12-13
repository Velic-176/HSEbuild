using System.Net;
using System.Net.Http.Headers;
using ApiGateway.DTOs;

namespace ApiGateway.Clients;

public class FileStoringClient : IFileStoringClient
{
    private readonly HttpClient _httpClient;

    public FileStoringClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<Guid> StoreArtifactAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        using var content = new MultipartFormDataContent();

        var fileContent = new StreamContent(file.OpenReadStream());

        fileContent.Headers.ContentType =
            new MediaTypeHeaderValue("application/octet-stream");

        content.Add(fileContent, "file", file.FileName);

        using var response = await _httpClient.PostAsync(
            "artifacts", content, cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<StoreArtifactResponse>(
                cancellationToken: cancellationToken);

        if (result == null || result.ArtifactId == Guid.Empty)
            throw new HttpRequestException(
                "Invalid response from File Storing Service");

        return result.ArtifactId;
    }

    public async Task<bool> DeleteArtifactAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.DeleteAsync(
            $"artifacts/{artifactId}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return false;

        response.EnsureSuccessStatusCode();

        return true;
    }
}
