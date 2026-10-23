using LearnAble.BE.Services.Audio;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class QuestionOptionService : IQuestionOptionService
{
    private readonly IGenericRepository<QuestionOption> _optionRepository;
    private readonly IGenericRepository<Question> _questionRepository;
    private readonly IQuestionAudioService? _audioService;
    private readonly IExamAuthoringRepository? _examRepository;

    public QuestionOptionService(
        IGenericRepository<QuestionOption> optionRepository,
        IGenericRepository<Question> questionRepository, IQuestionAudioService? audioService = null, IExamAuthoringRepository? examRepository = null)
    {
        _optionRepository = optionRepository;
        _questionRepository = questionRepository;
        _audioService = audioService; _examRepository = examRepository;
    }

    public async Task<PagedResult<QuestionOptionDto>> GetAllAsync(QuestionOptionQueryParameters queryParameters)
    {
        var query = _optionRepository.GetQueryable();

        // ---- Search: Content ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(o => o.Content.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.QuestionId.HasValue)
        {
            query = query.Where(o => o.QuestionId == queryParameters.QuestionId.Value);
        }
        if (queryParameters.IsCorrect.HasValue)
        {
            query = query.Where(o => o.IsCorrect == queryParameters.IsCorrect.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "DisplayOrder" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "content" => isDescending
                ? query.OrderByDescending(o => o.Content)
                : query.OrderBy(o => o.Content),
            "createdat" => isDescending
                ? query.OrderByDescending(o => o.CreatedAt)
                : query.OrderBy(o => o.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(o => o.DisplayOrder)
                : query.OrderBy(o => o.DisplayOrder)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<QuestionOptionDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<QuestionOptionDto?> GetByIdAsync(Guid id)
    {
        var option = await _optionRepository.GetByIdAsync(id);
        return option is null ? null : MapToDto(option);
    }

    public async Task<QuestionOptionDto> CreateAsync(CreateQuestionOptionRequest request)
    {
        var question = await _questionRepository.GetByIdAsync(request.QuestionId);
        if (question is null)
            throw new QuestionNotFoundException(request.QuestionId);

        if (question.QuestionType == QuestionType.Essay)
            throw new InvalidRequestException("Essay questions cannot have answer options.");

        var duplicates = await _optionRepository.FindAsync(o =>
            o.QuestionId == request.QuestionId && o.DisplayOrder == request.DisplayOrder);
        if (duplicates.Any())
            throw new DuplicateDisplayOrderException(request.DisplayOrder);

        var option = new QuestionOption
        {
            QuestionId = request.QuestionId,
            Content = request.Content,
            IsCorrect = request.IsCorrect,
            DisplayOrder = request.DisplayOrder
        };

        await _optionRepository.AddAsync(option);
        try
        {
            await _optionRepository.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new DuplicateDisplayOrderException(request.DisplayOrder);
        }

        return MapToDto(option);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateQuestionOptionRequest request)
    {
        var option = await _optionRepository.GetByIdAsync(id);
        if (option is null) return false;

        var question = await _questionRepository.GetByIdAsync(option.QuestionId);
        if (question is null)
            throw new QuestionNotFoundException(option.QuestionId);
        if (question.QuestionType == QuestionType.Essay)
            throw new InvalidRequestException("Essay questions cannot have answer options.");

        if (option.DisplayOrder != request.DisplayOrder)
        {
            var duplicates = await _optionRepository.FindAsync(o =>
                o.QuestionId == option.QuestionId
                && o.DisplayOrder == request.DisplayOrder
                && o.OptionId != id);
            if (duplicates.Any())
                throw new DuplicateDisplayOrderException(request.DisplayOrder);
        }

        option.Content = request.Content;
        option.IsCorrect = request.IsCorrect;
        option.DisplayOrder = request.DisplayOrder;

        _optionRepository.Update(option);
        await _optionRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var option = await _optionRepository.GetByIdAsync(id);
        if (option is null) return false;

        if (_examRepository is not null && await _examRepository.OptionIsReferencedAsync(option.QuestionId, id))
            throw new ExamAuthoringException(ExamError.Conflict, "Option is preserved in an exam snapshot and cannot be physically deleted.");
        if (_audioService is not null) await _audioService.RemoveOptionAudioAsync(id);
        _optionRepository.Remove(option);
        await _optionRepository.SaveChangesAsync();
        return true;
    }

    private static QuestionOptionDto MapToDto(QuestionOption option) => new(
        option.OptionId, option.QuestionId, option.Content, option.IsCorrect,
        option.DisplayOrder, option.CreatedAt);
}
