using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamAttendanceEventConfiguration : IEntityTypeConfiguration<ExamAttendanceEvent>
{
    public void Configure(EntityTypeBuilder<ExamAttendanceEvent> builder)
    {
        builder.ToTable("exam_attendance_event");
        builder.HasKey(attendanceEvent => attendanceEvent.EventId);
        builder.Property(attendanceEvent => attendanceEvent.EventId).HasColumnName("event_id");
        builder.Property(attendanceEvent => attendanceEvent.EnrollmentId).HasColumnName("enrollment_id");
        builder.Property(attendanceEvent => attendanceEvent.UniversityId).HasColumnName("university_id");
        builder.Property(attendanceEvent => attendanceEvent.OperationId).HasColumnName("operation_id");
        builder.Property(attendanceEvent => attendanceEvent.ActorId).HasColumnName("actor_id");
        builder.Property(attendanceEvent => attendanceEvent.Action).HasColumnName("action").HasMaxLength(40);
        builder.Property(attendanceEvent => attendanceEvent.PreviousStatus).HasColumnName("previous_status").HasConversion<string>().HasMaxLength(30);
        builder.Property(attendanceEvent => attendanceEvent.NewStatus).HasColumnName("new_status").HasConversion<string>().HasMaxLength(30);
        builder.Property(attendanceEvent => attendanceEvent.RecordedAt).HasColumnName("recorded_at");
        builder.Property(attendanceEvent => attendanceEvent.EffectiveAt).HasColumnName("effective_at");
        builder.Property(attendanceEvent => attendanceEvent.Note).HasColumnName("note").HasMaxLength(500);
        builder.HasOne(attendanceEvent => attendanceEvent.Enrollment).WithMany().HasForeignKey(attendanceEvent => attendanceEvent.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(attendanceEvent => attendanceEvent.ActorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<University>().WithMany().HasForeignKey(attendanceEvent => attendanceEvent.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(attendanceEvent => new { attendanceEvent.EnrollmentId, attendanceEvent.OperationId }).IsUnique();
        builder.HasIndex(attendanceEvent => new { attendanceEvent.UniversityId, attendanceEvent.RecordedAt });
    }
}
