using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class InvigilatorAssignmentConfiguration : IEntityTypeConfiguration<InvigilatorAssignment>
{
    public void Configure(EntityTypeBuilder<InvigilatorAssignment> builder)
    {
        builder.ToTable("invigilator_assignment");
        builder.HasKey(x => x.AssignmentId);
        builder.Property(x => x.AssignmentId).HasColumnName("assignment_id");
        builder.Property(x => x.ExamScheduleId).HasColumnName("exam_schedule_id");
        builder.Property(x => x.LecturerId).HasColumnName("lecturer_id");
        builder.Property(x => x.AssignmentRole).HasColumnName("assignment_role").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.AssignedAt).HasColumnName("assigned_at");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.HasOne(x => x.ExamSchedule).WithMany().HasForeignKey(x => x.ExamScheduleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Lecturer).WithMany().HasForeignKey(x => x.LecturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ExamScheduleId, x.LecturerId }).IsUnique();
        builder.HasIndex(x => x.ExamScheduleId).IsUnique().HasFilter("status = 'Assigned' AND assignment_role = 'Chief'");
    }
}
