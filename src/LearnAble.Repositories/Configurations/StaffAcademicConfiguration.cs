using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;

public sealed class UniversityExamPolicyConfiguration : IEntityTypeConfiguration<UniversityExamPolicy>
{
    public void Configure(EntityTypeBuilder<UniversityExamPolicy> builder)
    {
        builder.ToTable("university_exam_policy", t => t.HasCheckConstraint("ck_university_exam_policy_duration", "default_duration_minutes BETWEEN 1 AND 1440"));
        builder.HasKey(e => e.UniversityId);
        builder.Property(e => e.UniversityId).HasColumnName("university_id");
        builder.Property(e => e.DefaultDurationMinutes).HasColumnName("default_duration_minutes");
        builder.Property(e => e.ShuffleQuestions).HasColumnName("shuffle_questions");
        builder.Property(e => e.ShuffleOptions).HasColumnName("shuffle_options");
        builder.Property(e => e.ScoringPolicy).HasColumnName("scoring_policy").HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.CameraRequired).HasColumnName("camera_required");
        builder.Property(e => e.CameraUnavailablePolicy).HasColumnName("camera_unavailable_policy").HasConversion<string>().HasMaxLength(32);
        builder.Property(e => e.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.Property(e => e.UpdatedBy).HasColumnName("updated_by");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        builder.HasOne(e => e.University).WithOne().HasForeignKey<UniversityExamPolicy>(e => e.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.UpdatedByUser).WithMany().HasForeignKey(e => e.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CurriculumSubjectConfiguration : IEntityTypeConfiguration<CurriculumSubject>
{
    public void Configure(EntityTypeBuilder<CurriculumSubject> builder)
    {
        builder.ToTable("curriculum_subject");
        builder.HasKey(e => new { e.CurriculumId, e.SubjectId });
        builder.Property(e => e.CurriculumId).HasColumnName("curriculum_id");
        builder.Property(e => e.SubjectId).HasColumnName("subject_id");
        builder.Property(e => e.SuggestedSemester).HasColumnName("suggested_semester");
        builder.ToTable(t => t.HasCheckConstraint("ck_curriculum_subject_semester", "suggested_semester > 0"));
        builder.HasOne(e => e.Curriculum).WithMany().HasForeignKey(e => e.CurriculumId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Subject).WithMany().HasForeignKey(e => e.SubjectId).OnDelete(DeleteBehavior.Restrict);
    }
}
