using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class AttemptQuestionSnapshotConfiguration : IEntityTypeConfiguration<AttemptQuestionSnapshot>
{
    public void Configure(EntityTypeBuilder<AttemptQuestionSnapshot> builder)
    {
        builder.ToTable("attempt_question_snapshot");
        builder.HasKey(x => new { x.AttemptId, x.ExamQuestionId });
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.ExamQuestionId).HasColumnName("exam_question_id");
        builder.Property(x => x.Position).HasColumnName("position");
        builder.Property(x => x.QuestionType).HasColumnName("question_type").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.ContentSnapshot).HasColumnName("content_snapshot").IsRequired().HasColumnType("jsonb");
        builder.Property(x => x.OptionOrder).HasColumnName("option_order").IsRequired().HasColumnType("jsonb");
        builder.Property(x => x.MaxScore).HasColumnName("max_score").HasPrecision(6, 2);
        builder.HasIndex(x => new { x.AttemptId, x.Position }).IsUnique();
        builder.HasIndex(x => x.ExamQuestionId);
        builder.HasOne(x => x.Attempt).WithMany(x => x.Questions).HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ExamQuestion).WithMany().HasForeignKey(x => x.ExamQuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_attempt_question_snapshot", "position > 0 AND max_score > 0"));
    }
}
