using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Coding;

public sealed class CodingQuestionService(IQuestionRepository questions, ICodingRepository coding, IUniversityAccessContext access,
    IJudge0Client judge, CodingLanguageRegistry languages, IQuestionAudioGenerationScheduler? audio = null)
{
    public async Task<CodingQuestionDefinition?> GetAsync(Guid id, CancellationToken token) =>
        CodingQuestionRules.Read((await ReadableAsync(id, token)).CodingConfigurationJson);

    public async Task<CodingQuestionDefinition> SaveAsync(Guid id, CodingQuestionDefinition definition, CancellationToken token)
    {
        var json = CodingQuestionRules.Write(definition);
        await using var transaction = await questions.BeginApprovalAsync(token);
        var question = await OwnedAsync(id, token);
        if (question.Status == QuestionStatus.Archived)
        {
            throw new ExamAuthoringException(ExamError.Conflict, "Archived Coding questions cannot be edited.");
        }

        question.CodingConfigurationJson = json;
        if (audio is not null)
        {
            foreach (var segment in Questions.QuestionSpokenText.CodingSegments(json))
            {
                await audio.QueueCodingAsync(id, segment.Segment, segment.Text, token);
            }
        }
        question.Status = QuestionStatus.Draft;
        question.UpdatedAt = DateTimeOffset.UtcNow;
        coding.Audit(new AuditLog
        {
            ActorId = question.CreatedBy,
            EntityId = id,
            EntityType = "Question",
            Action = "UpdateCodingConfiguration",
            Changes = JsonSerializer.Serialize(new { universityId = access.UniversityId })
        });
        await questions.SaveChangesAsync(token);
        if (transaction is not null)
        {
            await transaction.CommitAsync(token);
        }

        return definition;
    }

    public async Task ValidateAsync(Guid id, CancellationToken token)
    {
        var definition = await GetAsync(id, token);
        if (!CodingQuestionRules.IsValid(definition))
        {
            throw new InvalidRequestException("Save a valid Coding configuration before validating.");
        }

        try
        {
            var available = await languages.AvailableAsync(judge, token);
            if (CodingQuestionRules.Languages(definition!).Keys.Any(code => !available.ContainsKey(code)))
            {
                throw new ExamAuthoringException(ExamError.Conflict, "A selected runtime is unavailable on Judge0.");
            }
        }
        catch (Judge0Exception)
        {
            throw new ExamAuthoringException(ExamError.Conflict, "The configured runtimes could not be verified.");
        }
    }

    private async Task<Question> ReadableAsync(Guid id, CancellationToken token)
    {
        var data = await questions.GetBankQuestionAsync(id, token);
        if (data is null || access.Role != "Lecturer" || data.Question.QuestionType != QuestionType.Coding ||
            data.Question.Topic.Subject.UniversityId != access.UniversityId ||
            (data.Question.CreatedBy != access.UserId && (data.Question.Purpose != QuestionPurpose.Practice || data.Question.Status != QuestionStatus.Active)))
        { throw new ExamAuthoringException(ExamError.NotFound, "Coding question not found."); }
        return data.Question;
    }

    private async Task<Question> OwnedAsync(Guid id, CancellationToken token)
    {
        var data = await questions.GetBankQuestionAsync(id, token);
        if (data is null || access.Role != "Lecturer" || data.Question.QuestionType != QuestionType.Coding ||
            data.Question.CreatedBy != access.UserId || data.Question.Topic.Subject.UniversityId != access.UniversityId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Coding question not found.");
        }

        return data.Question;
    }
}
