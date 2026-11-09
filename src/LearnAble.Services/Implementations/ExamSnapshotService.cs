using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;
public sealed class ExamSnapshotService : IExamSnapshotService
{
    private readonly IExamObjectStorage _storage;
    private readonly S3ExamSettings _settings;
    private readonly ILogger<ExamSnapshotService> _logger;
    public ExamSnapshotService(IExamObjectStorage storage, IOptions<S3ExamSettings> settings, ILogger<ExamSnapshotService> logger)
    {
        _storage = storage;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task<ExamAudio> CopyAudioAsync(
        ExamAudio source,
        Guid universityId,
        Guid paperId,
        Guid questionId,
        string part,
        List<ExamAudio> staged,
        CancellationToken cancellationToken
    )
    {
        var extension = string.Equals(source.ContentType, "audio/wav", StringComparison.OrdinalIgnoreCase) ? "wav" : "mp3";
        var key = $"{_settings.KeyPrefix.Trim('/')}/{universityId}/{paperId}/{questionId}/{part}/{Guid.NewGuid():N}.{extension}";
        var copy = source with
        {
            Bucket = _settings.BucketName,
            ObjectKey = key
        };
        // Track the key before calling S3, including an ambiguous failure after the object was created.
        staged.Add(copy);
        await _storage.CopyAsync(source.Bucket, source.ObjectKey, copy.Bucket, copy.ObjectKey, cancellationToken);
        return copy;
    }

    public async Task<FrozenQuestion> CreateAsync(
        QuestionInspection inspection,
        Guid universityId,
        Guid paperId,
        Guid examQuestionId,
        List<ExamAudio> staged,
        CancellationToken cancellationToken
    )
    {
        var audio = await CopyAudioAsync(inspection.Audio!, universityId, paperId, examQuestionId, "question", staged, cancellationToken);
        var options = new List<FrozenOption>();
        foreach (var option in inspection.Options)
        {
            var optionAudio = await CopyAudioAsync(inspection.Audios[option.OptionId], universityId, paperId, examQuestionId, $"options/{option.OptionId}", staged, cancellationToken);
            options.Add(new FrozenOption(option.OptionId, option.Content, option.IsCorrect, option.DisplayOrder, optionAudio));
        }

        var question = inspection.Question;
        return new FrozenQuestion(
            1,
            DateTimeOffset.UtcNow,
            question.QuestionId,
            question.Content,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.QuestionType),
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.Difficulty),
            question.ReferenceAnswer,
            question.GradingCriteria,
            question.MaxWords,
            audio,
            options,
            question.ExamTypeId
        );
    }

    public async Task CleanupAsync(IEnumerable<ExamAudio> assets)
    {
        foreach (var audio in assets)
        {
            try
            {
                await _storage.DeleteAsync(audio.Bucket, audio.ObjectKey, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logger.LogWarning("Exam audio cleanup required: {Bucket}/{Key} ({ErrorType})", audio.Bucket, audio.ObjectKey, exception.GetType().Name);
            }
        }
    }
}
