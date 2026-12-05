using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;
public class ExamPaperConfiguration : IEntityTypeConfiguration<ExamPaper>
{
    public void Configure(EntityTypeBuilder<ExamPaper> b)
    {
        b.ToTable("exam_paper");
        b.Property(x => x.Scenario).HasColumnName("scenario").HasColumnType("text");
        b.Property(x => x.Instructions).HasColumnName("instructions").HasMaxLength(10000);
        b.Property(x => x.PreserveQuestionOrder).HasColumnName("preserve_question_order");
        b.Property(x => x.ScenarioSnapshot).HasColumnName("scenario_snapshot").HasColumnType("jsonb");
        b.Property(e => e.ExamPaperId).HasColumnName("exam_paper_id");
        b.Property(e => e.ExamSubjectId).HasColumnName("exam_subject_id");
        b.Property(e => e.PaperCode).HasColumnName("paper_code").IsRequired().HasMaxLength(40);
        b.Property(e => e.Name).HasColumnName("name").IsRequired().HasMaxLength(250);
        b.Property(e => e.Version).HasColumnName("version");
        b.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        b.Property(e => e.PublishedAt).HasColumnName("published_at");
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.RowVersion).IsRowVersion().HasColumnName("xmin");
        b.HasKey(e => e.ExamPaperId);
        b.HasOne(e => e.ExamSubject).WithMany().HasForeignKey(e => e.ExamSubjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(e => new { e.ExamSubjectId, e.PaperCode, e.Version }).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("ck_exam_paper_version", "version > 0"));
    }
}
