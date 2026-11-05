namespace LearnAble.BE.Services.Interfaces;
public interface IUniversityAccessContext
{
    Guid? UniversityId { get; }

    bool IsSystemAdministrator { get; }
}
