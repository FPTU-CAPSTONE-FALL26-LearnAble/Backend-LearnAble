using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
public static class ExamRoomOperationModelMapper
{
    public static ExamAbsenceRequest ToServiceDto(this ExamAbsenceRequestModel model)
    {
        return new ExamAbsenceRequest(model.OperationId, model.Note);
    }

    public static ExamRoomStudentQueryParameters ToServiceDto(this ExamRoomStudentQueryRequestModel model)
    {
        return new ExamRoomStudentQueryParameters(model.PageNumber, model.PageSize, model.Search, model.AttendanceStatus);
    }

    public static ExamAttendanceResponseModel ToResponseModel(this ExamAttendanceDto dto)
    {
        return new ExamAttendanceResponseModel(
            dto.EnrollmentId,
            dto.StudentId,
            dto.SeatId,
            dto.SeatCode,
            dto.AttendanceStatus,
            dto.CheckedInAt,
            dto.CheckedInBy,
            dto.CheckedOutAt,
            dto.CheckedOutBy,
            dto.AbsentAt,
            dto.AbsentBy,
            dto.AbsenceRecordedAutomatically,
            dto.AttendanceRevision,
            dto.Replayed,
            LearnAble.BE.API.Models.Common.ETagHelper.Create(dto.EnrollmentId, dto.AttendanceRevision)
        );
    }

    public static ExamRoomStudentResponseModel ToResponseModel(this ExamRoomStudentDto dto)
    {
        return new ExamRoomStudentResponseModel(
            dto.EnrollmentId,
            dto.StudentId,
            dto.StudentCode,
            dto.StudentName,
            dto.SeatId,
            dto.SeatCode,
            dto.AttendanceStatus,
            dto.CheckedInAt,
            dto.CheckedInBy,
            dto.CheckedOutAt,
            dto.CheckedOutBy,
            dto.AttemptProgress,
            dto.AttemptId,
            dto.AbsentAt,
            dto.AbsentBy,
            dto.AbsenceRecordedAutomatically,
            dto.AttendanceRevision,
            LearnAble.BE.API.Models.Common.ETagHelper.Create(dto.EnrollmentId, dto.AttendanceRevision), dto.HasPhoto
        );
    }

    public static ExamSeatMapItemResponseModel ToResponseModel(this ExamSeatMapItemDto dto)
    {
        return new ExamSeatMapItemResponseModel(dto.SeatId, dto.SeatCode, dto.RowNumber, dto.ColumnNumber, dto.IsAvailable, dto.HasComputer, dto.HasCamera, dto.Student?.ToResponseModel());
    }

    public static ExamSeatMapResponseModel ToResponseModel(this ExamSeatMapDto dto)
    {
        return new ExamSeatMapResponseModel(
            dto.ExamScheduleId,
            dto.ExamShiftId,
            dto.ExamRoomId,
            dto.RoomName,
            dto.ScheduleStatus,
            dto.StartsAt,
            dto.EndsAt,
            dto.Seats.Select(x => x.ToResponseModel()).ToList()
        );
    }

    public static ExamRoomCloseResponseModel ToResponseModel(this ExamRoomCloseDto dto)
    {
        return new(dto.ExamScheduleId, dto.Status, dto.ClosedAt);
    }

    public static ExamRoomOpenResponseModel ToResponseModel(this ExamRoomOpenDto dto)
    {
        return new ExamRoomOpenResponseModel(dto.ExamScheduleId, dto.Status, dto.OpenedAt, dto.OpenedBy, dto.ExamPaperId);
    }

    public static ExamEntryStatusResponseModel ToResponseModel(this ExamEntryStatusDto dto)
    {
        return new ExamEntryStatusResponseModel(
            dto.ExamScheduleId,
            dto.EnrollmentId,
            dto.State,
            dto.CanEnterWaitingRoom,
            dto.CanStartExam,
            dto.ScheduleStatus,
            dto.AttendanceStatus,
            dto.OpenedAt,
            dto.AttemptId,
            dto.ServerTime,
            dto.MessageCode,
            dto.AnnouncementText
        );
    }
}
