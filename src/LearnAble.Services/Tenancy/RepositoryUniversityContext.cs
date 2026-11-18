using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Tenancy;
public sealed class RepositoryUniversityContext : IUniversityContext
{
    private readonly IUniversityAccessContext _access;
    public RepositoryUniversityContext(IUniversityAccessContext access)
    {
        _access = access;
    }

    internal CodingWorkerUniversity? WorkerUniversity { get; set; }

    public bool EnforceQuestionOwnership => true;
    public string? Role => _access.Role;
    public long? SecurityVersion => _access.SecurityVersion;
    public Guid? UserId => _access.UserId;
    public Guid? UniversityId => _access.UniversityId ?? WorkerUniversity?.UniversityId;
    public bool IsSystemAdministrator => _access.IsSystemAdministrator;
}
