using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private AppUser? _invigilationWriter;

    private async Task ValidateInvigilationWriterAsync(EntityEntry entry, CancellationToken ct)
    {
        _invigilationWriter ??= await AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(user => user.UserId == _universityContext!.UserId, ct);
        var actor = _invigilationWriter;
        var availability = entry.Entity as LecturerInvigilationAvailability;
        var role = availability is null ? UserRole.Examiner : UserRole.Lecturer;
        if (actor is null || actor.Role != role || actor.Status != UserStatus.Active || actor.UniversityId != CurrentUniversityId || SystemAdministrator ||
            (availability is not null && availability.LecturerId != actor.UserId))
            throw new UniversityAccessException("Invigilation writes require the correct active owner/role in this university.");
        if (entry.Entity is InvigilationRegistrationPeriod period && entry.State == EntityState.Added && period.CreatedBy != actor.UserId)
            throw new UniversityAccessException("Period creator must be the authenticated Examiner.");
        if (entry.Entity is InvigilationRegistrationSlot slot &&
            !await InvigilationPeriods.IgnoreQueryFilters().AnyAsync(period => period.PeriodId == slot.PeriodId && period.Status == InvigilationPeriodStatus.Draft, ct))
            throw new UniversityAccessException("Slots cannot change after the period is opened.");
        if (availability is not null && entry.State == EntityState.Deleted)
        {
            var slotData = await InvigilationSlots.IgnoreQueryFilters().AsNoTracking().SingleAsync(slot => slot.SlotId == availability.SlotId, ct);
            if (await InvigilatorAssignments.IgnoreQueryFilters().AnyAsync(assignment => assignment.LecturerId == actor.UserId && assignment.Status == InvigilatorAssignmentStatus.Assigned &&
                assignment.ExamSchedule.Status != ExamScheduleStatus.Cancelled && assignment.ExamSchedule.Status != ExamScheduleStatus.Closed &&
                assignment.ExamSchedule.ExamShift.StartsAt < slotData.EndsAt && slotData.StartsAt < assignment.ExamSchedule.ExamShift.EndsAt, ct))
                throw new UniversityAccessException("Assigned invigilation time cannot be withdrawn.");
        }
    }
}
