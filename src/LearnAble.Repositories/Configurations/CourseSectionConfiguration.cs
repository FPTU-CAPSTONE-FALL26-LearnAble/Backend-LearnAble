using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class CourseSectionConfiguration : IEntityTypeConfiguration<CourseSection>
{
    public void Configure(EntityTypeBuilder<CourseSection> builder)
    {
        builder.ToTable("course_section");

        builder.HasKey(cs => cs.SectionId);
        builder.Property(cs => cs.SectionId).HasColumnName("section_id");
        builder.Property(cs => cs.SubjectId).HasColumnName("subject_id").IsRequired();
        builder.Property(cs => cs.SemesterId).HasColumnName("semester_id").IsRequired();
        builder.Property(cs => cs.LecturerId).HasColumnName("lecturer_id");

        builder.Property(cs => cs.LecturerRole).HasColumnName("lecturer_role").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.UserRole.Lecturer).HasSentinel(Enums.UserRole.Lecturer);

        builder.Property(cs => cs.SectionCode).HasColumnName("section_code").IsRequired().HasMaxLength(20);
        builder.Property(cs => cs.Capacity).HasColumnName("capacity");

        builder.Property(cs => cs.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.CourseSectionStatus.Open).HasSentinel(Enums.CourseSectionStatus.Open);

        builder.Property(cs => cs.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        builder.HasIndex(cs => new { cs.SemesterId, cs.SectionCode }).IsUnique();
        builder.HasIndex(cs => cs.SubjectId);

        builder.HasOne(cs => cs.Subject)
            .WithMany(s => s.CourseSections)
            .HasForeignKey(cs => cs.SubjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(cs => cs.Semester)
            .WithMany(s => s.CourseSections)
            .HasForeignKey(cs => cs.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(cs => cs.Lecturer)
            .WithMany(u => u.CourseSections)
            .HasForeignKey(cs => new { cs.LecturerId, cs.LecturerRole })
            .HasPrincipalKey(u => new { u.UserId, u.Role })
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasData(CourseSectionSeedData.GetSeedCourseSections());
    }
}
