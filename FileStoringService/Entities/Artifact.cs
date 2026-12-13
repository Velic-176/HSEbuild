namespace FileStoringService.Entities;

public class Artifact
{
    public Guid ArtifactId { get; set; }
    public string Extension { get; set; } = string.Empty;
}