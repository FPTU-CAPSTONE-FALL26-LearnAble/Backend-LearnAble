using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class GoogleAccountLinkConfiguration : IEntityTypeConfiguration<GoogleAccountLink>
{
    public void Configure(EntityTypeBuilder<GoogleAccountLink> builder)
    {
        builder.ToTable("google_account_link");
        builder.HasKey(link => link.UserId);
        builder.Property(link => link.UserId).HasColumnName("user_id");
        builder.Property(link => link.Subject).HasColumnName("subject").HasMaxLength(255);
        builder.HasIndex(link => link.Subject).IsUnique();
        builder.HasOne<AppUser>().WithOne().HasForeignKey<GoogleAccountLink>(link => link.UserId);
    }
}

public sealed class GoogleAuthChallengeConfiguration : IEntityTypeConfiguration<GoogleAuthChallenge>
{
    public void Configure(EntityTypeBuilder<GoogleAuthChallenge> builder)
    {
        builder.ToTable("google_auth_challenge");
        builder.HasKey(challenge => challenge.NonceHash);
        builder.Property(challenge => challenge.NonceHash).HasColumnName("nonce_hash").HasMaxLength(64);
        builder.Property(challenge => challenge.UserId).HasColumnName("user_id");
        builder.Property(challenge => challenge.ExpiresAt).HasColumnName("expires_at");
        builder.HasIndex(challenge => challenge.ExpiresAt);
    }
}
