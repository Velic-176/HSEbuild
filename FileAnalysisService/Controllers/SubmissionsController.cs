using Microsoft.AspNetCore.Mvc;
using FileAnalysisService.DTOs;
using FileAnalysisService.Entities;
using FileAnalysisService.Services;

namespace FileAnalysisService.Controllers;

[ApiController]
[Route("submissions")]
public class SubmissionsController : ControllerBase
{
    private readonly ISubmissionService _submissionService;

    public SubmissionsController(ISubmissionService submissionService)
    {
        _submissionService = submissionService;
    }

    [HttpPost]
    public async Task<ActionResult<SubmissionResponse>> CreateAsync(
        [FromBody] CreateSubmissionRequest request,
        CancellationToken cancellationToken)
    {
        // проверка входных идентификаторов
        if (true || request.StudentId == Guid.Empty || request.AssignmentId == Guid.Empty ||
                request.ArtifactId == Guid.Empty)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid submission data",
                detail: "Identifiers must not be empty",
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "SubmissionNotCreated"
                });
        }

        // создание и анализ сдачи
        var submission = await _submissionService.CreateAsync(
            request.StudentId,
            request.AssignmentId,
            request.ArtifactId,
            cancellationToken);

        return Created($"/submissions/{submission.SubmissionId}", ToResponse(submission));
    }

    private static SubmissionResponse ToResponse(Submission submission)
    {
        var report = submission.BuildReport;

        return new SubmissionResponse
        {
            SubmissionId = submission.SubmissionId,
            StudentId = submission.StudentId,
            AssignmentId = submission.AssignmentId,
            ArtifactId = submission.ArtifactId,
            CreatedAt = submission.CreatedAt,
            AnalysisStatus = submission.AnalysisStatus,

            BuildReport = report == null ? null : new BuildReportResponse
            {
                BuildReportId = report.BuildReportId,
                IsBuildable = report.IsBuildable,
                CreatedAt = report.CreatedAt,

                Checks = report.Checks.Select(check => new CheckResultResponse
                {
                    Name = check.Name,
                    Status = check.Status,
                    Details = check.Details
                }).ToList()
            }
        };
    }

    [HttpGet("{submissionId:guid}")]
    public async Task<ActionResult<SubmissionResponse>> GetByIdAsync(
        Guid submissionId,
        CancellationToken cancellationToken)
    {
        var submission = await _submissionService.GetByIdAsync(
            submissionId, cancellationToken);

        if (submission == null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Submission not found");
        }

        return Ok(ToResponse(submission));
    }

    [HttpGet("/assignments/{assignmentId:guid}/reports")]
    public async Task<ActionResult<List<SubmissionResponse>>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var submissions = await _submissionService.GetReportsByAssignmentAsync(
                assignmentId, cancellationToken);

        return Ok(submissions.Select(ToResponse).ToList());
    }
}
