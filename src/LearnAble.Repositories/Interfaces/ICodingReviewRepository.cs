using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public sealed record CodingReviewSubmission(Guid SubmissionId, int Sequence, bool IsRun, string LanguageCode,
    string Status, decimal? Score, string? ErrorCode, DateTimeOffset CreatedAt, long AnswerRevision);

public interface ICodingReviewRepository
{
    Task<CodingReviewSubmission?> LatestAsync(Guid universityId, Guid attemptId, Guid questionId, CancellationToken ct);
    Task<Page<CodingReviewSubmission>> HistoryAsync(Guid universityId, Guid attemptId, Guid questionId, int page, int size, CancellationToken ct);
    Task<CodingSubmission?> SubmissionAsync(Guid universityId, Guid attemptId, Guid questionId, Guid submissionId, CancellationToken ct);
}
