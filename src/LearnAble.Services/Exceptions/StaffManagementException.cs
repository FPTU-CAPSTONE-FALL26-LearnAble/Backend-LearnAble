namespace LearnAble.BE.Services.Exceptions;

public enum StaffManagementError { InvalidRequest, NotFound, Forbidden, Conflict, PreconditionRequired, PreconditionFailed }
public sealed class StaffManagementException(StaffManagementError error, string code, string message) : Exception(message)
{
    public StaffManagementError Error { get; } = error;
    public string Code { get; } = code;
}
