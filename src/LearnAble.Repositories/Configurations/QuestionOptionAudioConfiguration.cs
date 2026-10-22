using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class QuestionOptionAudioConfiguration : IEntityTypeConfiguration<QuestionOptionAudio>
{
    public void Configure(EntityTypeBuilder<QuestionOptionAudio> builder)
    {
        builder.ToTable("question_option_audio");
        builder.HasKey(e => e.AudioId);
        builder.Property(e => e.AudioId).HasColumnName("audio_id");
        builder.Property(e => e.OptionId).HasColumnName("option_id");
        builder.Property(e => e.Bucket).HasColumnName("bucket").HasMaxLength(63).IsRequired();
        builder.Property(e => e.ObjectKey).HasColumnName("object_key").HasMaxLength(1024).IsRequired();
        builder.Property(e => e.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
        builder.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        builder.Property(e => e.SizeBytes).HasColumnName("size_bytes");
        builder.Property(e => e.UploadedAt).HasColumnName("uploaded_at");
        builder.Property(e => e.ContentSha256).HasColumnName("content_sha256").HasMaxLength(64);
        builder.Property(e => e.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.HasIndex(e => e.OptionId).IsUnique();
        builder.HasOne(e => e.QuestionOption).WithOne().HasForeignKey<QuestionOptionAudio>(e => e.OptionId).OnDelete(DeleteBehavior.Cascade);
    }
}
