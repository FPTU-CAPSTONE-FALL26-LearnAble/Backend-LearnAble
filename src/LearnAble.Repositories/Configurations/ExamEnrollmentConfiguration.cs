using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamEnrollmentConfiguration : IEntityTypeConfiguration<ExamEnrollment>
{
    public void Configure(EntityTypeBuilder<ExamEnrollment> builder)
    {
        builder.ToTable("exam_enrollment");
        builder.Property(enrollment => enrollment.ActivityConsentAt).HasColumnName("activity_consent_at");
        builder.Property(enrollment => enrollment.ActivityPolicyVersion).HasColumnName("activity_policy_version").HasMaxLength(100);
        builder.HasKey(x => x.EnrollmentId);
        builder.Property(x => x.EnrollmentId).HasColumnName("enrollment_id");
        builder.Property(x => x.ExamScheduleId).HasColumnName("exam_schedule_id");
        builder.Property(x => x.StudentId).HasColumnName("student_id");
        builder.Property(x => x.ExtraTimeMinutes).HasColumnName("extra_time_minutes");
        builder.Property(x => x.AccommodationNotes).HasColumnName("accommodation_notes").HasMaxLength(2000);
        builder.Property(x => x.RecordingConsentAt).HasColumnName("recording_consent_at");
        builder.Property(x => x.ConsentPolicyVersion).HasColumnName("consent_policy_version").HasMaxLength(100);
        builder.Property(x => x.RegisteredAt).HasColumnName("registered_at");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.HasOne(x => x.ExamSchedule).WithMany().HasForeignKey(x => x.ExamScheduleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ExamScheduleId, x.StudentId }).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_enrollment_extra_time", "extra_time_minutes >= 0"));
    }
}
