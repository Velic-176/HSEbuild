namespace FileAnalysisService.Exceptions;

public class ArtifactTooLargeException : Exception
{
    public ArtifactTooLargeException()
        : base("Artifact size exceeds the allowed limit") { }
}