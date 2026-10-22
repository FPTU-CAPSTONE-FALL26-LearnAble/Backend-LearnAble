using System.Security.Cryptography;
using System.Linq.Expressions;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Audio;

public sealed class QuestionAudioService(
    IGenericRepository<Question> questions,
    IGenericRepository<QuestionOption> options,
    IGenericRepository<QuestionAudio> questionAudio,
    IGenericRepository<QuestionOptionAudio> optionAudio,
    IAudioObjectStorage storage,
    IOptions<S3AudioSettings> settings,
    ILogger<QuestionAudioService> logger) : IQuestionAudioService
{
    public async Task<AudioUploadResult> UploadQuestionAsync(Guid questionId, string fileName, Stream data, CancellationToken ct)
    {
        await RequireQuestionAsync(questionId);
        return await UploadAsync(questionAudio, a => a.QuestionId == questionId,
            () => new QuestionAudio { QuestionId = questionId }, $"questions/{questionId}", fileName, data, ct);
    }

    public async Task<AudioUploadResult> UploadOptionAsync(Guid optionId, string fileName, Stream data, CancellationToken ct)
    {
        var option = await RequireOptionAsync(optionId);
        var parent = await RequireQuestionAsync(option.QuestionId);
        if (parent.QuestionType == QuestionType.Essay)
            throw new InvalidRequestException("Essay questions cannot have answer-option audio.");
        return await UploadAsync(optionAudio, a => a.OptionId == optionId,
            () => new QuestionOptionAudio { OptionId = optionId }, $"question-options/{optionId}", fileName, data, ct);
    }

    public async Task<AudioPlaybackDto> GetQuestionAsync(Guid questionId, CancellationToken ct)
    {
        await RequireQuestionAsync(questionId);
        return await ReadAsync(questionAudio, a => a.QuestionId == questionId, ct);
    }

    public async Task<AudioPlaybackDto> GetOptionAsync(Guid optionId, CancellationToken ct)
    {
        await RequireOptionAsync(optionId);
        return await ReadAsync(optionAudio, a => a.OptionId == optionId, ct);
    }

    public async Task RemoveQuestionAudioAsync(Guid questionId, CancellationToken ct = default)
    {
        await RequireQuestionAsync(questionId);
        await DeleteAsync(questionAudio, a => a.QuestionId == questionId, ct);
    }

    public async Task RemoveOptionAudioAsync(Guid optionId, CancellationToken ct = default)
    {
        await RequireOptionAsync(optionId);
        await DeleteAsync(optionAudio, a => a.OptionId == optionId, ct);
    }

    private async Task DeleteAsync<T>(IGenericRepository<T> repository, Expression<Func<T, bool>> predicate,
        CancellationToken ct) where T : class, IStoredAudio
    {
        var audio = await repository.GetQueryable().SingleOrDefaultAsync(predicate, ct);
        if (audio is null) return;
        // Delete the immutable S3 object first. A storage failure leaves metadata available for retry.
        // S3 DeleteObject also succeeds for an already missing key, allowing recovery after a DB failure.
        await storage.DeleteAsync(audio.Bucket, audio.ObjectKey, ct);
        repository.Remove(audio);
        try { await repository.SaveChangesAsync(); }
        catch (DbUpdateException) { throw new AudioConflictException(); }
    }

    private async Task<Question> RequireQuestionAsync(Guid id) =>
        await questions.GetByIdAsync(id) ?? throw new EntityNotFoundException("Question", id);
    private async Task<QuestionOption> RequireOptionAsync(Guid id) =>
        await options.GetByIdAsync(id) ?? throw new EntityNotFoundException("Question option", id);

    private async Task<AudioUploadResult> UploadAsync<T>(IGenericRepository<T> repository, Expression<Func<T, bool>> predicate,
        Func<T> create, string folder, string fileName, Stream data, CancellationToken ct) where T : class, IStoredAudio
    {
        fileName = Path.GetFileName(fileName.Replace('\\', '/'));
        if (fileName.Length > 255) throw new InvalidRequestException("The file name must not exceed 255 characters.");
        using var mp3 = await Mp3Upload.ReadAsync(fileName, data, ct);
        var audio = await repository.GetQueryable().SingleOrDefaultAsync(predicate, ct);
        var created = audio is null;
        var hash = Convert.ToHexString(SHA256.HashData(mp3.GetBuffer().AsSpan(0, (int)mp3.Length))).ToLowerInvariant();
        // Replaying an identical completed request must not upload another object or change metadata.
        if (audio is not null && audio.ContentSha256 == hash && audio.OriginalFileName == fileName &&
            audio.Bucket == settings.Value.BucketName && await storage.ExistsAsync(audio.Bucket, audio.ObjectKey, ct))
            return new AudioUploadResult(Map(audio), false);
        var previousBucket = audio?.Bucket;
        var previousKey = audio?.ObjectKey;
        var bucket = settings.Value.BucketName;
        var prefix = settings.Value.KeyPrefix.Trim('/');
        var key = $"{(prefix.Length == 0 ? "" : prefix + "/")}{folder}/{Guid.NewGuid():N}.mp3";
        await storage.UploadAsync(bucket, key, mp3, ct);
        try
        {
            if (audio is null) { audio = create(); await repository.AddAsync(audio); }
            audio.Bucket = bucket;
            audio.ObjectKey = key;
            audio.OriginalFileName = fileName;
            audio.ContentType = "audio/mpeg";
            audio.SizeBytes = mp3.Length;
            audio.ContentSha256 = hash;
            audio.UploadedAt = DateTimeOffset.UtcNow;
            audio.Revision = Guid.NewGuid();
            await repository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            await CleanupAsync(bucket, key);
            throw new AudioConflictException();
        }
        catch
        {
            await CleanupAsync(bucket, key);
            throw;
        }
        // Failed best-effort cleanup must not turn a committed upload into a reported failure.
        if (previousBucket is not null && previousKey is not null) await CleanupAsync(previousBucket, previousKey);
        return new AudioUploadResult(Map(audio), created);
    }

    private async Task<AudioPlaybackDto> ReadAsync<T>(IGenericRepository<T> repository, Expression<Func<T, bool>> predicate,
        CancellationToken ct) where T : class, IStoredAudio
    {
        var audio = await repository.GetQueryable().AsNoTracking().SingleOrDefaultAsync(predicate, ct)
            ?? throw new EntityNotFoundException("Audio", Guid.Empty);
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
        var url = await storage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expiresAt, ct);
        return new AudioPlaybackDto(Map(audio), url, expiresAt);
    }

    private async Task CleanupAsync(string bucket, string key)
    {
        try { await storage.DeleteAsync(bucket, key, CancellationToken.None); }
        catch (AudioStorageException)
        {
            logger.LogWarning("A superseded or uncommitted S3 audio object needs cleanup: {Bucket}/{Key}", bucket, key);
        }
    }

    private static AudioFileDto Map(IStoredAudio audio) =>
        new(audio.AudioId, audio.OriginalFileName, audio.ContentType, audio.SizeBytes, audio.UploadedAt);
}
