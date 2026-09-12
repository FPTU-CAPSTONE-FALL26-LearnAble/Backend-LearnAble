using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class SyllabusConfiguration : IEntityTypeConfiguration<Syllabus>
{
    public void Configure(EntityTypeBuilder<Syllabus> builder)
    {
        builder.ToTable("syllabus");

        builder.HasKey(s => s.SyllabusId);
        builder.Property(s => s.SyllabusId).HasColumnName("syllabus_id");
        builder.Property(s => s.SubjectId).HasColumnName("subject_id").IsRequired();
        builder.Property(s => s.CreatedBy).HasColumnName("created_by");

        builder.Property(s => s.AuthorRole).HasColumnName("author_role").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.UserRole.Lecturer).HasSentinel(Enums.UserRole.Lecturer);

        builder.Property(s => s.SyllabusCode).HasColumnName("syllabus_code").IsRequired().HasMaxLength(30);
        builder.HasIndex(s => s.SyllabusCode).IsUnique();

        builder.Property(s => s.SyllabusName).HasColumnName("syllabus_name").IsRequired().HasMaxLength(250);
        builder.Property(s => s.Version).HasColumnName("version").IsRequired().HasMaxLength(20).HasDefaultValue("1.0").HasSentinel("1.0");
        builder.Property(s => s.IsActive).HasColumnName("is_active").HasDefaultValue(true).HasSentinel(true);
        builder.Property(s => s.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(s => s.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(s => s.SubjectId);

        builder.HasOne(s => s.Subject)
            .WithMany(sub => sub.Syllabi)
            .HasForeignKey(s => s.SubjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.CreatedByUser)
            .WithMany(u => u.CreatedSyllabi)
            .HasForeignKey(s => new { s.CreatedBy, s.AuthorRole })
            .HasPrincipalKey(u => new { u.UserId, u.Role })
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasData(SyllabusSeedData.GetSeedSyllabi());
    }
}
