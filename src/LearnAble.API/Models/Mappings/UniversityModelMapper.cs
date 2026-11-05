using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class UniversityModelMapper
{
    public static CreateUniversityRequest ToServiceDto(this CreateUniversityRequestModel m)
    {
        return new(
            m.Code,
            m.Name,
            m.ShortName,
            m.NameEn,
            m.Address,
            m.Phone,
            m.ContactEmail,
            m.Subdomain,
            m.EmailDomain,
            m.LogoUrl);
    }

    public static UpdateUniversityRequest ToServiceDto(this UpdateUniversityRequestModel m)
    {
        return new(m.Name, m.ShortName, m.NameEn, m.Address, m.Phone, m.ContactEmail, m.LogoUrl);
    }

    public static UniversityQueryParameters ToServiceDto(this UniversityQueryRequestModel m)
    {
        return new()
        {
            SearchTerm = m.SearchTerm,
            Status = m.Status,
            SortBy = m.SortBy,
            PageNumber = m.PageNumber,
            PageSize = m.PageSize
        };
    }

    public static UniversityResponseModel ToResponseModel(this UniversityDto d)
    {
        return new()
        {
            UniversityId = d.UniversityId,
            Code = d.Code,
            Name = d.Name,
            ShortName = d.ShortName,
            NameEn = d.NameEn,
            Address = d.Address,
            Phone = d.Phone,
            ContactEmail = d.ContactEmail,
            Subdomain = d.Subdomain,
            EmailDomain = d.EmailDomain,
            LogoUrl = d.LogoUrl,
            Status = d.Status.ToString(),
            CreatedAt = d.CreatedAt,
            UpdatedAt = d.UpdatedAt
        };
    }

    public static PagedResponseModel<UniversityResponseModel> ToResponseModel(this PagedResult<UniversityDto> p)
    {
        return new()
        {
            Items = p.Items.Select(ToResponseModel).ToList(),
            PageNumber = p.PageNumber,
            PageSize = p.PageSize,
            TotalCount = p.TotalCount,
            TotalPages = p.TotalPages,
            HasPreviousPage = p.HasPreviousPage,
            HasNextPage = p.HasNextPage
        };
    }

    public static UniversityLookupResponseModel ToResponseModel(this UniversityLookupDto university)
    {
        return new(university.UniversityId, university.Code, university.Name, university.ShortName, university.Subdomain, university.LogoUrl);
    }

    public static PagedResponseModel<UniversityLookupResponseModel> ToResponseModel(this PagedResult<UniversityLookupDto> page)
    {
        return PagedModelMapper.Map(page, university => university.ToResponseModel());
    }
}
