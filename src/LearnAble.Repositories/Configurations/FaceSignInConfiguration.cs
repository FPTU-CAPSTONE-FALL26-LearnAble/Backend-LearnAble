using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class FaceSignInConsentConfiguration : IEntityTypeConfiguration<FaceSignInConsent>
{
    public void Configure(EntityTypeBuilder<FaceSignInConsent> builder)
    {
        builder.ToTable("face_sign_in_consents"); builder.HasKey(x => x.UserId);
        builder.Property(x => x.Revision).IsConcurrencyToken();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FaceEmbeddingConfiguration : IEntityTypeConfiguration<FaceEmbedding>
{
    public void Configure(EntityTypeBuilder<FaceEmbedding> builder)
    {
        builder.ToTable("face_embeddings"); builder.HasKey(x => x.UserId);
        builder.Property(x => x.ModelVersion).HasMaxLength(100);
        builder.Property(x => x.Status).HasMaxLength(20);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FaceSignInTicketConfiguration : IEntityTypeConfiguration<FaceSignInTicket>
{
    public void Configure(EntityTypeBuilder<FaceSignInTicket> builder)
    {
        builder.ToTable("face_sign_in_tickets", table => table.HasCheckConstraint("ck_face_ticket_purpose", "\"Purpose\" IN ('Exam', 'Web')"));
        builder.HasKey(x => x.TicketHash);
        builder.Property(x => x.Purpose).HasMaxLength(8).HasDefaultValue("Exam");
        builder.Property(x => x.TicketHash).HasMaxLength(64);
        builder.Property(x => x.ModelVersion).HasMaxLength(100);
        builder.HasIndex(x => x.ExpiresAt); builder.HasIndex(x => x.UserId);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class FaceSignInAttemptConfiguration : IEntityTypeConfiguration<FaceSignInAttempt>
{
    public void Configure(EntityTypeBuilder<FaceSignInAttempt> builder)
    {
        builder.ToTable("face_sign_in_attempts", table => table.HasCheckConstraint("ck_face_attempt_purpose", "\"Purpose\" IN ('Exam', 'Web')"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Purpose).HasMaxLength(8).HasDefaultValue("Exam");
        builder.Property(x => x.LivenessModelVersion).HasMaxLength(100);
        builder.Property(x => x.ClientIp).HasMaxLength(64);
        builder.Property(x => x.Outcome).HasMaxLength(30); builder.Property(x => x.Reason).HasMaxLength(50);
        builder.Property(x => x.ModelVersion).HasMaxLength(100); builder.HasIndex(x => x.CreatedAt);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.SetNull);
    }
}
