using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class AudioGenerationModelMapper
{
    public static AudioGenerationQuery ToServiceDto(this AudioGenerationSummaryRequestModel request)
    {
        return new AudioGenerationQuery { SubjectId = request.SubjectId, TopicId = request.TopicId, ExamTypeId = request.ExamTypeId };
    }

    public static AudioGenerationRetryRequest ToServiceDto(this RetryAudioGenerationRequestModel request)
    {
        return new AudioGenerationRetryRequest(request.SubjectId, request.TopicId, request.ExamTypeId, request.QuestionId, request.IncludeMissing);
    }

    public static AudioSegmentResponseModel ToResponseModel(this AudioSegmentDto segment)
    {
        return new(segment.QuestionId, segment.OptionId, segment.DisplayOrder, segment.GenerationStatus, segment.HasAudio,
            segment.AttemptCount, segment.LastError, segment.DurationSeconds, segment.NextAttemptAt, segment.UpdatedAt, segment.Segment);
    }

    public static AudioGenerationSummaryResponseModel ToResponseModel(this AudioGenerationSummaryDto summary)
    {
        return new(summary.Questions, summary.TotalSegments, summary.Ready, summary.Pending, summary.Processing, summary.Failed,
            summary.Missing, summary.WorkerEnabled, summary.FailedSegments.Select(s => s.ToResponseModel()).ToList());
    }

    public static QuestionAudioGenerationResponseModel ToResponseModel(this QuestionAudioGenerationDto question)
    {
        return new(question.QuestionId, question.TotalSegments, question.Ready, question.WorkerEnabled,
            question.Segments.Select(s => s.ToResponseModel()).ToList());
    }

    public static AudioGenerationRetryResponseModel ToResponseModel(this AudioGenerationRetryResultDto result)
    {
        return new(result.Requeued, result.Queued);
    }
}
