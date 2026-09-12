using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class CurriculumModelMapper
{
    public static CreateCurriculumRequest ToServiceDto(this CreateCurriculumRequestModel model) =>
        new(model.MajorId, model.CurriculumCode, model.CurriculumName, model.Version,
            model.IntakeYear, model.EffectiveFrom, model.EffectiveTo, model.TotalCredits);

    public static UpdateCurriculumRequest ToServiceDto(this UpdateCurriculumRequestModel model) =>
        new(model.CurriculumName, model.Version, model.EffectiveFrom, model.EffectiveTo, model.TotalCredits);

    public static CurriculumQueryParameters ToServiceDto(this CurriculumQueryRequestModel model) =>
        new()
        {
            SearchTerm = model.SearchTerm,
            MajorId = model.MajorId,
            Status = model.Status,
            IntakeYear = model.IntakeYear,
            SortBy = model.SortBy,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };

    public static CurriculumResponseModel ToResponseModel(this CurriculumDto dto) =>
        new()
        {
            CurriculumId = dto.CurriculumId,
            MajorId = dto.MajorId,
            CurriculumCode = dto.CurriculumCode,
            CurriculumName = dto.CurriculumName,
            Version = dto.Version,
            IntakeYear = dto.IntakeYear,
            EffectiveFrom = dto.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            TotalCredits = dto.TotalCredits,
            Status = dto.Status.ToString(),
            ApprovedBy = dto.ApprovedBy,
            ApprovedAt = dto.ApprovedAt,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };

    public static PagedResponseModel<CurriculumResponseModel> ToResponseModel(this PagedResult<CurriculumDto> paged) =>
        new()
        {
            Items = paged.Items.Select(c => c.ToResponseModel()).ToList(),
            PageNumber = paged.PageNumber,
            PageSize = paged.PageSize,
            TotalCount = paged.TotalCount,
            TotalPages = paged.TotalPages,
            HasPreviousPage = paged.HasPreviousPage,
            HasNextPage = paged.HasNextPage
        };
}
