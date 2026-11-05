namespace LearnAble.BE.Services.Exceptions;

public enum ExamResultError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }
public sealed class ExamResultException(ExamResultError error, string code, string message) : Exception(message)
{
    public ExamResultError Error { get; } = error;
    public string Code { get; } = code;
}
