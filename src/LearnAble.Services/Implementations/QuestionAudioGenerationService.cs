using LearnAble.BE.Services.Questions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using PersistedStatus = LearnAble.BE.Repositories.Enums.AudioGenerationStatus;
using ContractStatus = LearnAble.BE.Services.Enums.AudioGenerationStatus;

namespace LearnAble.BE.Services.Implementations;

public sealed class QuestionAudioGenerationService : IQuestionAudioGenerationService
{
    public const int MaxListedFailures = 200;
    private readonly LearnAble.BE.Repositories.Interfaces.IQuestionAudioGenerationRepository _repository;
    private readonly IQuestionAudioGenerationScheduler _scheduler;
    private readonly TtsSettings _settings;
    private readonly TimeProvider _time;
    private readonly IUniversityAccessContext? _actor;

    public QuestionAudioGenerationService(
        LearnAble.BE.Repositories.Interfaces.IQuestionAudioGenerationRepository repository,
        IQuestionAudioGenerationScheduler scheduler,
        IOptions<TtsSettings> settings,
        TimeProvider time,
        IUniversityAccessContext? actor = null
    )
    {
        _repository = repository;
        _scheduler = scheduler;
        _settings = settings.Value;
        _time = time;
        _actor = actor;
    }

    public async Task<AudioGenerationSummaryDto> GetSummaryAsync(AudioGenerationQuery query, CancellationToken ct)
    {
        if (query.SubjectId == Guid.Empty)
        {
            throw new InvalidRequestException("SubjectId is required.");
        }

        var segments = await _repository.GetSegmentsAsync(new AudioSegmentFilter
        {
            SubjectId = query.SubjectId,
            TopicId = query.TopicId,
            ExamTypeId = query.ExamTypeId
        }, ct);
        var states = segments.Select(segment => (Segment: segment, State: StateOf(segment))).ToList();
        return new AudioGenerationSummaryDto(
            segments.Select(s => s.QuestionId).Distinct().Count(),
            segments.Count,
            states.Count(s => s.State == SegmentState.Ready),
            states.Count(s => s.State == SegmentState.Pending),
            states.Count(s => s.State == SegmentState.Processing),
            states.Count(s => s.State == SegmentState.Failed),
            states.Count(s => s.State == SegmentState.Missing),
            _settings.Enabled,
            states.Where(s => s.State == SegmentState.Failed).Take(MaxListedFailures).Select(s => Map(s.Segment)).ToList()
        );
    }

    public async Task<QuestionAudioGenerationDto> GetQuestionAsync(Guid questionId, CancellationToken ct)
    {
        var segments = await RequireQuestionSegmentsAsync(questionId, ct);
        return new QuestionAudioGenerationDto(
            questionId,
            segments.Count,
            segments.Count(s => StateOf(s) == SegmentState.Ready),
            _settings.Enabled,
            segments.Select(Map).ToList()
        );
    }

    public async Task<AudioGenerationRetryResultDto> RetryAsync(AudioGenerationRetryRequest request, CancellationToken ct)
    {
        List<AudioSegmentData> segments;
        if (request.QuestionId.HasValue)
        {
            segments = await _repository.GetSegmentsAsync(new AudioSegmentFilter { QuestionId = request.QuestionId.Value, CreatedBy = _actor?.UserId }, ct);
            if (segments.Count == 0) { throw new EntityNotFoundException("Question", request.QuestionId.Value); }
        }
        else if (request.SubjectId.HasValue && request.SubjectId != Guid.Empty)
        {
            segments = await _repository.GetSegmentsAsync(new AudioSegmentFilter
            {
                CreatedBy = _actor?.UserId,
                SubjectId = request.SubjectId,
                TopicId = request.TopicId,
                ExamTypeId = request.ExamTypeId
            }, ct);
        }
        else
        {
            throw new InvalidRequestException("Provide subjectId or questionId.");
        }

        var resetIds = segments.Where(s => s.Generation is not null && (s.Generation.Status == PersistedStatus.Failed ||
                (request.IncludeMissing && s.Generation.Status == PersistedStatus.Ready && !s.HasAudio)))
            .Select(s => s.Generation!.GenerationId).ToList();
        var now = _time.GetUtcNow();
        foreach (var generation in await _repository.GetTrackedAsync(resetIds, ct))
        {
            QuestionAudioGenerationScheduler.Reset(generation, now);
        }

        var missing = request.IncludeMissing ? segments.Where(s => s.Generation is null && !s.HasAudio).ToList() : new List<AudioSegmentData>();
        foreach (var segment in missing)
        {
            if (segment.Segment != "Question")
            {
                var part = QuestionSpokenText.CodingSegments(segment.Text).Single(item => item.Segment == segment.Segment);
                await _scheduler.QueueCodingAsync(segment.QuestionId, part.Segment, part.Text, ct);
                continue;
            }
            await _scheduler.QueueNewAsync(segment.QuestionId, segment.OptionId, segment.OptionId.HasValue ? segment.Text : QuestionSpokenText.Compose(segment.Text, segment.Images), ct);
        }

        if (resetIds.Count > 0 || missing.Count > 0)
        {
            await _repository.SaveChangesAsync(ct);
        }

        return new AudioGenerationRetryResultDto(resetIds.Count, missing.Count);
    }

    private async Task<List<AudioSegmentData>> RequireQuestionSegmentsAsync(Guid questionId, CancellationToken ct)
    {
        if (!await _repository.QuestionExistsAsync(questionId, ct))
        {
            throw new EntityNotFoundException("Question", questionId);
        }

        return await _repository.GetSegmentsAsync(new AudioSegmentFilter { QuestionId = questionId }, ct);
    }

    private static SegmentState StateOf(AudioSegmentData segment)
    {
        return segment.Generation?.Status switch
        {
            null => segment.HasAudio ? SegmentState.Ready : SegmentState.Missing,
            PersistedStatus.Ready => segment.HasAudio ? SegmentState.Ready : SegmentState.Missing,
            PersistedStatus.Processing => SegmentState.Processing,
            PersistedStatus.Failed => SegmentState.Failed,
            _ => SegmentState.Pending
        };
    }

    private static AudioSegmentDto Map(AudioSegmentData segment)
    {
        var generation = segment.Generation;
        return new AudioSegmentDto(
            segment.QuestionId,
            segment.OptionId,
            segment.DisplayOrder,
            generation is null ? null : ToContract(generation.Status),
            segment.HasAudio,
            generation?.AttemptCount ?? 0,
            generation?.LastError,
            generation?.AudioDurationSeconds,
            generation?.Status == PersistedStatus.Pending ? generation.NextAttemptAt : null,
            generation?.UpdatedAt,
            segment.OptionId.HasValue ? "Option" : segment.Segment
        );
    }

    private static ContractStatus ToContract(PersistedStatus status)
    {
        return status switch
        {
            PersistedStatus.Pending => ContractStatus.Pending,
            PersistedStatus.Processing => ContractStatus.Processing,
            PersistedStatus.Ready => ContractStatus.Ready,
            PersistedStatus.Failed => ContractStatus.Failed,
            _ => throw new InvalidRequestException("Unsupported enum value.")
        };
    }

    private enum SegmentState
    {
        Missing,
        Pending,
        Processing,
        Ready,
        Failed
    }
}
