namespace LearnAble.BE.Services.Exceptions;

public enum InvigilationAvailabilityError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }
public sealed class InvigilationAvailabilityException(InvigilationAvailabilityError error, string code, string message) : Exception(message)
{
    public InvigilationAvailabilityError Error { get; } = error;
    public string Code { get; } = code;
}
