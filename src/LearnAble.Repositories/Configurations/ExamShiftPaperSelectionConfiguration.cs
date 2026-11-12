using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamShiftPaperSelectionConfiguration : IEntityTypeConfiguration<ExamShiftPaperSelection>
{
    public void Configure(EntityTypeBuilder<ExamShiftPaperSelection> b)
    {
        b.ToTable("exam_shift_paper_selection");
        b.HasKey(v => v.SelectionId);
        foreach (var p in b.Metadata.GetProperties())
        {
            p.SetColumnName(System.Text.RegularExpressions.Regex.Replace(p.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }

        b.HasOne(v => v.ExamShift).WithMany().HasForeignKey(v => v.ExamShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(v => v.PaperVersion).WithMany().HasForeignKey(v => v.PaperVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => v.ExamShiftId).IsUnique().HasFilter("released_at IS NULL");
        b.HasIndex(v => v.PaperVersionId).IsUnique().HasFilter("released_at IS NULL");
        b.HasIndex(v => new { v.ExamShiftId, v.OperationId }).IsUnique();
        b.ToTable(t => t.HasCheckConstraint("ck_consumed_selection_not_released", "consumed_at IS NULL OR released_at IS NULL"));
    }
}
