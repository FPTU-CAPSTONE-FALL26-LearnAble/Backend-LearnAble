namespace LearnAble.BE.Services.Interfaces;

public interface IUserSessionValidator
{
    Task<bool> IsCurrentAsync(Guid userId, Guid universityId, string? role, bool isSuperAdmin);
}
