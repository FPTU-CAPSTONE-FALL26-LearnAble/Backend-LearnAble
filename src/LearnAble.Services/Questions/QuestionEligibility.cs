using LearnAble.BE.Services.Audio;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Questions;
public sealed record QuestionInspection(
    Question Question,
    List<QuestionOption> Options,
    ExamAudio? Audio,
    Dictionary<Guid, ExamAudio> Audios,
    List<string> Errors,
    ExamAudio? CodingInputAudio = null,
    ExamAudio? CodingOutputAudio = null
);
public static class QuestionEligibility
{
    public static QuestionInspection Inspect(BankQuestionData bank, bool requireActive)
    {
        var question = bank.Question;
        var options = bank.Options;
        var errors = new List<string>();
        if (question.ExamTypeId == Guid.Empty || question.ExamType is null || !question.ExamType.IsActive)
        {
            errors.Add("Question must belong to an active exam type.");
        }

        if (requireActive && question.Status != QuestionStatus.Active)
        {
            errors.Add("Question must be Active.");
        }

        if (!question.Topic.IsActive || !question.Topic.Subject.IsActive)
        {
            errors.Add("Subject/topic is inactive.");
        }

        if (!Enum.IsDefined(question.QuestionType))
        {
            errors.Add("Unsupported question type.");
        }

        if (string.IsNullOrWhiteSpace(question.Content))
        {
            errors.Add("Question content is required.");
        }

        if (question.QuestionType == QuestionType.Essay)
        {
            if (options.Count != 0)
            {
                errors.Add("Essay cannot have options.");
            }

            if (!EssayAnswerFormats.Valid(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.QuestionType), question.AnswerFormat, question.MaxWords))
            {
                errors.Add("Invalid Essay answer format.");
            }
            if (question.MaxWords is <= 0)
            {
                errors.Add("Essay maxWords must be positive.");
            }
        }
        else if (question.QuestionType == QuestionType.Coding)
        {
            if (options.Count != 0 || !Coding.CodingQuestionRules.IsValid(Coding.CodingQuestionRules.Read(question.CodingConfigurationJson)))
            {
                errors.Add("Coding requires a valid test configuration without choice options.");
            }
        }
        else
        {
            if (question.AnswerFormat is not null)
            {
                errors.Add("Answer format is only supported for Essay.");
            }
            if (options.Count < 2)
            {
                errors.Add("Choice questions need at least two options.");
            }

            var correctCount = options.Count(option => option.IsCorrect);
            if (question.QuestionType == QuestionType.Single && correctCount != 1)
            {
                errors.Add("Single needs exactly one correct option.");
            }

            if (question.QuestionType == QuestionType.Multiple && correctCount < 2)
            {
                errors.Add("Multiple needs at least two correct options.");
            }

            if (options.Any(option => string.IsNullOrWhiteSpace(option.Content)))
            {
                errors.Add("Option content is required.");
            }

            if (options.Any(option => bank.OptionAudios.All(audio => audio.OptionId != option.OptionId)))
            {
                errors.Add("Every option needs audio.");
            }
        }

        if (bank.Audio is null)
        {
            errors.Add("Question needs audio.");
        }

        if (question.Images.Count > 5 || question.Images.Any(image => string.IsNullOrWhiteSpace(image.Description) || image.Description.Length > 2000 ||
            image.DisplayOrder <= 0 || image.ContentType is not ("image/jpeg" or "image/png" or "image/webp")))
        {
            errors.Add("Question images must have valid descriptions, formats and ordering.");
        }
        if (question.Images.Select(image => image.DisplayOrder).Distinct().Count() != question.Images.Count)
        {
            errors.Add("Question image ordering must be unique.");
        }
        if (question.Images.Count > 0)
        {
            var narration = bank.AudioGenerations.SingleOrDefault(generation => generation.OptionId == null && generation.Segment == "Question");
            if (narration is null || narration.Status != AudioGenerationStatus.Ready || narration.ContentSha256 != AudioGenerationText.Hash(QuestionSpokenText.Compose(question)))
            {
                errors.Add("Question audio must include the current image descriptions. Regenerate or upload the audio again.");
            }
        }

        // Existing audio may describe old text until regeneration finishes, so TTS state also gates approval.
        var optionIds = options.Select(option => option.OptionId).ToHashSet();
        var generations = bank.AudioGenerations.Where(g => g.OptionId is null || optionIds.Contains(g.OptionId.Value)).ToList();
        if (generations.Any(g => g.Status is AudioGenerationStatus.Pending or AudioGenerationStatus.Processing))
        {
            errors.Add("Audio is still being generated.");
        }

        if (generations.Any(g => g.Status == AudioGenerationStatus.Failed))
        {
            errors.Add("Audio generation failed. Retry it or upload the audio manually.");
        }

        var codingAudio = new Dictionary<string, ExamAudio>(StringComparer.Ordinal);
        if (question.QuestionType == QuestionType.Coding)
        {
            foreach (var part in QuestionSpokenText.CodingSegments(question.CodingConfigurationJson))
            {
                var audio = bank.CodingAudio.SingleOrDefault(item => item.Segment == part.Segment);
                var job = bank.AudioGenerations.SingleOrDefault(item => item.OptionId == null && item.Segment == part.Segment);
                if (audio is null || job is null || job.Status != AudioGenerationStatus.Ready ||
                    job.AudioStorageKey != audio.ObjectKey || job.ContentSha256 != AudioGenerationText.Hash(part.Text))
                {
                    errors.Add($"{part.Segment} needs audio matching the current description.");
                }
                else
                {
                    codingAudio.Add(part.Segment, Map(audio));
                }
            }
        }

        return new QuestionInspection(question, options, bank.Audio is null ? null : Map(bank.Audio), bank.OptionAudios.ToDictionary(audio => audio.OptionId, audio => Map(audio)), errors,
            codingAudio.GetValueOrDefault(QuestionSpokenText.CodingInput), codingAudio.GetValueOrDefault(QuestionSpokenText.CodingOutput));
    }

    public static void InvalidateApproval(Question question)
    {
        if (question.Status != QuestionStatus.Archived)
        {
            question.Status = QuestionStatus.Draft;
        }

        question.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static ExamAudio Map(IStoredAudio audio)
    {
        return new(audio.Bucket, audio.ObjectKey, audio.OriginalFileName, audio.ContentType, audio.SizeBytes, audio.ContentSha256);
    }
}
