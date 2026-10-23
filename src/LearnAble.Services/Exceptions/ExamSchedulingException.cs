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

    public ExamSchedulingException(ExamSchedulingError error, string message) : base(message)
    {
        Error = error;
    }
}
