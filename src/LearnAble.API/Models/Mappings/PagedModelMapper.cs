using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class PagedModelMapper
{
    public static PagedResponseModel<TResponse> Map<TDto, TResponse>(PagedResult<TDto> page, Func<TDto, TResponse> map)
    {
        return new PagedResponseModel<TResponse>
        {
            Items = page.Items.Select(map).ToList(),
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
            TotalPages = page.TotalPages,
            HasPreviousPage = page.HasPreviousPage,
            HasNextPage = page.HasNextPage
        };
    }
}
