using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class GestureBindingConfiguration : IEntityTypeConfiguration<GestureBinding>
{
    public void Configure(EntityTypeBuilder<GestureBinding> builder)
    {
        builder.ToTable("gesture_binding", table => table.HasCheckConstraint("ck_gesture_binding_codes",
            "length(gesture_code) > 0 AND length(action_code) > 0 AND gesture_code = upper(gesture_code) AND action_code = upper(action_code)"));
        builder.HasKey(binding => binding.BindingId);
        builder.Property(binding => binding.BindingId).HasColumnName("binding_id");
        builder.Property(binding => binding.SettingId).HasColumnName("setting_id");
        builder.Property(binding => binding.GestureCode).HasColumnName("gesture_code").HasMaxLength(64).IsRequired();
        builder.Property(binding => binding.ActionCode).HasColumnName("action_code").HasMaxLength(64).IsRequired();
        builder.Property(binding => binding.IsEnabled).HasColumnName("is_enabled");
        builder.Property(binding => binding.UpdatedBy).HasColumnName("updated_by");
        builder.Property(binding => binding.UpdatedAt).HasColumnName("updated_at");
        builder.HasIndex(binding => new { binding.SettingId, binding.GestureCode }).IsUnique();
        builder.HasOne(binding => binding.Setting).WithMany(setting => setting.Bindings).HasForeignKey(binding => binding.SettingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(binding => binding.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
    }
}
