namespace LearnAble.BE.Services.Interfaces;

public interface IJwtService
{
    string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid? universityId);
    string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid? universityId, long securityVersion, bool mustChangePassword);
    string GenerateRefreshToken();
    string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid? universityId, long securityVersion, bool mustChangePassword, Guid? sessionId);
}
