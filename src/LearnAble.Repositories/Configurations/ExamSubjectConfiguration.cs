using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public class ExamSubjectConfiguration : IEntityTypeConfiguration<ExamSubject>
{
    public void Configure(EntityTypeBuilder<ExamSubject> b)
    {
        b.ToTable("exam_subject");
        b.Property(e => e.Purpose).HasColumnName("purpose").HasMaxLength(20).IsRequired().HasDefaultValue("Legacy");
        b.ToTable(t => t.HasCheckConstraint("ck_exam_subject_purpose", "purpose IN ('Legacy','Practice','Official') AND (purpose <> 'Practice' OR NOT requires_sealing) AND (purpose <> 'Official' OR requires_sealing)"));
        b.Property(e => e.RequiresSealing).HasColumnName("requires_sealing");
        b.Property(e => e.ExamSubjectId).HasColumnName("exam_subject_id");
        b.Property(e => e.SubjectId).HasColumnName("subject_id");
        b.Property(e => e.ExamTypeId).HasColumnName("exam_type_id");
        b.Property(e => e.SemesterId).HasColumnName("semester_id");
        b.Property(e => e.CreatedBy).HasColumnName("created_by");
        b.Property(e => e.Name).HasColumnName("name").IsRequired().HasMaxLength(250);
        b.Property(e => e.Instructions).HasColumnName("instructions");
        b.Property(e => e.DurationMinutes).HasColumnName("duration_minutes");
        b.Property(e => e.PassScore).HasColumnName("pass_score").HasPrecision(10, 2);
        b.Property(e => e.ShuffleQuestions).HasColumnName("shuffle_questions");
        b.Property(e => e.ShuffleOptions).HasColumnName("shuffle_options");
        b.Property(e => e.ScoringPolicy).HasColumnName("scoring_policy").HasConversion<string>().HasMaxLength(30);
        b.Property(e => e.CameraRequired).HasColumnName("camera_required");
        b.Property(e => e.CameraUnavailablePolicy).HasColumnName("camera_unavailable_policy").HasConversion<string>().HasMaxLength(30);
        b.Property(e => e.RecordingRetentionDays).HasColumnName("recording_retention_days");
        b.Property(e => e.MaxAttempts).HasColumnName("max_attempts");
        b.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        b.Property(e => e.ResultsReleasedAt).HasColumnName("results_released_at");
        b.Property(e => e.ResultsReleasedBy).HasColumnName("results_released_by");
        b.Property(e => e.CreatedAt).HasColumnName("created_at");
        b.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        b.Property(e => e.RowVersion).IsRowVersion().HasColumnName("xmin");
        b.HasKey(e => e.ExamSubjectId);
        b.HasOne(e => e.Subject).WithMany().HasForeignKey(e => e.SubjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.Semester).WithMany().HasForeignKey(e => e.SemesterId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(e => e.ExamType).WithMany().HasForeignKey(e => e.ExamTypeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(e => e.ResultsReleasedBy).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_exam_subject_settings", "duration_minutes > 0 AND pass_score >= 0 AND max_attempts > 0 AND recording_retention_days >= 0"));
    }
}
