using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class ExamPaperScenarioAudioConfiguration : IEntityTypeConfiguration<ExamPaperScenarioAudio>
{
    public void Configure(EntityTypeBuilder<ExamPaperScenarioAudio> b)
    {
        b.ToTable("exam_paper_scenario_audio");
        b.HasKey(x => x.ExamPaperId);
        b.Property(x => x.Bucket).HasMaxLength(255);
        b.Property(x => x.ObjectKey).HasMaxLength(1024);
        b.Property(x => x.SourceHash).HasMaxLength(64);
        b.Property(x => x.ContentType).HasMaxLength(100);
        b.Property(x => x.ContentSha256).HasMaxLength(64);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasOne(x => x.Paper).WithOne().HasForeignKey<ExamPaperScenarioAudio>(x => x.ExamPaperId).OnDelete(DeleteBehavior.Cascade);
        foreach (var property in b.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}

public sealed class ExamPaperScenarioJobConfiguration : IEntityTypeConfiguration<ExamPaperScenarioAudioGeneration>
{
    public void Configure(EntityTypeBuilder<ExamPaperScenarioAudioGeneration> b)
    {
        b.ToTable("exam_paper_scenario_audio_generation");
        b.HasKey(x => x.ExamPaperId);
        b.HasIndex(x => x.JobId).IsUnique();
        b.Property(x => x.LocalLeaseHash).HasMaxLength(64);
        b.Property(x => x.LocalUploadKey).HasMaxLength(1024);
        b.Property(x => x.Language).HasMaxLength(10);
        b.Property(x => x.VoiceId).HasMaxLength(100);
        b.Property(x => x.ModelId).HasMaxLength(100);
        b.Property(x => x.ModelVersion).HasMaxLength(100);
        b.HasOne<TtsAgentRegistration>().WithMany().HasForeignKey(x => x.LocalAgentId).OnDelete(DeleteBehavior.SetNull);
        b.Property(x => x.SourceHash).HasMaxLength(64);
        b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.ErrorCode).HasMaxLength(40);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasIndex(x => new { x.Status, x.NextAttemptAt });
        b.HasOne(x => x.Paper).WithOne().HasForeignKey<ExamPaperScenarioAudioGeneration>(x => x.ExamPaperId).OnDelete(DeleteBehavior.Cascade);
        foreach (var property in b.Metadata.GetProperties())
        {
            property.SetColumnName(System.Text.RegularExpressions.Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
        }
    }
}
