using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public sealed class ExamAttemptConfiguration : IEntityTypeConfiguration<ExamAttempt>
{
    public void Configure(EntityTypeBuilder<ExamAttempt> builder)
    {
        builder.ToTable("exam_attempt");
        builder.Property(attempt => attempt.ActivityLoggingEnabled).HasColumnName("activity_logging_enabled");
        builder.Property(attempt => attempt.ActivityPolicyVersion).HasColumnName("activity_policy_version").HasMaxLength(100);
        builder.Property(attempt => attempt.ActivityRetentionDays).HasColumnName("activity_retention_days");
        builder.Property(attempt => attempt.ActivityUploadGraceSeconds).HasColumnName("activity_upload_grace_seconds");
        builder.Property(attempt => attempt.RecordingRequired).HasColumnName("recording_required");
        builder.Property(attempt => attempt.RecordingRetentionDays).HasColumnName("recording_retention_days");
        builder.Property(attempt => attempt.RecordingPolicyVersion).HasColumnName("recording_policy_version").HasMaxLength(100);
        builder.Property(attempt => attempt.RecordingCameraUnavailablePolicy).HasColumnName("recording_camera_unavailable_policy").HasConversion<string>().HasMaxLength(30);
        builder.Property(attempt => attempt.RecordingUploadGraceSeconds).HasColumnName("recording_upload_grace_seconds");
        builder.Property(e => e.PaperVersionId).HasColumnName("paper_version_id");
        builder.Property(e => e.SnapshotScoringPolicy).HasColumnName("snapshot_scoring_policy").HasConversion<string>().HasMaxLength(30);
        builder.HasOne(e => e.SealedPaperVersion).WithMany().HasForeignKey(e => e.PaperVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasKey(x => x.AttemptId);
        builder.Property(x => x.AttemptId).HasColumnName("attempt_id");
        builder.Property(x => x.EnrollmentId).HasColumnName("enrollment_id");
        builder.Property(x => x.ExamPaperId).HasColumnName("exam_paper_id");
        builder.Property(x => x.PaperVersion).HasColumnName("paper_version");
        builder.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.StartedAt).HasColumnName("started_at");
        builder.Property(x => x.DeadlineAt).HasColumnName("deadline_at");
        builder.Property(x => x.ShiftEndsAt).HasColumnName("shift_ends_at");
        builder.Property(x => x.DurationMinutes).HasColumnName("duration_minutes");
        builder.Property(x => x.ExtraTimeMinutes).HasColumnName("extra_time_minutes");
        builder.Property(x => x.SnapshotVersion).HasColumnName("snapshot_version");
        builder.Property(x => x.SubmissionReason).HasColumnName("submission_reason").HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        builder.Property(x => x.FinalizedAt).HasColumnName("finalized_at");
        builder.Property(x => x.ReceiptId).HasColumnName("receipt_id");
        builder.Property(x => x.ReceiptJson).HasColumnName("receipt_json").HasColumnType("jsonb");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.RowVersion).IsRowVersion().HasColumnName("xmin");
        // Unconditional: one attempt per enrollment, including after submission.
        builder.HasIndex(x => x.EnrollmentId).IsUnique();
        builder.HasIndex(x => x.ReceiptId).IsUnique();
        builder.HasIndex(x => new { x.DeadlineAt, x.AttemptId }).HasDatabaseName("ix_exam_attempt_active_deadline").HasFilter("status = 'Active'");
        builder.HasOne(x => x.Enrollment).WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ExamPaper).WithMany().HasForeignKey(x => x.ExamPaperId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_attempt_activity_policy", "(activity_logging_enabled AND activity_policy_version IS NOT NULL AND length(activity_policy_version) > 0 AND activity_retention_days BETWEEN 1 AND 3650 AND activity_upload_grace_seconds BETWEEN 60 AND 3600) OR (NOT activity_logging_enabled AND activity_policy_version IS NULL AND activity_retention_days = 0 AND activity_upload_grace_seconds = 0)");
            t.HasCheckConstraint("ck_exam_attempt_status", "status IN ('Active', 'Submitted', 'Cancelled')");
            t.HasCheckConstraint("ck_exam_attempt_timing", "deadline_at > started_at AND deadline_at <= shift_ends_at AND duration_minutes > 0 AND extra_time_minutes >= 0 AND paper_version > 0");
            t.HasCheckConstraint("ck_exam_attempt_terminal", "(status = 'Submitted' AND submission_reason IN ('Student', 'Deadline') AND submitted_at IS NOT NULL AND finalized_at IS NOT NULL AND receipt_id IS NOT NULL AND receipt_json IS NOT NULL)" + " OR (status <> 'Submitted' AND submission_reason IS NULL AND submitted_at IS NULL AND receipt_id IS NULL AND receipt_json IS NULL)");
        });
    }
}
