namespace LearnAble.BE.Services.Exceptions;

public enum ExamActivityError
{
    InvalidRequest,
    NotFound,
    Forbidden,
    Conflict,
    Gone,
    Unavailable
}

public sealed class ExamActivityException(ExamActivityError error, string code, string message) : Exception(message)
{
    public ExamActivityError Error { get; } = error;
    public string Code { get; } = code;
}
