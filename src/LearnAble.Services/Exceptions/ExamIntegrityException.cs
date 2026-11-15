namespace LearnAble.BE.Services.Exceptions;

public enum ExamIntegrityError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }
public sealed class ExamIntegrityException(ExamIntegrityError error, string code, string message) : Exception(message)
{
    public ExamIntegrityError Error { get; } = error;
    public string Code { get; } = code;
}
