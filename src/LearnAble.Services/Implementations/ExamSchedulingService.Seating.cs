using LearnAble.BE.Services.Exams;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService
{
    public async Task<List<ExamSeatAssignmentDto>> GetSeatingAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
        return (await _repository.GetSheetsAsync(scheduleId, cancellationToken)).Select(MapSheet).ToList();
    }

    public Task<List<ExamSeatAssignmentDto>> AllocateSeatsAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var schedule = Found(await _repository.GetScheduleAsync(scheduleId, cancellationToken));
            EnsureDraft(schedule);
            Require(
                schedule.ExamShift.ExamRoom.IsActive && schedule.ExamShift.Status == ExamShiftStatus.Planned,
                "Room or shift is unavailable.",
                ExamSchedulingError.Conflict
            );
            var enrollments = (await _repository.GetEnrollmentsAsync(scheduleId, cancellationToken)).Where(x => x.Status == ExamEnrollmentStatus.Registered).OrderBy(x => x.Student.AppUser.UserCode).ThenBy(x => x.StudentId).ToList();
            Require(enrollments.Count != 0, "Enroll students before allocating seats.");
            var sheets = await _repository.GetSheetsAsync(scheduleId, cancellationToken);
            var existingEnrollmentIds = sheets.Select(x => x.EnrollmentId).ToHashSet();
            var occupiedSeatIds = sheets.Select(x => x.SeatId).ToHashSet();
            var requiresCamera = ExamCameraPolicy.RequiresCameraSeat(schedule.ExamSubject.CameraRequired, schedule.ExamSubject.CameraUnavailablePolicy);
            var seats = (await _repository.GetSeatsAsync(schedule.ExamShift.ExamRoomId, cancellationToken)).Where(x => x.IsAvailable && x.HasComputer && (!requiresCamera || x.HasCamera) && !occupiedSeatIds.Contains(x.SeatId)).ToList();
            var missing = enrollments.Where(x => !existingEnrollmentIds.Contains(x.EnrollmentId)).ToList();
            Require(seats.Count >= missing.Count, "Not enough available seats with the required computer/camera. No seats were assigned.", ExamSchedulingError.Conflict);
            Require(
                sheets.All(x => x.Seat.ExamRoomId == schedule.ExamShift.ExamRoomId && x.Seat.IsAvailable && x.Seat.HasComputer && (!requiresCamera || x.Seat.HasCamera)),
                "An existing assignment is invalid.",
                ExamSchedulingError.Conflict
            );
            // Stable row/column order from the repository; preserve previously assigned seats.
            for (var index = 0; index < missing.Count; index++)
            {
                var sheet = new StudentExamSheet
                {
                    EnrollmentId = missing[index].EnrollmentId,
                    Enrollment = missing[index],
                    SeatId = seats[index].SeatId,
                    Seat = seats[index]
                };
                _repository.AddSheet(sheet);
                sheets.Add(sheet);
            }

            return sheets.OrderBy(x => x.Seat.RowNumber).ThenBy(x => x.Seat.ColumnNumber).Select(MapSheet).ToList();
        },
            cancellationToken
        );
    }
}
