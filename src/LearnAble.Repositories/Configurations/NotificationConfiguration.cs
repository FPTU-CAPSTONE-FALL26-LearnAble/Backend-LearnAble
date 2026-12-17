using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notification", table =>
        {
            table.HasCheckConstraint("ck_notification_relation", "(related_entity_type IS NULL) = (related_entity_id IS NULL)");
            table.HasCheckConstraint("ck_notification_publication", "(status = 'Draft' AND published_at IS NULL) OR (status IN ('Published','Archived') AND published_at IS NOT NULL)");
            table.HasCheckConstraint("ck_notification_expiry", "expires_at IS NULL OR expires_at > COALESCE(published_at, created_at)");
            table.HasCheckConstraint("ck_notification_type", "notification_type IN ('GeneralAnnouncement','SystemMaintenance','ExamSchedulePublished','PracticeSubmissionNeedsGrading','ResultsReleased')");
        });
        builder.HasKey(notification => notification.NotificationId);
        builder.Property(notification => notification.NotificationId).HasColumnName("notification_id");
        builder.Property(notification => notification.UniversityId).HasColumnName("university_id");
        builder.Property(notification => notification.CreatedBy).HasColumnName("created_by");
        builder.Property(notification => notification.Title).HasColumnName("title").HasMaxLength(250).IsRequired();
        builder.Property(notification => notification.Content).HasColumnName("content").HasMaxLength(20000).IsRequired();
        builder.Property(notification => notification.NotificationType).HasColumnName("notification_type").HasConversion<string>().HasMaxLength(50);
        builder.Property(notification => notification.RelatedEntityType).HasColumnName("related_entity_type").HasMaxLength(80);
        builder.Property(notification => notification.RelatedEntityId).HasColumnName("related_entity_id");
        builder.Property(notification => notification.ActionUrl).HasColumnName("action_url").HasMaxLength(500);
        builder.Property(notification => notification.AudienceConfig).HasColumnName("audience_config").HasColumnType("jsonb").IsRequired();
        builder.Property(notification => notification.DeduplicationKey).HasColumnName("deduplication_key").HasMaxLength(200);
        builder.Property(notification => notification.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
        builder.Property(notification => notification.PublishedAt).HasColumnName("published_at");
        builder.Property(notification => notification.ExpiresAt).HasColumnName("expires_at");
        builder.Property(notification => notification.CreatedAt).HasColumnName("created_at");
        builder.Property(notification => notification.UpdatedAt).HasColumnName("updated_at");
        builder.Property(notification => notification.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasOne<University>().WithMany().HasForeignKey(notification => notification.UniversityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(notification => notification.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(notification => new { notification.UniversityId, notification.Status, notification.PublishedAt });
        builder.HasIndex(notification => new { notification.RelatedEntityType, notification.RelatedEntityId });
        builder.HasIndex(notification => notification.DeduplicationKey).IsUnique().HasFilter("deduplication_key IS NOT NULL");
    }
}
