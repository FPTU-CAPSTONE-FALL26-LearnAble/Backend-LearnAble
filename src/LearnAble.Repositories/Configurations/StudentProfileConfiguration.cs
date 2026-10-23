using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class StudentProfileConfiguration : IEntityTypeConfiguration<StudentProfile>
{
    public void Configure(EntityTypeBuilder<StudentProfile> builder)
    {
        builder.ToTable("student_profile", t => t.HasCheckConstraint("ck_student_profile_preferences",
            "speech_rate BETWEEN 0.50 AND 2.00 AND font_size BETWEEN 12 AND 48 AND zoom_percent BETWEEN 50 AND 300 AND contrast_theme IN ('Default','HighContrast','Light','Dark') AND preferred_input_method IN ('Keyboard','Voice')"));

        builder.HasKey(sp => sp.UserId);

        builder.Property(sp => sp.UserRole).HasColumnName("user_role").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.UserRole.Student).HasSentinel(Enums.UserRole.Student);
        builder.Property(sp => sp.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(sp => sp.UserId).ValueGeneratedNever();
        builder.Property(sp => sp.VoiceCode).HasColumnName("voice_code").HasMaxLength(100);
        builder.Property(sp => sp.SpeechRate).HasColumnName("speech_rate").HasPrecision(3, 2).HasDefaultValue(1m).HasSentinel(1m);
        builder.Property(sp => sp.FontSize).HasColumnName("font_size").HasDefaultValue((short)16).HasSentinel((short)16);
        builder.Property(sp => sp.ZoomPercent).HasColumnName("zoom_percent").HasDefaultValue((short)100).HasSentinel((short)100);
        builder.Property(sp => sp.ContrastTheme).HasColumnName("contrast_theme").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.ContrastTheme.Default).HasSentinel(Enums.ContrastTheme.Default);
        builder.Property(sp => sp.PreferredInputMethod).HasColumnName("preferred_input_method").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.PreferredInputMethod.Keyboard).HasSentinel(Enums.PreferredInputMethod.Keyboard);
        builder.Property(sp => sp.AudioFeedbackEnabled).HasColumnName("audio_feedback_enabled").HasDefaultValue(true).HasSentinel(true);


        builder.Property(sp => sp.MajorId).HasColumnName("major_id").IsRequired();
        builder.Property(sp => sp.CurriculumId).HasColumnName("curriculum_id").IsRequired();
        builder.Property(sp => sp.IntakeYear).HasColumnName("intake_year").IsRequired();
        builder.Property(sp => sp.CurrentSemester).HasColumnName("current_semester").HasDefaultValue((short)1).HasSentinel((short)1);

        builder.Property(sp => sp.EnrollmentStatus).HasColumnName("enrollment_status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.EnrollmentStatus.Studying).HasSentinel(Enums.EnrollmentStatus.Studying);

        builder.Property(sp => sp.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(sp => sp.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(sp => sp.MajorId);
        builder.HasIndex(sp => sp.CurriculumId);

        builder.HasOne(sp => sp.AppUser)
            .WithOne(u => u.StudentProfile)
            .HasForeignKey<StudentProfile>(sp => new { sp.UserId, sp.UserRole })
            .HasPrincipalKey<AppUser>(u => new { u.UserId, u.Role })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(sp => sp.Major)
            .WithMany(m => m.StudentProfiles)
            .HasForeignKey(sp => sp.MajorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(sp => sp.Curriculum)
            .WithMany(c => c.StudentProfiles)
            .HasForeignKey(sp => sp.CurriculumId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(StudentProfileSeedData.GetSeedStudentProfiles());
    }
}
