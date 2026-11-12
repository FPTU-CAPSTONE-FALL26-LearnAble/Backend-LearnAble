using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamScheduleConfiguration : IEntityTypeConfiguration<ExamSchedule>
{
    public void Configure(EntityTypeBuilder<ExamSchedule> builder)
    {
        builder.ToTable("exam_schedule");
        builder.Property(x => x.RoomId).HasColumnName("room_id");
        builder.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ExamShiftId, x.RoomId }).IsUnique().HasFilter("room_id IS NOT NULL AND status <> 'Cancelled'");
        builder.Property(x => x.ResultsRevision).HasColumnName("results_revision").IsConcurrencyToken();
        builder.Property(x => x.ResultsReleasedAt).HasColumnName("results_released_at");
        builder.Property(x => x.ResultsReleasedBy).HasColumnName("results_released_by");
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ResultsReleasedBy).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_schedule_results_release", "(results_released_at IS NULL AND results_released_by IS NULL) OR (results_released_at IS NOT NULL AND results_released_by IS NOT NULL)"));
        builder.Property(x => x.InvigilationSlotId).HasColumnName("invigilation_slot_id");
        builder.HasOne(x => x.InvigilationSlot).WithMany().HasForeignKey(x => x.InvigilationSlotId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(schedule => schedule.AttendancePolicyVersion).HasColumnName("attendance_policy_version");
        builder.Property(schedule => schedule.AttendanceFinalizedAt).HasColumnName("attendance_finalized_at");
        builder.HasIndex(schedule => schedule.ExamShiftId, "ix_exam_schedule_attendance_pending")
            .HasFilter("attendance_policy_version = 1 AND attendance_finalized_at IS NULL");
        builder.HasKey(x => x.ExamScheduleId);
        builder.Property(x => x.ExamScheduleId).HasColumnName("exam_schedule_id");
        builder.Property(x => x.ExamSubjectId).HasColumnName("exam_subject_id");
        builder.Property(x => x.ExamShiftId).HasColumnName("exam_shift_id");
        builder.Property(x => x.EntryOpensAt).HasColumnName("entry_opens_at");
        builder.Property(x => x.EntryClosesAt).HasColumnName("entry_closes_at");
        builder.Property(x => x.OpenedAt).HasColumnName("opened_at");
        builder.Property(x => x.OpenedBy).HasColumnName("opened_by");
        builder.Property(x => x.ClosedAt).HasColumnName("closed_at");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.HasOne(x => x.ExamSubject).WithMany().HasForeignKey(x => x.ExamSubjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ExamShift).WithMany().HasForeignKey(x => x.ExamShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ExamShiftId).IsUnique().HasFilter("status <> 'Cancelled' AND room_id IS NULL");
        builder.ToTable(t => t.HasCheckConstraint("ck_exam_schedule_entry", "entry_opens_at < entry_closes_at"));
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.OpenedBy).OnDelete(DeleteBehavior.Restrict);
        // Pinned on first opening; the service validates same exam subject under the scheduling lock.
        builder.Property(x => x.ExamPaperId).HasColumnName("exam_paper_id");
        builder.HasOne(x => x.ExamPaper).WithMany().HasForeignKey(x => x.ExamPaperId).OnDelete(DeleteBehavior.Restrict);
    }
}
