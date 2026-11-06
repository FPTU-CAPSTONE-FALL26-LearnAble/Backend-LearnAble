using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class UserNotificationConfiguration : IEntityTypeConfiguration<UserNotification>
{
    public void Configure(EntityTypeBuilder<UserNotification> builder)
    {
        builder.ToTable("user_notification", table => table.HasCheckConstraint("ck_user_notification_read", "read_at IS NULL OR read_at >= received_at"));
        builder.HasKey(receipt => new { receipt.NotificationId, receipt.UserId });
        builder.Property(receipt => receipt.NotificationId).HasColumnName("notification_id");
        builder.Property(receipt => receipt.UserId).HasColumnName("user_id");
        builder.Property(receipt => receipt.ReceivedAt).HasColumnName("received_at");
        builder.Property(receipt => receipt.ReadAt).HasColumnName("read_at");
        builder.HasOne(receipt => receipt.Notification).WithMany().HasForeignKey(receipt => receipt.NotificationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(receipt => receipt.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(receipt => new { receipt.UserId, receipt.ReceivedAt, receipt.NotificationId });
        builder.HasIndex(receipt => receipt.UserId).HasFilter("read_at IS NULL").HasDatabaseName("ix_user_notification_unread");
    }
}
