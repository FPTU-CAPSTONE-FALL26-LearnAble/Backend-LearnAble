using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class LecturerProfileConfiguration : IEntityTypeConfiguration<LecturerProfile>
{
    public void Configure(EntityTypeBuilder<LecturerProfile> builder)
    {
        builder.ToTable("lecturer_profile");

        builder.HasKey(lp => lp.LecturerProfileId);
        builder.Property(lp => lp.LecturerProfileId).HasColumnName("lecturer_profile_id");

        builder.Property(lp => lp.UserId).HasColumnName("user_id").IsRequired();
        builder.HasIndex(lp => lp.UserId).IsUnique();

        builder.Property(lp => lp.UserRole).HasColumnName("user_role").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.UserRole.Lecturer).HasSentinel(Enums.UserRole.Lecturer);

        builder.Property(lp => lp.DepartmentId).HasColumnName("department_id");
        builder.Property(lp => lp.AcademicRank).HasColumnName("academic_rank").HasMaxLength(50);
        builder.Property(lp => lp.OfficeRoom).HasColumnName("office_room").HasMaxLength(50);
        builder.Property(lp => lp.HireDate).HasColumnName("hire_date");
        builder.Property(lp => lp.Bio).HasColumnName("bio");
        builder.Property(lp => lp.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(lp => lp.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasIndex(lp => lp.DepartmentId);

        builder.HasOne(lp => lp.AppUser)
            .WithOne(u => u.LecturerProfile)
            .HasForeignKey<LecturerProfile>(lp => new { lp.UserId, lp.UserRole })
            .HasPrincipalKey<AppUser>(u => new { u.UserId, u.Role })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lp => lp.Department)
            .WithMany(d => d.LecturerProfiles)
            .HasForeignKey(lp => lp.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasData(LecturerProfileSeedData.GetSeedLecturerProfiles());
    }
}
