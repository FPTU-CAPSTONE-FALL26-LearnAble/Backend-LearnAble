namespace LearnAble.BE.Services.Exceptions;

public enum UserShortcutError
{
    InvalidRequest,
    Forbidden,
    NotFound,
    Conflict,
    PreconditionRequired,
    PreconditionFailed
}

public sealed class UserShortcutException : Exception
{
    public UserShortcutError Error { get; }
    public string Code { get; }

    public UserShortcutException(UserShortcutError error, string code, string message) : base(message)
    {
        Error = error;
        Code = code;
    }
}
