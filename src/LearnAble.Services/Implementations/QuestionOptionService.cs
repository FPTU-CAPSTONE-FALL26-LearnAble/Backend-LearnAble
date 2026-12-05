using LearnAble.BE.Services.Questions;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public class QuestionOptionService : IQuestionOptionService
{
    private readonly IQuestionOptionRepository _optionRepository;
    private readonly IQuestionRepository _questionRepository;
    private readonly IQuestionAudioService _audioService;
    private readonly IExamAuthoringRepository _examRepository;
    private readonly IQuestionAudioGenerationScheduler? _audioGeneration;

    public QuestionOptionService(
        IQuestionOptionRepository optionRepository,
        IQuestionRepository questionRepository,
        IQuestionAudioService audioService,
        IExamAuthoringRepository examRepository,
        IQuestionAudioGenerationScheduler? audioGeneration = null
    )
    {
        _optionRepository = optionRepository;
        _questionRepository = questionRepository;
        _audioService = audioService;
        _examRepository = examRepository;
        _audioGeneration = audioGeneration;
    }

    public async Task<PagedResult<QuestionOptionDto>> GetAllAsync(QuestionOptionQueryParameters queryParameters)
    {
        var filter = new QuestionOptionFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            QuestionId = queryParameters.QuestionId,
            IsCorrect = queryParameters.IsCorrect,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _optionRepository.GetPageAsync(filter);
        return new PagedResult<QuestionOptionDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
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
        {
            throw new QuestionNotFoundException(request.QuestionId);
        }

        if (question.QuestionType is QuestionType.Essay or QuestionType.Coding)
        {
            throw new InvalidRequestException("Essay questions cannot have answer options.");
        }

        var duplicates = await _optionRepository.FindAsync(o => o.QuestionId == request.QuestionId && o.DisplayOrder == request.DisplayOrder);
        if (duplicates.Any())
        {
            throw new DuplicateDisplayOrderException(request.DisplayOrder);
        }

        var option = new QuestionOption
        {
            QuestionId = request.QuestionId,
            Content = request.Content,
            IsCorrect = request.IsCorrect,
            DisplayOrder = request.DisplayOrder
        };
        QuestionEligibility.InvalidateApproval(question);
        _questionRepository.UpdateApprovalState(question);
        await _optionRepository.AddAsync(option);
        if (_audioGeneration is not null)
        {
            await _audioGeneration.QueueNewAsync(option.QuestionId, option.OptionId, option.Content);
        }

        try
        {
            await _optionRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateDisplayOrderException(request.DisplayOrder);
        }

        return MapToDto(option);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateQuestionOptionRequest request)
    {
        var option = await _optionRepository.GetByIdAsync(id);
        if (option is null)
        {
            return false;
        }

        var question = await _questionRepository.GetByIdAsync(option.QuestionId);
        if (question is null)
        {
            throw new QuestionNotFoundException(option.QuestionId);
        }

        if (question.QuestionType is QuestionType.Essay or QuestionType.Coding)
        {
            throw new InvalidRequestException("Essay questions cannot have answer options.");
        }

        if (option.DisplayOrder != request.DisplayOrder)
        {
            var duplicates = await _optionRepository.FindAsync(o => o.QuestionId == option.QuestionId && o.DisplayOrder == request.DisplayOrder && o.OptionId != id);
            if (duplicates.Any())
            {
                throw new DuplicateDisplayOrderException(request.DisplayOrder);
            }
        }

        if (_audioGeneration is not null && !string.Equals(option.Content, request.Content, StringComparison.Ordinal))
        {
            await _audioGeneration.QueueIfChangedAsync(option.QuestionId, option.OptionId, request.Content);
        }

        option.Content = request.Content;
        option.IsCorrect = request.IsCorrect;
        option.DisplayOrder = request.DisplayOrder;
        QuestionEligibility.InvalidateApproval(question);
        _questionRepository.UpdateApprovalState(question);
        _optionRepository.Update(option);
        await _optionRepository.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var option = await _optionRepository.GetByIdAsync(id);
        if (option is null)
        {
            return false;
        }

        _ = await _questionRepository.GetByIdAsync(option.QuestionId) ?? throw new QuestionNotFoundException(option.QuestionId);
        if (await _examRepository.OptionIsReferencedAsync(option.QuestionId, id))
        {
            throw new ExamAuthoringException(ExamError.Conflict, "Option is preserved in an exam snapshot and cannot be physically deleted.");
        }

        await _audioService.RemoveOptionAudioAsync(id);
        var parent = await _questionRepository.GetByIdAsync(option.QuestionId) ?? throw new QuestionNotFoundException(option.QuestionId);
        QuestionEligibility.InvalidateApproval(parent);
        _questionRepository.UpdateApprovalState(parent);
        _optionRepository.Remove(option);
        await _optionRepository.SaveChangesAsync();
        return true;
    }

    private static QuestionOptionDto MapToDto(QuestionOption option)
    {
        return new(option.OptionId, option.QuestionId, option.Content, option.IsCorrect, option.DisplayOrder, option.CreatedAt);
    }
}
