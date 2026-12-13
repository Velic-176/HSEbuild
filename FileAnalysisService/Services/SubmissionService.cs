using FileAnalysisService.Analyzers;
using FileAnalysisService.Clients;
using FileAnalysisService.Data;
using FileAnalysisService.Entities;
using FileAnalysisService.Exceptions;

using Microsoft.EntityFrameworkCore;

namespace FileAnalysisService.Services;

public class SubmissionService : ISubmissionService
{
    private readonly AnalysisDbContext _context;
    private readonly IFileStoringClient _storingClient;
    private readonly IProjectAnalyzer _analyzer;
    private readonly ILogger<SubmissionService> _logger;

    public SubmissionService(
        AnalysisDbContext context,
        IFileStoringClient storingClient,
        IProjectAnalyzer analyzer,
        ILogger<SubmissionService> logger)
    {
        _context = context;
        _storingClient = storingClient;
        _analyzer = analyzer;
        _logger = logger;
    }

    public async Task<Submission> CreateAsync(
        Guid studentId,
        Guid assignmentId,
        Guid artifactId,
        CancellationToken cancellationToken = default)
    {
        // создание и сохранение сдачи
        var submission = new Submission
        {
            SubmissionId = Guid.NewGuid(),
            StudentId = studentId,
            AssignmentId = assignmentId,
            ArtifactId = artifactId,
            CreatedAt = DateTime.UtcNow,
            AnalysisStatus = AnalysisStatus.Pending
        };

        _context.Submissions.Add(submission);
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            // получение артефакта
            using var content = await _storingClient.GetArtifactAsync(artifactId, cancellationToken);

            if (content == null)
                throw new ArtifactNotFoundException(artifactId);

            // выполнение эвристического анализа
            var analysis = await _analyzer.AnalyzeAsync(content, cancellationToken);

            // формирование отчёта
            var report = new BuildReport
            {
                BuildReportId = Guid.NewGuid(),
                SubmissionId = submission.SubmissionId,
                IsBuildable = analysis.IsBuildable,
                Checks = analysis.Checks,
                CreatedAt = DateTime.UtcNow
            };

            // сохранение отчёта и обновление статуса сдачи
            submission.BuildReport = report;
            submission.AnalysisStatus = AnalysisStatus.Completed;

            _context.BuildReports.Add(report);
            await _context.SaveChangesAsync(cancellationToken);

            return submission;
        }
        catch (Exception)
        {
            await MarkFailedAsync(submission.SubmissionId);
            throw;
        }
    }

    private async Task MarkFailedAsync(Guid submissionId)
    {
        try
        {
            // сброс несохранённых изменений
            _context.ChangeTracker.Clear();

            // получение актуального состояния сдачи
            var submission = await _context.Submissions.FindAsync(submissionId);

            if (submission == null || submission.AnalysisStatus != AnalysisStatus.Pending)
                return;

            // сохранение статуса неудачного анализа
            submission.AnalysisStatus = AnalysisStatus.Failed;

            await _context.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to update submission {SubmissionId} status", submissionId);
        }
    }

    public async Task<Submission?> GetByIdAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Submissions.AsNoTracking()
            .Include(submission => submission.BuildReport)
            .FirstOrDefaultAsync(
                submission => submission.SubmissionId == submissionId,
                cancellationToken);
    }

    public async Task<List<Submission>> GetReportsByAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Submissions
            .AsNoTracking()
            .Include(submission => submission.BuildReport)
            .Where(submission => submission.AssignmentId == assignmentId)
            .OrderByDescending(submission => submission.CreatedAt)
            .ToListAsync(cancellationToken);
    }
}
