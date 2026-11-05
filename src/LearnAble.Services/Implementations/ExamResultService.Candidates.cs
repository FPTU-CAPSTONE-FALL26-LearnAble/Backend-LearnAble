using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamResultService
{
    public Task<PagedResult<ExamGraderCandidateDto>> GetCandidatesAsync(Guid scheduleId, Guid actorId, string? search, int page, int size, CancellationToken ct)
    {
        return Run(async () =>
        {
            Page(page, size);
            await Actor(actorId, UserRole.Examiner, ct);
            Found(await _repository.GetScheduleAsync(scheduleId, ct));
            Require(search is null || search.Length <= 100, "INVALID_SEARCH", "Search cannot exceed 100 characters.", ExamResultError.InvalidRequest);
            var data = await _repository.GetCandidatesAsync(search, page, size, ct);
            return new PagedResult<ExamGraderCandidateDto> { Items = data.Items.Select(c => new ExamGraderCandidateDto(c.LecturerId, c.UserCode, c.FullName, c.DepartmentId)).ToList(), TotalCount = data.TotalCount, PageNumber = page, PageSize = size };
        });
    }
}
