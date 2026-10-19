using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> builder)
    {
        builder.ToTable("subject");

        builder.HasKey(s => s.SubjectId);
        builder.Property(s => s.SubjectId).HasColumnName("subject_id");
        builder.Property(s => s.UniversityId).HasColumnName("university_id").IsRequired();
        builder.Property(s => s.DepartmentId).HasColumnName("department_id");

        builder.Property(s => s.SubjectCode).HasColumnName("subject_code").IsRequired().HasMaxLength(20);
        builder.HasIndex(s => s.SubjectCode).IsUnique();
        builder.HasIndex(s => s.UniversityId);

        builder.Property(s => s.SubjectNameEn).HasColumnName("subject_name_en").IsRequired().HasMaxLength(200);
        builder.Property(s => s.SubjectNameVi).HasColumnName("subject_name_vi").HasMaxLength(200);
        builder.Property(s => s.Description).HasColumnName("description");
        builder.Property(s => s.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        builder.Property(s => s.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(s => s.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasOne(s => s.Department)
            .WithMany(d => d.Subjects)
            .HasForeignKey(s => s.DepartmentId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(s => s.University).WithMany(u => u.Subjects).HasForeignKey(s => s.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(SubjectSeedData.GetSeedSubjects());
    }
}
