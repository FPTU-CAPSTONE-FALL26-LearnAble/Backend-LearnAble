namespace LearnAble.BE.Services.Exceptions;
public enum AccountImportErrorKind { InvalidRequest, Forbidden, NotFound, Conflict, PreconditionFailed, Expired }
public sealed class AccountImportException(AccountImportErrorKind kind, string code, string message) : Exception(message)
{
    public AccountImportErrorKind Kind { get; } = kind;
    public string Code { get; } = code;
}
