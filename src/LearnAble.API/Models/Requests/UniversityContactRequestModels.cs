using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.RequestModel;
public sealed record CreateUniversityContactRequestModel(string UniversityName, string ContactName, string ContactEmail, string ContactPhone, string Message);
public sealed record UpdateUniversityContactRequestModel(UniversityContactStatus? Status, string? AdminNote);
public sealed class UniversityContactQueryRequestModel
{
    public string? Search { get; set; }
    public UniversityContactStatus? Status { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
