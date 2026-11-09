using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class GestureSettingConfiguration : IEntityTypeConfiguration<GestureSetting>
{
    public void Configure(EntityTypeBuilder<GestureSetting> builder)
    {
        builder.ToTable("gesture_setting", table =>
        {
            table.HasCheckConstraint("ck_gesture_version", "version > 0 AND (updated_by IS NOT NULL OR version = 1)");
            table.HasCheckConstraint("ck_gesture_parameters", "preferred_hand IN ('Left','Right','Either') AND confidence_threshold BETWEEN 0 AND 1 AND hold_duration_ms BETWEEN 0 AND 10000 AND cooldown_ms BETWEEN 0 AND 60000");
        });
        builder.HasKey(setting => setting.SettingId);
        builder.Property(setting => setting.SettingId).HasColumnName("setting_id");
        builder.Property(setting => setting.Version).HasColumnName("version");
        builder.HasIndex(setting => setting.Version).IsUnique();
        builder.Property(setting => setting.IsEnabled).HasColumnName("is_enabled");
        builder.Property(setting => setting.PreferredHand).HasColumnName("preferred_hand").HasMaxLength(10).IsRequired();
        builder.Property(setting => setting.ConfidenceThreshold).HasColumnName("confidence_threshold").HasPrecision(5, 4);
        builder.Property(setting => setting.HoldDurationMs).HasColumnName("hold_duration_ms");
        builder.Property(setting => setting.CooldownMs).HasColumnName("cooldown_ms");
        builder.Property(setting => setting.RequireRelease).HasColumnName("require_release");
        builder.Property(setting => setting.UpdatedBy).HasColumnName("updated_by");
        builder.Property(setting => setting.UpdatedAt).HasColumnName("updated_at");
        builder.HasOne<AppUser>().WithMany().HasForeignKey(setting => setting.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
        // Disabled bootstrap is system-created; every later version requires an authenticated Admin.
        builder.HasData(new GestureSetting
        {
            SettingId = new Guid("9a000000-0000-0000-0000-000000000001"), Version = 1,
            IsEnabled = false, UpdatedAt = new DateTimeOffset(2026, 11, 8, 0, 0, 0, TimeSpan.Zero)
        });
    }
}
