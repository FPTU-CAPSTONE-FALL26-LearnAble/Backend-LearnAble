namespace LearnAble.BE.Services.Exceptions;
public enum UniversityContactError { InvalidRequest, NotFound, Forbidden, PreconditionRequired, PreconditionFailed }
public sealed class UniversityContactException(UniversityContactError error, string code, string message) : Exception(message)
{
    public UniversityContactError Error { get; } = error;
    public string Code { get; } = code;
}
