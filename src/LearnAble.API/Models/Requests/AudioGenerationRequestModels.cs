namespace LearnAble.BE.API.Models.RequestModel;

public sealed class AudioGenerationSummaryRequestModel
{
    public Guid SubjectId { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? ExamTypeId { get; set; }
}

/// <summary>Scope: a subject (optionally narrowed by topic/exam type) or a single question.</summary>
public sealed class RetryAudioGenerationRequestModel
{
    public Guid? SubjectId { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? ExamTypeId { get; set; }
    public Guid? QuestionId { get; set; }

    /// <summary>Also queue segments that have no audio and were never queued (for example questions created before TTS).</summary>
    public bool IncludeMissing { get; set; } = true;
}
