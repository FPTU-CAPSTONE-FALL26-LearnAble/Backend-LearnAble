using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(e => e.MustChangePassword).HasColumnName("must_change_password");
        builder.Property(e => e.SecurityVersion).HasColumnName("security_version");
        builder.Property(e => e.ActiveSessionId).HasColumnName("active_session_id");
        builder.Property(e => e.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.ToTable("app_user", table => table.HasCheckConstraint("ck_app_user_admin_university",
            "(role = 'Admin' AND university_id IS NULL) OR (role <> 'Admin' AND university_id IS NOT NULL)"));

        builder.HasKey(u => u.UserId);
        builder.Property(u => u.UserId).HasColumnName("user_id");
        builder.Property(u => u.UniversityId).HasColumnName("university_id").IsRequired(false);

        builder.HasAlternateKey(u => new { u.UserId, u.Role }).HasName("ak_app_user_user_id_role");

        builder.Property(u => u.UserCode).HasColumnName("user_code").IsRequired().HasMaxLength(20);
        builder.HasIndex(u => u.UserCode).IsUnique();

        builder.Property(u => u.Email).HasColumnName("email").IsRequired().HasMaxLength(255);
        builder.HasIndex(u => u.Email).IsUnique();

        builder.Property(u => u.PasswordHash).HasColumnName("password_hash").IsRequired().HasMaxLength(255);
        builder.Property(u => u.FullName).HasColumnName("full_name").IsRequired().HasMaxLength(150);
        builder.Property(u => u.Phone).HasColumnName("phone").HasMaxLength(20);
        builder.Property(u => u.DateOfBirth).HasColumnName("date_of_birth");
        builder.Property(u => u.Gender).HasColumnName("gender").HasMaxLength(10);

        builder.Property(u => u.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasIndex(u => u.Role);
        builder.HasIndex(u => u.UniversityId);

        builder.Property(u => u.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20)
            .HasDefaultValue(Enums.UserStatus.Active).HasSentinel(Enums.UserStatus.Active);

        builder.Property(u => u.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(u => u.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        builder.HasOne(u => u.University).WithMany(university => university.Users).HasForeignKey(u => u.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasData(UserSeedData.GetSeedUsers());
    }
}
