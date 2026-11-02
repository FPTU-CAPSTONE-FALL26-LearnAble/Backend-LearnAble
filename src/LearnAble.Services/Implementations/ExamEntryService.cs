using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public sealed class ExamEntryService : IExamEntryService
{
    private readonly IExamRoomOperationRepository _repository;
    private readonly IExamAttemptStatusReader _attempts;
    private readonly TimeProvider _time;
    public ExamEntryService(IExamRoomOperationRepository repository, IExamAttemptStatusReader attempts, TimeProvider time)
    {
        _repository = repository;
        _attempts = attempts;
        _time = time;
    }

    public async Task<ExamEntryStatusDto> GetEntryStatusAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken)
    {
        var schedule = await _repository.GetScheduleAsync(scheduleId, cancellationToken) ?? throw new ExamRoomOperationException(ExamRoomOperationError.NotFound, "Exam schedule not found.");
        var enrollment = await _repository.GetOwnEnrollmentAsync(scheduleId, studentId, cancellationToken) ?? throw new ExamRoomOperationException(ExamRoomOperationError.NotFound, "Your exam enrollment was not found.");
        var sheet = await _repository.GetSheetAsync(enrollment.EnrollmentId, cancellationToken);
        var now = _time.GetUtcNow();
        var attendance = sheet?.AttendanceStatus ?? ExamAttendanceStatus.NotCheckedIn;
        ExamEntryStatusDto Result(ExamEntryState state, bool waiting, bool start, string code, string text, Guid? attemptId = null)
        {
            return new ExamEntryStatusDto(
                scheduleId,
                enrollment.EnrollmentId,
                state,
                waiting,
                start,
                LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status),
                LearnAble.BE.Services.Mappings.EnumMapping.ToContract(attendance),
                schedule.OpenedAt,
                attemptId,
                now,
                code,
                text
            );
        }

        if (enrollment.Status != ExamEnrollmentStatus.Registered || enrollment.Student.AppUser.Role != UserRole.Student || enrollment.Student.AppUser.Status != UserStatus.Active || enrollment.Student.EnrollmentStatus != EnrollmentStatus.Studying || schedule.Status is ExamScheduleStatus.Draft or ExamScheduleStatus.Cancelled or ExamScheduleStatus.Closed || schedule.ExamShift.Status != ExamShiftStatus.Planned || !schedule.ExamShift.ExamRoom.IsActive)
        {
            return Result(ExamEntryState.Unavailable, false, false, "EXAM_UNAVAILABLE", "Ca thi hiện không khả dụng.");
        }

        if (attendance == ExamAttendanceStatus.CheckedOut)
        {
            return Result(ExamEntryState.CheckedOut, false, false, "EXAM_CHECKED_OUT", "Bạn đã hoàn tất thủ tục rời phòng thi.");
        }

        if (sheet is null || attendance != ExamAttendanceStatus.Present || !sheet.CheckedInAt.HasValue || !sheet.CheckedInBy.HasValue)
        {
            return Result(ExamEntryState.NotCheckedIn, false, false, "EXAM_CHECK_IN_REQUIRED", "Bạn chưa được điểm danh. Vui lòng liên hệ giảng viên coi thi.");
        }

        if (sheet.Seat.ExamRoomId != schedule.ExamShift.ExamRoomId || !sheet.Seat.IsAvailable)
        {
            return Result(ExamEntryState.Unavailable, false, false, "EXAM_SEAT_UNAVAILABLE", "Chỗ ngồi của bạn hiện không khả dụng. Vui lòng liên hệ giảng viên coi thi.");
        }

        if (schedule.Status == ExamScheduleStatus.Published)
        {
            if (now >= schedule.EntryClosesAt || now >= schedule.ExamShift.EndsAt)
            {
                return Result(ExamEntryState.Unavailable, false, false, "EXAM_ENTRY_CLOSED", "Đã hết thời gian cho phép vào thi.");
            }

            return Result(ExamEntryState.WaitingForOpen, true, false, "EXAM_WAITING_FOR_OPEN", "Bạn đã được điểm danh. Vui lòng chờ giảng viên mở đề.");
        }

        // Read server-owned attempt state before enforcing the NEW-entry cutoff:
        // an existing attempt must still be resumable after entry_closes_at.
        var statuses = await _attempts.GetStatusesAsync(new[] { enrollment.EnrollmentId }, cancellationToken);
        if (!statuses.TryGetValue(enrollment.EnrollmentId, out var attempt) || attempt.EnrollmentId != enrollment.EnrollmentId || !Enum.IsDefined(attempt.Progress) || attempt.Progress == ExamAttemptProgress.Unknown)
        {
            throw new ExamRoomOperationException(ExamRoomOperationError.AttemptStatusUnavailable, "Attempt status integration is unavailable. Entry cannot safely be determined.");
        }

        if (attempt.Progress == ExamAttemptProgress.InProgress)
        {
            return Result(ExamEntryState.InProgress, false, false, "EXAM_IN_PROGRESS", "Bạn có bài thi đang làm. Đang khôi phục phiên thi.", attempt.AttemptId);
        }

        if (attempt.Progress == ExamAttemptProgress.Submitted)
        {
            return Result(ExamEntryState.Submitted, false, false, "EXAM_SUBMITTED", "Bạn đã nộp bài. Vui lòng chờ giảng viên xác nhận rời phòng.", attempt.AttemptId);
        }

        if (now < schedule.EntryOpensAt || now < schedule.ExamShift.StartsAt || now >= schedule.EntryClosesAt || now >= schedule.ExamShift.EndsAt)
        {
            return Result(ExamEntryState.Unavailable, false, false, "EXAM_ENTRY_CLOSED", "Hiện không trong thời gian cho phép bắt đầu bài thi.");
        }

        if (!schedule.OpenedAt.HasValue || !schedule.OpenedBy.HasValue || !schedule.ExamPaperId.HasValue)
        {
            return Result(ExamEntryState.Unavailable, false, false, "EXAM_OPEN_STATE_INVALID", "Trạng thái mở phòng thi chưa hợp lệ. Vui lòng liên hệ giảng viên.");
        }

        return Result(ExamEntryState.ReadyToStart, true, true, "EXAM_READY_TO_START", "Phòng thi đã mở. Bạn có thể bắt đầu làm bài.");
    }
}
