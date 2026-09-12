using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class TopicModelMapper
{
    public static CreateTopicRequest ToServiceDto(this CreateTopicRequestModel model) =>
        new(model.SubjectId, model.SyllabusId, model.TopicCode, model.TopicName,
            model.Description, model.DisplayOrder);

    public static UpdateTopicRequest ToServiceDto(this UpdateTopicRequestModel model) =>
        new(model.TopicName, model.Description, model.DisplayOrder);

    public static TopicQueryParameters ToServiceDto(this TopicQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            SubjectId = model.SubjectId,
            SyllabusId = model.SyllabusId,
            IsActive = model.IsActive,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static TopicResponseModel ToResponseModel(this TopicDto dto) =>
        new()
        {
            TopicId = dto.TopicId,
            SubjectId = dto.SubjectId,
            SyllabusId = dto.SyllabusId,
            TopicCode = dto.TopicCode,
            TopicName = dto.TopicName,
            Description = dto.Description,
            DisplayOrder = dto.DisplayOrder,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<TopicResponseModel> ToResponseModel(this PagedResult<TopicDto> paged) =>
        new()
        {
            Items = paged.Items.Select(t => t.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
