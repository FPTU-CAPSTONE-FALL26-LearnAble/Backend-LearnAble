using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;
public class ExamTypeConfiguration : IEntityTypeConfiguration<ExamType>
{
    public void Configure(EntityTypeBuilder<ExamType> b)
    {
        b.ToTable("exam_type");
        b.Property(e => e.Id).HasColumnName("id");
        b.Property(e => e.Code).HasColumnName("code").IsRequired().HasMaxLength(40);
        b.Property(e => e.Name).HasColumnName("name").IsRequired().HasMaxLength(250);
        b.Property(e => e.Description).HasColumnName("description");
        b.Property(e => e.IsActive).HasColumnName("is_active");
        b.HasKey(e => e.Id);
        b.HasIndex(e => e.Code).IsUnique();
    }
}
