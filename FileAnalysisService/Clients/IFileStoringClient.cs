namespace FileAnalysisService.Clients;

public interface IFileStoringClient
{
    Task<Stream?> GetArtifactAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default);
}