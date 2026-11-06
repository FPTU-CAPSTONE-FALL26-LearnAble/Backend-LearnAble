namespace LearnAble.BE.Services.Interfaces;
public interface IUniversityAccessContext
{
    Guid? UniversityId { get; }
    Guid? UserId => null;

    bool IsSystemAdministrator { get; }
}
