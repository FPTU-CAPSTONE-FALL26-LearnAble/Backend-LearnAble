using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class SemesterConfiguration : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> builder)
    {
        builder.ToTable("semester", t => t.HasCheckConstraint(
            "ck_semester_dates",
            "end_date > start_date"));

        builder.HasKey(s => s.SemesterId);
        builder.Property(s => s.SemesterId).HasColumnName("semester_id");
        builder.Property(s => s.UniversityId).HasColumnName("university_id").IsRequired();

        builder.Property(s => s.SemesterCode).HasColumnName("semester_code").IsRequired().HasMaxLength(10);
        builder.HasIndex(s => s.SemesterCode).IsUnique();
        builder.HasIndex(s => s.UniversityId);

        builder.Property(s => s.SemesterName).HasColumnName("semester_name").IsRequired().HasMaxLength(50);
        builder.Property(s => s.AcademicYear).HasColumnName("academic_year").IsRequired().HasMaxLength(9);
        builder.Property(s => s.StartDate).HasColumnName("start_date").IsRequired();
        builder.Property(s => s.EndDate).HasColumnName("end_date").IsRequired();

        builder.Property(s => s.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.SemesterStatus.Planned).HasSentinel(Enums.SemesterStatus.Planned);

        builder.Property(s => s.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(s => s.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasOne(s => s.University).WithMany(u => u.Semesters).HasForeignKey(s => s.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(SemesterSeedData.GetSeedSemesters());
    }
}
