using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

internal static class LocalTtsColumns
{
    internal static void Map<T>(EntityTypeBuilder<T> b) where T : class
    {
        foreach (var p in b.Metadata.GetProperties())
        {
            p.SetColumnName(System.Text.RegularExpressions.Regex.Replace(p.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}

public sealed class MaterialSlideConfiguration : IEntityTypeConfiguration<MaterialSlide>
{
    public void Configure(EntityTypeBuilder<MaterialSlide> b)
    {
        b.ToTable("material_slide");
        b.HasKey(x => x.Id);
        b.Property(x => x.SourceHash).HasMaxLength(64);
        b.Property(x => x.OriginalText).HasMaxLength(100000);
        b.Property(x => x.TtsText).HasMaxLength(100000);
        b.Property(x => x.ExtractionStatus).HasMaxLength(32);
        b.HasIndex(x => new { x.MaterialId, x.SourceHash, x.PageNumber }).IsUnique();
        b.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Cascade);
        LocalTtsColumns.Map(b);
    }
}

public sealed class SlideAudioConfiguration : IEntityTypeConfiguration<SlideAudio>
{
    public void Configure(EntityTypeBuilder<SlideAudio> b)
    {
        b.ToTable("slide_audio");
        b.HasKey(x => x.Id);
        b.Property(x => x.TextSnapshot).HasMaxLength(100000);
        b.Property(x => x.VoiceId).HasMaxLength(100);
        b.Property(x => x.ModelId).HasMaxLength(100);
        b.Property(x => x.ModelVersion).HasMaxLength(100);
        b.Property(x => x.Status).HasMaxLength(32);
        b.Property(x => x.ObjectKey).HasMaxLength(1024);
        b.HasIndex(x => new { x.SlideId, x.Version }).IsUnique();
        b.HasOne(x => x.Slide).WithMany().HasForeignKey(x => x.SlideId).OnDelete(DeleteBehavior.Cascade);
        LocalTtsColumns.Map(b);
    }
}

public sealed class TtsGenerationJobConfiguration : IEntityTypeConfiguration<TtsGenerationJob>
{
    public void Configure(EntityTypeBuilder<TtsGenerationJob> b)
    {
        b.ToTable("tts_generation_job");
        b.HasKey(x => x.Id);
        b.Property(x => x.Status).HasMaxLength(32);
        b.Property(x => x.LeaseHash).HasMaxLength(64);
        b.Property(x => x.UploadKey).HasMaxLength(1024);
        b.Property(x => x.ErrorCode).HasMaxLength(64);
        b.HasIndex(x => new { x.LecturerId, x.RequestKey }).IsUnique();
        b.HasIndex(x => new { x.LecturerId, x.Status, x.CreatedAt });
        b.HasIndex(x => x.BatchId);
        b.HasOne(x => x.Audio).WithMany().HasForeignKey(x => x.AudioId).OnDelete(DeleteBehavior.Cascade);
        LocalTtsColumns.Map(b);
    }
}

public sealed class TtsAgentRegistrationConfiguration : IEntityTypeConfiguration<TtsAgentRegistration>
{
    public void Configure(EntityTypeBuilder<TtsAgentRegistration> b)
    {
        b.ToTable("tts_agent_registration");
        b.HasKey(x => x.Id);
        b.Property(x => x.DeviceName).HasMaxLength(100);
        b.Property(x => x.AgentVersion).HasMaxLength(100);
        b.Property(x => x.ModelVersion).HasMaxLength(100);
        b.Property(x => x.Capabilities).HasMaxLength(1000);
        b.Property(x => x.TokenHash).HasMaxLength(64);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.LecturerId);
        LocalTtsColumns.Map(b);
    }
}
