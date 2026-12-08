using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Implementations;

public sealed class IntegrityReviewBrowser(IIntegrityReviewQueryRepository repository, IExamIntegrityRepository access,
    IUniversityAccessContext actor) : IIntegrityReviewBrowser
{
    public async Task<PagedResult<IntegrityReviewSummaryDto>> ListAsync(IntegrityReviewSearch search, CancellationToken token)
    {
        if (!actor.UserId.HasValue || !actor.UniversityId.HasValue || actor.IsSystemAdministrator ||
            (actor.Role != "Examiner" && (actor.Role != "Lecturer" || !search.ScheduleId.HasValue)))
        {
            throw new ExamIntegrityException(ExamIntegrityError.Forbidden, "INTEGRITY_FORBIDDEN", "An Examiner or assigned Lecturer is required.");
        }
        if (search.Page < 1 || search.Page > 10000 || search.PageSize < 1 || search.PageSize > 100 ||
            search.Status is not (null or "PendingReview" or "Dismissed" or "Invalidated") ||
            search.Source is not (null or "Manual" or "System") || search.ReasonCode is not (null or "APP_SIGNAL_LOST" or "CAMERA_UNAVAILABLE" or "MULTIPLE_PERSONS") ||
            search.IncidentStatus is not (null or "Ongoing" or "Recovered" or "EndedWithAttempt") ||
            search.Sort is not ("UpdatedDesc" or "FlaggedAsc" or "FlaggedDesc") || search.StudentKeyword?.Length > 200 ||
            (search.FlaggedFrom.HasValue && search.FlaggedTo.HasValue && search.FlaggedFrom > search.FlaggedTo))
        {
            throw new ExamIntegrityException(ExamIntegrityError.InvalidRequest, "INVALID_INTEGRITY_FILTER", "Invalid review filters or pagination.");
        }
        if (search.ScheduleId.HasValue)
        {
            var schedule = await access.GetScheduleAsync(search.ScheduleId.Value, token);
            if (schedule is null || schedule.ExamSubject.Subject.UniversityId != actor.UniversityId ||
                (actor.Role == "Lecturer" && !await access.IsAssignedAsync(search.ScheduleId.Value, actor.UserId.Value, token)))
            {
                throw new ExamIntegrityException(ExamIntegrityError.NotFound, "INTEGRITY_NOT_FOUND", "Exam schedule not found.");
            }
        }
        var filter = new IntegrityReviewFilter(search.Status, search.Source, search.ReasonCode, search.IncidentStatus,
            search.ScheduleId, search.ExamShiftId, search.StudentKeyword, search.FlaggedFrom?.ToUniversalTime(), search.FlaggedTo?.ToUniversalTime(), search.Page, search.PageSize, search.Sort);
        var page = await repository.ListAsync(actor.UniversityId.Value, filter, token);
        return new PagedResult<IntegrityReviewSummaryDto>
        {
            PageNumber = search.Page, PageSize = search.PageSize, TotalCount = page.TotalCount,
            Items = page.Items.Select(row => new IntegrityReviewSummaryDto(row.AttemptId, row.StudentId, row.UserCode, row.StudentName,
                row.ScheduleId, row.ExamShiftId, row.RoomName, row.AttemptStatus, row.Status, row.Revision, row.CreatedAt, row.UpdatedAt,
                row.ResolvedBy, row.ResolvedAt, row.Sources, row.ReportCount, row.LatestReason, row.LastFlaggedAt, row.OngoingIncidentCount)).ToList()
        };
    }
}
