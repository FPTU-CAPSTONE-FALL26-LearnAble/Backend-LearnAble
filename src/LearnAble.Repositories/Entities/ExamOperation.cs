using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Entities;
public class ExamOperation
{
    public Guid AttemptId { get; set; }
    public Guid OperationId { get; set; }
    public ExamOperationType OperationType { get; set; }
    public Guid? ExamQuestionId { get; set; }
    public byte[] RequestHash { get; set; } = Array.Empty<byte>();
    public int HashVersion { get; set; } = 1;
    public long? AcceptedRevision { get; set; }
    public string ResponsePayload { get; set; } = "{}";
    public DateTimeOffset ProcessedAt { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;
}
