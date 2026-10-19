using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class UniversityConfiguration : IEntityTypeConfiguration<University>
{
    public void Configure(EntityTypeBuilder<University> builder)
    {
        builder.ToTable("university");
        builder.HasKey(u => u.UniversityId);
        builder.Property(u => u.UniversityId).HasColumnName("university_id");
        builder.Property(u => u.Code).HasColumnName("code").IsRequired().HasMaxLength(20);
        builder.Property(u => u.Name).HasColumnName("name").IsRequired().HasMaxLength(200);
        builder.Property(u => u.ShortName).HasColumnName("short_name").IsRequired().HasMaxLength(50);
        builder.Property(u => u.NameEn).HasColumnName("name_en").IsRequired().HasMaxLength(200);
        builder.Property(u => u.Address).HasColumnName("address").HasMaxLength(500);
        builder.Property(u => u.Phone).HasColumnName("phone").HasMaxLength(20);
        builder.Property(u => u.ContactEmail).HasColumnName("contact_email").HasMaxLength(255);
        builder.Property(u => u.Website).HasColumnName("website").HasMaxLength(500);
        builder.Property(u => u.Subdomain).HasColumnName("subdomain").IsRequired().HasMaxLength(63);
        builder.Property(u => u.EmailDomain).HasColumnName("email_domain").IsRequired().HasMaxLength(255);
        builder.Property(u => u.Timezone).HasColumnName("timezone").IsRequired().HasMaxLength(100).HasDefaultValue("Asia/Ho_Chi_Minh");
        builder.Property(u => u.LogoUrl).HasColumnName("logo_url").HasMaxLength(500);
        builder.Property(u => u.PrimaryColor).HasColumnName("primary_color").HasMaxLength(7);
        builder.Property(u => u.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Enums.UniversityStatus.Active).HasSentinel(Enums.UniversityStatus.Active);
        builder.Property(u => u.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        builder.Property(u => u.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        builder.HasIndex(u => u.Code).IsUnique();
        builder.HasIndex(u => u.Subdomain).IsUnique();
        builder.HasIndex(u => u.EmailDomain).IsUnique();
        builder.HasData(UniversitySeedData.GetSeedUniversities());
    }
}
