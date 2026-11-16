using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;

public static class IntegrityReviewBrowserMapper
{
    public static IntegrityReviewSearch ToServiceDto(this IntegrityReviewSearchRequestModel model, Guid? scheduleId = null)
    {
        return new(model.Status, model.Source, model.ReasonCode, model.IncidentStatus, scheduleId ?? model.ScheduleId,
            model.ExamShiftId, model.StudentKeyword, model.FlaggedFrom, model.FlaggedTo, model.Page, model.PageSize, model.Sort);
    }
    public static IntegrityReviewSummaryResponseModel ToResponseModel(this IntegrityReviewSummaryDto row)
    {
        return new(row.AttemptId, row.StudentId, row.UserCode, row.StudentName, row.ScheduleId, row.ExamShiftId,
            row.RoomName, row.AttemptStatus, row.Status, row.Revision, row.CreatedAt, row.UpdatedAt, row.ResolvedBy,
            row.ResolvedAt, row.Sources, row.ReportCount, row.LatestReason, row.LastFlaggedAt, row.OngoingIncidentCount);
    }
}
