using LearnAble.BE.Repositories.Enums;
namespace LearnAble.BE.Services.DTOs;
public class UniversityQueryParameters
{
    public string? SearchTerm { get; set; }
    public UniversityStatus? Status { get; set; }
    public string SortBy { get; set; } = "Code";
    private int _pageNumber = 1;
    public int PageNumber { get => _pageNumber; set => _pageNumber = value < 1 ? 1 : value; }
    private int _pageSize = 10;
    public int PageSize { get => _pageSize; set => _pageSize = value is < 1 or > 100 ? 10 : value; }
}
