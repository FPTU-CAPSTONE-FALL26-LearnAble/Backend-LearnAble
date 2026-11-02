namespace LearnAble.BE.Repositories.Entities;
public class AttemptAnswer
{
    public Guid AttemptId { get; set; }
    public Guid ExamQuestionId { get; set; }
    public string AnswerPayload { get; set; } = "{}";
    public long Revision { get; set; }
    public Guid LastOperationId { get; set; }
    public DateTimeOffset ServerSavedAt { get; set; }
    public AttemptQuestionSnapshot Question { get; set; } = null!;
}
