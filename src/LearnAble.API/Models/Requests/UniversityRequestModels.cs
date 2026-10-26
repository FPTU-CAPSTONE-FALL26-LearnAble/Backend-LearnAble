using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public class CreateUniversityRequestModel
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Website { get; set; }
    public string Subdomain { get; set; } = string.Empty;
    public string EmailDomain { get; set; } = string.Empty;
    public string Timezone { get; set; } = "Asia/Ho_Chi_Minh";
    public string? LogoUrl { get; set; }
    public string? PrimaryColor { get; set; }
}

public class UpdateUniversityRequestModel
{
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Website { get; set; }
    public string Timezone { get; set; } = "Asia/Ho_Chi_Minh";
    public string? LogoUrl { get; set; }
    public string? PrimaryColor { get; set; }
}

public class UniversityQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public UniversityStatus? Status { get; set; }
    public string SortBy { get; set; } = "Code";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
