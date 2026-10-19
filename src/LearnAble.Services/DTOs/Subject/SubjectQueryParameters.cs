namespace LearnAble.BE.Services.DTOs;

public class SubjectQueryParameters
{
    public string? SearchTerm { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? UniversityId { get; set; }
    public bool? IsActive { get; set; }

    public string SortBy { get; set; } = "SubjectCode";

    private int _pageNumber = 1;
    public int PageNumber
    {
        get => _pageNumber;
        set => _pageNumber = value < 1 ? 1 : value;
    }

    private int _pageSize = 10;
    private const int MaxPageSize = 100;
    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value switch
        {
            < 1 => 10,
            > MaxPageSize => MaxPageSize,
            _ => value
        };
    }
}
