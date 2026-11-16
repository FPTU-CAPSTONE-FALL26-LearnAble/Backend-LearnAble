namespace LearnAble.BE.Services.Exceptions;

public enum LocalTtsError { InvalidRequest, NotFound, Forbidden, Conflict, Unauthenticated, RateLimited }
public sealed class LocalTtsException(LocalTtsError error, string message) : Exception(message)
{
    public LocalTtsError Error { get; } = error;
}
