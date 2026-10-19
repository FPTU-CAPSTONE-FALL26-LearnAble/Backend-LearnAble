using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

public class UserQueryRequestModel
{
    public string? SearchTerm { get; set; }
    public UserRole? Role { get; set; }
    public UserStatus? Status { get; set; }
    public Guid? UniversityId { get; set; }
    /// <summary>Available values : createdAt, fullName, email. Prefix with '-' for descending.</summary>
    public string SortBy { get; set; } = "-CreatedAt";
    public string? Fields { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
