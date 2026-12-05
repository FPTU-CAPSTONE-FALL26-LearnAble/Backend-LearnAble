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
        List<ExamAsset> staged,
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

    public async Task<ExamImage> CopyImageAsync(ExamImage source, Guid universityId, Guid paperId, Guid questionId,
        List<ExamAsset> staged, CancellationToken cancellationToken)
    {
        var extension = source.Asset.ContentType switch
        {
            "image/jpeg" => "jpg",
            "image/png" => "png",
            "image/webp" => "webp",
            _ => throw new LearnAble.BE.Services.Exceptions.ExamAuthoringException(LearnAble.BE.Services.Exceptions.ExamError.Conflict, "Unsupported snapshot image.")
        };
        var copy = source.Asset with
        {
            Bucket = _settings.BucketName,
            ObjectKey = $"{_settings.KeyPrefix.Trim('/')}/{universityId}/{paperId}/{questionId}/images/{Guid.NewGuid():N}.{extension}",
            StorageVersionId = null
        };
        staged.Add(copy);
        await _storage.CopyAsync(source.Asset.Bucket, source.Asset.ObjectKey, copy.Bucket, copy.ObjectKey, cancellationToken);
        return source with { Asset = copy };
    }

    public async Task<FrozenQuestion> CreateAsync(
        QuestionInspection inspection,
        Guid universityId,
        Guid paperId,
        Guid examQuestionId,
        List<ExamAsset> staged,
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
        var images = new List<ExamImage>();
        foreach (var image in question.Images.OrderBy(image => image.DisplayOrder))
        {
            var source = new ExamImage(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height,
                new ExamAsset(image.Bucket, image.ObjectKey, image.OriginalFileName, image.ContentType, image.SizeBytes, image.ContentSha256));
            images.Add(await CopyImageAsync(source, universityId, paperId, examQuestionId, staged, cancellationToken));
        }
        return new FrozenQuestion(
            images.Count == 0 ? 1 : 2,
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
            question.ExamTypeId,
            images,
            LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.QuestionType), question.AnswerFormat),
            Coding.CodingQuestionRules.Read(question.CodingConfigurationJson),
            inspection.CodingInputAudio is { } input ? await CopyAudioAsync(input, universityId, paperId, examQuestionId, "coding-input", staged, cancellationToken) : null,
            inspection.CodingOutputAudio is { } output ? await CopyAudioAsync(output, universityId, paperId, examQuestionId, "coding-output", staged, cancellationToken) : null,
            (LearnAble.BE.Services.Enums.QuestionPurpose)(int)question.Purpose
        );
    }

    public async Task CleanupAsync(IEnumerable<ExamAsset> assets)
    {
        foreach (var audio in assets)
        {
            try
            {
                await _storage.DeleteAsync(audio.Bucket, audio.ObjectKey, CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logger.LogWarning("Exam asset cleanup required: {Bucket}/{Key} ({ErrorType})", audio.Bucket, audio.ObjectKey, exception.GetType().Name);
            }
        }
    }
}
