using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamPaperVersionConfiguration : IEntityTypeConfiguration<ExamPaperVersion>
{
    public void Configure(EntityTypeBuilder<ExamPaperVersion> b)
    {
        b.ToTable("exam_paper_version");
        b.HasKey(v => v.PaperVersionId);
        foreach (var p in b.Metadata.GetProperties())
        {
            p.SetColumnName(System.Text.RegularExpressions.Regex.Replace(p.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }

        b.Property(v => v.Revision).IsRowVersion().HasColumnName("xmin");
        b.Property(v => v.Status).HasConversion<string>().HasMaxLength(30);
        b.Property(v => v.TotalScore).HasPrecision(12, 2);
        b.HasOne(v => v.ExamPaper).WithMany().HasForeignKey(v => v.ExamPaperId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<University>().WithMany().HasForeignKey(v => v.UniversityId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => v.ExamPaperId).IsUnique();
        b.HasIndex(v => new { v.UniversityId, v.Status });
    }
}
