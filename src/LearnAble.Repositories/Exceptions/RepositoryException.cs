namespace LearnAble.BE.Repositories.Exceptions;

public enum PersistenceFailure
{
    UniqueConstraint,
    ForeignKey,
    CheckConstraint,
    Concurrency,
    Storage
}

public sealed class RepositoryException(PersistenceFailure failure, string? constraint = null, Exception? inner = null) : Exception("The database operation could not be completed.", inner)
{
    public PersistenceFailure Failure { get; } = failure;
    public string? Constraint { get; } = constraint;
}
