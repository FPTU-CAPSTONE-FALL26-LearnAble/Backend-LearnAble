using LearnAble.BE.Services.Questions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class QuestionAudioGenerationScheduler : IQuestionAudioGenerationScheduler
{
    private readonly IQuestionAudioGenerationRepository _repository;
    private readonly TimeProvider _time;
    private readonly IQuestionRepository? _questions;

    public QuestionAudioGenerationScheduler(IQuestionAudioGenerationRepository repository, TimeProvider time, IQuestionRepository? questions = null)
    {
        _repository = repository;
        _time = time;
        _questions = questions;
    }

    public Task QueueNewAsync(Guid questionId, Guid? optionId, string text, CancellationToken ct = default)
    {
        var now = _time.GetUtcNow();
        return _repository.AddAsync(new QuestionAudioGeneration
        {
            QuestionId = questionId,
            OptionId = optionId,
            Status = AudioGenerationStatus.Pending,
            ContentSha256 = AudioGenerationText.Hash(text),
            NextAttemptAt = now,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public async Task QueueCodingAsync(Guid questionId, string segment, string text, CancellationToken ct)
    {
        var generation = await _repository.GetCodingSegmentAsync(questionId, segment, ct);
        var hash = AudioGenerationText.Hash(text);
        if (generation is null)
        {
            var now = _time.GetUtcNow();
            await _repository.AddAsync(new QuestionAudioGeneration
            {
                QuestionId = questionId, Segment = segment, ContentSha256 = hash,
                CreatedAt = now, UpdatedAt = now, NextAttemptAt = now
            });
        }
        else if (generation.ContentSha256 != hash)
        {
            Reset(generation, _time.GetUtcNow());
            generation.ContentSha256 = hash;
        }
    }

    public async Task QueueIfChangedAsync(Guid questionId, Guid? optionId, string text, CancellationToken ct = default)
    {
        var hash = AudioGenerationText.Hash(text);
        var generation = await _repository.GetSegmentAsync(questionId, optionId, ct);
        if (generation is null)
        {
            await QueueNewAsync(questionId, optionId, text, ct);
            return;
        }

        if (generation.ContentSha256 == hash)
        {
            return;
        }

        Reset(generation, _time.GetUtcNow());
        generation.ContentSha256 = hash;
    }

    public async Task<bool> MarkManualAudioAsync(Guid questionId, Guid? optionId, string storageKey, CancellationToken ct = default)
    {
        var generation = await _repository.GetSegmentAsync(questionId, optionId, ct);
        if (generation is null || (generation.Status == AudioGenerationStatus.Ready && generation.AudioStorageKey == storageKey))
        {
            return false;
        }

        if (!optionId.HasValue && _questions is not null)
        {
            var question = await _questions.GetWithOptionsAsync(questionId);
            if (question is not null)
            {
                generation.ContentSha256 = AudioGenerationText.Hash(QuestionSpokenText.Compose(question));
            }
        }
        generation.LocalAgentId = null;
        generation.LocalLeaseHash = null;
        generation.LocalUploadKey = null;
        generation.LocalRequestKey = null;
        generation.Status = AudioGenerationStatus.Ready;
        generation.AudioStorageKey = storageKey;
        generation.AudioDurationSeconds = null;
        generation.TtsCacheKey = null;
        if (generation.LocalRequestedBy is null)
        {
            generation.Voice = null;
            generation.ModelVersion = null;
        }
        generation.LastError = null;
        generation.LockedUntil = null;
        generation.UpdatedAt = _time.GetUtcNow();
        generation.Version = Guid.NewGuid();
        return true;
    }

    public async Task RequeueAfterAudioRemovedAsync(Guid questionId, Guid? optionId, CancellationToken ct = default)
    {
        var generation = await _repository.GetSegmentAsync(questionId, optionId, ct);
        if (generation is null || generation.Status != AudioGenerationStatus.Ready)
        {
            return;
        }

        Reset(generation, _time.GetUtcNow());
    }

    internal static void Reset(QuestionAudioGeneration generation, DateTimeOffset now)
    {
        generation.LocalAgentId = null;
        generation.LocalLeaseHash = null;
        generation.LocalUploadKey = null;
        generation.LocalRequestKey = null;
        generation.Status = AudioGenerationStatus.Pending;
        generation.AttemptCount = 0;
        generation.LastError = null;
        generation.NextAttemptAt = now;
        generation.LockedUntil = null;
        generation.AudioStorageKey = null;
        generation.AudioDurationSeconds = null;
        generation.TtsCacheKey = null;
        generation.UpdatedAt = now;
        if (generation.LocalRequestedBy is null)
        {
            generation.Voice = null;
            generation.ModelVersion = null;
        }

        // A new version invalidates the result of any worker still processing the old text.
        generation.Version = Guid.NewGuid();
    }
}
