namespace LearnAble.BE.Services.Exceptions;
public enum ExamRoomOperationError
{
    InvalidRequest,
    NotFound,
    Forbidden,
    Conflict,
    AttemptStatusUnavailable
}

public sealed class ExamRoomOperationException : Exception
{
    public ExamRoomOperationError Error { get; }
    public string? Code { get; }

    public ExamRoomOperationException(ExamRoomOperationError error, string message, string? code = null) : base(message)
    {
        Error = error;
        Code = code;
    }
}
