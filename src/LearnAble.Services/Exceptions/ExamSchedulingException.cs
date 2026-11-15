namespace LearnAble.BE.Services.Exceptions;
public enum ExamSchedulingError
{
    InvalidRequest,
    NotFound,
    Conflict
}

public sealed class ExamSchedulingException : Exception
{
    public ExamSchedulingError Error { get; }
    public string? Code { get; }

    public ExamSchedulingException(ExamSchedulingError error, string message, string? code = null) : base(message)
    {
        Error = error;
        Code = code;
    }
}
