using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LearnAble.BE.Repositories.Configurations;

public sealed class AssistantConversationConfiguration : IEntityTypeConfiguration<AssistantConversation>
{
    public void Configure(EntityTypeBuilder<AssistantConversation> b)
    {
        b.ToTable("assistant_conversation");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Language).HasMaxLength(2);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.HasIndex(x => new { x.UniversityId, x.StudentId, x.SubjectId, x.UpdatedAt });
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => x.DeletedAt);
        b.HasOne<StudentProfile>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LearningMaterial>().WithMany().HasForeignKey(x => x.ActiveMaterialId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class AssistantMessageConfiguration : IEntityTypeConfiguration<AssistantMessage>
{
    public void Configure(EntityTypeBuilder<AssistantMessage> b)
    {
        b.ToTable("assistant_message");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Content).HasMaxLength(32000);
        b.Property(x => x.Role).HasMaxLength(16);
        b.Property(x => x.Status).HasMaxLength(16);
        b.Property(x => x.EvidenceStatus).HasMaxLength(16);
        b.Property(x => x.SearchMode).HasMaxLength(16);
        b.Property(x => x.Model).HasMaxLength(100);
        b.HasIndex(x => new { x.ConversationId, x.CreatedAt, x.Id });
        b.HasOne(x => x.Conversation).WithMany(x => x.Messages).HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AssistantCitationConfiguration : IEntityTypeConfiguration<AssistantCitation>
{
    public void Configure(EntityTypeBuilder<AssistantCitation> b)
    {
        b.ToTable("assistant_citation");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.SourceId).HasMaxLength(80);
        b.Property(x => x.SourceType).HasMaxLength(24);
        b.Property(x => x.Title).HasMaxLength(500);
        b.Property(x => x.Url).HasMaxLength(2048);
        b.HasIndex(x => new { x.MessageId, x.SourceId }).IsUnique();
        b.HasOne(x => x.Message).WithMany(x => x.Citations).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AssistantToolInvocationConfiguration : IEntityTypeConfiguration<AssistantToolInvocation>
{
    public void Configure(EntityTypeBuilder<AssistantToolInvocation> b)
    {
        b.ToTable("assistant_tool_invocation");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ToolName).HasMaxLength(40);
        b.Property(x => x.SanitizedErrorCode).HasMaxLength(64);
        b.HasOne(x => x.Message).WithMany(x => x.Tools).HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class KnowledgeChunkConfiguration : IEntityTypeConfiguration<KnowledgeChunk>
{
    public void Configure(EntityTypeBuilder<KnowledgeChunk> b)
    {
        b.ToTable("knowledge_chunk", t =>
        {
            t.HasCheckConstraint("ck_chunk_page", "\"PageNumber\" IS NULL OR \"PageNumber\" > 0");
            t.HasCheckConstraint("ck_chunk_slide", "\"SlideNumber\" IS NULL OR \"SlideNumber\" > 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Content).HasMaxLength(8000);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Section).HasMaxLength(250);
        b.Property(x => x.EmbeddingModel).HasMaxLength(100);
        b.Property(x => x.Embedding).HasColumnType("real[]");
        b.HasIndex(x => new { x.UniversityId, x.SubjectId, x.MaterialId, x.IsPublished, x.DocumentVersion });
        b.HasOne(x => x.Material).WithMany().HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<University>().WithMany().HasForeignKey(x => x.UniversityId).OnDelete(DeleteBehavior.Restrict);
    }
}
