using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Execution;
/// <summary>Normalizes infrastructure failures at the application boundary without exposing persistence types to clients.</summary>
public static class ServiceExceptionBoundary
{
    public static async Task ExecuteAsync(Func<Task> operation)
    {
        try
        {
            await operation();
        }
        catch (RepositoryException error)
        {
            var failure = error.Failure switch
            {
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.UniqueConstraint => LearnAble.BE.Services.Exceptions.ServicePersistenceFailure.UniqueConstraint,
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.ForeignKey => LearnAble.BE.Services.Exceptions.ServicePersistenceFailure.ForeignKey,
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.CheckConstraint => LearnAble.BE.Services.Exceptions.ServicePersistenceFailure.CheckConstraint,
                LearnAble.BE.Repositories.Exceptions.PersistenceFailure.Concurrency => LearnAble.BE.Services.Exceptions.ServicePersistenceFailure.Concurrency,
                _ => LearnAble.BE.Services.Exceptions.ServicePersistenceFailure.Storage
            };
            throw new ServicePersistenceException(failure);
        }
        catch (FileStorageException error)
        {
            throw new ServiceStorageException(error.Message);
        }
        catch (ExamPersistenceException error)
        {
            throw new ServiceExamPersistenceException(error.IsConcurrency, error.Message);
        }
        catch (UniversityAccessException error)
        {
            throw new ServiceUniversityAccessException(error.Message);
        }
    }
}
