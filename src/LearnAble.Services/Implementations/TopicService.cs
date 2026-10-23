using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public class TopicService : ITopicService
{
    private const string EntityName = "Topic";
    private readonly ITopicRepository _topicRepository;
    private readonly IGenericRepository<Subject> _subjectRepository;

    public TopicService(ITopicRepository topicRepository, IGenericRepository<Subject> subjectRepository)
    {
        _topicRepository = topicRepository;
        _subjectRepository = subjectRepository;
    }

    public async Task<PagedResult<TopicDto>> GetAllAsync(TopicQueryParameters queryParameters)
    {
        var filter = new TopicFilter
        {
            SearchTerm = queryParameters.SearchTerm,
            SubjectId = queryParameters.SubjectId,
            IsActive = queryParameters.IsActive,
            SortBy = queryParameters.SortBy,
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize
        };
        var page = await _topicRepository.GetPageAsync(filter);
        return new PagedResult<TopicDto>
        {
            Items = page.Items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = page.TotalCount
        };
    }

    public async Task<TopicDto?> GetByIdAsync(Guid id)
    {
        var topic = await _topicRepository.GetByIdAsync(id);
        return topic is null ? null : MapToDto(topic);
    }

    public async Task<TopicDto> CreateAsync(CreateTopicRequest request)
    {
        var subject = await _subjectRepository.GetByIdAsync(request.SubjectId);
        if (subject is null)
        {
            throw new EntityNotFoundException("Subject", request.SubjectId);
        }

        // Unique is (subject_id, topic_code), and topic_code is optional:
        // Postgres treats NULLs as distinct, so only a supplied code can clash.
        if (!string.IsNullOrWhiteSpace(request.TopicCode))
        {
            var existing = await _topicRepository.FindAsync(t => t.SubjectId == request.SubjectId && t.TopicCode != null && t.TopicCode.ToLower() == request.TopicCode.ToLower());
            if (existing.Any())
            {
                throw new DuplicateCodeException(EntityName, request.TopicCode);
            }
        }

        var topic = new Topic
        {
            SubjectId = request.SubjectId,
            TopicCode = request.TopicCode,
            TopicName = request.TopicName,
            Description = request.Description,
            DisplayOrder = request.DisplayOrder,
            IsActive = true
        };
        await _topicRepository.AddAsync(topic);
        try
        {
            await _topicRepository.SaveChangesAsync();
        }
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.UniqueConstraint)
        {
            throw new DuplicateCodeException(EntityName, request.TopicCode ?? string.Empty);
        }

        return MapToDto(topic);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateTopicRequest request)
    {
        var topic = await _topicRepository.GetByIdAsync(id);
        if (topic is null)
        {
            return false;
        }

        topic.TopicName = request.TopicName;
        topic.Description = request.Description;
        topic.DisplayOrder = request.DisplayOrder;
        topic.UpdatedAt = DateTimeOffset.UtcNow;
        _topicRepository.Update(topic);
        await _topicRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id)
    {
        return SetActiveAsync(id, false);
    }

    public Task<bool> ActivateAsync(Guid id)
    {
        return SetActiveAsync(id, true);
    }

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var topic = await _topicRepository.GetByIdAsync(id);
        if (topic is null)
        {
            return false;
        }

        topic.IsActive = isActive;
        topic.UpdatedAt = DateTimeOffset.UtcNow;
        _topicRepository.Update(topic);
        await _topicRepository.SaveChangesAsync();
        return true;
    }

    private static TopicDto MapToDto(Topic topic)
    {
        return new(
            topic.TopicId,
            topic.SubjectId,
            topic.TopicCode,
            topic.TopicName,
            topic.Description,
            topic.DisplayOrder,
            topic.IsActive,
            topic.CreatedAt,
            topic.UpdatedAt
        );
    }
}
