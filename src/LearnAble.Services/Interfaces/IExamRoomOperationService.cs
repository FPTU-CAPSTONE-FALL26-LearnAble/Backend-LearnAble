using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamRoomOperationService
{
    Task<PagedResult<ExamRoomStudentDto>> GetStudentsAsync(Guid scheduleId, Guid lecturerId, ExamRoomStudentQueryParameters query, CancellationToken cancellationToken);
    Task<ExamSeatMapDto> GetSeatMapAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken);
    Task<ExamAttendanceDto> CheckInAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, CancellationToken cancellationToken);
    Task<ExamAttendanceDto> UndoCheckInAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, CancellationToken cancellationToken);
    Task<ExamAttendanceDto> CheckOutAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, CancellationToken cancellationToken);
    Task<ExamAttendanceDto> MarkAbsentAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, uint expectedRevision, ExamAbsenceRequest request, CancellationToken cancellationToken);
    Task<ExamAttendanceDto> UndoAbsenceAsync(Guid scheduleId, Guid enrollmentId, Guid lecturerId, uint expectedRevision, ExamAbsenceRequest request, CancellationToken cancellationToken);
    Task<ExamRoomCloseDto> CloseAsync(Guid scheduleId, Guid lecturerId, CancellationToken cancellationToken);
    Task<ExamRoomOpenDto> OpenAsync(Guid scheduleId, Guid lecturerId, Guid? examPaperId, CancellationToken cancellationToken);
}
