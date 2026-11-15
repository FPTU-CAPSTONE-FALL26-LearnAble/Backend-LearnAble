using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public sealed class ExamScheduleBulkRepository : IExamScheduleBulkRepository
{
    private readonly LearnAbleDbContext _context;
    public ExamScheduleBulkRepository(LearnAbleDbContext context)
    {
        _context = context;
    }

    public Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken cancellationToken)
    {
        return _context.AppUsers.AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId, cancellationToken);
    }

    public async Task<AuditLog?> GetCreationAsync(
        Guid actorId,
        Guid universityId,
        Guid requestId,
        CancellationToken cancellationToken
    )
    {
        var query = _context.AuditLogs.AsNoTracking();
        if (!_context.Database.IsRelational())
        {
            // EF InMemory cannot translate PostgreSQL JsonContains. Restrict the
            // receipt by its authenticated actor/key, then explicitly check school.
            // PostgreSQL keeps the normal database-side university query filter.
            query = query.IgnoreQueryFilters();
        }

        var audit = await query.SingleOrDefaultAsync(audit => audit.ActorId == actorId && audit.EntityId == requestId && audit.EntityType == "BulkExamScheduling" && audit.Action == "CreateExamSchedulesBulk", cancellationToken);
        if (audit is not null)
        {
            using var json = System.Text.Json.JsonDocument.Parse(audit.Changes);
            if (json.RootElement.GetProperty("universityId").GetGuid() != universityId)
            {
                return null;
            }
        }

        return audit;
    }

    public async Task<BulkExamSchedulingData> GetResourcesAsync(
        List<Guid> roomIds,
        List<Guid> studentIds,
        List<Guid> lecturerIds,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        CancellationToken cancellationToken,
        Guid? excludedShiftId = null
    )
    {
        var rooms = await _context.ExamRooms.AsNoTracking().Where(room => roomIds.Contains(room.ExamRoomId)).ToListAsync(cancellationToken);
        var seats = await _context.RoomSeats.AsNoTracking().Where(seat => roomIds.Contains(seat.ExamRoomId)).OrderBy(seat => seat.RowNumber).ThenBy(seat => seat.ColumnNumber).ThenBy(seat => seat.SeatId).ToListAsync(cancellationToken);
        var students = await _context.StudentProfiles.AsNoTracking().Include(student => student.AppUser).Where(student => studentIds.Contains(student.UserId)).ToListAsync(cancellationToken);
        var lecturers = await _context.LecturerProfiles.AsNoTracking().Include(lecturer => lecturer.AppUser).Where(lecturer => lecturerIds.Contains(lecturer.UserId)).ToListAsync(cancellationToken);
        var shifts = await _context.ExamShifts.AsNoTracking().Where(shift => shift.ExamShiftId != excludedShiftId && roomIds.Contains(shift.ExamRoomId) && shift.Status != ExamShiftStatus.Cancelled && shift.StartsAt < endsAt && startsAt < shift.EndsAt).ToListAsync(cancellationToken);
        var sharedRooms = await _context.ExamSchedules.AsNoTracking().Where(s => s.ExamShiftId != excludedShiftId && s.RoomId.HasValue && roomIds.Contains(s.RoomId.Value) && s.Status != ExamScheduleStatus.Cancelled && s.ExamShift.Status != ExamShiftStatus.Cancelled && s.ExamShift.StartsAt < endsAt && startsAt < s.ExamShift.EndsAt).Select(s => new ExamShift { ExamShiftId = s.ExamShiftId, ExamRoomId = s.RoomId!.Value, StartsAt = s.ExamShift.StartsAt, EndsAt = s.ExamShift.EndsAt }).ToListAsync(cancellationToken);
        shifts.AddRange(sharedRooms.Where(s => !shifts.Any(existing => existing.ExamShiftId == s.ExamShiftId && existing.ExamRoomId == s.ExamRoomId)));
        var schedules = _context.ExamSchedules.Where(schedule => schedule.Status != ExamScheduleStatus.Cancelled && schedule.Status != ExamScheduleStatus.Closed && schedule.ExamShift.StartsAt < endsAt && startsAt < schedule.ExamShift.EndsAt);
        var scheduleIds = schedules.Select(schedule => schedule.ExamScheduleId);
        var studentReservations = await _context.ExamEnrollments.AsNoTracking().Where(enrollment => scheduleIds.Contains(enrollment.ExamScheduleId) && studentIds.Contains(enrollment.StudentId) && enrollment.Status == ExamEnrollmentStatus.Registered).ToListAsync(cancellationToken);
        var lecturerReservations = await _context.InvigilatorAssignments.AsNoTracking().Where(assignment => scheduleIds.Contains(assignment.ExamScheduleId) && lecturerIds.Contains(assignment.LecturerId) && assignment.Status == InvigilatorAssignmentStatus.Assigned).ToListAsync(cancellationToken);
        return new BulkExamSchedulingData(rooms, seats, students, lecturers, shifts, studentReservations, lecturerReservations);
    }

    public void AddCreationAudit(AuditLog audit)
    {
        _context.AuditLogs.Add(audit);
    }
}
