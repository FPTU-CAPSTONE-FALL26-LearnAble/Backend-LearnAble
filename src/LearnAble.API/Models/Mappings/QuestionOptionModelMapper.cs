using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class QuestionOptionModelMapper
{
    public static CreateQuestionOptionRequest ToServiceDto(this CreateQuestionOptionRequestModel model) =>
        new(model.QuestionId, model.Content, model.IsCorrect, model.DisplayOrder);

    public static UpdateQuestionOptionRequest ToServiceDto(this UpdateQuestionOptionRequestModel model) =>
        new(model.Content, model.IsCorrect, model.DisplayOrder);

    public static QuestionOptionQueryParameters ToServiceDto(this QuestionOptionQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            QuestionId = model.QuestionId,
            IsCorrect = model.IsCorrect,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static QuestionOptionResponseModel ToResponseModel(this QuestionOptionDto dto) =>
        new()
        {
            OptionId = dto.OptionId,
            QuestionId = dto.QuestionId,
            Content = dto.Content,
            IsCorrect = dto.IsCorrect,
            DisplayOrder = dto.DisplayOrder,
            CreatedAt = dto.CreatedAt
        };

    public static PagedResponseModel<QuestionOptionResponseModel> ToResponseModel(this PagedResult<QuestionOptionDto> paged) =>
        new()
        {
            Items = paged.Items.Select(o => o.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
