using FileStoringService.Entities;

namespace FileStoringService.Services;

public interface IArtifactStorage
{
    Task<Artifact> SaveAsync(
        Stream stream,
        string extension,
        CancellationToken cancellationToken = default);

    Task<(Artifact Artifact, Stream Content)?> GetAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default);
}