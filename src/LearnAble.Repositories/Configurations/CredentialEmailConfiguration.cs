using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class CredentialEmailConfiguration : IEntityTypeConfiguration<CredentialEmail>
{
    public void Configure(EntityTypeBuilder<CredentialEmail> b)
    {
        b.ToTable("email_outbox", t => t.HasCheckConstraint("ck_email_outbox_status", "status IN ('Pending','Processing','Sent','Failed','Cancelled')"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Recipient).HasMaxLength(255);
        b.Property(x => x.Kind).HasMaxLength(30);
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.ProviderMessageId).HasMaxLength(255);
        b.Property(x => x.LeaseId).IsConcurrencyToken();
        b.HasIndex(x => new { x.Status, x.NextAttemptAt });
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        foreach (var p in b.Metadata.GetProperties()) { p.SetColumnName(ToSnake(p.Name)); }
    }
    internal static string ToSnake(string name) => string.Concat(name.Select((c, i) => char.IsUpper(c) && i > 0 ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}

