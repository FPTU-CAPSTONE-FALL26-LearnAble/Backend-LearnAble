using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;
public sealed partial class ExamResultRepository
{
    public async Task<Page<ExamGraderCandidate>> GetCandidatesAsync(string? search, int page, int size, CancellationToken ct)
    {
        var query = Context.LecturerProfiles.AsNoTracking().Where(p => p.AppUser.Role == UserRole.Lecturer && p.AppUser.Status == UserStatus.Active);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p => p.AppUser.FullName.ToLower().Contains(term) || p.AppUser.UserCode.ToLower().Contains(term));
        }
        var count = await query.CountAsync(ct);
        var items = await query.OrderBy(p => p.AppUser.FullName).ThenBy(p => p.UserId).Skip((page - 1) * size).Take(size)
            .Select(p => new ExamGraderCandidate(p.UserId, p.AppUser.UserCode, p.AppUser.FullName, p.DepartmentId)).ToListAsync(ct);
        return new Page<ExamGraderCandidate>(items, count);
    }
}
