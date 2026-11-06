using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface IInvigilationAvailabilityService
{
    Task<PagedResult<InvigilationPeriodDto>> GetPeriodsAsync(Guid actorId, bool lecturerView, InvigilationQuery query, CancellationToken ct);
    Task<InvigilationPeriodDetailDto> GetPeriodAsync(Guid actorId, Guid id, bool lecturerView, CancellationToken ct);
    Task<InvigilationPeriodDto> CreatePeriodAsync(Guid actorId, InvigilationPeriodRequest request, CancellationToken ct);
    Task<InvigilationPeriodDto> UpdatePeriodAsync(Guid actorId, Guid id, Guid revision, InvigilationPeriodRequest request, CancellationToken ct);
    Task DeletePeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<InvigilationPeriodDto> OpenPeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<InvigilationPeriodDto> ClosePeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<InvigilationPeriodDto> CancelPeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct);
    Task<List<InvigilationSlotDto>> AddSlotsAsync(Guid actorId, Guid periodId, Guid revision, List<InvigilationSlotRequest> requests, CancellationToken ct);
    Task<InvigilationSlotDto> GetSlotAsync(Guid actorId, Guid periodId, Guid slotId, CancellationToken ct);
    Task<InvigilationSlotDto> UpdateSlotAsync(Guid actorId, Guid periodId, Guid slotId, Guid revision, InvigilationSlotRequest request, CancellationToken ct);
    Task DeleteSlotAsync(Guid actorId, Guid periodId, Guid slotId, Guid revision, CancellationToken ct);
    Task<LecturerAvailabilityDto> GetOwnAsync(Guid actorId, Guid periodId, CancellationToken ct);
    Task<LecturerAvailabilityDto> SetOwnAsync(Guid actorId, Guid periodId, Guid revision, List<Guid> slotIds, CancellationToken ct);
    Task<PagedResult<InvigilationRegistrationDto>> GetRegistrationsAsync(Guid actorId, Guid periodId, InvigilationQuery query, CancellationToken ct);
    Task<PagedResult<InvigilationRegistrationDto>> GetCandidatesAsync(Guid actorId, Guid periodId, Guid slotId, InvigilationQuery query, CancellationToken ct);
}
