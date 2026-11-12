using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Tenancy;
public sealed class RepositoryUniversityContext(IUniversityAccessContext access) : IUniversityContext
{
    public bool EnforceQuestionOwnership => true;
    public string? Role => access.Role;
    public long? SecurityVersion => access.SecurityVersion;
    public Guid? UserId => access.UserId;
    public Guid? UniversityId => access.UniversityId;
    public bool IsSystemAdministrator => access.IsSystemAdministrator;
}
