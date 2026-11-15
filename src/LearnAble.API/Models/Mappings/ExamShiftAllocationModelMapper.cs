using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamShiftAllocationModelMapper
{
    public static ExamShiftAllocationRequest ToServiceDto(this ExamShiftAllocationRequestModel model)
    {
        return new(model.RequestId, model.Students.Select(student => new ExamEnrollmentSelection(
            student.StudentId, student.ExtraTimeMinutes, student.AccommodationNotes)).ToList(), model.LecturerIds, model.InvigilatorsPerRoom);
    }

    private static ExamShiftRoomAllocationResponseModel MapRoom(ExamShiftRoomAllocationDto room)
    {
        var allocation = room.Allocation;
        return new(room.ScheduleId, new BulkScheduleRoomPlanResponseModel(allocation.RoomId, allocation.RoomCode, allocation.RoomName, allocation.Capacity,
            allocation.Students.Select(student => new BulkScheduleStudentResponseModel(student.StudentId, student.StudentName, student.SeatId,
                student.SeatCode, student.RowNumber, student.ColumnNumber, student.ExtraTimeMinutes, student.AccommodationNotes)).ToList(),
            allocation.Invigilators.Select(lecturer => new BulkScheduleInvigilatorResponseModel(lecturer.LecturerId, lecturer.LecturerName, lecturer.IsChief)).ToList()));
    }

    public static ExamShiftAllocationPlanResponseModel ToResponseModel(this ExamShiftAllocationPlanDto dto)
    {
        return new(dto.ShiftId, dto.RequestId, dto.Revision, ETagHelper.Create(dto.ShiftId, dto.Revision), dto.IsValid, dto.PlanHash,
            dto.Rooms.Select(MapRoom).ToList(), dto.UnusedLecturerIds,
            dto.Issues.Select(issue => new BulkScheduleIssueResponseModel(issue.Code, issue.ResourceType, issue.ResourceId, issue.ConflictingScheduleId, issue.Message)).ToList());
    }

    public static ExamShiftAllocationAppliedResponseModel ToResponseModel(this ExamShiftAllocationAppliedDto dto)
    {
        return new(dto.ShiftId, dto.RequestId, dto.Revision, ETagHelper.Create(dto.ShiftId, dto.Revision), dto.PlanHash,
            dto.AppliedAt, dto.Rooms.Select(MapRoom).ToList());
    }

    public static PagedResponseModel<ExamInvigilatorCandidateResponseModel> ToResponseModel(this PagedResult<ExamInvigilatorCandidateDto> dto)
    {
        return new PagedResponseModel<ExamInvigilatorCandidateResponseModel>
        {
            Items = dto.Items.Select(candidate => new ExamInvigilatorCandidateResponseModel(candidate.LecturerId, candidate.UserCode, candidate.FullName, candidate.DepartmentId)).ToList(),
            PageNumber = dto.PageNumber,
            PageSize = dto.PageSize,
            TotalCount = dto.TotalCount,
            TotalPages = dto.TotalPages,
            HasPreviousPage = dto.HasPreviousPage,
            HasNextPage = dto.HasNextPage
        };
    }

    private static ExamInvigilatorImportIssueResponseModel MapIssue(ExamInvigilatorImportIssueDto issue)
    {
        return new(issue.RowNumber, issue.Column, issue.Code, issue.Message);
    }

    public static ExamInvigilatorImportValidationResponseModel ToResponseModel(this ExamInvigilatorImportValidationDto dto)
    {
        return new(dto.ShiftId, dto.FileSha256, dto.TotalRows, dto.ValidRows, dto.InvalidRows, dto.CanContinue,
            dto.Rows.Select(row => new ExamInvigilatorImportRowResponseModel(row.RowNumber, row.LecturerCode, row.LecturerId,
                row.FullName, row.IsValid, row.Errors.Select(MapIssue).ToList())).ToList(), dto.Errors.Select(MapIssue).ToList());
    }
}
