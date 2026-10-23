namespace LearnAble.BE.Repositories.Exceptions;

public sealed class ExamPersistenceException(bool concurrency, string message) : Exception(message)
{
    public bool IsConcurrency { get; } = concurrency;
}
