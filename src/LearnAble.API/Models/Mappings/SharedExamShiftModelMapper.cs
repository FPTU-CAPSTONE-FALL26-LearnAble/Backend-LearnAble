using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
public static class SharedExamShiftModelMapper
{
    public static SharedExamShiftRequest ToServiceDto(this SharedExamShiftRequestModel r) => new(
            r.ExamSubjectId,
            r.Name,
            r.StartsAt,
            r.EndsAt,
            r.EntryOpensAt,
            r.EntryClosesAt,
            r.RoomIds
        );
    public static SharedExamShiftResponseModel ToResponseModel(this SharedExamShiftDto s) => new(
            s.ShiftId,
            s.Name,
            s.StartsAt,
            s.EndsAt,
            s.PublishedAt,
            s.OpenedAt,
            s.Status,
            ETagHelper.Create(s.ShiftId, s.Revision),
            s.ScheduleIds,
            s.ExamSubjectId,
            s.HasImage ? $"/api/v1/exam-shifts/{s.ShiftId:D}/image" : null
        );
    public static SharedShiftRoomPreviewResponseModel ToResponseModel(this SharedShiftRoomPreviewDto r) => new(
            r.RoomId,
            r.Name,
            r.AvailableComputerSeats,
            r.AvailableCameraSeats
        );
    public static ShiftPaperSelectionResponseModel ToResponseModel(this ShiftPaperSelectionDto s) => new(
            s.SelectionId,
            s.ShiftId,
            s.VersionId,
            s.OperationId,
            s.SelectedAt,
            s.ReleasedAt,
            s.ConsumedAt
        );
}
