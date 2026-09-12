using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Services.Implementations;

public class TopicService : ITopicService
{
    private const string EntityName = "Topic";

    private readonly IGenericRepository<Topic> _topicRepository;
    private readonly IGenericRepository<Subject> _subjectRepository;
    private readonly IGenericRepository<Syllabus> _syllabusRepository;

    public TopicService(
        IGenericRepository<Topic> topicRepository,
        IGenericRepository<Subject> subjectRepository,
        IGenericRepository<Syllabus> syllabusRepository)
    {
        _topicRepository = topicRepository;
        _subjectRepository = subjectRepository;
        _syllabusRepository = syllabusRepository;
    }

    public async Task<PagedResult<TopicDto>> GetAllAsync(TopicQueryParameters queryParameters)
    {
        var query = _topicRepository.GetQueryable();

        // ---- Search: Name (topic_code is optional so it is not searched) ----
        if (!string.IsNullOrWhiteSpace(queryParameters.SearchTerm))
        {
            var term = queryParameters.SearchTerm.Trim().ToLower();
            query = query.Where(t => t.TopicName.ToLower().Contains(term));
        }

        // ---- Filter ----
        if (queryParameters.SubjectId.HasValue)
        {
            query = query.Where(t => t.SubjectId == queryParameters.SubjectId.Value);
        }
        if (queryParameters.SyllabusId.HasValue)
        {
            query = query.Where(t => t.SyllabusId == queryParameters.SyllabusId.Value);
        }
        if (queryParameters.IsActive.HasValue)
        {
            query = query.Where(t => t.IsActive == queryParameters.IsActive.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(queryParameters.SortBy) ? "DisplayOrder" : queryParameters.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();

        query = sortField switch
        {
            "topicname" => isDescending
                ? query.OrderByDescending(t => t.TopicName)
                : query.OrderBy(t => t.TopicName),
            "topiccode" => isDescending
                ? query.OrderByDescending(t => t.TopicCode)
                : query.OrderBy(t => t.TopicCode),
            "createdat" => isDescending
                ? query.OrderByDescending(t => t.CreatedAt)
                : query.OrderBy(t => t.CreatedAt),
            _ => isDescending
                ? query.OrderByDescending(t => t.DisplayOrder)
                : query.OrderBy(t => t.DisplayOrder)
        };

        // ---- Paging ----
        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((queryParameters.PageNumber - 1) * queryParameters.PageSize)
            .Take(queryParameters.PageSize)
            .ToListAsync();

        return new PagedResult<TopicDto>
        {
            Items = items.Select(MapToDto).ToList(),
            PageNumber = queryParameters.PageNumber,
            PageSize = queryParameters.PageSize,
            TotalCount = totalCount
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
            throw new EntityNotFoundException("Subject", request.SubjectId);

        if (request.SyllabusId.HasValue)
        {
            var syllabus = await _syllabusRepository.GetByIdAsync(request.SyllabusId.Value);
            if (syllabus is null)
                throw new EntityNotFoundException("Syllabus", request.SyllabusId.Value);
        }

        // Unique is (subject_id, topic_code), and topic_code is optional:
        // Postgres treats NULLs as distinct, so only a supplied code can clash.
        if (!string.IsNullOrWhiteSpace(request.TopicCode))
        {
            var existing = await _topicRepository.FindAsync(t =>
                t.SubjectId == request.SubjectId
                && t.TopicCode != null
                && t.TopicCode.ToLower() == request.TopicCode.ToLower());
            if (existing.Any())
                throw new DuplicateCodeException(EntityName, request.TopicCode);
        }

        var topic = new Topic
        {
            SubjectId = request.SubjectId,
            SyllabusId = request.SyllabusId,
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
        catch (DbUpdateException)
        {
            throw new DuplicateCodeException(EntityName, request.TopicCode ?? string.Empty);
        }

        return MapToDto(topic);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdateTopicRequest request)
    {
        var topic = await _topicRepository.GetByIdAsync(id);
        if (topic is null) return false;

        topic.TopicName = request.TopicName;
        topic.Description = request.Description;
        topic.DisplayOrder = request.DisplayOrder;
        topic.UpdatedAt = DateTimeOffset.UtcNow;

        _topicRepository.Update(topic);
        await _topicRepository.SaveChangesAsync();
        return true;
    }

    public Task<bool> DeactivateAsync(Guid id) => SetActiveAsync(id, false);

    public Task<bool> ActivateAsync(Guid id) => SetActiveAsync(id, true);

    private async Task<bool> SetActiveAsync(Guid id, bool isActive)
    {
        var topic = await _topicRepository.GetByIdAsync(id);
        if (topic is null) return false;

        topic.IsActive = isActive;
        topic.UpdatedAt = DateTimeOffset.UtcNow;

        _topicRepository.Update(topic);
        await _topicRepository.SaveChangesAsync();
        return true;
    }

    private static TopicDto MapToDto(Topic topic) => new(
        topic.TopicId, topic.SubjectId, topic.SyllabusId, topic.TopicCode, topic.TopicName,
        topic.Description, topic.DisplayOrder, topic.IsActive, topic.CreatedAt, topic.UpdatedAt);
}
