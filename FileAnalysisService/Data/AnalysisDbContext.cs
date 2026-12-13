using Microsoft.EntityFrameworkCore;
using FileAnalysisService.Entities;

namespace FileAnalysisService.Data;

public class AnalysisDbContext : DbContext
{
    public AnalysisDbContext(
        DbContextOptions<AnalysisDbContext> options)
        : base(options)
    {
    }

    public DbSet<Submission> Submissions { get; set; }
    public DbSet<BuildReport> BuildReports { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Submission>(entity =>
        {
            entity.HasKey(s => s.SubmissionId);

            entity.HasIndex(s => s.AssignmentId);

            entity.HasOne(s => s.BuildReport)
                .WithOne(r => r.Submission)
                .HasForeignKey<BuildReport>(r => r.SubmissionId);
        });

        modelBuilder.Entity<BuildReport>(entity =>
        {
            entity.HasKey(r => r.BuildReportId);

            entity.ComplexCollection(r => r.Checks)
                .ToJson();
        });
    }
}