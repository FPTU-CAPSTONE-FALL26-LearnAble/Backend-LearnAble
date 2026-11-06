using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private async Task ValidateScheduleAvailabilityLinkAsync(ExamSchedule schedule, CancellationToken ct)
    {
        if (!schedule.InvigilationSlotId.HasValue) return;
        var slot = await InvigilationSlots.IgnoreQueryFilters().AsNoTracking().Include(slot => slot.Period)
            .SingleOrDefaultAsync(slot => slot.SlotId == schedule.InvigilationSlotId, ct);
        var exam = await ExamSubjects.IgnoreQueryFilters().AsNoTracking().Where(exam => exam.ExamSubjectId == schedule.ExamSubjectId)
            .Select(exam => new { exam.SemesterId, exam.Subject.UniversityId }).SingleOrDefaultAsync(ct);
        var shift = _pendingShifts.GetValueOrDefault(schedule.ExamShiftId) ??
            await ExamShifts.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(shift => shift.ExamShiftId == schedule.ExamShiftId, ct);
        if (slot is null || exam is null || shift is null || slot.Period.UniversityId != exam.UniversityId || slot.Period.SemesterId != exam.SemesterId ||
            shift.StartsAt < slot.StartsAt || shift.EndsAt > slot.EndsAt)
            throw new UniversityAccessException("Linked availability must cover the schedule's school, semester and whole shift.");
    }
    private async Task ValidateInvigilatorAvailabilityLinkAsync(InvigilatorAssignment assignment, CancellationToken ct)
    {
        if (assignment.Status != InvigilatorAssignmentStatus.Assigned) return;
        var slotId = _pendingSchedules.TryGetValue(assignment.ExamScheduleId, out var pending) ? pending.InvigilationSlotId :
            await ExamSchedules.IgnoreQueryFilters().AsNoTracking().Where(schedule => schedule.ExamScheduleId == assignment.ExamScheduleId)
                .Select(schedule => schedule.InvigilationSlotId).SingleOrDefaultAsync(ct);
        if (slotId.HasValue && !await InvigilationAvailabilities.IgnoreQueryFilters().AnyAsync(choice => choice.SlotId == slotId && choice.LecturerId == assignment.LecturerId, ct))
            throw new UniversityAccessException("Assigned Lecturer must have registered for the linked availability slot.");
    }
}
