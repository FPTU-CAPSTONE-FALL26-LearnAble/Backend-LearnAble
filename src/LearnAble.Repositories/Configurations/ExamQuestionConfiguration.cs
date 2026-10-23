using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;
public class ExamQuestionConfiguration : IEntityTypeConfiguration<ExamQuestion>
{
    public void Configure(EntityTypeBuilder<ExamQuestion> b)
    {
        b.ToTable("exam_question");
        b.Property(e => e.ExamQuestionId).HasColumnName("exam_question_id");
        b.Property(e => e.ExamPaperId).HasColumnName("exam_paper_id");
        b.Property(e => e.QuestionId).HasColumnName("question_id");
        b.Property(e => e.DisplayOrder).HasColumnName("display_order");
        b.Property(e => e.MaxScore).HasColumnName("max_score").HasPrecision(6, 2);
        b.Property(e => e.QuestionSnapshot).HasColumnName("question_snapshot").IsRequired().HasColumnType("jsonb");
        b.HasKey(e => e.ExamQuestionId);
        b.HasOne(e => e.ExamPaper).WithMany(e => e.Questions).HasForeignKey(e => e.ExamPaperId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(e => e.Question).WithMany().HasForeignKey(e => e.QuestionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.ExamPaperId, e.QuestionId }).IsUnique();
        b.HasIndex(e => new { e.ExamPaperId, e.DisplayOrder }).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("ck_exam_question_score_order", "max_score > 0 AND display_order > 0"));
    }
}
