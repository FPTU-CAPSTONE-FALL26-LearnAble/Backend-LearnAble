namespace LearnAble.BE.Services.Exceptions;

public enum ExamError
{
    InvalidRequest,
    NotFound,
    Conflict,
    PreconditionRequired,
    PreconditionFailed
}

public sealed class ExamAuthoringException(ExamError error, string message) : Exception(message)
{
    public ExamError Error { get; } = error;
}
