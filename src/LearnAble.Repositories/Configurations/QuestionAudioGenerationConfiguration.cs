using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public class QuestionAudioGenerationConfiguration : IEntityTypeConfiguration<QuestionAudioGeneration>
{
    public void Configure(EntityTypeBuilder<QuestionAudioGeneration> builder)
    {
        builder.ToTable("question_audio_generation");
        builder.HasKey(e => e.GenerationId);
        builder.Property(e => e.GenerationId).HasColumnName("generation_id");
        builder.Property(e => e.QuestionId).HasColumnName("question_id");
        builder.Property(e => e.OptionId).HasColumnName("option_id");
        builder.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.ContentSha256).HasColumnName("content_sha256").HasMaxLength(64).IsRequired();
        builder.Property(e => e.AttemptCount).HasColumnName("attempt_count");
        builder.Property(e => e.LastError).HasColumnName("last_error").HasMaxLength(500);
        builder.Property(e => e.NextAttemptAt).HasColumnName("next_attempt_at");
        builder.Property(e => e.LockedUntil).HasColumnName("locked_until");
        builder.Property(e => e.AudioStorageKey).HasColumnName("audio_storage_key").HasMaxLength(1024);
        builder.Property(e => e.AudioDurationSeconds).HasColumnName("audio_duration_seconds").HasPrecision(9, 3);
        builder.Property(e => e.TtsCacheKey).HasColumnName("tts_cache_key").HasMaxLength(64);
        builder.Property(e => e.Voice).HasColumnName("voice").HasMaxLength(100);
        builder.Property(e => e.ModelVersion).HasColumnName("model_version").HasMaxLength(200);
        builder.Property(e => e.CreatedAt).HasColumnName("created_at");
        builder.Property(e => e.UpdatedAt).HasColumnName("updated_at");
        builder.Property(e => e.Version).HasColumnName("version").IsConcurrencyToken();

        builder.Property(e => e.LocalRequestedBy).HasColumnName("local_requested_by");
        builder.Property(e => e.LocalRequestKey).HasColumnName("local_request_key");
        builder.Property(e => e.LocalAgentId).HasColumnName("local_agent_id");
        builder.Property(e => e.LocalLeaseHash).HasColumnName("local_lease_hash").HasMaxLength(64);
        builder.Property(e => e.LocalUploadKey).HasColumnName("local_upload_key").HasMaxLength(1024);
        builder.Property(e => e.LocalLanguage).HasColumnName("local_language").HasMaxLength(2);
        builder.Property(e => e.LocalModelId).HasColumnName("local_model_id").HasMaxLength(100);

        builder.Property(e => e.Segment).HasColumnName("segment").HasMaxLength(20).HasDefaultValue("Question");
        // One row per question segment and one per option segment.
        builder.HasIndex(e => new { e.QuestionId, e.Segment }, "ux_question_audio_generation_question_segment").IsUnique().HasFilter("option_id IS NULL");
        builder.HasIndex(e => e.QuestionId, "ix_question_audio_generation_question_id");
        builder.HasIndex(e => e.OptionId, "ux_question_audio_generation_option_id").IsUnique();
        builder.HasIndex(e => new { e.Status, e.NextAttemptAt }, "ix_question_audio_generation_status_next_attempt_at");

        builder.HasOne(e => e.Question).WithMany().HasForeignKey(e => e.QuestionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.Option).WithMany().HasForeignKey(e => e.OptionId).OnDelete(DeleteBehavior.Cascade);
    }
}
