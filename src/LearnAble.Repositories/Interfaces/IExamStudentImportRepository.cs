using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamStudentImportRepository
{
    Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken cancellationToken);
    Task<ExamStudentImportContext?> GetExamAsync(Guid examSubjectId, CancellationToken cancellationToken);
    Task<List<ExamStudentImportAccount>> FindAccountsAsync(IReadOnlyList<string> normalizedCodes, CancellationToken cancellationToken);
}
