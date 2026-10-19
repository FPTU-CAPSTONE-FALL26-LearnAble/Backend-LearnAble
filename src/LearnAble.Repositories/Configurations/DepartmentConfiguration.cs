using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("department");

        builder.HasKey(d => d.DepartmentId);
        builder.Property(d => d.DepartmentId).HasColumnName("department_id");
        builder.Property(d => d.UniversityId).HasColumnName("university_id").IsRequired();

        builder.Property(d => d.DepartmentCode).HasColumnName("department_code").IsRequired().HasMaxLength(20);
        builder.HasIndex(d => d.DepartmentCode).IsUnique();
        builder.HasIndex(d => d.UniversityId);

        builder.Property(d => d.DepartmentName).HasColumnName("department_name").IsRequired().HasMaxLength(150);
        builder.Property(d => d.Description).HasColumnName("description");
        builder.Property(d => d.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        builder.Property(d => d.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(d => d.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasOne(d => d.University).WithMany(u => u.Departments).HasForeignKey(d => d.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(DepartmentSeedData.GetSeedDepartments());
    }
}
