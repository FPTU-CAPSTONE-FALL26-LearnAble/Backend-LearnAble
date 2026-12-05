using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public record BankQuestionData(Question Question, List<QuestionOption> Options, QuestionAudio? Audio, List<QuestionOptionAudio> OptionAudios)
{
    public List<QuestionAudio> CodingAudio { get; init; } = new();
    // Text-to-speech state of the question and its options; empty for audio managed only by manual upload.
    public List<QuestionAudioGeneration> AudioGenerations { get; init; } = new();
}
