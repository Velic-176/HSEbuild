namespace ApiGateway.DTOs;

public class SubmitWorkRequest
{
    public Guid StudentId { get; set; }
    public Guid AssignmentId { get; set; }
    public IFormFile File { get; set; } = null!;
}