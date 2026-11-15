namespace LearnAble.BE.Repositories.Entities;

public sealed class QuestionImage
{
    public Guid ImageId { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public string Bucket { get; set; } = "";
    public string ObjectKey { get; set; } = "";
    public string OriginalFileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string ContentSha256 { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public string Description { get; set; } = "";
    public int DisplayOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Question Question { get; set; } = null!;
}
