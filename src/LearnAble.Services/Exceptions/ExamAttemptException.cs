namespace LearnAble.BE.Services.Exceptions;
public enum ExamAttemptError
{
    InvalidRequest,
    NotFound,
    Forbidden,
    Conflict
}

/// <summary>Known exam-attempt outcome with a stable client code (e.g. ANSWER_REVISION_CONFLICT) and a safe message.</summary>
public sealed class ExamAttemptException : Exception
{
    public ExamAttemptError Error { get; }
    public string Code { get; }

    public ExamAttemptException(ExamAttemptError error, string code, string message) : base(message)
    {
        Error = error;
        Code = code;
    }
}
