namespace LearnAble.BE.Services.Exceptions;

public enum ProctoringError
{
    InvalidRequest,
    NotFound,
    Forbidden,
    Conflict,
    Gone,
    Unavailable
}

public sealed class ProctoringException(ProctoringError error, string code, string message) : Exception(message)
{
    public ProctoringError Error { get; } = error;
    public string Code { get; } = code;
}
