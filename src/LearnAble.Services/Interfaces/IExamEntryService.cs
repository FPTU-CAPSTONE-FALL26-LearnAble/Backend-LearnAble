using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;
public interface IExamEntryService
{
    Task<ExamEntryStatusDto> GetEntryStatusAsync(Guid scheduleId, Guid studentId, CancellationToken cancellationToken);
}
