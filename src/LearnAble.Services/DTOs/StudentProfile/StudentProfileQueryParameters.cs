using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public class StudentProfileQueryParameters
{
    public Guid? UserId { get; set; }
    public Guid? MajorId { get; set; }
    public Guid? SpecializationId { get; set; }
    public Guid? CurriculumId { get; set; }
    public EnrollmentStatus? EnrollmentStatus { get; set; }
    public short? IntakeYear { get; set; }

    public string SortBy { get; set; } = "CreatedAt";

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
