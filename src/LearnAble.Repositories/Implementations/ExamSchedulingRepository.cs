using System.Data;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public sealed class ExamSchedulingRepository : GenericRepository<ExamSchedule>, IExamSchedulingRepository
{
    public ExamSchedulingRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public Task<ExamShiftImage?> GetStudentShiftImageAsync(Guid scheduleId, Guid studentId, Guid universityId, CancellationToken cancellationToken) =>
        Context.Set<ExamShiftImage>().AsNoTracking().Where(image => Context.ExamEnrollments.Any(enrollment =>
            enrollment.ExamScheduleId == scheduleId && enrollment.StudentId == studentId && enrollment.Status == ExamEnrollmentStatus.Registered &&
            enrollment.Student.AppUser.UniversityId == universityId && enrollment.ExamSchedule.ExamSubject.Subject.UniversityId == universityId &&
            enrollment.ExamSchedule.ExamShiftId == image.ExamShiftId &&
            (enrollment.ExamSchedule.Status == ExamScheduleStatus.Published || enrollment.ExamSchedule.Status == ExamScheduleStatus.Open ||
             enrollment.ExamSchedule.Status == ExamScheduleStatus.Closed)))
        .SingleOrDefaultAsync(cancellationToken);

    public Task<List<Guid>> GetShiftIdsWithImagesAsync(List<Guid> shiftIds, CancellationToken cancellationToken) =>
        Context.Set<ExamShiftImage>().AsNoTracking().Where(image => shiftIds.Contains(image.ExamShiftId))
            .Select(image => image.ExamShiftId).ToListAsync(cancellationToken);

    public async Task<IRepositoryTransaction?> BeginSchedulingAsync(CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }

        var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private static async Task<Page<T>> PageAsync<T>(
        IQueryable<T> query,
        int page,
        int size,
        CancellationToken cancellationToken
    )
    {
        var count = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * size).Take(size).ToListAsync(cancellationToken);
        return new Page<T>(items, count);
    }

    public Task<Page<ExamRoom>> GetRoomsAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        return PageAsync(Context.ExamRooms.AsNoTracking().OrderBy(x => x.RoomCode).ThenBy(x => x.ExamRoomId), page, pageSize, cancellationToken);
    }

    public Task<ExamRoom?> GetRoomAsync(Guid id, CancellationToken cancellationToken)
    {
        return Context.ExamRooms.SingleOrDefaultAsync(x => x.ExamRoomId == id, cancellationToken);
    }

    public Task<List<RoomSeat>> GetSeatsAsync(Guid roomId, CancellationToken cancellationToken)
    {
        return Context.RoomSeats.Where(x => x.ExamRoomId == roomId).OrderBy(x => x.RowNumber).ThenBy(x => x.ColumnNumber).ThenBy(x => x.SeatId).ToListAsync(cancellationToken);
    }

    public Task<RoomSeat?> GetSeatAsync(Guid roomId, Guid seatId, CancellationToken cancellationToken)
    {
        return Context.RoomSeats.SingleOrDefaultAsync(x => x.ExamRoomId == roomId && x.SeatId == seatId, cancellationToken);
    }

    public Task<bool> RoomCodeExistsAsync(
        Guid universityId,
        string code,
        Guid? exceptId,
        CancellationToken cancellationToken
    )
    {
        return Context.ExamRooms.AnyAsync(x => x.UniversityId == universityId && x.RoomCode == code && x.ExamRoomId != exceptId, cancellationToken);
    }

    public Task<bool> RoomHasShiftsAsync(Guid roomId, CancellationToken cancellationToken)
    {
        return Context.ExamShifts.AnyAsync(x => x.ExamRoomId == roomId, cancellationToken);
    }

    public Task<bool> SeatHasSheetsAsync(Guid seatId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.AnyAsync(x => x.SeatId == seatId, cancellationToken);
    }

    public Task<bool> RoomHasActiveSchedulesAsync(Guid roomId, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AnyAsync(x => (x.RoomId ?? x.ExamShift.ExamRoomId) == roomId && x.Status != ExamScheduleStatus.Cancelled && x.Status != ExamScheduleStatus.Closed, cancellationToken);
    }

    public Task<Page<ExamShift>> GetShiftsAsync(ExamSchedulingFilter filter, CancellationToken cancellationToken)
    {
        var query = Context.ExamShifts.Include(x => x.ExamRoom).AsNoTracking().AsQueryable();
        if (filter.RoomId.HasValue)
        {
            query = query.Where(x => x.ExamRoomId == filter.RoomId);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(x => x.EndsAt > filter.From);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(x => x.StartsAt < filter.To);
        }

        return PageAsync(query.OrderBy(x => x.StartsAt).ThenBy(x => x.ExamShiftId), filter.Page, filter.PageSize, cancellationToken);
    }

    public Task<ExamShift?> GetShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        return Context.ExamShifts.Include(x => x.ExamRoom).SingleOrDefaultAsync(x => x.ExamShiftId == id, cancellationToken);
    }

    public Task<bool> ShiftHasSchedulesAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AnyAsync(x => x.ExamShiftId == shiftId, cancellationToken);
    }

    public Task<bool> ShiftHasActiveSchedulesAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return Context.ExamSchedules.AnyAsync(x => x.ExamShiftId == shiftId && x.Status != ExamScheduleStatus.Cancelled, cancellationToken);
    }

    public Task<bool> ShiftOverlapsAsync(
        Guid roomId,
        DateTimeOffset start,
        DateTimeOffset end,
        Guid? exceptId,
        CancellationToken cancellationToken
    )
    {
        return Context.ExamShifts.AnyAsync(x => x.ExamRoomId == roomId && x.ExamShiftId != exceptId && x.Status != ExamShiftStatus.Cancelled && x.StartsAt < end && start < x.EndsAt, cancellationToken);
    }

    public Task<ExamSubject?> GetExamSubjectAsync(Guid id, CancellationToken cancellationToken)
    {
        return Context.ExamSubjects.Include(x => x.Subject).Include(x => x.Semester).SingleOrDefaultAsync(x => x.ExamSubjectId == id, cancellationToken);
    }

    public Task<bool> HasPublishedPaperAsync(Guid examSubjectId, CancellationToken cancellationToken)
    {
        return Context.ExamPapers.AnyAsync(x => x.ExamSubjectId == examSubjectId && x.Status == ExamPaperStatus.Published, cancellationToken);
    }

    private IQueryable<ExamSchedule> ScheduleQuery()
    {
        return Context.ExamSchedules.Include(e => e.Room).Include(x => x.ExamShift).ThenInclude(x => x.ExamRoom).Include(x => x.ExamSubject).ThenInclude(x => x.Subject).Include(x => x.ExamSubject).ThenInclude(x => x.Semester);
    }

    public Task<ExamSchedule?> GetScheduleAsync(Guid id, CancellationToken cancellationToken)
    {
        return ScheduleQuery().SingleOrDefaultAsync(x => x.ExamScheduleId == id, cancellationToken);
    }

    public Task<Page<ExamSchedule>> GetSchedulesAsync(ExamSchedulingFilter filter, CancellationToken cancellationToken)
    {
        var query = ScheduleQuery().AsNoTracking();
        if (filter.RoomId.HasValue)
        {
            query = query.Where(x => (x.RoomId ?? x.ExamShift.ExamRoomId) == filter.RoomId);
        }

        if (filter.ExamSubjectId.HasValue)
        {
            query = query.Where(x => x.ExamSubjectId == filter.ExamSubjectId);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(x => x.ExamShift.EndsAt > filter.From);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(x => x.ExamShift.StartsAt < filter.To);
        }

        if (filter.PublishedOnly)
        {
            query = query.Where(x => x.Status == ExamScheduleStatus.Published || x.Status == ExamScheduleStatus.Open || x.Status == ExamScheduleStatus.Closed);
        }

        if (filter.StudentId.HasValue)
        {
            query = query.Where(x => Context.ExamEnrollments.Any(entity => entity.ExamScheduleId == x.ExamScheduleId && entity.StudentId == filter.StudentId && entity.Status == ExamEnrollmentStatus.Registered));
        }

        if (filter.LecturerId.HasValue)
        {
            query = query.Where(x => Context.InvigilatorAssignments.Any(a => a.ExamScheduleId == x.ExamScheduleId && a.LecturerId == filter.LecturerId && a.Status == InvigilatorAssignmentStatus.Assigned));
        }

        return PageAsync(query.OrderBy(x => x.ExamShift.StartsAt).ThenBy(x => x.ExamScheduleId), filter.Page, filter.PageSize, cancellationToken);
    }

    public Task<List<ExamSchedule>> GetOverlappingSchedulesAsync(
        DateTimeOffset start,
        DateTimeOffset end,
        Guid? exceptId,
        CancellationToken cancellationToken
    )
    {
        return ScheduleQuery().Where(x => x.ExamScheduleId != exceptId && x.Status != ExamScheduleStatus.Cancelled && x.Status != ExamScheduleStatus.Closed && x.ExamShift.StartsAt < end && start < x.ExamShift.EndsAt).ToListAsync(cancellationToken);
    }

    public Task<List<ExamEnrollment>> GetEnrollmentsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.Include(x => x.Student).ThenInclude(x => x.AppUser).Where(x => x.ExamScheduleId == scheduleId).OrderBy(x => x.StudentId).ToListAsync(cancellationToken);
    }

    public Task<List<InvigilatorAssignment>> GetInvigilatorsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.Include(x => x.Lecturer).ThenInclude(x => x.AppUser).Where(x => x.ExamScheduleId == scheduleId).OrderBy(x => x.LecturerId).ToListAsync(cancellationToken);
    }

    public Task<List<StudentExamSheet>> GetSheetsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.Include(x => x.Seat).Include(x => x.Enrollment).Where(x => x.Enrollment.ExamScheduleId == scheduleId).OrderBy(x => x.Seat.RowNumber).ThenBy(x => x.Seat.ColumnNumber).ToListAsync(cancellationToken);
    }

    public Task<List<ExamEnrollment>> GetStudentReservationsAsync(List<Guid> scheduleIds, List<Guid> studentIds, CancellationToken cancellationToken)
    {
        return Context.ExamEnrollments.Where(x => scheduleIds.Contains(x.ExamScheduleId) && studentIds.Contains(x.StudentId) && x.Status == ExamEnrollmentStatus.Registered).ToListAsync(cancellationToken);
    }

    public Task<List<InvigilatorAssignment>> GetLecturerReservationsAsync(List<Guid> scheduleIds, List<Guid> lecturerIds, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.Where(x => scheduleIds.Contains(x.ExamScheduleId) && lecturerIds.Contains(x.LecturerId) && x.Status == InvigilatorAssignmentStatus.Assigned).ToListAsync(cancellationToken);
    }

    public Task<List<StudentProfile>> GetStudentsAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        return Context.StudentProfiles.Include(x => x.AppUser).Where(x => ids.Contains(x.UserId)).ToListAsync(cancellationToken);
    }

    public Task<List<LecturerProfile>> GetLecturersAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        return Context.LecturerProfiles.Include(x => x.AppUser).Where(x => ids.Contains(x.UserId)).ToListAsync(cancellationToken);
    }

    public Task<List<StudentExamSheet>> GetPersonalSeatsAsync(List<Guid> scheduleIds, Guid studentId, CancellationToken cancellationToken)
    {
        return Context.StudentExamSheets.AsNoTracking().Include(x => x.Seat).Include(x => x.Enrollment).Where(x => scheduleIds.Contains(x.Enrollment.ExamScheduleId) && x.Enrollment.StudentId == studentId && x.Enrollment.Status == ExamEnrollmentStatus.Registered).ToListAsync(cancellationToken);
    }

    public Task<List<InvigilatorAssignment>> GetPersonalInvigilatorsAsync(List<Guid> scheduleIds, Guid lecturerId, CancellationToken cancellationToken)
    {
        return Context.InvigilatorAssignments.AsNoTracking().Where(x => scheduleIds.Contains(x.ExamScheduleId) && x.LecturerId == lecturerId && x.Status == InvigilatorAssignmentStatus.Assigned).ToListAsync(cancellationToken);
    }

    public void AddRoom(ExamRoom room)
    {
        Context.ExamRooms.Add(room);
    }

    public void AddSeat(RoomSeat seat)
    {
        Context.RoomSeats.Add(seat);
    }

    public void AddShift(ExamShift shift)
    {
        Context.ExamShifts.Add(shift);
    }

    public void AddSchedule(ExamSchedule schedule)
    {
        Context.ExamSchedules.Add(schedule);
    }

    public void AddEnrollment(ExamEnrollment enrollment)
    {
        Context.ExamEnrollments.Add(enrollment);
    }

    public void AddInvigilator(InvigilatorAssignment assignment)
    {
        Context.InvigilatorAssignments.Add(assignment);
    }

    public void AddSheet(StudentExamSheet sheet)
    {
        Context.StudentExamSheets.Add(sheet);
    }

    public void RemoveRoom(ExamRoom room)
    {
        Context.ExamRooms.Remove(room);
    }

    public void RemoveSeat(RoomSeat seat)
    {
        Context.RoomSeats.Remove(seat);
    }

    public void RemoveShift(ExamShift shift)
    {
        Context.ExamShifts.Remove(shift);
    }

    public void RemoveSchedule(ExamSchedule schedule)
    {
        Context.ExamSchedules.Remove(schedule);
    }

    public void RemoveEnrollments(IEnumerable<ExamEnrollment> enrollments)
    {
        Context.ExamEnrollments.RemoveRange(enrollments);
    }

    public void RemoveInvigilators(IEnumerable<InvigilatorAssignment> assignments)
    {
        Context.InvigilatorAssignments.RemoveRange(assignments);
    }

    public void RemoveSheets(IEnumerable<StudentExamSheet> sheets)
    {
        Context.StudentExamSheets.RemoveRange(sheets);
    }
}
