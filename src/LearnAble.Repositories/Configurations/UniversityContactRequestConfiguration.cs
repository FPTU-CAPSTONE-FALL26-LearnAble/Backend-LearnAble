using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace LearnAble.BE.Repositories.Configurations;
public sealed class UniversityContactRequestConfiguration : IEntityTypeConfiguration<UniversityContactRequest>
{
    public void Configure(EntityTypeBuilder<UniversityContactRequest> b)
    {
        b.ToTable("university_contact_request");
        b.HasKey(x => x.RequestId);
        b.Property(x => x.RequestId).HasColumnName("request_id");
        b.Property(x => x.UniversityName).HasColumnName("university_name").HasMaxLength(250);
        b.Property(x => x.ContactName).HasColumnName("contact_name").HasMaxLength(150);
        b.Property(x => x.ContactEmail).HasColumnName("contact_email").HasMaxLength(254);
        b.Property(x => x.ContactPhone).HasColumnName("contact_phone").HasMaxLength(30);
        b.Property(x => x.Message).HasColumnName("message").HasMaxLength(4000);
        b.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.AdminNote).HasColumnName("admin_note").HasMaxLength(4000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        b.Property(x => x.UpdatedBy).HasColumnName("updated_by");
        b.Property(x => x.Revision).HasColumnName("revision").IsConcurrencyToken();
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasIndex(x => x.CreatedAt);
    }
}
