namespace LearnAble.BE.Services.Exceptions;

public enum ExamTimeExtensionError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }
public sealed class ExamTimeExtensionException(ExamTimeExtensionError error, string code, string message) : Exception(message)
{
    public ExamTimeExtensionError Error { get; } = error;
    public string Code { get; } = code;
}
