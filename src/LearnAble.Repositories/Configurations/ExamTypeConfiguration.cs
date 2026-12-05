using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;
public class ExamTypeConfiguration : IEntityTypeConfiguration<ExamType>
{
    public void Configure(EntityTypeBuilder<ExamType> b)
    {
        b.ToTable("exam_type");
        b.Property(e => e.UniversityId).HasColumnName("university_id");
        b.HasOne(e => e.University).WithMany().HasForeignKey(e => e.UniversityId).OnDelete(DeleteBehavior.Restrict);
        b.Property(e => e.ExamTypeId).HasColumnName("exam_type_id");
        b.Property(e => e.Code).HasColumnName("code").IsRequired().HasMaxLength(40);
        b.Property(e => e.Name).HasColumnName("name").IsRequired().HasMaxLength(250);
        b.Property(e => e.Description).HasColumnName("description");
        b.Property(e => e.IsActive).HasColumnName("is_active");
        b.HasKey(e => e.ExamTypeId);
        b.HasIndex(e => new { e.UniversityId, e.Code }).IsUnique();
        b.HasData(LearnAble.BE.Repositories.Seed.ExamTypeSeedData.GetExamTypes());
    }
}
