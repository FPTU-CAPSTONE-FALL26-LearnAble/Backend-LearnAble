using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class SpecializationConfiguration : IEntityTypeConfiguration<Specialization>
{
    public void Configure(EntityTypeBuilder<Specialization> builder)
    {
        builder.ToTable("specialization");

        builder.HasKey(s => s.SpecializationId);
        builder.Property(s => s.SpecializationId).HasColumnName("specialization_id");
        builder.Property(s => s.MajorId).HasColumnName("major_id");

        builder.Property(s => s.SpecializationCode).HasColumnName("specialization_code").IsRequired().HasMaxLength(20);
        builder.Property(s => s.SpecializationName).HasColumnName("specialization_name").IsRequired().HasMaxLength(150);
        builder.Property(s => s.Description).HasColumnName("description");
        builder.Property(s => s.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        builder.Property(s => s.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(s => s.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(s => new { s.MajorId, s.SpecializationCode }).IsUnique();
        builder.HasIndex(s => s.MajorId);

        builder.HasOne(s => s.Major)
            .WithMany(m => m.Specializations)
            .HasForeignKey(s => s.MajorId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasData(SpecializationSeedData.GetSeedSpecializations());
    }
}
