using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamQuestionResultConfiguration : IEntityTypeConfiguration<ExamQuestionResult>
{
    public void Configure(EntityTypeBuilder<ExamQuestionResult> builder)
    {
        builder.ToTable("exam_question_result");
        builder.HasKey(x => new { x.AttemptId, x.ExamQuestionId });
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.ExamQuestionId).HasColumnName("exam_question_id");
        builder.Property(x => x.Score).HasColumnName("score").HasPrecision(6, 2);
        builder.Property(x => x.MaxScore).HasColumnName("max_score").HasPrecision(6, 2);
        builder.Property(x => x.GradingMethod).HasColumnName("grading_method").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.SourceAnswerRevision).HasColumnName("source_answer_revision");
        builder.Property(x => x.SourceSnapshotDigest).HasColumnName("source_snapshot_digest").HasMaxLength(64);
        builder.Property(x => x.GradedAt).HasColumnName("graded_at");
        builder.Property(x => x.GradedBy).HasColumnName("graded_by");
        builder.Property(x => x.Feedback).HasColumnName("feedback").HasMaxLength(4000);
        builder.HasOne(x => x.Result).WithMany(x => x.Questions).HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Question).WithOne().HasForeignKey<ExamQuestionResult>(x => new { x.AttemptId, x.ExamQuestionId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.GradedBy).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_question_result_score", "max_score > 0 AND source_answer_revision >= 0 AND (score IS NULL OR (score >= 0 AND score <= max_score)) AND grading_method IN ('Automatic','Manual')"));
    }
}
