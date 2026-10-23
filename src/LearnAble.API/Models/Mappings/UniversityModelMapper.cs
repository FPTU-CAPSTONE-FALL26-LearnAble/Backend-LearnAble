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
            m.Website,
            m.Subdomain,
            m.EmailDomain,
            m.Timezone,
            m.LogoUrl,
            m.PrimaryColor
        );
    }

    public static UpdateUniversityRequest ToServiceDto(this UpdateUniversityRequestModel m)
    {
        return new(m.Name, m.ShortName, m.NameEn, m.Address, m.Phone, m.ContactEmail, m.Website, m.Timezone, m.LogoUrl, m.PrimaryColor);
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
            Website = d.Website,
            Subdomain = d.Subdomain,
            EmailDomain = d.EmailDomain,
            Timezone = d.Timezone,
            LogoUrl = d.LogoUrl,
            PrimaryColor = d.PrimaryColor,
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
        return new(university.UniversityId, university.Code, university.Name, university.ShortName, university.Subdomain, university.LogoUrl, university.PrimaryColor);
    }

    public static PagedResponseModel<UniversityLookupResponseModel> ToResponseModel(this PagedResult<UniversityLookupDto> page)
    {
        return PagedModelMapper.Map(page, university => university.ToResponseModel());
    }
}
