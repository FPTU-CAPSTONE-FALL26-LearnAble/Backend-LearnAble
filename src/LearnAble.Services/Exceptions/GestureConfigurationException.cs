namespace LearnAble.BE.Services.Exceptions;

public enum GestureConfigurationError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }

public sealed class GestureConfigurationException(GestureConfigurationError error, string code, string message) : Exception(message)
{
    public GestureConfigurationError Error { get; } = error;
    public string Code { get; } = code;
}
