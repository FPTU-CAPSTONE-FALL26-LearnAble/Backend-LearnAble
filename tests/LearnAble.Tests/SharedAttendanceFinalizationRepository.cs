using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Tests;
internal sealed class SharedAttendanceFinalizationRepository : ExamRoomOperationRepository, IExamAttendanceFinalizationRepository
{
    private readonly LearnAbleDbContext _database;
    public SharedAttendanceFinalizationRepository(LearnAbleDbContext database) : base(database)
    {
        _database = database;
    }

    public Task<List<Guid>> GetDueScheduleIdsAsync(DateTimeOffset now, int take, CancellationToken cancellationToken)
    {
        return _database.ExamSchedules.Where(schedule => schedule.AttendancePolicyVersion == 1 && schedule.AttendanceFinalizedAt == null && (schedule.ExamShift.EndsAt <= now || (schedule.Status == ExamScheduleStatus.Closed && schedule.ClosedAt <= now))).Select(schedule => schedule.ExamScheduleId).Take(take).ToListAsync(cancellationToken);
    }

    public Task<List<StudentExamSheet>> GetRegisteredSheetsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return _database.StudentExamSheets.Include(sheet => sheet.Enrollment).Where(sheet => sheet.Enrollment.ExamScheduleId == scheduleId && sheet.Enrollment.Status == ExamEnrollmentStatus.Registered).ToListAsync(cancellationToken);
    }

    public Task<bool> HasMissingSheetsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return _database.ExamEnrollments.AnyAsync(enrollment => enrollment.ExamScheduleId == scheduleId && enrollment.Status == ExamEnrollmentStatus.Registered && !_database.StudentExamSheets.Any(sheet => sheet.EnrollmentId == enrollment.EnrollmentId), cancellationToken);
    }
}
