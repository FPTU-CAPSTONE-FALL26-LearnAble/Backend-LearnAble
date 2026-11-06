namespace LearnAble.BE.Repositories.Tenancy;

/// <summary>Request scope. A missing university never grants access.</summary>
public interface IUniversityContext
{
    Guid? UniversityId { get; }
    Guid? UserId => null;
    bool IsSystemAdministrator { get; }
}

public sealed class UniversityAccessException : Exception
{
    public UniversityAccessException(string message) : base(message) { }
}
