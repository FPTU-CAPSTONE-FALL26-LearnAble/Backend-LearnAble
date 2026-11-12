using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class UserShortcutConfiguration : IEntityTypeConfiguration<UserShortcut>
{
    public void Configure(EntityTypeBuilder<UserShortcut> builder)
    {
        builder.ToTable("user_shortcut", table =>
        {
            table.HasCheckConstraint("ck_user_shortcut_action", "action_code ~ '^[A-Z][A-Z0-9_]{0,63}$'");
            table.HasCheckConstraint("ck_user_shortcut_key", "key_combination ~ '^(Ctrl[+])?(Alt[+])?(Shift[+])?(Meta[+])?(Key[A-Z]|Digit[0-9]|Arrow(Up|Down|Left|Right)|Home|End|PageUp|PageDown|Space|Enter|Escape)$' AND key_combination ~ '(^|[+])(Ctrl|Alt|Meta)[+]'");
            table.HasCheckConstraint("ck_user_shortcut_timestamps", "updated_at >= created_at");
        });
        builder.HasKey(shortcut => shortcut.ShortcutId);
        builder.Property(shortcut => shortcut.ShortcutId).HasColumnName("shortcut_id");
        builder.Property(shortcut => shortcut.UserId).HasColumnName("user_id");
        builder.Property(shortcut => shortcut.ActionCode).HasColumnName("action_code").HasMaxLength(64).IsRequired();
        builder.Property(shortcut => shortcut.KeyCombination).HasColumnName("key_combination").HasMaxLength(64).IsRequired();
        builder.Property(shortcut => shortcut.IsEnabled).HasColumnName("is_enabled");
        builder.Property(shortcut => shortcut.CreatedAt).HasColumnName("created_at");
        builder.Property(shortcut => shortcut.UpdatedAt).HasColumnName("updated_at");
        builder.Property(shortcut => shortcut.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(shortcut => shortcut.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(shortcut => new { shortcut.UserId, shortcut.ActionCode }).IsUnique();
        builder.HasIndex(shortcut => new { shortcut.UserId, shortcut.KeyCombination }).IsUnique();
    }
}
