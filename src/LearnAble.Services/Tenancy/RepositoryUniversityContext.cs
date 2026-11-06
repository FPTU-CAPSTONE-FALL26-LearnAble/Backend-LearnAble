using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Tenancy;
public sealed class RepositoryUniversityContext(IUniversityAccessContext access) : IUniversityContext
{
    public Guid? UserId => access.UserId;
    public Guid? UniversityId => access.UniversityId;
    public bool IsSystemAdministrator => access.IsSystemAdministrator;
}
