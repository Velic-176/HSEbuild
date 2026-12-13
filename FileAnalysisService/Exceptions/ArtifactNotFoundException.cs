namespace FileAnalysisService.Exceptions;

public class ArtifactNotFoundException : Exception
{
    public ArtifactNotFoundException(Guid artifactId)
        : base($"Artifact {artifactId} not found") {}
}