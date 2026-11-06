using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class InvigilationAvailabilityRepository
{
    private IQueryable<LecturerInvigilationAvailability> Registrations(Guid periodId, InvigilationFilter filter)
    {
        var query = Context.InvigilationAvailabilities.AsNoTracking().Where(choice => choice.Slot.PeriodId == periodId);
        if (filter.SlotId.HasValue) query = query.Where(choice => choice.SlotId == filter.SlotId);
        if (filter.LecturerId.HasValue) query = query.Where(choice => choice.LecturerId == filter.LecturerId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToUpperInvariant();
            query = query.Where(choice => choice.Lecturer.AppUser.FullName.ToUpper().Contains(term) || choice.Lecturer.AppUser.UserCode.ToUpper().Contains(term));
        }
        return query;
    }
    private static async Task<Page<InvigilationRegistrationRow>> Page(IQueryable<LecturerInvigilationAvailability> query, InvigilationFilter filter, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var rows = await query.OrderBy(choice => choice.SlotId).ThenBy(choice => choice.LecturerId).Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(choice => new InvigilationRegistrationRow(choice.SlotId, choice.LecturerId, choice.Lecturer.AppUser.UserCode, choice.Lecturer.AppUser.FullName,
                choice.Lecturer.AppUser.Status == UserStatus.Active && choice.Lecturer.AppUser.Role == UserRole.Lecturer,
                choice.Lecturer.DepartmentId, choice.RegisteredAt, choice.Revision)).ToListAsync(ct);
        return new(rows, count);
    }
    public Task<Page<InvigilationRegistrationRow>> GetRegistrationsAsync(Guid periodId, InvigilationFilter filter, CancellationToken ct) => Page(Registrations(periodId, filter), filter, ct);
    public Task<Page<InvigilationRegistrationRow>> GetCandidatesAsync(Guid slotId, DateTimeOffset startsAt, DateTimeOffset endsAt, InvigilationFilter filter, CancellationToken ct)
    {
        var query = Context.InvigilationAvailabilities.AsNoTracking().Where(choice => choice.SlotId == slotId &&
            choice.Lecturer.AppUser.Status == UserStatus.Active && choice.Lecturer.AppUser.Role == UserRole.Lecturer &&
            !Context.InvigilatorAssignments.Any(assignment => assignment.LecturerId == choice.LecturerId && assignment.Status == InvigilatorAssignmentStatus.Assigned &&
                assignment.ExamSchedule.Status != ExamScheduleStatus.Cancelled && assignment.ExamSchedule.Status != ExamScheduleStatus.Closed &&
                assignment.ExamSchedule.ExamShift.StartsAt < endsAt && startsAt < assignment.ExamSchedule.ExamShift.EndsAt));
        if (filter.LecturerId.HasValue) query = query.Where(choice => choice.LecturerId == filter.LecturerId);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToUpperInvariant();
            query = query.Where(choice => choice.Lecturer.AppUser.FullName.ToUpper().Contains(term) || choice.Lecturer.AppUser.UserCode.ToUpper().Contains(term));
        }
        return Page(query, filter, ct);
    }
}
