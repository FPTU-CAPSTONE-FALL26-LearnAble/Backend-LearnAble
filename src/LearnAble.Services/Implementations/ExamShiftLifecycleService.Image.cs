using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Questions;
using Microsoft.Extensions.Logging;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamShiftLifecycleService
{
    private async Task<ExamShift> GetImageShiftAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        if (_accessContext.UniversityId is not Guid universityId ||
            shift.SharedExamSubject?.Subject?.UniversityId != universityId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Shared shift not found.");
        }

        return shift;
    }

    public async Task<string> GetImageUrlAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        await GetImageShiftAsync(shiftId, cancellationToken);
        var image = await _shiftRepository.GetImageAsync(shiftId, cancellationToken)
            ?? throw new ExamAuthoringException(ExamError.NotFound, "Shift image not found.");
        return await (_imageStorage ?? throw new FileStorageException()).GetReadUrlAsync(
            image.Bucket, image.ObjectKey, _timeProvider.GetUtcNow().AddMinutes(10), cancellationToken);
    }

    public async Task<SharedExamShiftDto> SetImageAsync(Guid shiftId, uint revision, string fileName,
        Stream content, CancellationToken cancellationToken)
    {
        var file = await QuestionImageUpload.ReadAsync(fileName, content, cancellationToken);
        return await ChangeImageAsync(shiftId, revision, file, cancellationToken);
    }

    public Task<SharedExamShiftDto> RemoveImageAsync(Guid shiftId, uint revision, CancellationToken cancellationToken) =>
        ChangeImageAsync(shiftId, revision, null, cancellationToken);

    private async Task<SharedExamShiftDto> ChangeImageAsync(Guid shiftId, uint revision, NormalizedQuestionImage? file,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetImageShiftAsync(shiftId, cancellationToken);
        EnsureRevision(shift, revision);
        Require(shift.PublishedAt is null && shift.Status == ExamShiftStatus.Planned,
            "Only an unpublished shift may be configured.");
        var image = await _shiftRepository.GetImageAsync(shiftId, cancellationToken);
        if (file is null && image is null)
        {
            return await MapShiftToDtoAsync(shift, cancellationToken);
        }

        var storage = _imageStorage ?? throw new FileStorageException();
        var previousBucket = image?.Bucket;
        var previousKey = image?.ObjectKey;
        string? uploadedKey = null;
        var canRemoveUpload = true;
        try
        {
            if (file is null)
            {
                _shiftRepository.RemoveImage(image!);
            }
            else
            {
                uploadedKey = $"imgs/exam-shifts/{_accessContext.UniversityId:N}/{shiftId:N}/{Guid.NewGuid():N}.{file.Extension}";
                using var data = new MemoryStream(file.Content, writable: false);
                await storage.UploadAsync(_imageBucket, uploadedKey, data, file.ContentType, cancellationToken);
                if (image is null)
                {
                    image = new ExamShiftImage { ExamShiftId = shiftId };
                    _shiftRepository.AddImage(image);
                }

                image.Bucket = _imageBucket;
                image.ObjectKey = uploadedKey;
            }

            await SaveChangesAsync(shift, file is null ? "RemoveSharedShiftImage" : "SetSharedShiftImage",
                null, cancellationToken);
            // A failed commit response can leave the outcome unknown. Keep the object in that case.
            canRemoveUpload = false;
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            if (canRemoveUpload && uploadedKey is not null)
            {
                await DeleteImageObjectAsync(_imageBucket, uploadedKey);
            }
        }

        if (previousBucket is not null && previousKey is not null)
        {
            await DeleteImageObjectAsync(previousBucket, previousKey);
        }

        return await MapShiftToDtoAsync(shift, cancellationToken);
    }

    private async Task DeleteImageObjectAsync(string bucket, string key)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await _imageStorage!.DeleteAsync(bucket, key, timeout.Token);
        }
        catch (Exception exception) when (exception is FileStorageException or OperationCanceledException)
        {
            _logger?.LogWarning("Shift image object needs storage cleanup: {Bucket}/{Key}", bucket, key);
        }
    }
}
