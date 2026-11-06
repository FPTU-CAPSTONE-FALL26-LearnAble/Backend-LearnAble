namespace LearnAble.BE.Services.Exceptions;

public enum NotificationError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }
public sealed class NotificationException(NotificationError error, string code, string message) : Exception(message)
{
    public NotificationError Error { get; } = error;
    public string Code { get; } = code;
}
