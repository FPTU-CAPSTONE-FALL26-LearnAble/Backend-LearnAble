namespace LearnAble.BE.Services.DTOs;

public class QuestionOptionQueryParameters
{
    public string? SearchTerm { get; set; }
    public Guid? QuestionId { get; set; }
    public bool? IsCorrect { get; set; }

    public string SortBy { get; set; } = "DisplayOrder";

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
