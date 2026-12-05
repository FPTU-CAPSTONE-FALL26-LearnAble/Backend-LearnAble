using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class QuestionImageService : IQuestionImageService
{
    private readonly IQuestionImageRepository _repository;
    private readonly IQuestionImageStorage _storage;
    private readonly IQuestionAudioGenerationScheduler _audio;
    private readonly IUniversityAccessContext _scope;
    private readonly QuestionImageSettings _settings;
    private readonly ILogger<QuestionImageService> _logger;
    private readonly TimeProvider _time;

    public QuestionImageService(IQuestionImageRepository repository, IQuestionImageStorage storage,
        IQuestionAudioGenerationScheduler audio, IUniversityAccessContext scope, IOptions<QuestionImageSettings> settings,
        ILogger<QuestionImageService> logger, TimeProvider time)
    {
        _repository = repository;
        _storage = storage;
        _audio = audio;
        _scope = scope;
        _settings = settings.Value;
        _logger = logger;
        _time = time;
    }

    private static void Require(bool condition, string code, string message, QuestionImageError error = QuestionImageError.Conflict)
    {
        if (!condition)
        {
            throw new QuestionImageException(error, code, message);
        }
    }

    private async Task<Question> AuthorizeQuestionAsync(Guid questionId, bool writing, bool tracked, CancellationToken cancellationToken)
    {
        var question = await _repository.GetQuestionAsync(questionId, tracked, cancellationToken);
        if (question is null || _scope.IsSystemAdministrator || !_scope.UserId.HasValue ||
            question.Topic.Subject.UniversityId != _scope.UniversityId ||
            (_scope.Role != "Lecturer" || (question.CreatedBy != _scope.UserId && (writing || question.Purpose != LearnAble.BE.Repositories.Enums.QuestionPurpose.Practice || question.Status != QuestionStatus.Active))))
        {
            throw new QuestionImageException(QuestionImageError.NotFound, "QUESTION_IMAGE_NOT_FOUND", "Question image resource not found.");
        }
        if (writing)
        {
            Require(_scope.Role == "Lecturer" && question.CreatedBy == _scope.UserId, "QUESTION_IMAGE_FORBIDDEN", "Only the owning Lecturer can edit images.", QuestionImageError.Forbidden);
            Require(question.Status != QuestionStatus.Archived && question.Topic.IsActive && question.Topic.Subject.IsActive,
                "QUESTION_NOT_EDITABLE", "Archived questions or inactive subjects/topics cannot be edited.");
        }
        return question;
    }

    private static string Description(string description)
    {
        Require(!string.IsNullOrWhiteSpace(description) && description.Length <= QuestionImageSettings.MaxDescriptionLength &&
            description.All(character => !char.IsControl(character) || character is '\r' or '\n' or '\t'),
            "INVALID_IMAGE_DESCRIPTION", "Provide a description of 1..2000 characters.", QuestionImageError.InvalidRequest);
        return description.Trim();
    }

    private static void Revision(Question question, Guid expected)
    {
        Require(question.ImageRevision == expected, "QUESTION_IMAGES_CHANGED", "The images changed. Reload and retry.", QuestionImageError.PreconditionFailed);
    }

    private async Task<QuestionImagesDto> Map(Question question, CancellationToken cancellationToken)
    {
        var expiresAt = _time.GetUtcNow().AddMinutes(10);
        var images = new List<QuestionImageDto>();
        foreach (var image in question.Images.OrderBy(image => image.DisplayOrder))
        {
            images.Add(new(image.ImageId, image.OriginalFileName, image.ContentType, image.SizeBytes,
                image.Width, image.Height, image.Description, image.DisplayOrder, image.CreatedAt, image.UpdatedAt,
                await _storage.GetReadUrlAsync(image.Bucket, image.ObjectKey, expiresAt, cancellationToken), expiresAt));
        }
        return new(question.QuestionId, question.ImageRevision, images);
    }

    private async Task Changed(Question question, string action, Guid? imageId, CancellationToken cancellationToken)
    {
        QuestionEligibility.InvalidateApproval(question);
        question.ImageRevision = Guid.NewGuid();
        await _audio.QueueIfChangedAsync(question.QuestionId, null, QuestionSpokenText.Compose(question), cancellationToken);
        _repository.AddAudit(new AuditLog
        {
            ActorId = _scope.UserId!.Value,
            EntityType = "QuestionImage",
            EntityId = imageId ?? question.QuestionId,
            Action = action,
            OccurredAt = _time.GetUtcNow(),
            Changes = JsonSerializer.Serialize(new { universityId = _scope.UniversityId, questionId = question.QuestionId, imageId, revision = question.ImageRevision })
        });
        await _repository.SaveChangesAsync(cancellationToken);
    }

    private async Task Cleanup(string bucket, string key)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                await _storage.DeleteAsync(bucket, key, timeout.Token);
                return;
            }
            catch (Exception exception) when (exception is FileStorageException or OperationCanceledException)
            {
                if (attempt == 2)
                {
                    _logger.LogWarning("Uncommitted question image needs storage cleanup: {Bucket}/{Key}", bucket, key);
                }
            }
        }
    }

    private static async Task<T> Run<T>(Func<Task<T>> operation)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await operation());
        return result;
    }

    public Task<QuestionImagesDto> GetAsync(Guid questionId, CancellationToken cancellationToken)
    {
        return Run(async () => await Map(await AuthorizeQuestionAsync(questionId, false, false, cancellationToken), cancellationToken));
    }

    public Task<QuestionImagesDto> UploadAsync(Guid questionId, Guid expectedRevision, string fileName, Stream content,
        string description, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            description = Description(description);
            var initial = await AuthorizeQuestionAsync(questionId, true, false, cancellationToken);
            Revision(initial, expectedRevision);
            Require(initial.Images.Count < QuestionImageSettings.MaxImages, "QUESTION_IMAGE_LIMIT", "A question supports at most 5 images.");
            var file = await QuestionImageUpload.ReadAsync(fileName, content, cancellationToken);
            var imageId = Guid.NewGuid();
            var key = $"{_settings.KeyPrefix.Trim('/')}/{_scope.UniversityId:N}/{questionId:N}/{imageId:N}.{file.Extension}";
            var committed = false;
            try
            {
                using var input = new MemoryStream(file.Content, false);
                await _storage.UploadAsync(_settings.BucketName, key, input, file.ContentType, cancellationToken);
                await using var transaction = await _repository.BeginWriteAsync(questionId, cancellationToken);
                var question = await AuthorizeQuestionAsync(questionId, true, true, cancellationToken);
                Revision(question, expectedRevision);
                Require(question.Images.Count < QuestionImageSettings.MaxImages, "QUESTION_IMAGE_LIMIT", "A question supports at most 5 images.");
                var image = new QuestionImage
                {
                    ImageId = imageId,
                    QuestionId = questionId,
                    Bucket = _settings.BucketName,
                    ObjectKey = key,
                    OriginalFileName = file.FileName,
                    ContentType = file.ContentType,
                    SizeBytes = file.Content.Length,
                    ContentSha256 = file.Sha256,
                    Width = file.Width,
                    Height = file.Height,
                    Description = description,
                    DisplayOrder = question.Images.Count + 1,
                    CreatedAt = _time.GetUtcNow(),
                    UpdatedAt = _time.GetUtcNow()
                };
                _repository.AddImage(image);
                // EF fixes up the loaded parent navigation; the same snapshot feeds the TTS request.
                if (question.Images.All(item => item.ImageId != imageId))
                {
                    question.Images.Add(image);
                }
                await Changed(question, "UploadQuestionImage", imageId, cancellationToken);
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }
                committed = true;
                return await Map(question, cancellationToken);
            }
            finally
            {
                if (!committed)
                {
                    await Cleanup(_settings.BucketName, key);
                }
            }
        });
    }

    public Task<QuestionImagesDto> DescribeAsync(Guid questionId, Guid imageId, Guid expectedRevision, string description, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            description = Description(description);
            Revision(await AuthorizeQuestionAsync(questionId, true, false, cancellationToken), expectedRevision);
            await using var transaction = await _repository.BeginWriteAsync(questionId, cancellationToken);
            var question = await AuthorizeQuestionAsync(questionId, true, true, cancellationToken);
            Revision(question, expectedRevision);
            var image = question.Images.SingleOrDefault(image => image.ImageId == imageId) ?? throw new QuestionImageException(QuestionImageError.NotFound, "QUESTION_IMAGE_NOT_FOUND", "Image not found.");
            if (image.Description != description)
            {
                image.Description = description;
                image.UpdatedAt = _time.GetUtcNow();
                await Changed(question, "DescribeQuestionImage", imageId, cancellationToken);
            }
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return await Map(question, cancellationToken);
        });
    }

    public Task<QuestionImagesDto> ReorderAsync(Guid questionId, Guid expectedRevision, IReadOnlyList<Guid> imageIds, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            Require(imageIds is not null && imageIds.Count <= 5 && imageIds.Distinct().Count() == imageIds.Count,
                "INVALID_IMAGE_ORDER", "Provide each current image ID exactly once.", QuestionImageError.InvalidRequest);
            Revision(await AuthorizeQuestionAsync(questionId, true, false, cancellationToken), expectedRevision);
            await using var transaction = await _repository.BeginWriteAsync(questionId, cancellationToken);
            var question = await AuthorizeQuestionAsync(questionId, true, true, cancellationToken);
            Revision(question, expectedRevision);
            var ordered = question.Images.OrderBy(image => image.DisplayOrder).ToList();
            Require(imageIds!.ToHashSet().SetEquals(ordered.Select(image => image.ImageId)), "INVALID_IMAGE_ORDER", "Provide each current image ID exactly once.", QuestionImageError.InvalidRequest);
            if (!imageIds.SequenceEqual(ordered.Select(image => image.ImageId)))
            {
                await _repository.PrepareOrderAsync(questionId, cancellationToken);
                for (var index = 0; index < imageIds.Count; index++)
                {
                    ordered.Single(image => image.ImageId == imageIds[index]).DisplayOrder = index + 1;
                }
                await Changed(question, "ReorderQuestionImages", null, cancellationToken);
            }
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return await Map(question, cancellationToken);
        });
    }

    public Task<QuestionImagesDto> DeleteAsync(Guid questionId, Guid imageId, Guid expectedRevision, CancellationToken cancellationToken)
    {
        return Run(async () =>
        {
            Revision(await AuthorizeQuestionAsync(questionId, true, false, cancellationToken), expectedRevision);
            await using var transaction = await _repository.BeginWriteAsync(questionId, cancellationToken);
            var question = await AuthorizeQuestionAsync(questionId, true, true, cancellationToken);
            Revision(question, expectedRevision);
            var image = question.Images.SingleOrDefault(image => image.ImageId == imageId) ?? throw new QuestionImageException(QuestionImageError.NotFound, "QUESTION_IMAGE_NOT_FOUND", "Image not found.");
            // Keep metadata on storage failure, allowing an explicit retry. Snapshot files use independent keys.
            await _storage.DeleteAsync(image.Bucket, image.ObjectKey, cancellationToken);
            await _repository.PrepareOrderAsync(questionId, cancellationToken);
            _repository.RemoveImage(image);
            question.Images.Remove(image);
            var ordered = question.Images.OrderBy(item => item.DisplayOrder).ToList();
            for (var index = 0; index < ordered.Count; index++)
            {
                ordered[index].DisplayOrder = index + 1;
            }
            await Changed(question, "DeleteQuestionImage", imageId, cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            return await Map(question, cancellationToken);
        });
    }
}
