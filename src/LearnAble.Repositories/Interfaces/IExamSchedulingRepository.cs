using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;
public interface IExamSchedulingRepository : IGenericRepository<ExamSchedule>
{
    Task<IRepositoryTransaction?> BeginSchedulingAsync(CancellationToken cancellationToken);
    Task<Page<ExamRoom>> GetRoomsAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<ExamRoom?> GetRoomAsync(Guid id, CancellationToken cancellationToken);
    Task<List<RoomSeat>> GetSeatsAsync(Guid roomId, CancellationToken cancellationToken);
    Task<RoomSeat?> GetSeatAsync(Guid roomId, Guid seatId, CancellationToken cancellationToken);
    Task<bool> RoomCodeExistsAsync(Guid universityId, string code, Guid? exceptId, CancellationToken cancellationToken);
    Task<bool> RoomHasShiftsAsync(Guid roomId, CancellationToken cancellationToken);
    Task<bool> SeatHasSheetsAsync(Guid seatId, CancellationToken cancellationToken);
    Task<bool> RoomHasActiveSchedulesAsync(Guid roomId, CancellationToken cancellationToken);
    Task<Page<ExamShift>> GetShiftsAsync(ExamSchedulingFilter filter, CancellationToken cancellationToken);
    Task<ExamShift?> GetShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> ShiftHasSchedulesAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<bool> ShiftHasActiveSchedulesAsync(Guid shiftId, CancellationToken cancellationToken);
    Task<bool> ShiftOverlapsAsync(Guid roomId, DateTimeOffset start, DateTimeOffset end, Guid? exceptId, CancellationToken cancellationToken);
    Task<ExamSubject?> GetExamSubjectAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> HasPublishedPaperAsync(Guid examSubjectId, CancellationToken cancellationToken);
    Task<ExamSchedule?> GetScheduleAsync(Guid id, CancellationToken cancellationToken);
    Task<Page<ExamSchedule>> GetSchedulesAsync(ExamSchedulingFilter filter, CancellationToken cancellationToken);
    Task<List<ExamSchedule>> GetOverlappingSchedulesAsync(DateTimeOffset start, DateTimeOffset end, Guid? exceptId, CancellationToken cancellationToken);
    Task<List<ExamEnrollment>> GetEnrollmentsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<InvigilatorAssignment>> GetInvigilatorsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<StudentExamSheet>> GetSheetsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<ExamEnrollment>> GetStudentReservationsAsync(List<Guid> scheduleIds, List<Guid> studentIds, CancellationToken cancellationToken);
    Task<List<InvigilatorAssignment>> GetLecturerReservationsAsync(List<Guid> scheduleIds, List<Guid> lecturerIds, CancellationToken cancellationToken);
    Task<List<StudentProfile>> GetStudentsAsync(List<Guid> ids, CancellationToken cancellationToken);
    Task<List<LecturerProfile>> GetLecturersAsync(List<Guid> ids, CancellationToken cancellationToken);
    Task<List<StudentExamSheet>> GetPersonalSeatsAsync(List<Guid> scheduleIds, Guid studentId, CancellationToken cancellationToken);
    Task<List<InvigilatorAssignment>> GetPersonalInvigilatorsAsync(List<Guid> scheduleIds, Guid lecturerId, CancellationToken cancellationToken);
    void AddRoom(ExamRoom room);
    void AddSeat(RoomSeat seat);
    void AddShift(ExamShift shift);
    void AddSchedule(ExamSchedule schedule);
    void AddEnrollment(ExamEnrollment enrollment);
    void AddInvigilator(InvigilatorAssignment assignment);
    void AddSheet(StudentExamSheet sheet);
    void RemoveRoom(ExamRoom room);
    void RemoveSeat(RoomSeat seat);
    void RemoveShift(ExamShift shift);
    void RemoveSchedule(ExamSchedule schedule);
    void RemoveEnrollments(IEnumerable<ExamEnrollment> enrollments);
    void RemoveInvigilators(IEnumerable<InvigilatorAssignment> assignments);
    void RemoveSheets(IEnumerable<StudentExamSheet> sheets);
}
