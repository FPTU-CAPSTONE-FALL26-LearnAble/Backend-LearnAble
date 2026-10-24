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

    public ExamRoomOperationException(ExamRoomOperationError error, string message) : base(message)
    {
        Error = error;
    }
}
