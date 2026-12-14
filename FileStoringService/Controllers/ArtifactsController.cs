using Microsoft.AspNetCore.Mvc;
using FileStoringService.Services;
using FileStoringService.DTOs;

namespace FileStoringService.Controllers;

[ApiController]
[Route("artifacts")]
public class ArtifactsController : ControllerBase
{
    private readonly IArtifactStorage _storage;
    private const long MaxArchiveSize = 50L * 1024 * 1024;

    public ArtifactsController(IArtifactStorage storage)
    {
        _storage = storage;
    }

    [HttpPost]
    public async Task<IActionResult> Store(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file",
                detail: "File must not be empty");
        }

        if (file.Length > MaxArchiveSize)
        {
            return Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "Artifact too large",
                detail: "Maximum file size is 50 MB");
        }

        string extension = Path.GetExtension(file.FileName);

        await using var stream = file.OpenReadStream();

        var artifact = await _storage.SaveAsync(stream, extension, cancellationToken);

        var response = new StoreArtifactResponse
        {
            ArtifactId = artifact.ArtifactId
        };

        return CreatedAtAction(
            nameof(Get),
            new { artifactId = artifact.ArtifactId },
            response);
    }

    [HttpGet("{artifactId:guid}")]
    public async Task<IActionResult> Get(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        var result = await _storage.GetAsync(
            artifactId, cancellationToken);

        if (result == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Artifact not found");
        }

        var (artifact, content) = result.Value;

        return File(
            content,
            "application/octet-stream",
            $"artifact{artifact.Extension}");
    }

    [HttpDelete("{artifactId:guid}")]
    public async Task<IActionResult> Delete(
        Guid artifactId,
        CancellationToken cancellationToken)
    {
        bool deleted = await _storage.DeleteAsync(
            artifactId, cancellationToken);

        if (!deleted)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Artifact not found");
        }

        return NoContent();
    }
}