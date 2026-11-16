using LearnAble.BE.Repositories.Queries;
namespace LearnAble.BE.Repositories.Interfaces;

public interface IExamReportRepository
{
    Task<ExamReportData?> LoadAsync(Guid examSubjectId, Guid universityId, ExamReportScope scope,
        int maxEnrollments, int maxIncidents, CancellationToken token);
    Task AuditExportAsync(Guid actorId, Guid universityId, Guid examSubjectId, string format, string filters,
        int enrollments, int incidents, DateTimeOffset generatedAt, CancellationToken token);
}
