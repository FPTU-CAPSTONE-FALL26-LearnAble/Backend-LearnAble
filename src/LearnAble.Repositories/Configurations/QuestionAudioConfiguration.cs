using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class QuestionAudioConfiguration : IEntityTypeConfiguration<QuestionAudio>
{
    public void Configure(EntityTypeBuilder<QuestionAudio> builder)
    {
        builder.ToTable("question_audio");
        builder.HasKey(e => e.AudioId);
        builder.Property(e => e.AudioId).HasColumnName("audio_id");
        builder.Property(e => e.QuestionId).HasColumnName("question_id");
        builder.Property(e => e.Bucket).HasColumnName("bucket").HasMaxLength(63).IsRequired();
        builder.Property(e => e.ObjectKey).HasColumnName("object_key").HasMaxLength(1024).IsRequired();
        builder.Property(e => e.OriginalFileName).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
        builder.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(100).IsRequired();
        builder.Property(e => e.SizeBytes).HasColumnName("size_bytes");
        builder.Property(e => e.UploadedAt).HasColumnName("uploaded_at");
        builder.Property(e => e.ContentSha256).HasColumnName("content_sha256").HasMaxLength(64);
        builder.Property(e => e.Revision).HasColumnName("revision").IsConcurrencyToken();
        builder.Property(e => e.Segment).HasColumnName("segment").HasMaxLength(20).HasDefaultValue("Question");
        builder.HasIndex(e => new { e.QuestionId, e.Segment }).IsUnique();
        builder.HasOne(e => e.Question).WithMany().HasForeignKey(e => e.QuestionId).OnDelete(DeleteBehavior.Cascade);
    }
}
