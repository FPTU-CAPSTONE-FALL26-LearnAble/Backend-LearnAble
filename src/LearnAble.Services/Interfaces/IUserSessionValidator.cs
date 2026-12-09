namespace LearnAble.BE.Services.Interfaces;

public interface IUserSessionValidator
{
    Task<bool?> ValidateAsync(Guid userId, Guid? universityId, string? role, long securityVersion, Guid? sessionId = null);
    Task<bool> IsCurrentAsync(Guid userId, Guid? universityId, string? role);
}
