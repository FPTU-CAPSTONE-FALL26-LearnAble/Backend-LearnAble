namespace LearnAble.BE.Services.Interfaces;
public interface IUniversityAccessContext
{
    Guid? UniversityId { get; }
    Guid? UserId => null;
    string? Role => null;
    long? SecurityVersion => null;

    bool IsSystemAdministrator { get; }
}
