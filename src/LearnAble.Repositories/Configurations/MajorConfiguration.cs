using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class MajorConfiguration : IEntityTypeConfiguration<Major>
{
    public void Configure(EntityTypeBuilder<Major> builder)
    {
        builder.ToTable("major");

        builder.HasKey(m => m.MajorId);
        builder.Property(m => m.MajorId).HasColumnName("major_id");
        builder.Property(m => m.DepartmentId).HasColumnName("department_id");

        builder.Property(m => m.MajorCode).HasColumnName("major_code").IsRequired().HasMaxLength(20);
        builder.HasIndex(m => m.MajorCode).IsUnique();

        builder.Property(m => m.MajorName).HasColumnName("major_name").IsRequired().HasMaxLength(150);
        builder.Property(m => m.Description).HasColumnName("description");
        builder.Property(m => m.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        builder.Property(m => m.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(m => m.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(m => m.DepartmentId);

        builder.HasOne(m => m.Department)
            .WithMany(d => d.Majors)
            .HasForeignKey(m => m.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(MajorSeedData.GetSeedMajors());
    }
}
