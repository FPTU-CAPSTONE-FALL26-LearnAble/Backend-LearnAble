using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class QuestionService : IQuestionService
{
    private readonly IGenericRepository<Question> _questionRepository;
    private readonly IGenericRepository<Topic> _topicRepository;
    private readonly IQuestionAccessContext? _access;

    public QuestionService(
        IGenericRepository<Question> questionRepository,
        IGenericRepository<Topic> topicRepository, IQuestionAccessContext? access = null)
    {
        _questionRepository = questionRepository;
        _topicRepository = topicRepository; _access = access;
    }

    public async Task<PagedResult<QuestionDto>> GetAllAsync(QuestionQueryParameters queryParameters)
    {
        var query = _questionRepository.GetQueryable().Include(q => q.Options).AsQueryable();

        // ---- Search: Content ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(q => q.Content.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.TopicId.HasValue)
        {
            query = query.Where(q => q.TopicId == queryParameters.TopicId.Value);
        }
        if (queryParameters.CreatedBy.HasValue)
        {
            query = query.Where(q => q.CreatedBy == queryParameters.CreatedBy.Value);
        }
        if (queryParameters.QuestionType.HasValue)
        {
            query = query.Where(q => q.QuestionType == queryParameters.QuestionType.Value);
        }
        if (queryParameters.Difficulty.HasValue)
        {
            query = query.Where(q => q.Difficulty == queryParameters.Difficulty.Value);
        }
        if (queryParameters.Status.HasValue)
        {
            query = query.Where(q => q.Status == queryParameters.Status.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "-CreatedAt" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "content" => isDescending
                ? query.OrderByDescending(q => q.Content)
                : query.OrderBy(q => q.Content),
            "difficulty" => isDescending
                ? query.OrderByDescending(q => q.Difficulty)
                : query.OrderBy(q => q.Difficulty),
            "defaultscore" => isDescending
                ? query.OrderByDescending(q => q.DefaultScore)
                : query.OrderBy(q => q.DefaultScore),
            _ => isDescending
                ? query.OrderByDescending(q => q.CreatedAt)
                : query.OrderBy(q => q.CreatedAt)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<QuestionDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<QuestionDto?> GetByIdAsync(Guid id)
    {
        var question = await _questionRepository.GetQueryable()
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.QuestionId == id);

        return question is null ? null : MapToDto(question);
    }

    public async Task<QuestionDto> CreateAsync(CreateQuestionRequest request)
    {
        var topic = await _topicRepository.GetByIdAsync(request.TopicId);
        if (topic is null)
            throw new TopicNotFoundException(request.TopicId);

        ValidateEssay(request.QuestionType, request.ReferenceAnswer, request.GradingCriteria, request.MaxWords);
        var question = new Question
        {
            TopicId = request.TopicId,
            CreatedBy = request.CreatedBy,
            CreatorRole = request.CreatorRole,
            ReferenceAnswer = request.ReferenceAnswer, GradingCriteria = request.GradingCriteria, MaxWords = request.MaxWords,
            Content = request.Content,
            QuestionType = request.QuestionType,
            Difficulty = request.Difficulty,
            AudioHintText = request.AudioHintText,
            DefaultScore = request.DefaultScore,
            SourceType = request.SourceType,
            Status = QuestionStatus.Draft
        };

        await _questionRepository.AddAsync(question);
        try
        {
            await _questionRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Composite FK (created_by, creator_role) -> app_user(user_id, role): the token
            // still names a lecturer whose role changed, or the account was removed.
            throw new InvalidQuestionCreatorException(request.CreatedBy, request.CreatorRole.ToString());
        }

        return MapToDto(question);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateQuestionRequest request)
    {
        var question = await _questionRepository.GetByIdAsync(id);
        if (question is null) return false;

        if (request.QuestionType == QuestionType.Essay &&
            await _questionRepository.GetQueryable().AnyAsync(q => q.QuestionId == id && q.Options.Any()))
            throw new InvalidRequestException("Remove existing answer options before changing the question to Essay.");

        ValidateEssay(request.QuestionType, request.ReferenceAnswer, request.GradingCriteria, request.MaxWords);
        question.ReferenceAnswer = request.ReferenceAnswer; question.GradingCriteria = request.GradingCriteria; question.MaxWords = request.MaxWords;
        question.Content = request.Content;
        question.QuestionType = request.QuestionType;
        question.Difficulty = request.Difficulty;
        question.AudioHintText = request.AudioHintText;
        question.DefaultScore = request.DefaultScore;
        question.UpdatedAt = DateTimeOffset.UtcNow;

        _questionRepository.Update(question);
        await _questionRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ArchiveAsync(Guid id)
    {
        var question = await _questionRepository.GetByIdAsync(id);
        if (question is null) return false;

        question.Status = QuestionStatus.Archived;
        question.UpdatedAt = DateTimeOffset.UtcNow;

        _questionRepository.Update(question);
        await _questionRepository.SaveChangesAsync();
        return true;
    }

    private static void ValidateEssay(QuestionType type, string? answer, string? criteria, int? maxWords)
    {
        if (maxWords is <= 0 || answer?.Length > 100_000 || criteria?.Length > 100_000)
            throw new InvalidRequestException("Essay maxWords must be positive; referenceAnswer and gradingCriteria must be at most 100000 characters.");
        if (type != QuestionType.Essay && (answer is not null || criteria is not null || maxWords is not null))
            throw new InvalidRequestException("Reference answer, grading criteria and maxWords are only supported for Essay questions.");
    }

    private QuestionDto MapToDto(Question question) => new(
        question.QuestionId, question.TopicId, question.CreatedBy, question.CreatorRole,
        question.Content, question.QuestionType, question.Difficulty, question.AudioHintText,
        question.DefaultScore, question.SourceType, question.Status,
        question.CreatedAt, question.UpdatedAt,
        question.Options
            .OrderBy(o => o.DisplayOrder)
            .Select(o => new QuestionOptionDto(
                o.OptionId, o.QuestionId, o.Content, o.IsCorrect, o.DisplayOrder, o.CreatedAt))
            .ToList(),
        _access is null || _access.CanViewAnswers ? question.ReferenceAnswer : null,
        _access is null || _access.CanViewAnswers ? question.GradingCriteria : null,
        question.MaxWords);
}
