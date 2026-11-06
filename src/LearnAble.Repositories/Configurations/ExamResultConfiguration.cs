using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamResultConfiguration : IEntityTypeConfiguration<ExamResult>
{
    public void Configure(EntityTypeBuilder<ExamResult> builder)
    {
        builder.ToTable("exam_result");
        builder.Property(x => x.MarkingCompletedAt).HasColumnName("marking_completed_at");
        builder.Property(x => x.MarkingCompletedBy).HasColumnName("marking_completed_by");
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.MarkingCompletedBy).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_result_marking_completion", "(marking_completed_at IS NULL AND marking_completed_by IS NULL) OR (marking_completed_at IS NOT NULL AND marking_completed_by IS NOT NULL AND grading_status = 'Complete')"));
        builder.Property(x => x.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(x => x.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(x => x.ReviewNote).HasColumnName("review_note").HasMaxLength(4000);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_result_review", "(reviewed_at IS NULL AND reviewed_by IS NULL) OR (reviewed_at IS NOT NULL AND reviewed_by IS NOT NULL AND grading_status = 'Complete')"));
        builder.HasKey(x => x.AttemptId);
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.AutoScore).HasColumnName("auto_score").HasPrecision(10, 2);
        builder.Property(x => x.ManualScore).HasColumnName("manual_score").HasPrecision(10, 2);
        builder.Property(x => x.TotalScore).HasColumnName("total_score").HasPrecision(10, 2);
        builder.Property(x => x.MaxScore).HasColumnName("max_score").HasPrecision(10, 2);
        builder.Property(x => x.GradingStatus).HasColumnName("grading_status").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ScoringPolicy).HasColumnName("scoring_policy").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.EngineVersion).HasColumnName("engine_version").HasMaxLength(64);
        builder.Property(x => x.SourceAnswerDigest).HasColumnName("source_answer_digest").HasMaxLength(64);
        builder.Property(x => x.GradedAt).HasColumnName("graded_at");
        builder.Property(x => x.GradedBy).HasColumnName("graded_by");
        builder.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasOne(x => x.Attempt).WithOne().HasForeignKey<ExamResult>(x => x.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.GradedBy).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_result_score", "max_score > 0 AND auto_score >= 0 AND auto_score <= max_score AND (manual_score IS NULL OR manual_score >= 0) AND (total_score IS NULL OR (total_score >= 0 AND total_score <= max_score AND manual_score IS NOT NULL AND total_score = auto_score + manual_score)) AND ((grading_status = 'Complete' AND total_score IS NOT NULL) OR (grading_status IN ('Pending','NeedsManual') AND total_score IS NULL))"));
    }
}
