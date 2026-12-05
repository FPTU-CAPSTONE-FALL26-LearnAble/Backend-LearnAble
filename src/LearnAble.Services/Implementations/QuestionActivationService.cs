using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Questions;

namespace LearnAble.BE.Services.Implementations;

public sealed class QuestionActivationService : IQuestionActivationService
{
    private readonly IQuestionRepository _questions;
    private readonly IExamObjectStorage _storage;
    private readonly IUniversityAccessContext? _actor;

    public QuestionActivationService(IQuestionRepository questions, IExamObjectStorage storage, IUniversityAccessContext? actor = null)
    {
        _questions = questions;
        _storage = storage;
        _actor = actor;
    }

    public async Task ActivateQuestionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _questions.BeginApprovalAsync(cancellationToken);
        var bank = await _questions.GetBankQuestionAsync(id, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Question not found.");
        if (_actor is not null && (_actor.Role != "Lecturer" || bank.Question.CreatedBy != _actor.UserId))
        { throw new ExamAuthoringException(ExamError.NotFound, "Question not found."); }
        var inspection = QuestionEligibility.Inspect(bank, false);
        if (inspection.Question.Status == QuestionStatus.Archived)
        {
            throw new ExamAuthoringException(ExamError.Conflict, "Archived questions cannot be activated directly.");
        }

        if (inspection.Errors.Count != 0)
        {
            throw new ExamAuthoringException(ExamError.Conflict, string.Join(" ", inspection.Errors));
        }

        foreach (var audio in new[]
        {
            inspection.Audio!
        }.Concat(inspection.Audios.Values))
        {
            if (!await _storage.ExistsAsync(audio.Bucket, audio.ObjectKey, cancellationToken))
            {
                throw new ExamAuthoringException(ExamError.Conflict, "Question/option audio object is missing.");
            }
        }

        foreach (var image in inspection.Question.Images)
        {
            if (!await _storage.ExistsAsync(image.Bucket, image.ObjectKey, cancellationToken))
            {
                throw new ExamAuthoringException(ExamError.Conflict, "Question image object is missing.");
            }
        }
        inspection.Question.Status = QuestionStatus.Active;
        inspection.Question.UpdatedAt = DateTimeOffset.UtcNow;
        await _questions.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
