using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamSchedulingService
{
    Task<AttemptPlaybackDto> GetMyShiftImageAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<PagedResult<ExamRoomDto>> GetRoomsAsync(ExamSchedulingQuery query, CancellationToken cancellationToken);
    Task<ExamRoomDto> GetRoomAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamRoomDto> CreateRoomAsync(ExamRoomRequest request, CancellationToken cancellationToken);
    Task<ExamRoomDto> UpdateRoomAsync(Guid id, ExamRoomRequest request, CancellationToken cancellationToken);
    Task DeleteRoomAsync(Guid id, CancellationToken cancellationToken);
    Task<List<RoomSeatDto>> GetSeatsAsync(Guid roomId, CancellationToken cancellationToken);
    Task<RoomSeatDto> CreateSeatAsync(Guid roomId, RoomSeatRequest request, CancellationToken cancellationToken);
    Task<RoomSeatDto> UpdateSeatAsync(Guid roomId, Guid seatId, RoomSeatRequest request, CancellationToken cancellationToken);
    Task DeleteSeatAsync(Guid roomId, Guid seatId, CancellationToken cancellationToken);
    Task<PagedResult<ExamShiftDto>> GetShiftsAsync(ExamSchedulingQuery query, CancellationToken cancellationToken);
    Task<ExamShiftDto> GetShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamShiftDto> CreateShiftAsync(ExamShiftRequest request, CancellationToken cancellationToken);
    Task<ExamShiftDto> UpdateShiftAsync(Guid id, ExamShiftRequest request, CancellationToken cancellationToken);
    Task DeleteShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamShiftDto> CancelShiftAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<ExamScheduleDto>> GetSchedulesAsync(ExamSchedulingQuery query, CancellationToken cancellationToken);
    Task<ExamScheduleDto> GetScheduleAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamScheduleDto> CreateScheduleAsync(ExamScheduleRequest request, CancellationToken cancellationToken);
    Task<ExamScheduleDto> UpdateScheduleAsync(Guid id, ExamScheduleRequest request, CancellationToken cancellationToken);
    Task DeleteScheduleAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamScheduleDto> PublishScheduleAsync(Guid id, CancellationToken cancellationToken);
    Task<ExamScheduleDto> CancelScheduleAsync(Guid id, CancellationToken cancellationToken);
    Task<List<ExamEnrollmentDto>> GetEnrollmentsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<ExamEnrollmentDto>> AddEnrollmentsAsync(Guid scheduleId, AddExamEnrollmentsRequest request, CancellationToken cancellationToken);
    Task<ExamEnrollmentDto> UpdateEnrollmentAsync(Guid scheduleId, Guid enrollmentId, UpdateExamEnrollmentRequest request, CancellationToken cancellationToken);
    Task CancelEnrollmentAsync(Guid scheduleId, Guid enrollmentId, CancellationToken cancellationToken);
    Task<List<InvigilatorAssignmentDto>> GetInvigilatorsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<InvigilatorAssignmentDto>> SetInvigilatorsAsync(Guid scheduleId, SetInvigilatorsRequest request, CancellationToken cancellationToken);
    Task<List<ExamSeatAssignmentDto>> GetSeatingAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<ExamSeatAssignmentDto>> AllocateSeatsAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<List<ExamConflictDto>> CheckConflictsAsync(ExamConflictCheckRequest request, CancellationToken cancellationToken);
    Task<ExamScheduleValidationDto> ValidateScheduleAsync(Guid scheduleId, CancellationToken cancellationToken);
    Task<PagedResult<MyExamScheduleDto>> GetMySchedulesAsync(Guid userId, UserRole role, ExamSchedulingQuery query, CancellationToken cancellationToken);
}
