using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IExamTimeExtensionService
{
    Task<ExamTimeExtensionStateDto> GetAsync(Guid attemptId, Guid actorId, CancellationToken ct);
    Task<ExamTimeExtensionResultDto> ExtendAsync(Guid attemptId, Guid actorId, Guid expectedRevision, ExtendExamTimeRequest request, CancellationToken ct);
}
