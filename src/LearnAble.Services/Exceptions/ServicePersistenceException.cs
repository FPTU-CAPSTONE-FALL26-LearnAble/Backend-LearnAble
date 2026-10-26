namespace LearnAble.BE.Services.Exceptions;
public enum ServicePersistenceFailure
{
    UniqueConstraint,
    ForeignKey,
    CheckConstraint,
    Concurrency,
    Storage
}

public sealed class ServicePersistenceException(ServicePersistenceFailure failure) : Exception("The database operation could not be completed.")
{
    public ServicePersistenceFailure Failure { get; } = failure;
}

public sealed class ServiceStorageException(string message) : Exception(message);
public sealed class ServiceUniversityAccessException(string message) : Exception(message);
public sealed class ServiceExamPersistenceException(bool concurrency, string message) : Exception(message)
{
    public bool IsConcurrency { get; } = concurrency;
}
