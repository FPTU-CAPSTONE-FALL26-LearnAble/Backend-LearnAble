using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ProctoringModelMapper
{
    public static RegisterProctoringSegmentRequest ToServiceDto(this RegisterProctoringSegmentRequestModel model)
    {
        return new(model.SequenceNumber, model.ContentType, model.SizeBytes, model.Sha256, model.StartedOffsetMs, model.DurationMs);
    }

    public static ProctoringPolicyResponseModel ToResponseModel(this ProctoringPolicyDto dto)
    {
        return new(dto.Enabled, dto.RecordingRequired, dto.CameraUnavailablePolicy, dto.PolicyVersion, dto.RetentionDays,
            dto.ConsentAccepted, dto.UploadGraceSeconds, dto.SegmentDurationSeconds, dto.UploadJitterMaxSeconds, dto.MaxSegmentSizeBytes);
    }

    public static ProctoringConsentResponseModel ToResponseModel(this ProctoringConsentDto dto)
    {
        return new(dto.ScheduleId, dto.RecordingConsentAt, dto.PolicyVersion);
    }

    public static ProctoringSegmentResponseModel ToResponseModel(this ProctoringSegmentDto dto)
    {
        return new(dto.SequenceNumber, dto.Status, dto.ContentType, dto.ExpectedSizeBytes, dto.VerifiedSizeBytes,
            dto.StartedOffsetMs, dto.DurationMs, dto.VerifiedDurationMs, dto.VerifiedAt, dto.FailureCode, dto.CanDeleteLocalFile);
    }

    public static ProctoringRecordingResponseModel ToResponseModel(this ProctoringRecordingDto dto)
    {
        return new(dto.RecordingId, dto.AttemptId, dto.Status, dto.Revision, dto.StartedAt, dto.CompletedAt, dto.ExpiresAt,
            dto.UploadDeadlineAt, dto.LastSequenceNumber, dto.SegmentDurationSeconds, dto.UploadJitterMaxSeconds,
            dto.MaxSegmentSizeBytes, dto.MaxSegmentsPerRecording, dto.PolicyVersion,
            dto.Segments.ToSchedulingResponse(segment => segment.ToResponseModel()), dto.MissingSequenceNumbers);
    }

    public static ProctoringUploadResponseModel ToResponseModel(this ProctoringUploadDto dto)
    {
        return new(dto.RecordingId, dto.SequenceNumber, dto.Status, dto.UploadUrl, dto.Method, dto.RequiredHeaders,
            dto.RequiresAuthentication, dto.ExpiresAt);
    }

    public static ProctoringPlaybackResponseModel ToResponseModel(this ProctoringPlaybackDto dto)
    {
        return new(dto.Url, dto.ExpiresAt, dto.RequiresAuthentication);
    }
}
