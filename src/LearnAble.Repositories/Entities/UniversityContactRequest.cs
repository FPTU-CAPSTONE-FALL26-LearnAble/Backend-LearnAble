using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Repositories.Entities;
public sealed class UniversityContactRequest
{
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public string UniversityName { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string Message { get; set; } = "";
    public UniversityContactStatus Status { get; set; }
    public string? AdminNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}
