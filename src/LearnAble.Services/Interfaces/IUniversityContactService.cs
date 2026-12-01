using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.Services.Interfaces;
public interface IUniversityContactService
{
    Task<UniversityContactReceiptDto> CreateAsync(CreateUniversityContactDto request, CancellationToken ct);
    Task<PagedResult<UniversityContactDto>> ListAsync(string? search, UniversityContactStatus? status, int page, int size, CancellationToken ct);
    Task<UniversityContactDto> GetAsync(Guid id, CancellationToken ct);
    Task<UniversityContactDto> UpdateAsync(Guid id, Guid revision, UpdateUniversityContactDto request, CancellationToken ct);
}
