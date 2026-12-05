using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using P = LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.Implementations;

public sealed class QuestionCopyService(IQuestionRepository questions, IQuestionService reader, IUniversityAccessContext actor,
    IQuestionAudioGenerationScheduler audio, IExamObjectStorage storage, IOptions<QuestionImageSettings> settings,
    ILogger<QuestionCopyService> logger) : IQuestionCopyService
{
    public async Task<QuestionDto> CopyAsync(Guid id, QuestionPurpose targetPurpose, CancellationToken ct)
    {
        if (actor.Role != "Lecturer" || !actor.UserId.HasValue)
        { throw new AccessDeniedException("An active Lecturer and valid Purpose are required."); }
        if (!Enum.IsDefined(targetPurpose)) { throw new InvalidRequestException("Invalid question Purpose."); }
        var staged = new List<(string Bucket, string Key)>();
        var committed = false;
        try
        {
            await using var transaction = await questions.BeginApprovalAsync(ct);
            var bank = await questions.GetBankQuestionAsync(id, ct) ?? throw new EntityNotFoundException("Question", id);
            var source = bank.Question;
            if (source.Topic.Subject.UniversityId != actor.UniversityId ||
                (source.CreatedBy != actor.UserId && (source.Purpose != P.QuestionPurpose.Practice || source.Status != P.QuestionStatus.Active)))
            { throw new EntityNotFoundException("Question", id); }
            if (source.Purpose == P.QuestionPurpose.Practice && targetPurpose == QuestionPurpose.Official)
            { throw new InvalidRequestException("A shared Practice question cannot be converted into an Official question."); }
            var copy = new Question
            {
                TopicId = source.TopicId, ExamTypeId = source.ExamTypeId, CreatedBy = actor.UserId.Value,
                CreatorRole = P.UserRole.Lecturer, Purpose = (P.QuestionPurpose)(int)targetPurpose,
                Content = source.Content, QuestionType = source.QuestionType, Difficulty = source.Difficulty,
                DefaultScore = source.DefaultScore, ReferenceAnswer = source.ReferenceAnswer, GradingCriteria = source.GradingCriteria,
                AnswerFormat = source.AnswerFormat, MaxWords = source.MaxWords, CodingConfigurationJson = source.CodingConfigurationJson,
                ImageRevision = Guid.NewGuid(), Status = P.QuestionStatus.Draft
            };
            foreach (var option in bank.Options)
            {
                copy.Options.Add(new QuestionOption { QuestionId = copy.QuestionId, Content = option.Content,
                    IsCorrect = option.IsCorrect, DisplayOrder = option.DisplayOrder });
            }
            foreach (var image in source.Images)
            {
                var next = new QuestionImage
                {
                    QuestionId = copy.QuestionId, Bucket = settings.Value.BucketName,
                    ObjectKey = $"{settings.Value.KeyPrefix.Trim('/')}/{actor.UniversityId}/{copy.QuestionId}/{Guid.NewGuid():N}{Path.GetExtension(image.OriginalFileName)}",
                    OriginalFileName = image.OriginalFileName, ContentType = image.ContentType, SizeBytes = image.SizeBytes,
                    ContentSha256 = image.ContentSha256, Width = image.Width, Height = image.Height,
                    Description = image.Description, DisplayOrder = image.DisplayOrder,
                    CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
                };
                staged.Add((next.Bucket, next.ObjectKey));
                await storage.CopyAsync(image.Bucket, image.ObjectKey, next.Bucket, next.ObjectKey, ct);
                copy.Images.Add(next);
            }
            await questions.AddAsync(copy);
            await audio.QueueNewAsync(copy.QuestionId, null, Questions.QuestionSpokenText.Compose(copy), ct);
            foreach (var option in copy.Options) { await audio.QueueNewAsync(copy.QuestionId, option.OptionId, option.Content, ct); }
            foreach (var segment in Questions.QuestionSpokenText.CodingSegments(copy.CodingConfigurationJson))
            { await audio.QueueCodingAsync(copy.QuestionId, segment.Segment, segment.Text, ct); }
            await questions.SaveChangesAsync(ct);
            if (transaction is not null) { await transaction.CommitAsync(ct); }
            committed = true;
            return (await reader.GetByIdAsync(copy.QuestionId))!;
        }
        finally
        {
            if (!committed)
            {
                foreach (var asset in staged)
                {
                    try { await storage.DeleteAsync(asset.Bucket, asset.Key, CancellationToken.None); }
                    catch (Exception error) { logger.LogWarning("Copied question image cleanup required ({ErrorType}).", error.GetType().Name); }
                }
            }
        }
    }
}
