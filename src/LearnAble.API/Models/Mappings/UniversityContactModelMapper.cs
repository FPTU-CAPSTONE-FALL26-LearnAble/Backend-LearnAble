using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;
public static class UniversityContactModelMapper
{
    public static CreateUniversityContactDto ToServiceDto(this CreateUniversityContactRequestModel x) => new(x.UniversityName, x.ContactName, x.ContactEmail, x.ContactPhone, x.Message);
    public static UpdateUniversityContactDto ToServiceDto(this UpdateUniversityContactRequestModel x) => new(x.Status!.Value, x.AdminNote);
    public static UniversityContactReceiptResponseModel ToResponseModel(this UniversityContactReceiptDto x) => new(x.RequestId, x.Status, x.CreatedAt);
    public static UniversityContactResponseModel ToResponseModel(this UniversityContactDto x) => new(x.RequestId, x.UniversityName,
        x.ContactName, x.ContactEmail, x.ContactPhone, x.Message, x.Status, x.AdminNote, x.CreatedAt, x.UpdatedAt, x.UpdatedBy, x.Revision);
    public static PagedResponseModel<UniversityContactResponseModel> ToResponseModel(this PagedResult<UniversityContactDto> x) => new()
    {
        Items = x.Items.Select(ToResponseModel).ToList(), TotalCount = x.TotalCount, PageNumber = x.PageNumber, PageSize = x.PageSize,
        TotalPages = x.TotalPages, HasPreviousPage = x.HasPreviousPage, HasNextPage = x.HasNextPage
    };
}
