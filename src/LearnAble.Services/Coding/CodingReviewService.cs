using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Coding;

public sealed record CodingSubmissionSummaryDto(Guid SubmissionId, int Sequence, bool IsRun, string LanguageCode,
    string Status, decimal? Score, string? ErrorCode, DateTimeOffset CreatedAt, long AnswerRevision);
public sealed record CodingReviewQuestionDto(Guid QuestionId, int Position, string Content, decimal MaxScore,
    decimal? RecordedScore, CodingSubmissionSummaryDto? GradedSubmission);
public sealed record CodingReviewDto(Guid AttemptId, IReadOnlyList<CodingReviewQuestionDto> Questions);
public sealed record CodingSubmissionDetailDto(CodingSubmissionSummaryDto Submission, string SourceCode, bool UsedForGrading);

public sealed class CodingReviewService(IExamResultService results, ICodingReviewRepository repository, IUniversityAccessContext access)
{
    private async Task<ExamGradingDetailDto> AuthorizeAsync(Guid attemptId, CancellationToken ct)
    {
        if (access.Role != "Examiner" || access.UserId is null || access.UniversityId is null)
            throw new ExamResultException(ExamResultError.Forbidden, "FORBIDDEN", "An Examiner account is required.");
        // Reuse the active-account and tenant checks from the grading workflow.
        var detail = await results.GetDetailAsync(attemptId, access.UserId.Value, false, ct);
        if (detail.AttemptStatus != ExamAttemptStatus.Submitted)
            throw new ExamResultException(ExamResultError.Conflict, "ATTEMPT_NOT_SUBMITTED", "Submit the exam attempt before reviewing code.");
        return detail;
    }

    private async Task AuthorizeQuestionAsync(Guid attemptId, Guid questionId, CancellationToken ct)
    {
        var detail = await AuthorizeAsync(attemptId, ct);
        if (!detail.Questions.Any(q => q.AttemptQuestionId == questionId && q.QuestionType == QuestionType.Coding))
            throw Missing();
    }

    public async Task<CodingReviewDto> ReviewAsync(Guid attemptId, CancellationToken ct)
    {
        var detail = await AuthorizeAsync(attemptId, ct);
        var questions = new List<CodingReviewQuestionDto>();
        foreach (var question in detail.Questions.Where(q => q.QuestionType == QuestionType.Coding))
        {
            // Match FinalScore: latest non-run by Sequence, regardless of processing status.
            var latest = await repository.LatestAsync(access.UniversityId!.Value, attemptId, question.AttemptQuestionId, ct);
            questions.Add(new(question.AttemptQuestionId, question.Position, question.Content, question.MaxScore,
                question.Score, latest is null ? null : Map(latest)));
        }
        return new(attemptId, questions);
    }

    public async Task<PagedResult<CodingSubmissionSummaryDto>> HistoryAsync(Guid attemptId, Guid questionId, int page, int size, CancellationToken ct)
    {
        if (page is < 1 or > 100000 || size is < 1 or > 100)
            throw new ExamResultException(ExamResultError.InvalidRequest, "INVALID_PAGE", "Use page >= 1 and pageSize 1..100.");
        await AuthorizeQuestionAsync(attemptId, questionId, ct);
        var rows = await repository.HistoryAsync(access.UniversityId!.Value, attemptId, questionId, page, size, ct);
        return new() { Items = rows.Items.Select(Map).ToList(), TotalCount = rows.TotalCount, PageNumber = page, PageSize = size };
    }

    public async Task<CodingSubmissionDetailDto> SubmissionAsync(Guid attemptId, Guid questionId, Guid submissionId, CancellationToken ct)
    {
        await AuthorizeQuestionAsync(attemptId, questionId, ct);
        var row = await repository.SubmissionAsync(access.UniversityId!.Value, attemptId, questionId, submissionId, ct) ?? throw Missing();
        var latest = await repository.LatestAsync(access.UniversityId.Value, attemptId, questionId, ct);
        return new(Map(new(row.SubmissionId, row.Sequence, row.IsRun, row.LanguageCode, row.Status.ToString(), row.Score,
            row.ErrorCode, row.CreatedAt, row.AnswerRevision)), row.SourceCode, latest?.SubmissionId == row.SubmissionId);
    }

    private static CodingSubmissionSummaryDto Map(CodingReviewSubmission row) => new(row.SubmissionId, row.Sequence,
        row.IsRun, row.LanguageCode, row.Status, row.Score, row.ErrorCode, row.CreatedAt, row.AnswerRevision);
    private static ExamResultException Missing() => new(ExamResultError.NotFound, "RESOURCE_NOT_FOUND", "Coding submission or question not found.");
}
