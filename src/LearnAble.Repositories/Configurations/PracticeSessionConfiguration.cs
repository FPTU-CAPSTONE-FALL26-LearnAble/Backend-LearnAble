using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;
public sealed class PracticeSessionConfiguration : IEntityTypeConfiguration<PracticeSession>
{
    public void Configure(EntityTypeBuilder<PracticeSession> b)
    {
        b.Property(x => x.PracticeSessionId).HasColumnName("practice_session_id");
        b.Property(x => x.ExamPaperId).HasColumnName("exam_paper_id");
        b.Property(x => x.Name).HasColumnName("name");
        b.Property(x => x.OpensAt).HasColumnName("opens_at");
        b.Property(x => x.ClosesAt).HasColumnName("closes_at");
        b.Property(x => x.DurationMinutes).HasColumnName("duration_minutes");
        b.Property(x => x.Status).HasColumnName("status");
        b.Property(x => x.SnapshotJson).HasColumnName("snapshot_json");
        b.Property(x => x.PassScore).HasColumnName("pass_score");
        b.Property(x => x.Revision).HasColumnName("revision");
        b.Property(x => x.ReleasedAt).HasColumnName("released_at");
        b.Property(x => x.ShowAnswers).HasColumnName("show_answers");
        b.Property(x => x.Mode).HasColumnName("mode").HasMaxLength(20).HasDefaultValue("Scheduled");
        b.Property(x => x.AccessScope).HasColumnName("access_scope").HasMaxLength(20).HasDefaultValue("Curriculum");

        b.ToTable("practice_session", t =>
        {
            t.HasCheckConstraint("ck_practice_session_window", "(mode = 'Scheduled' AND opens_at IS NOT NULL AND closes_at IS NOT NULL AND closes_at > opens_at AND duration_minutes IS NOT NULL AND duration_minutes BETWEEN 1 AND 1440) OR (mode = 'SelfPaced' AND opens_at IS NULL AND closes_at IS NULL AND (duration_minutes IS NULL OR duration_minutes BETWEEN 1 AND 1440))");
            t.HasCheckConstraint("ck_practice_session_status", "(mode = 'Scheduled' AND status IN ('Draft','Scheduled','Open','Closed','Cancelled')) OR (mode = 'SelfPaced' AND status IN ('Draft','Published','Unpublished'))");
            t.HasCheckConstraint("ck_practice_access_scope", "access_scope IN ('Curriculum','University')");
        });
        b.HasKey(x => x.PracticeSessionId);
        b.Property(x => x.Name).HasMaxLength(250).IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.SnapshotJson).HasColumnType("jsonb");
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne(x => x.ExamPaper).WithMany().HasForeignKey(x => x.ExamPaperId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.ExamPaperId);
    }
}
public sealed class PracticeParticipantConfiguration : IEntityTypeConfiguration<PracticeParticipant>
{
    public void Configure(EntityTypeBuilder<PracticeParticipant> b)
    {
        b.Property(x => x.PracticeParticipantId).HasColumnName("practice_participant_id");
        b.Property(x => x.PracticeSessionId).HasColumnName("practice_session_id");
        b.Property(x => x.StudentId).HasColumnName("student_id");
        b.Property(x => x.ExtraTimeMinutes).HasColumnName("extra_time_minutes");
        b.Property(x => x.AccommodationNotes).HasColumnName("accommodation_notes");

        b.ToTable("practice_participant", t => t.HasCheckConstraint("ck_practice_extra_time", "extra_time_minutes BETWEEN 0 AND 1440"));
        b.HasKey(x => x.PracticeParticipantId);
        b.HasIndex(x => new { x.PracticeSessionId, x.StudentId }).IsUnique();
        b.Property(x => x.AccommodationNotes).HasMaxLength(2000);
        b.HasOne(x => x.Session).WithMany(x => x.Participants).HasForeignKey(x => x.PracticeSessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class PracticeAttemptConfiguration : IEntityTypeConfiguration<PracticeAttempt>
{
    public void Configure(EntityTypeBuilder<PracticeAttempt> b)
    {
        b.Property(x => x.PracticeAttemptId).HasColumnName("practice_attempt_id");
        b.Property(x => x.PracticeParticipantId).HasColumnName("practice_participant_id");
        b.Property(x => x.StartedAt).HasColumnName("started_at");
        b.Property(x => x.DeadlineAt).HasColumnName("deadline_at");
        b.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
        b.Property(x => x.SubmissionReason).HasColumnName("submission_reason");
        b.Property(x => x.SnapshotJson).HasColumnName("snapshot_json");
        b.Property(x => x.AttemptNumber).HasColumnName("attempt_number");
        b.Property(x => x.StartOperationId).HasColumnName("start_operation_id");
        b.Property(x => x.EndOperationId).HasColumnName("end_operation_id");
        b.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();
        b.Property(x => x.Status).HasColumnName("status").HasMaxLength(20);
        b.Property(x => x.PassScore).HasColumnName("pass_score").HasPrecision(10, 2);
        b.Property(x => x.ShowAnswers).HasColumnName("show_answers");

        b.ToTable("practice_attempt", t =>
        {
            t.HasCheckConstraint("ck_practice_attempt_window", "(deadline_at IS NULL OR deadline_at > started_at) AND (submitted_at IS NULL OR submitted_at >= started_at)");
            t.HasCheckConstraint("ck_practice_attempt_status", "attempt_number > 0 AND ((status = 'Active' AND submitted_at IS NULL) OR (status IN ('Submitted','Abandoned') AND submitted_at IS NOT NULL))");
        });
        b.HasKey(x => x.PracticeAttemptId);
        b.HasOne(x => x.Participant).WithMany(x => x.Attempts).HasForeignKey(x => x.PracticeParticipantId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.PracticeParticipantId, x.AttemptNumber }).IsUnique();
        b.HasIndex(x => new { x.PracticeParticipantId, x.StartOperationId }).IsUnique();
        b.HasIndex(x => x.PracticeParticipantId).IsUnique().HasFilter("status = 'Active'").HasDatabaseName("ux_practice_attempt_active");
        b.HasIndex(x => x.DeadlineAt);
        b.Property(x => x.SnapshotJson).HasColumnType("jsonb");
        b.Property(x => x.SubmissionReason).HasMaxLength(30);
    }
}
public sealed class PracticeAnswerConfiguration : IEntityTypeConfiguration<PracticeAnswer>
{
    public void Configure(EntityTypeBuilder<PracticeAnswer> b)
    {
        b.Property(x => x.PracticeAttemptId).HasColumnName("practice_attempt_id");
        b.Property(x => x.QuestionId).HasColumnName("question_id");
        b.Property(x => x.PayloadJson).HasColumnName("payload_json");
        b.Property(x => x.Revision).HasColumnName("revision");
        b.Property(x => x.OperationId).HasColumnName("operation_id");
        b.Property(x => x.Score).HasColumnName("score");
        b.Property(x => x.SavedAt).HasColumnName("saved_at");
        b.Property(x => x.GradedBy).HasColumnName("graded_by");
        b.Property(x => x.GradedAt).HasColumnName("graded_at");
        b.Property(x => x.Feedback).HasColumnName("feedback");

        b.ToTable("practice_answer", t => t.HasCheckConstraint("ck_practice_answer_values", "revision >= 0 AND (score IS NULL OR score >= 0)"));
        b.Property(x => x.Score).HasPrecision(10, 2);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.GradedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasKey(x => new { x.PracticeAttemptId, x.QuestionId });
        b.Property(x => x.PayloadJson).HasColumnType("jsonb");
        b.Property(x => x.Feedback).HasMaxLength(2000);
        b.HasOne(x => x.Attempt).WithMany(x => x.Answers).HasForeignKey(x => x.PracticeAttemptId).OnDelete(DeleteBehavior.Cascade);
    }
}
