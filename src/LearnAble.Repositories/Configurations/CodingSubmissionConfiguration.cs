using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class CodingSubmissionConfiguration : IEntityTypeConfiguration<CodingSubmission>
{
    public void Configure(EntityTypeBuilder<CodingSubmission> builder)
    {
        builder.ToTable("coding_submission", table =>
        {
            table.HasCheckConstraint("ck_coding_submission_owner", "num_nonnulls(\"ExamAttemptId\", \"PracticeAttemptId\") = 1");
            table.HasCheckConstraint("ck_coding_submission_revision", "\"AnswerRevision\" > 0 AND \"Sequence\" > 0");
        });
        builder.HasKey(job => job.SubmissionId);
        builder.Property(job => job.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(job => job.LeaseId).IsConcurrencyToken();
        builder.Property(job => job.LanguageCode).HasMaxLength(32).HasDefaultValue("python3");
        builder.Property(job => job.Score).HasPrecision(10, 2);
        builder.Property(job => job.ErrorCode).HasMaxLength(40);
        builder.Property(job => job.PublicResultJson).HasColumnType("jsonb");
        builder.HasIndex(job => new { job.ExamAttemptId, job.QuestionId, job.OperationId }).IsUnique();
        builder.HasIndex(job => new { job.PracticeAttemptId, job.QuestionId, job.OperationId }).IsUnique();
        builder.HasIndex(job => new { job.ExamAttemptId, job.QuestionId, job.IsRun, job.Sequence }).IsUnique();
        builder.HasIndex(job => new { job.PracticeAttemptId, job.QuestionId, job.IsRun, job.Sequence }).IsUnique();
        builder.HasIndex(job => new { job.Status, job.NextRunAt });
        builder.HasOne<AttemptQuestionSnapshot>().WithMany()
            .HasForeignKey(job => new { job.ExamAttemptId, job.QuestionId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PracticeAttempt>().WithMany(attempt => attempt.CodingSubmissions).HasForeignKey(job => job.PracticeAttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<University>().WithMany().HasForeignKey(job => job.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(job => job.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(job => job.Executions).WithOne().HasForeignKey(row => row.SubmissionId);
    }
}

public sealed class CodingExecutionConfiguration : IEntityTypeConfiguration<CodingExecution>
{
    public void Configure(EntityTypeBuilder<CodingExecution> builder)
    {
        builder.ToTable("coding_execution");
        builder.HasKey(row => row.ExecutionId);
        builder.HasIndex(row => new { row.SubmissionId, row.TestIndex, row.AttemptNumber }).IsUnique();
        builder.Property(row => row.Token).HasMaxLength(36);
        builder.Property(row => row.Outcome).HasMaxLength(40);
    }
}
