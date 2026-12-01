using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class CodingReviewRepository(LearnAbleDbContext database) : ICodingReviewRepository
{
    private IQueryable<CodingSubmission> Query(Guid universityId, Guid attemptId, Guid questionId) =>
        database.Set<CodingSubmission>().AsNoTracking().Where(job => job.UniversityId == universityId &&
            job.ExamAttemptId == attemptId && job.QuestionId == questionId);

    private static IQueryable<CodingReviewSubmission> Summary(IQueryable<CodingSubmission> query) => query
        .Select(job => new CodingReviewSubmission(job.SubmissionId, job.Sequence, job.IsRun, job.LanguageCode,
            job.Status.ToString(), job.Score, job.ErrorCode, job.CreatedAt, job.AnswerRevision));

    public Task<CodingReviewSubmission?> LatestAsync(Guid universityId, Guid attemptId, Guid questionId, CancellationToken ct) =>
        Summary(Query(universityId, attemptId, questionId).Where(job => !job.IsRun).OrderByDescending(job => job.Sequence))
            .FirstOrDefaultAsync(ct);

    public async Task<Page<CodingReviewSubmission>> HistoryAsync(Guid universityId, Guid attemptId, Guid questionId, int page, int size, CancellationToken ct)
    {
        var query = Query(universityId, attemptId, questionId);
        var total = await query.CountAsync(ct);
        var items = await Summary(query.OrderByDescending(job => job.CreatedAt).ThenByDescending(job => job.SubmissionId))
            .Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new Page<CodingReviewSubmission>(items, total);
    }

    public Task<CodingSubmission?> SubmissionAsync(Guid universityId, Guid attemptId, Guid questionId, Guid submissionId, CancellationToken ct) =>
        Query(universityId, attemptId, questionId).SingleOrDefaultAsync(job => job.SubmissionId == submissionId, ct);
}
