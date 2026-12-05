using LearnAble.BE.Services.Questions;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public class QuestionService : IQuestionService
{
    private readonly IQuestionRepository _questionRepository;
    private readonly IGenericRepository<Topic> _topicRepository;
    private readonly IQuestionAccessContext _access;
    private readonly IUniversityAccessContext? _identity;
    private readonly IQuestionAudioGenerationScheduler? _audioGeneration;
    public QuestionService(
        IQuestionRepository questionRepository,
        IGenericRepository<Topic> topicRepository,
        IQuestionAccessContext access,
        IQuestionAudioGenerationScheduler? audioGeneration = null,
        IUniversityAccessContext? identity = null
    )
    {
        _questionRepository = questionRepository;
        _topicRepository = topicRepository;
        _access = access;
        _identity = identity;
        _audioGeneration = audioGeneration;
    }

    public async Task<PagedResult<QuestionDto>> GetAllAsync(QuestionQueryParameters queryParameters)
    {
        if (queryParameters.Purpose.HasValue && !Enum.IsDefined(queryParameters.Purpose.Value))
        { throw new InvalidRequestException("Invalid question Purpose."); }
        var filter = new QuestionFilter
        {
            Purpose = queryParameters.Purpose.HasValue ? (QuestionPurpose)(int)queryParameters.Purpose.Value : null,
            ExamTypeId = queryParameters.ExamTypeId,
            SearchTerm = queryParameters.SearchTerm,
            TopicId = queryParameters.TopicId,
            CreatedBy = queryParameters.CreatedBy,
            QuestionType = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.QuestionType),
            Difficulty = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Difficulty),
            Status = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(queryParameters.Status),
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _questionRepository.GetPageAsync(filter);
        return new PagedResult<QuestionDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<QuestionDto?> GetByIdAsync(Guid id)
    {
        var question = await _questionRepository.GetWithOptionsAsync(id);
        return question is null ? null : MapToDto(question);
    }

    private async Task<ExamType> RequireExamTypeAsync(Guid examTypeId)
    {
        if (examTypeId == Guid.Empty)
        {
            throw new InvalidRequestException("ExamTypeId is required.");
        }

        var type = await _questionRepository.GetExamTypeAsync(examTypeId);
        if (type is null || !type.IsActive)
        {
            throw new InvalidRequestException("Choose an active exam type.");
        }

        return type;
    }

    public async Task<QuestionDto> CreateAsync(CreateQuestionRequest request)
    {
        if (_identity is not null && (_identity.Role != "Lecturer" || _identity.UserId != request.CreatedBy))
        {
            throw new AccessDeniedException("Only the signed-in Lecturer can create questions.");
        }

        if (!Enum.IsDefined(request.Purpose)) { throw new InvalidRequestException("Invalid question Purpose."); }
        var examType = await RequireExamTypeAsync(request.ExamTypeId);
        var topic = await _topicRepository.GetByIdAsync(request.TopicId);
        if (topic is null)
        {
            throw new TopicNotFoundException(request.TopicId);
        }

        ValidateEssay(LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.QuestionType), request.ReferenceAnswer, request.GradingCriteria, request.MaxWords, request.AnswerFormat);
        var question = new Question
        {
            Purpose = (QuestionPurpose)(int)request.Purpose,
            ExamTypeId = examType.ExamTypeId,
            ExamType = examType,
            TopicId = request.TopicId,
            CreatedBy = request.CreatedBy,
            CreatorRole = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.CreatorRole),
            ReferenceAnswer = request.ReferenceAnswer,
            GradingCriteria = request.GradingCriteria,
            MaxWords = request.MaxWords,
            AnswerFormat = LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(request.QuestionType, request.AnswerFormat),
            Content = request.Content,
            QuestionType = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.QuestionType),
            Difficulty = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.Difficulty),
            DefaultScore = request.DefaultScore,
            Status = QuestionStatus.Draft
        };
        await _questionRepository.AddAsync(question);
        if (_audioGeneration is not null)
        {
            // Audio is generated in the background; the question is saved and returned immediately.
            await _audioGeneration.QueueNewAsync(question.QuestionId, null, question.Content);
        }

        try
        {
            await _questionRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception)when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            // Composite FK (created_by, creator_role) -> app_user(user_id, role): the token
            // still names a lecturer whose role changed, or the account was removed.
            throw new InvalidQuestionCreatorException(request.CreatedBy, request.CreatorRole.ToString());
        }

        return MapToDto(question);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateQuestionRequest request)
    {
        await using var transaction = await _questionRepository.BeginApprovalAsync(CancellationToken.None);
        var question = await _questionRepository.GetByIdAsync(id);
        if (question is null)
        {
            return false;
        }

        if (request.Purpose.HasValue && (int)request.Purpose.Value != (int)question.Purpose) { throw new InvalidRequestException("Purpose cannot be changed. Copy the question instead."); }
        var examType = await RequireExamTypeAsync(request.ExamTypeId);
        if (question.ExamTypeId != request.ExamTypeId && await _questionRepository.HasPaperReferencesAsync(id))
        {
            throw new ExamAuthoringException(ExamError.Conflict, "Question is selected in a paper. Remove Draft references or create a new question for another exam type.");
        }

        if (request.QuestionType is LearnAble.BE.Services.Enums.QuestionType.Essay or LearnAble.BE.Services.Enums.QuestionType.Coding && await _questionRepository.HasOptionsAsync(id))
        {
            throw new InvalidRequestException("Remove existing options before changing to a question type without choices.");
        }

        ValidateEssay(LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.QuestionType), request.ReferenceAnswer, request.GradingCriteria, request.MaxWords, request.AnswerFormat);
        if (question.Status == QuestionStatus.Active)
        {
            question.Status = QuestionStatus.Draft;
        }

        if (_audioGeneration is not null && !string.Equals(question.Content, request.Content, StringComparison.Ordinal))
        {
            await _audioGeneration.QueueIfChangedAsync(question.QuestionId, null, QuestionSpokenText.Compose(request.Content, question.Images));
        }

        question.ExamTypeId = examType.ExamTypeId;
        question.ExamType = examType;
        question.ReferenceAnswer = request.ReferenceAnswer;
        question.GradingCriteria = request.GradingCriteria;
        question.MaxWords = request.MaxWords;
        question.AnswerFormat = LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(request.QuestionType, request.AnswerFormat);
        question.Content = request.Content;
        if (request.QuestionType != LearnAble.BE.Services.Enums.QuestionType.Coding)
        {
            question.CodingConfigurationJson = null;
        }

        question.QuestionType = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.QuestionType);
        question.Difficulty = LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.Difficulty);
        question.DefaultScore = request.DefaultScore;
        question.UpdatedAt = DateTimeOffset.UtcNow;
        _questionRepository.Update(question);
        await _questionRepository.SaveChangesAsync();
        if (transaction is not null)
        {
            await transaction.CommitAsync();
        }

        return true;
    }

    public async Task<bool> ArchiveAsync(Guid id)
    {
        await using var transaction = await _questionRepository.BeginApprovalAsync(CancellationToken.None);
        var question = await _questionRepository.GetByIdAsync(id);
        if (question is null)
        {
            return false;
        }

        if (await _questionRepository.HasScheduledExamReferenceAsync(id, CancellationToken.None))
        {
            throw new ExamSchedulingException(ExamSchedulingError.Conflict, "Question is used by a scheduled exam and cannot be archived.");
        }

        question.Status = QuestionStatus.Archived;
        question.UpdatedAt = DateTimeOffset.UtcNow;
        _questionRepository.Update(question);
        await _questionRepository.SaveChangesAsync();
        if (transaction is not null)
        {
            await transaction.CommitAsync();
        }

        return true;
    }

    private static void ValidateEssay(
        QuestionType type,
        string? answer,
        string? criteria,
        int? maxWords,
        string? answerFormat
    )
    {
        if (!LearnAble.BE.Services.Questions.EssayAnswerFormats.Valid(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(type), answerFormat, maxWords))
        {
            throw new InvalidRequestException("Invalid Essay answer format. PlantUml cannot use MaxWords.");
        }
        if (maxWords is <= 0 || answer?.Length > 100_000 || criteria?.Length > 100_000)
        {
            throw new InvalidRequestException("Essay maxWords must be positive; referenceAnswer and gradingCriteria must be at most 100000 characters.");
        }

        if (type != QuestionType.Essay && (answer is not null || criteria is not null || maxWords is not null))
        {
            throw new InvalidRequestException("Reference answer, grading criteria and maxWords are only supported for Essay questions.");
        }
    }

    private QuestionDto MapToDto(Question question)
    {
        return new(
            question.QuestionId,
            question.TopicId,
            question.CreatedBy,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.CreatorRole),
            question.Content,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.QuestionType),
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.Difficulty),
            question.DefaultScore,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.Status),
            question.CreatedAt,
            question.UpdatedAt,
            question.Options.OrderBy(o => o.DisplayOrder).Select(o => new QuestionOptionDto(o.OptionId, o.QuestionId, o.Content, o.IsCorrect, o.DisplayOrder, o.CreatedAt)).ToList(),
            _access.CanViewAnswers ? question.ReferenceAnswer : null,
            _access.CanViewAnswers ? question.GradingCriteria : null,
            question.MaxWords,
            question.ExamTypeId,
            question.ExamType?.Code,
            question.ExamType?.Name,
            question.Images.Count,
            LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(question.QuestionType), question.AnswerFormat),
            (LearnAble.BE.Services.Enums.QuestionPurpose)(int)question.Purpose
        );
    }
}
