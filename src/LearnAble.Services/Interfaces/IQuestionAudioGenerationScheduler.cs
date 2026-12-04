namespace LearnAble.BE.Services.Interfaces;

/// <summary>
/// Stages TTS state changes in the caller's unit of work. Callers persist them with their own SaveChanges,
/// so a question and its Pending audio segments are committed together.
/// </summary>
public interface IQuestionAudioGenerationScheduler
{
    /// <summary>Queues a segment created in this unit of work. Pass optionId null for the question text.</summary>
    Task QueueNewAsync(Guid questionId, Guid? optionId, string text, CancellationToken ct = default);

    /// <summary>Resets the segment to Pending when its text hash differs from the stored one, or creates it when missing.</summary>
    Task QueueIfChangedAsync(Guid questionId, Guid? optionId, string text, CancellationToken ct = default);

    Task QueueCodingAsync(Guid questionId, string segment, string text, CancellationToken ct);

    /// <summary>A lecturer uploaded audio by hand: mark the segment Ready so TTS never overwrites it. Returns true when a change was staged.</summary>
    Task<bool> MarkManualAudioAsync(Guid questionId, Guid? optionId, string storageKey, CancellationToken ct = default);

    /// <summary>The segment's audio was deleted: a Ready segment returns to Pending so TTS restores it.</summary>
    Task RequeueAfterAudioRemovedAsync(Guid questionId, Guid? optionId, CancellationToken ct = default);
}
