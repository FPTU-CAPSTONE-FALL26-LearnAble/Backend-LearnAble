using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Queries;

public sealed class AudioSegmentFilter
{
    public Guid? CreatedBy { get; init; }
    public Guid? SubjectId { get; set; }
    public Guid? TopicId { get; set; }
    public Guid? ExamTypeId { get; set; }
    public Guid? QuestionId { get; set; }
}

/// <summary>One spoken segment: a question (OptionId null) or an answer option, with its current audio and TTS state.</summary>
public sealed record AudioSegmentData(
    Guid QuestionId,
    Guid? OptionId,
    short? DisplayOrder,
    string Text,
    bool HasAudio,
    QuestionAudioGeneration? Generation
)
{
    public string Segment { get; init; } = "Question";
    public IReadOnlyList<QuestionImage> Images { get; init; } = Array.Empty<QuestionImage>();
}

public sealed record AudioGenerationWorkItem(
    QuestionAudioGeneration Generation,
    Question Question,
    QuestionOption? Option,
    QuestionAudio? QuestionAudio,
    QuestionOptionAudio? OptionAudio
);
