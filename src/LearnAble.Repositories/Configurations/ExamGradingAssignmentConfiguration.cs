using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamGradingAssignmentConfiguration : IEntityTypeConfiguration<ExamGradingAssignment>
{
    public void Configure(EntityTypeBuilder<ExamGradingAssignment> builder)
    {
        builder.ToTable("exam_grading_assignment");
        builder.HasKey(x => x.AttemptId);
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.LecturerId).HasColumnName("lecturer_id");
        builder.Property(x => x.AssignedBy).HasColumnName("assigned_by");
        builder.Property(x => x.AssignedAt).HasColumnName("assigned_at");
        builder.Property(x => x.AssignmentNote).HasColumnName("assignment_note").HasMaxLength(4000);
        builder.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasIndex(x => x.LecturerId);
        builder.HasOne(x => x.Attempt).WithOne().HasForeignKey<ExamGradingAssignment>(x => x.AttemptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.AssignedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
