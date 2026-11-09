using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class CurriculumConfiguration : IEntityTypeConfiguration<Curriculum>
{
    public void Configure(EntityTypeBuilder<Curriculum> builder)
    {
        builder.Property(e => e.SubjectsRevision).HasColumnName("subjects_revision").IsConcurrencyToken();
        builder.ToTable("curriculum", t => t.HasCheckConstraint(
            "ck_curriculum_effective_dates",
            "effective_to > effective_from"));

        builder.HasKey(c => c.CurriculumId);
        builder.Property(c => c.CurriculumId).HasColumnName("curriculum_id");
        builder.Property(c => c.MajorId).HasColumnName("major_id");

        builder.Property(c => c.CurriculumCode).HasColumnName("curriculum_code").IsRequired().HasMaxLength(30);
        builder.HasIndex(c => c.CurriculumCode).IsUnique();

        builder.Property(c => c.CurriculumName).HasColumnName("curriculum_name").IsRequired().HasMaxLength(200);
        builder.Property(c => c.Version).HasColumnName("version").IsRequired().HasMaxLength(20).HasDefaultValue("1.0").HasSentinel("1.0");
        builder.Property(c => c.IntakeYear).HasColumnName("intake_year").IsRequired();
        builder.Property(c => c.EffectiveFrom).HasColumnName("effective_from");
        builder.Property(c => c.EffectiveTo).HasColumnName("effective_to");

        builder.Property(c => c.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.CurriculumStatus.Draft).HasSentinel(Enums.CurriculumStatus.Draft);

        builder.Property(c => c.ApprovedBy).HasColumnName("approved_by");
        builder.Property(c => c.ApprovedAt).HasColumnName("approved_at");
        builder.Property(c => c.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(c => c.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(c => c.MajorId);

        builder.HasOne(c => c.Major)
            .WithMany(m => m.Curriculums)
            .HasForeignKey(c => c.MajorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.ApprovedByUser)
            .WithMany(u => u.ApprovedCurriculums)
            .HasForeignKey(c => c.ApprovedBy)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasData(CurriculumSeedData.GetSeedCurriculums());
    }
}
