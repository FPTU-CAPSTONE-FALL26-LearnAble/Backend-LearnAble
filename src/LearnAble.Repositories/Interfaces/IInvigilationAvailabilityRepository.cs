using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IInvigilationAvailabilityRepository
{
    Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct);
    Task<bool> HasLecturerProfileAsync(Guid lecturerId, CancellationToken ct);
    Task<InvigilationRegistrationSlot?> GetPolicySlotAsync(Guid slotId, CancellationToken ct);
    Task<List<LecturerInvigilationAvailability>> GetSelectedAsync(Guid slotId, List<Guid> lecturerIds, CancellationToken ct);
    Task<Semester?> GetSemesterAsync(Guid semesterId, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginWriteAsync(CancellationToken ct);
    Task<Page<InvigilationPeriodRow>> GetPeriodsAsync(bool lecturerView, InvigilationFilter filter, CancellationToken ct);
    Task<InvigilationRegistrationPeriod?> GetPeriodAsync(Guid id, CancellationToken ct);
    Task<List<InvigilationRegistrationSlot>> GetSlotsAsync(Guid periodId, CancellationToken ct);
    Task<InvigilationRegistrationSlot?> GetSlotAsync(Guid periodId, Guid slotId, CancellationToken ct);
    Task<List<LecturerInvigilationAvailability>> GetOwnAsync(Guid periodId, Guid lecturerId, CancellationToken ct);
    Task<Page<InvigilationRegistrationRow>> GetRegistrationsAsync(Guid periodId, InvigilationFilter filter, CancellationToken ct);
    Task<Page<InvigilationRegistrationRow>> GetCandidatesAsync(Guid slotId, DateTimeOffset startsAt, DateTimeOffset endsAt, InvigilationFilter filter, CancellationToken ct);
    Task<List<InvigilationReservation>> GetReservationsAsync(List<Guid> lecturerIds, DateTimeOffset startsAt, DateTimeOffset endsAt, Guid? exceptScheduleId, CancellationToken ct);
    Task<bool> HasReservedWorkAsync(Guid periodId, CancellationToken ct);
    void AddPeriod(InvigilationRegistrationPeriod period);
    void RemovePeriod(InvigilationRegistrationPeriod period);
    void AddSlots(IEnumerable<InvigilationRegistrationSlot> slots);
    void RemoveSlots(IEnumerable<InvigilationRegistrationSlot> slots);
    void AddAvailability(IEnumerable<LecturerInvigilationAvailability> choices);
    void RemoveAvailability(IEnumerable<LecturerInvigilationAvailability> choices);
    void AddAudit(AuditLog audit);
    Task SaveAsync(CancellationToken ct);
}
