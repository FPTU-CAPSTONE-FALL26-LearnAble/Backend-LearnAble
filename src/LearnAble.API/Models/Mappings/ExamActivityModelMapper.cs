using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamActivityModelMapper
{
    public static CreateActivitySessionRequest ToServiceDto(this CreateActivitySessionRequestModel model)
    {
        return new(model.ClientSessionId, model.ClientStartedAt, model.SchemaVersion);
    }

    public static ActivityBatchRequest ToServiceDto(this ActivityBatchRequestModel model)
    {
        return new(model.SessionId, model.Events.Select(item => new ActivityEventRequest(item.ClientEventId, item.SequenceNumber,
            item.EventType, item.OccurredAt, item.ClientElapsedMs, item.Metadata)).ToList());
    }

    public static ActivityQuery ToServiceDto(this ActivityQueryRequestModel model)
    {
        return new(model.EventType, model.SessionId, model.FromOffsetMs, model.ToOffsetMs, model.AsOfReceivedAt, model.Page, model.PageSize);
    }

    public static ActivityPolicyResponseModel ToResponseModel(this ActivityPolicyDto dto)
    {
        return new(dto.Enabled, dto.PolicyVersion, dto.RetentionDays, dto.ConsentAccepted, dto.UploadGraceSeconds,
            dto.MaxBatchSize, dto.MaxMetadataBytes, dto.FlushIntervalSeconds, dto.FlushJitterSeconds, dto.EventTypes);
    }

    public static ActivityConsentResponseModel ToResponseModel(this ActivityConsentDto dto)
    {
        return new(dto.ScheduleId, dto.ConsentAt, dto.PolicyVersion);
    }

    public static ActivitySessionResponseModel ToResponseModel(this ActivitySessionDto dto)
    {
        return new(dto.SessionId, dto.AttemptId, dto.ClientSessionId, dto.SchemaVersion, dto.ServerTime, dto.ClientStartedAt,
            dto.TimelineAnchorAt, dto.TimeBasis, dto.ExpiresAt, dto.UploadDeadlineAt);
    }

    public static ActivityBatchResponseModel ToResponseModel(this ActivityBatchDto dto)
    {
        return new(dto.AcceptedEventIds, dto.DuplicateEventIds, dto.ServerTime);
    }

    public static ActivityPageResponseModel ToResponseModel(this ActivityPageDto dto)
    {
        return new(dto.Events.ToSchedulingResponse(item => new ActivityEventResponseModel(item.ActivityId, item.SessionId,
            item.ClientEventId, item.SequenceNumber, item.EventType, item.OccurredAt, item.ReceivedAt, item.ClientElapsedMs,
            item.AttemptOffsetMs, item.TimeBasis, item.Metadata, new ActivityVideoResponseModel(item.Video.Status,
                item.Video.RecordingId, item.Video.SequenceNumber, item.Video.SeekOffsetMs, item.Video.SyncQuality))), dto.AsOfReceivedAt);
    }

    public static ActivitySummaryResponseModel ToResponseModel(this ActivitySummaryDto dto)
    {
        return new(dto.AttemptId, dto.Enabled, dto.TotalCount, dto.AsOfReceivedAt, dto.CountsByEventType,
            dto.Sessions.Select(session => new ActivitySessionSummaryResponseModel(session.SessionId, session.ClientSessionId,
                session.TimeBasis, session.EventCount, session.HighestSequenceNumber,
                session.MissingRanges.Select(range => new ActivitySequenceRangeResponseModel(range.From, range.To)).ToList())).ToList(),
            dto.MissingTailDetectable);
    }
}
