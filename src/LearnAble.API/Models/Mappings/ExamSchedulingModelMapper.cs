using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.API.Models.Common;

namespace LearnAble.BE.API.Models.Mappings;
public static class ExamSchedulingModelMapper
{
    public static ExamRoomRequest ToServiceDto(this ExamRoomRequestModel model)
    {
        return new(model.UniversityId, model.RoomCode, model.Name, model.Building, model.Floor, model.IsActive);
    }

    public static RoomSeatRequest ToServiceDto(this RoomSeatRequestModel model)
    {
        return new(model.SeatCode, model.RowNumber, model.ColumnNumber, model.IsAvailable, model.HasComputer, model.HasCamera, model.Notes);
    }

    public static ExamShiftRequest ToServiceDto(this ExamShiftRequestModel model)
    {
        return new(model.ExamRoomId, model.Name, model.StartsAt, model.EndsAt);
    }

    public static ExamScheduleRequest ToServiceDto(this ExamScheduleRequestModel model)
    {
        return new(model.ExamSubjectId, model.ExamShiftId, model.EntryOpensAt, model.EntryClosesAt);
    }

    public static ExamEnrollmentSelection ToServiceDto(this ExamEnrollmentSelectionModel model)
    {
        return new(model.StudentId, model.ExtraTimeMinutes, model.AccommodationNotes);
    }

    public static AddExamEnrollmentsRequest ToServiceDto(this AddExamEnrollmentsRequestModel model)
    {
        return new(model.Students?.Select(x => x.ToServiceDto()).ToList()!);
    }

    public static UpdateExamEnrollmentRequest ToServiceDto(this UpdateExamEnrollmentRequestModel model)
    {
        return new(model.ExtraTimeMinutes, model.AccommodationNotes);
    }

    public static InvigilatorSelection ToServiceDto(this InvigilatorSelectionModel model)
    {
        return new(model.LecturerId, model.AssignmentRole);
    }

    public static SetInvigilatorsRequest ToServiceDto(this SetInvigilatorsRequestModel model)
    {
        return new(model.Invigilators?.Select(x => x.ToServiceDto()).ToList()!);
    }

    public static ExamConflictCheckRequest ToServiceDto(this ExamConflictCheckRequestModel model)
    {
        return new(model.ExamShiftId, model.StudentIds, model.LecturerIds, model.ExcludeScheduleId);
    }

    public static ExamSchedulingQuery ToServiceDto(this ExamSchedulingQueryRequestModel model)
    {
        return new(model.Page, model.PageSize, model.From, model.To, model.RoomId, model.ExamSubjectId);
    }

    public static ExamRoomResponseModel ToResponseModel(this ExamRoomDto dto)
    {
        return new(dto.ExamRoomId, dto.UniversityId, dto.RoomCode, dto.Name, dto.Building, dto.Floor, dto.IsActive);
    }

    public static RoomSeatResponseModel ToResponseModel(this RoomSeatDto dto)
    {
        return new(dto.SeatId, dto.ExamRoomId, dto.SeatCode, dto.RowNumber, dto.ColumnNumber, dto.IsAvailable, dto.HasComputer, dto.HasCamera, dto.Notes);
    }

    public static ExamShiftResponseModel ToResponseModel(this ExamShiftDto dto)
    {
        return new(dto.ExamShiftId, dto.ExamRoomId, dto.RoomName, dto.Name, dto.StartsAt, dto.EndsAt, dto.Status);
    }

    public static ExamScheduleResponseModel ToResponseModel(this ExamScheduleDto dto)
    {
        return new(
            dto.ExamScheduleId,
            dto.ExamSubjectId,
            dto.ExamName,
            dto.ExamShiftId,
            dto.ExamRoomId,
            dto.RoomName,
            dto.StartsAt,
            dto.EndsAt,
            dto.EntryOpensAt,
            dto.EntryClosesAt,
            dto.OpenedAt,
            dto.OpenedBy,
            dto.ClosedAt,
            dto.Status,
            dto.InvigilationSlotId
        );
    }

    public static ExamEnrollmentResponseModel ToResponseModel(this ExamEnrollmentDto dto)
    {
        return new(dto.EnrollmentId, dto.ExamScheduleId, dto.StudentId, dto.StudentName, dto.ExtraTimeMinutes, dto.AccommodationNotes, dto.RegisteredAt, dto.Status);
    }

    public static InvigilatorAssignmentResponseModel ToResponseModel(this InvigilatorAssignmentDto dto)
    {
        return new(dto.AssignmentId, dto.ExamScheduleId, dto.LecturerId, dto.LecturerName, dto.AssignmentRole, dto.AssignedAt, dto.Status);
    }

    public static ExamSeatAssignmentResponseModel ToResponseModel(this ExamSeatAssignmentDto dto)
    {
        return new(dto.StudentExamSheetId, dto.EnrollmentId, dto.StudentId, dto.SeatId, dto.SeatCode, dto.RowNumber, dto.ColumnNumber, dto.AttendanceStatus);
    }

    public static ExamConflictResponseModel ToResponseModel(this ExamConflictDto dto)
    {
        return new(dto.Type, dto.ResourceId, dto.ExamScheduleId, dto.StartsAt, dto.EndsAt);
    }

    public static ExamScheduleValidationResponseModel ToResponseModel(this ExamScheduleValidationDto dto)
    {
        return new(dto.IsValid, dto.Errors);
    }

    public static MyExamScheduleResponseModel ToResponseModel(this MyExamScheduleDto dto)
    {
        return new(dto.Schedule.ToResponseModel(), dto.SeatCode, dto.InvigilatorRole, dto.HasShiftImage);
    }

    public static PagedResponseModel<TResponse> ToSchedulingResponse<TDto, TResponse>(this PagedResult<TDto> page, Func<TDto, TResponse> map)
    {
        return new()
        {
            Items = page.Items.Select(map).ToList(),
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
            TotalPages = page.TotalPages,
            HasPreviousPage = page.HasPreviousPage,
            HasNextPage = page.HasNextPage
        };
    }
}
