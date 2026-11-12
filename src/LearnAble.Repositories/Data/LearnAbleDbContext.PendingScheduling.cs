using LearnAble.BE.Repositories.Entities;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories;
public partial class LearnAbleDbContext
{
    private Dictionary<Guid, ExamShift> _pendingShifts = new();
    private Dictionary<Guid, ExamSchedule> _pendingSchedules = new();
    private Dictionary<Guid, ExamEnrollment> _pendingEnrollments = new();
    private void PreparePendingSchedulingParents()
    {
        // Only Added parents may use this path. Persisted/modified parents still resolve
        // from the database, and every added parent receives its own full scope check.
        _pendingShifts = ChangeTracker.Entries<ExamShift>().Where(entry => entry.State == EntityState.Added).ToDictionary(entry => entry.Entity.ExamShiftId, entry => entry.Entity);
        _pendingSchedules = ChangeTracker.Entries<ExamSchedule>().Where(entry => entry.State == EntityState.Added).ToDictionary(entry => entry.Entity.ExamScheduleId, entry => entry.Entity);
        _pendingEnrollments = ChangeTracker.Entries<ExamEnrollment>().Where(entry => entry.State == EntityState.Added).ToDictionary(entry => entry.Entity.EnrollmentId, entry => entry.Entity);
    }

    private Task<Guid> ShiftUniversityAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return _pendingShifts.TryGetValue(shiftId, out var shift) ? UniversityOfAsync<ExamRoom>(shift.ExamRoomId, room => room.UniversityId, cancellationToken) : UniversityOfAsync<ExamShift>(shiftId, shift => shift.ExamRoom.UniversityId, cancellationToken);
    }

    private Task<Guid> ScheduleUniversityAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return _pendingSchedules.TryGetValue(scheduleId, out var schedule) ? UniversityOfAsync<ExamSubject>(schedule.ExamSubjectId, exam => exam.Subject.UniversityId, cancellationToken) : UniversityOfAsync<ExamSchedule>(scheduleId, schedule => schedule.ExamSubject.Subject.UniversityId, cancellationToken);
    }

    private Task<Guid> EnrollmentUniversityAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        return _pendingEnrollments.TryGetValue(enrollmentId, out var enrollment) ? ScheduleUniversityAsync(enrollment.ExamScheduleId, cancellationToken) : UniversityOfAsync<ExamEnrollment>(enrollmentId, enrollment => enrollment.ExamSchedule.ExamSubject.Subject.UniversityId, cancellationToken);
    }

    private async Task<Guid> EnrollmentRoomAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        if (!_pendingEnrollments.TryGetValue(enrollmentId, out var enrollment))
        {
            return await ExamEnrollments.IgnoreQueryFilters().Where(enrollment => enrollment.EnrollmentId == enrollmentId).Select(enrollment => (enrollment.ExamSchedule.RoomId ?? enrollment.ExamSchedule.ExamShift.ExamRoomId)).SingleOrDefaultAsync(cancellationToken);
        }

        if (!_pendingSchedules.TryGetValue(enrollment.ExamScheduleId, out var schedule))
        {
            return await ExamSchedules.IgnoreQueryFilters().Where(schedule => schedule.ExamScheduleId == enrollment.ExamScheduleId).Select(schedule => (schedule.RoomId ?? schedule.ExamShift.ExamRoomId)).SingleOrDefaultAsync(cancellationToken);
        }

        if (schedule.RoomId.HasValue)
        {
            return schedule.RoomId.Value;
        }

        return _pendingShifts.TryGetValue(schedule.ExamShiftId, out var shift) ? shift.ExamRoomId : await ExamShifts.IgnoreQueryFilters().Where(shift => shift.ExamShiftId == schedule.ExamShiftId).Select(shift => shift.ExamRoomId).SingleOrDefaultAsync(cancellationToken);
    }
}
