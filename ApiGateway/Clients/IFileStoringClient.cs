namespace ApiGateway.Clients;

public interface IFileStoringClient
{
    Task<Guid> StoreArtifactAsync(
        IFormFile file,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteArtifactAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default);
}
