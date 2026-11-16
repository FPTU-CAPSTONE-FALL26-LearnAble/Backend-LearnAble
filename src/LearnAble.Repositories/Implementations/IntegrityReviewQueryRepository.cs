using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

public sealed class IntegrityReviewQueryRepository(LearnAbleDbContext context) : IIntegrityReviewQueryRepository
{
    public Task<List<ExamAttemptSignalIncident>> IncidentsAsync(Guid attemptId, CancellationToken token)
    {
        return context.Set<ExamAttemptSignalIncident>().AsNoTracking().Where(item => item.AttemptId == attemptId)
            .OrderBy(item => item.DetectedAt).ToListAsync(token);
    }

    public async Task<Page<IntegrityReviewRow>> ListAsync(Guid universityId, IntegrityReviewFilter filter, CancellationToken token)
    {
        var events = context.ExamAttemptIntegrityEvents.AsNoTracking().Where(entry => entry.EventType == ExamIntegrityEventType.Reported);
        var incidents = context.Set<ExamAttemptSignalIncident>().AsNoTracking();
        var query = context.ExamAttemptIntegrityReviews.AsNoTracking().Where(review => review.UniversityId == universityId);
        if (filter.Status is not null)
        {
            var status = Enum.Parse<ExamIntegrityStatus>(filter.Status);
            query = query.Where(review => review.Status == status);
        }
        if (filter.ScheduleId.HasValue)
        {
            query = query.Where(review => review.Attempt.Enrollment.ExamScheduleId == filter.ScheduleId);
        }
        if (filter.ExamShiftId.HasValue)
        {
            query = query.Where(review => review.Attempt.Enrollment.ExamSchedule.ExamShiftId == filter.ExamShiftId);
        }
        if (!string.IsNullOrWhiteSpace(filter.StudentKeyword))
        {
            var keyword = filter.StudentKeyword.Trim().ToLowerInvariant();
            query = query.Where(review => review.Attempt.Enrollment.Student.AppUser.UserCode.ToLower().Contains(keyword) || review.Attempt.Enrollment.Student.AppUser.FullName.ToLower().Contains(keyword));
        }
        // All report-specific predicates must match the same event.
        query = query.Where(review => events.Any(entry => entry.AttemptId == review.AttemptId &&
            (filter.Source == null || entry.Source == filter.Source) && (filter.ReasonCode == null || entry.ReasonCode == filter.ReasonCode) &&
            (!filter.FlaggedFrom.HasValue || entry.CreatedAt >= filter.FlaggedFrom) && (!filter.FlaggedTo.HasValue || entry.CreatedAt <= filter.FlaggedTo) &&
            (filter.IncidentStatus == null || incidents.Any(item => item.IntegrityEventId == entry.EventId &&
                ((filter.IncidentStatus == "Ongoing" && item.RecoveredAt == null && item.EndedAt == null) ||
                 (filter.IncidentStatus == "Recovered" && item.RecoveredAt != null) || (filter.IncidentStatus == "EndedWithAttempt" && item.EndedAt != null))))));
        var total = await query.CountAsync(token);
        var ordered = filter.Sort switch
        {
            "FlaggedAsc" => query.OrderBy(review => events.Where(entry => entry.AttemptId == review.AttemptId).Max(entry => entry.CreatedAt)),
            "FlaggedDesc" => query.OrderByDescending(review => events.Where(entry => entry.AttemptId == review.AttemptId).Max(entry => entry.CreatedAt)),
            _ => query.OrderByDescending(review => review.UpdatedAt)
        };
        var rows = await ordered.ThenBy(review => review.AttemptId).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Include(review => review.Attempt).ThenInclude(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
            .Include(review => review.Attempt).ThenInclude(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.Room)
            .Include(review => review.Attempt).ThenInclude(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.ExamSchedule).ThenInclude(schedule => schedule.ExamShift).ThenInclude(shift => shift.ExamRoom)
            .ToListAsync(token);
        var ids = rows.Select(review => review.AttemptId).ToArray();
        var reports = await events.Where(entry => ids.Contains(entry.AttemptId)).OrderByDescending(entry => entry.CreatedAt).ThenBy(entry => entry.EventId).ToListAsync(token);
        var open = await incidents.Where(item => ids.Contains(item.AttemptId) && item.RecoveredAt == null && item.EndedAt == null).Select(item => item.AttemptId).ToListAsync(token);
        return new(rows.Select(review =>
        {
            var attempt = review.Attempt;
            var schedule = attempt.Enrollment.ExamSchedule;
            var entries = reports.Where(entry => entry.AttemptId == review.AttemptId).ToList();
            return new IntegrityReviewRow(review.AttemptId, attempt.Enrollment.StudentId, attempt.Enrollment.Student.AppUser.UserCode,
                attempt.Enrollment.Student.AppUser.FullName, schedule.ExamScheduleId, schedule.ExamShiftId, schedule.EffectiveRoom.Name,
                attempt.Status.ToString(), review.Status.ToString(), review.Revision, review.CreatedAt, review.UpdatedAt, review.ResolvedBy,
                review.ResolvedAt, entries.Select(entry => entry.Source).Distinct().Order().ToArray(), entries.Count,
                entries.FirstOrDefault()?.Reason, entries.FirstOrDefault()?.CreatedAt, open.Count(id => id == review.AttemptId));
        }).ToList(), total);
    }
}
