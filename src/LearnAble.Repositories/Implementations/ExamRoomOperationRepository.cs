using System.Data;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public partial class ExamRoomOperationRepository : GenericRepository<StudentExamSheet>, IExamRoomOperationRepository
{
    public ExamRoomOperationRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public Task<bool> HasActiveAttemptsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.ExamAttempts.AnyAsync(attempt => attempt.Enrollment.ExamScheduleId == scheduleId && attempt.Status == ExamAttemptStatus.Active, cancellationToken);
    }

    public async Task<IRepositoryTransaction?> BeginOperationAsync(CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }

        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            foreach (var entry in Context.ChangeTracker.Entries<ExamSchedule>())
            {
                await entry.ReloadAsync(cancellationToken);
            }
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<ExamSchedule?> GetScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.Include(e => e.Room).Include(x => x.ExamShift).ThenInclude(x => x.ExamRoom).Include(x => x.ExamSubject).ThenInclude(x => x.Subject).SingleOrDefaultAsync(x => x.ExamScheduleId == scheduleId, cancellationToken);
    }

    public Task<InvigilatorAssignment?> GetAssignmentAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.Include(x => x.Lecturer).ThenInclude(x => x.AppUser).SingleOrDefaultAsync(x => x.ExamScheduleId == scheduleId && x.LecturerId == lecturerId && x.Status == InvigilatorAssignmentStatus.Assigned, cancellationToken);
    }

    public async Task<Page<ExamRoomStudentData>> GetStudentsAsync(Guid scheduleId, ExamRoomStudentFilter filter, CancellationToken cancellationToken)
    {
        var query = Context.ExamEnrollments.AsNoTracking().Include(x => x.Student).ThenInclude(x => x.AppUser).Include(x => x.Student).ThenInclude(x => x.AppUser).ThenInclude(x => x.Photo).Where(x => x.ExamScheduleId == scheduleId && x.Status == ExamEnrollmentStatus.Registered);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToUpperInvariant();
            query = query.Where(x => x.Student.AppUser.UserCode.ToUpper().Contains(term) || x.Student.AppUser.FullName.ToUpper().Contains(term));
        }

        if (filter.AttendanceStatus.HasValue)
        {
            var status = filter.AttendanceStatus.Value;
            query = query.Where(x => Context.StudentExamSheets.Any(s => s.EnrollmentId == x.EnrollmentId && s.AttendanceStatus == status) || (status == ExamAttendanceStatus.NotCheckedIn && !Context.StudentExamSheets.Any(s => s.EnrollmentId == x.EnrollmentId)));
        }

        var total = await query.CountAsync(cancellationToken);
        var students = await query.OrderBy(x => x.Student.AppUser.UserCode).ThenBy(x => x.EnrollmentId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(cancellationToken);
        var enrollmentIds = students.Select(x => x.EnrollmentId).ToList();
        var sheets = await Context.StudentExamSheets.AsNoTracking().Include(x => x.Seat).Where(x => enrollmentIds.Contains(x.EnrollmentId)).ToDictionaryAsync(x => x.EnrollmentId, cancellationToken);
        return new Page<ExamRoomStudentData>(students.Select(x => new ExamRoomStudentData(x, sheets.GetValueOrDefault(x.EnrollmentId))).ToList(), total);
    }

    public Task<ExamEnrollment?> GetEnrollmentAsync(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.Include(x => x.Student).ThenInclude(x => x.AppUser).Include(x => x.Student).ThenInclude(x => x.AppUser).ThenInclude(x => x.Photo).SingleOrDefaultAsync(x => x.ExamScheduleId == scheduleId && x.EnrollmentId == enrollmentId, cancellationToken);
    }

    public Task<ExamEnrollment?> GetOwnEnrollmentAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.Include(x => x.Student).ThenInclude(x => x.AppUser).Include(x => x.Student).ThenInclude(x => x.AppUser).ThenInclude(x => x.Photo).SingleOrDefaultAsync(x => x.ExamScheduleId == scheduleId && x.StudentId == studentId, cancellationToken);
    }

    public Task<StudentExamSheet?> GetSheetAsync(Guid enrollmentId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.Include(x => x.Seat).SingleOrDefaultAsync(x => x.EnrollmentId == enrollmentId, cancellationToken);
    }

    public Task<bool> HasUnclosedSchedulesAsync(Guid shiftId, Guid excludedScheduleId, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AnyAsync(schedule => schedule.ExamShiftId == shiftId && schedule.ExamScheduleId != excludedScheduleId && schedule.Status != ExamScheduleStatus.Closed && schedule.Status != ExamScheduleStatus.Cancelled, cancellationToken);
    }

    public Task<ExamPaper?> GetPaperAsync(Guid paperId, CancellationToken cancellationToken)
    {
        return Context.ExamPapers.AsNoTracking().Include(x => x.Questions).SingleOrDefaultAsync(x => x.ExamPaperId == paperId, cancellationToken);
    }

    public Task<List<RoomSeat>> GetRoomSeatsAsync(Guid roomId, CancellationToken cancellationToken)
    {
        return Context.RoomSeats.AsNoTracking().Where(x => x.ExamRoomId == roomId).OrderBy(x => x.RowNumber).ThenBy(x => x.ColumnNumber).ThenBy(x => x.SeatId).ToListAsync(cancellationToken);
    }

    public Task<List<StudentExamSheet>> GetActiveSheetsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.AsNoTracking().Include(x => x.Enrollment).ThenInclude(x => x.Student).ThenInclude(x => x.AppUser).Include(x => x.Enrollment).ThenInclude(x => x.Student).ThenInclude(x => x.AppUser).ThenInclude(x => x.Photo).Where(x => x.Enrollment.ExamScheduleId == scheduleId && x.Enrollment.Status == ExamEnrollmentStatus.Registered).OrderBy(x => x.SeatId).ToListAsync(cancellationToken);
    }

    public void AddAudit(AuditLog audit)
    {
        Context.AuditLogs.Add(audit);
    }
}
