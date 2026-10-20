namespace LearnAble.BE.Services.Interfaces;

public interface IJwtService
{
    string GenerateAccessToken(Guid userId, string fullName, string email, string role, Guid universityId, bool isSuperAdmin);
    string GenerateRefreshToken();
}
