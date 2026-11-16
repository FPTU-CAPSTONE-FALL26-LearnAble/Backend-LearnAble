namespace LearnAble.BE.Repositories.Entities;

/// <summary>Published by the separate ingestion workflow, never by the chat model.</summary>
public sealed class KnowledgeChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UniversityId { get; set; }
    public Guid SubjectId { get; set; }
    public Guid MaterialId { get; set; }
    public Guid DocumentVersion { get; set; }
    public string Content { get; set; } = string.Empty;
    public int? PageNumber { get; set; }
    public int? SlideNumber { get; set; }
    public string? Section { get; set; }
    public string EmbeddingModel { get; set; } = string.Empty;
    public float[] Embedding { get; set; } = Array.Empty<float>();
    public bool IsPublished { get; set; }
    public LearningMaterial Material { get; set; } = null!;
}
