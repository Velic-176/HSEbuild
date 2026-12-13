using FileStoringService.Entities;
using FileStoringService.Exceptions;

namespace FileStoringService.Services;

public class FileSystemArtifactStorage : IArtifactStorage
{
    private readonly string _storagePath;

    public FileSystemArtifactStorage(IConfiguration configuration)
    {
        _storagePath = configuration["ArtifactStorage:Path"]
            ?? throw new InvalidOperationException(
                "Artifact storage path is not configured");

        Directory.CreateDirectory(_storagePath);
    }

    public async Task<Artifact> SaveAsync(
        Stream stream,
        string extension,
        CancellationToken cancellationToken = default)
    {
        if (extension.Length > 0 &&
            (extension[0] != '.' ||
             extension.Length < 2 ||
             !extension.Skip(1).All(char.IsAsciiLetterOrDigit)))
        {
            throw new InvalidExtensionException();
        }

        var artifact = new Artifact
        {
            ArtifactId = Guid.NewGuid(),
            Extension = extension
        };

        string directory = Path.Combine(
            _storagePath, artifact.ArtifactId.ToString());

        string filePath = Path.Combine(
            directory, $"artifact{artifact.Extension}");

        Directory.CreateDirectory(directory);

        try
        {
            await using var fileStream = new FileStream(
                filePath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None,
                81920, useAsync: true);

            await stream.CopyToAsync(
                fileStream, cancellationToken);

            return artifact;
        }
        catch
        {
            Directory.Delete(directory, recursive: true);
            throw;
        }
    }

    public Task<(Artifact Artifact, Stream Content)?> GetAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string directory = Path.Combine(
            _storagePath, artifactId.ToString());

        if (!Directory.Exists(directory))
            return Task.FromResult<(Artifact, Stream)?>(null);

        string? filePath = Directory
            .EnumerateFiles(directory)
            .SingleOrDefault();

        if (filePath == null)
            return Task.FromResult<(Artifact, Stream)?>(null);

        var artifact = new Artifact
        {
            ArtifactId = artifactId,
            Extension = Path.GetExtension(filePath)
        };

        Stream stream = new FileStream(
            filePath, FileMode.Open,
            FileAccess.Read, FileShare.Read,
            81920, useAsync: true);

        return Task.FromResult<(Artifact, Stream)?>(
            (artifact, stream));
    }

    public Task<bool> DeleteAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string directory = Path.Combine(
            _storagePath, artifactId.ToString());

        try
        {
            Directory.Delete(directory, recursive: true);
            return Task.FromResult(true);
        }
        catch (DirectoryNotFoundException)
        {
            return Task.FromResult(false);
        }
    }
}