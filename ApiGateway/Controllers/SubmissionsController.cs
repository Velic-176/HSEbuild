using ApiGateway.DTOs;
using ApiGateway.Services;
using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.Controllers;

[ApiController]
[Route("submissions")]
public class SubmissionsController : ControllerBase
{
    private readonly ISubmissionService _submissionService;
    private const long MaxArchiveSize = 50L * 1024 * 1024;

    public SubmissionsController(ISubmissionService submissionService)
    {
        _submissionService = submissionService;
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<SubmissionResponse>> SubmitAsync(
        [FromForm] SubmitWorkRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StudentId == Guid.Empty || request.AssignmentId == Guid.Empty)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid submission data",
                detail: "Identifiers must not be empty");
        }

        if (request.File == null || request.File.Length == 0)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid file",
                detail: "File must not be empty");
        }

        if (request.File.Length > MaxArchiveSize)
        {
            return Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "Artifact too large",
                detail: "Maximum file size is 50 MB");
        }

        var submission = await _submissionService.SubmitAsync(request, cancellationToken);

        return Created($"/submissions/{submission.SubmissionId}", submission);
    }

    [HttpGet("{submissionId:guid}")]
    public async Task<ActionResult<SubmissionResponse>> GetByIdAsync(
        Guid submissionId,
        CancellationToken cancellationToken)
    {
        var submission = await _submissionService.GetByIdAsync(submissionId, cancellationToken);

        if (submission == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Submission not found");
        }

        return Ok(submission);
    }

    [HttpGet("/assignments/{assignmentId:guid}/reports")]
    public async Task<ActionResult<List<SubmissionResponse>>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var submissions = await _submissionService.GetReportsByAssignmentAsync(
            assignmentId, cancellationToken);

        return Ok(submissions);
    }
}