namespace LearnAble.BE.Services.Exceptions;

public sealed class PracticeActiveAttemptException(Guid activeAttemptId) : Exception("An active practice attempt already exists. Continue that attempt.")
{
    public Guid ActiveAttemptId { get; } = activeAttemptId;
}
