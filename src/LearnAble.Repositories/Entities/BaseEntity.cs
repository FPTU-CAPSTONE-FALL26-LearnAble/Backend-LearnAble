namespace LearnAble.BE.Repositories.Entities;

/// <summary>
/// Base class chung cho các entity: chứa các field audit dùng chung.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; } = false;
}
