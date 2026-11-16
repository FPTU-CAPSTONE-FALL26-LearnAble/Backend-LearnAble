using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamIntegrityModelMapper
{
    public static ReportExamIntegrityRequest ToServiceDto(this ReportExamIntegrityRequestModel model)
    {
        return new(model.OperationId, model.ReportKind, model.Reason, model.AttemptOffsetMs);
    }

    public static ResolveExamIntegrityRequest ToServiceDto(this ResolveExamIntegrityRequestModel model)
    {
        return new(model.OperationId, model.Decision, model.Reason);
    }

    public static ExamIntegrityReviewResponseModel ToResponseModel(this ExamIntegrityReviewDto dto)
    {
        return new(dto.AttemptId, dto.ScheduleId, dto.Status, dto.Revision, dto.CreatedAt, dto.UpdatedAt,
            dto.ResolvedAt, dto.ResolvedBy, dto.DecisionReason, dto.Events.ToSchedulingResponse(entry =>
                new ExamIntegrityEventResponseModel(entry.EventId, entry.ActorId, entry.OperationId, entry.EventType,
                    entry.ReportKind, entry.Reason, entry.AttemptOffsetMs, entry.CreatedAt, entry.Source, entry.ReasonCode, entry.ActorName, entry.ActorRole)), dto.SignalIncidents?.Select(item => new SignalIncidentResponseModel(
                        item.IncidentId, item.LastSeenAt, item.DetectedAt, item.RecoveredAt, item.EndedAt, item.Status, item.DurationMs, item.IntegrityEventId, item.FromOffsetMs, item.ToOffsetMs)).ToList());
    }

    public static ExamIntegrityListItemResponseModel ToResponseModel(this ExamIntegrityListItemDto dto)
    {
        return new(dto.AttemptId, dto.StudentId, dto.UserCode, dto.StudentName, dto.Status, dto.Revision,
            dto.UpdatedAt, dto.ResolvedAt, dto.ResolvedBy);
    }
}
