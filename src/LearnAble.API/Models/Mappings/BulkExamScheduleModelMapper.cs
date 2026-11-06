using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class BulkExamScheduleModelMapper
{
    public static BulkExamScheduleRequest ToServiceDto(this BulkExamScheduleRequestModel model)
    {
        return new BulkExamScheduleRequest(model.RequestId, model.ExamSubjectId, model.Name,
            model.StartsAt, model.EndsAt, model.EntryOpensAt, model.EntryClosesAt, model.RoomIds,
            model.Students.Select(student => new ExamEnrollmentSelection(student.StudentId, student.ExtraTimeMinutes, student.AccommodationNotes)).ToList(),
            model.LecturerIds, model.InvigilatorsPerRoom, model.InvigilationSlotId);
    }

    public static BulkExamSchedulePlanResponseModel ToResponseModel(this BulkExamSchedulePlanDto dto)
    {
        return new BulkExamSchedulePlanResponseModel(dto.RequestId, dto.IsValid, dto.PlanHash,
            dto.Rooms.Select(room => new BulkScheduleRoomPlanResponseModel(room.RoomId, room.RoomCode, room.RoomName, room.Capacity,
                room.Students.Select(student => new BulkScheduleStudentResponseModel(student.StudentId, student.StudentName, student.SeatId,
                    student.SeatCode, student.RowNumber, student.ColumnNumber, student.ExtraTimeMinutes, student.AccommodationNotes)).ToList(),
                room.Invigilators.Select(lecturer => new BulkScheduleInvigilatorResponseModel(lecturer.LecturerId, lecturer.LecturerName, lecturer.IsChief)).ToList())).ToList(),
            dto.UnusedRoomIds, dto.UnusedLecturerIds,
            dto.Issues.Select(issue => new BulkScheduleIssueResponseModel(issue.Code, issue.ResourceType, issue.ResourceId, issue.ConflictingScheduleId, issue.Message)).ToList());
    }

    public static BulkExamScheduleCreatedResponseModel ToResponseModel(this BulkExamScheduleCreatedDto dto)
    {
        return new BulkExamScheduleCreatedResponseModel(dto.RequestId, dto.PlanHash, dto.CreatedAt,
            dto.Schedules.Select(schedule => new BulkCreatedScheduleResponseModel(schedule.RoomId, schedule.ExamShiftId,
                schedule.ExamScheduleId, schedule.StudentCount, schedule.InvigilatorCount)).ToList());
    }
}
