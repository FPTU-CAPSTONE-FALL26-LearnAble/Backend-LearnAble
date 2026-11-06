using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IInvigilationSchedulingPolicy
{
    Task<InvigilationSelectionCheckDto> CheckAsync(Guid slotId, Guid examSubjectId, DateTimeOffset startsAt, DateTimeOffset endsAt,
        List<Guid> lecturerIds, Guid? exceptScheduleId, CancellationToken ct);
}
