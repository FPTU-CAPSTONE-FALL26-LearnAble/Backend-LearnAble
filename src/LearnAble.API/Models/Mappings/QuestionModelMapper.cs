using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
public static class QuestionModelMapper
{
    // CreatedBy/CreatorRole come from the caller's JWT, never from the request body:
    // the composite FK requires creator_role to match the user's real role.
    public static CreateQuestionRequest ToServiceDto(this CreateQuestionRequestModel model, Guid createdBy, UserRole creatorRole)
    {
        return new(
            model.TopicId,
            model.Content,
            model.QuestionType,
            model.Difficulty,
            model.DefaultScore,
            createdBy,
            creatorRole,
            model.ReferenceAnswer,
            model.GradingCriteria,
            model.MaxWords,
            model.ExamTypeId,
            model.AnswerFormat, model.Purpose
        );
    }

    public static UpdateQuestionRequest ToServiceDto(this UpdateQuestionRequestModel model)
    {
        return new(
            model.Content,
            model.QuestionType,
            model.Difficulty,
            model.DefaultScore,
            model.ReferenceAnswer,
            model.GradingCriteria,
            model.MaxWords,
            model.ExamTypeId,
            model.AnswerFormat, model.Purpose
        );
    }

    public static QuestionQueryParameters ToServiceDto(this QuestionQueryRequestModel model)
    {
        return new()
        {
            Purpose = model.Purpose,
            ExamTypeId = model.ExamTypeId,
            SearchTerm = model.SearchTerm,
            TopicId = model.TopicId,
            CreatedBy = model.CreatedBy,
            QuestionType = model.QuestionType,
            Difficulty = model.Difficulty,
            Status = model.Status,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };
    }

    public static QuestionResponseModel ToResponseModel(this QuestionDto dto)
    {
        return new()
        {
            Purpose = dto.Purpose,
            ExamTypeId = dto.ExamTypeId,
            ExamTypeCode = dto.ExamTypeCode,
            ExamTypeName = dto.ExamTypeName,
            QuestionId = dto.QuestionId,
            ImageCount = dto.ImageCount,
            TopicId = dto.TopicId,
            CreatedBy = dto.CreatedBy,
            CreatorRole = dto.CreatorRole.ToString(),
            Content = dto.Content,
            ReferenceAnswer = dto.ReferenceAnswer,
            GradingCriteria = dto.GradingCriteria,
            MaxWords = dto.MaxWords,
            AnswerFormat = dto.AnswerFormat,
            QuestionType = dto.QuestionType.ToString(),
            Difficulty = dto.Difficulty.ToString(),
            DefaultScore = dto.DefaultScore,
            Status = dto.Status.ToString(),
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt,
            Options = dto.Options.Select(o => o.ToResponseModel()).ToList()
        };
    }

    public static PagedResponseModel<QuestionResponseModel> ToResponseModel(this PagedResult<QuestionDto> paged)
    {
        return new()
        {
            Items = paged.Items.Select(q => q.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
    }
}
