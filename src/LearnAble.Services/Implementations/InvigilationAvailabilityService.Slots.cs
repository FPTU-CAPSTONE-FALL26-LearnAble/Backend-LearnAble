using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class InvigilationAvailabilityService
{
    public Task<List<InvigilationSlotDto>> AddSlotsAsync(Guid actorId, Guid periodId, Guid revision, List<InvigilationSlotRequest> requests, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var period = Found(await _repository.GetPeriodAsync(periodId, ct));
        Draft(period);
        Revision(revision, period.Revision);
        Require(requests is { Count: > 0 and <= 500 } && requests.All(request => request is not null), "INVALID_SLOTS", "Supply 1..500 slots.", InvigilationAvailabilityError.InvalidRequest);
        var existing = await _repository.GetSlotsAsync(periodId, ct);
        Require(existing.Count + requests.Count <= 1000, "TOO_MANY_SLOTS", "A period supports up to 1000 slots.", InvigilationAvailabilityError.InvalidRequest);
        var created = new List<InvigilationRegistrationSlot>();
        foreach (var request in requests)
        {
            ValidateSlot(period.ExamFromDate, period.ExamToDate, request);
            Require(!existing.Concat(created).Any(slot => slot.StartsAt < request.EndsAt && request.StartsAt < slot.EndsAt), "SLOT_OVERLAP", "Slots in one period cannot overlap.");
            created.Add(new InvigilationRegistrationSlot { PeriodId = periodId, Name = request.Name.Trim(), StartsAt = request.StartsAt.ToUniversalTime(), EndsAt = request.EndsAt.ToUniversalTime(), CreatedAt = Now(), UpdatedAt = Now() });
        }
        _repository.AddSlots(created);
        Touch(period);
        Audit(period, actorId, "AddInvigilationSlots", new { slotIds = created.Select(slot => slot.SlotId) });
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return created.Select(Map).ToList();
    });
    public Task<InvigilationSlotDto> GetSlotAsync(Guid actorId, Guid periodId, Guid slotId, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct);
        return Map(Found(await _repository.GetSlotAsync(periodId, slotId, ct)));
    });
    public Task<InvigilationSlotDto> UpdateSlotAsync(Guid actorId, Guid periodId, Guid slotId, Guid revision, InvigilationSlotRequest request, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var period = Found(await _repository.GetPeriodAsync(periodId, ct));
        Draft(period);
        var slot = Found(await _repository.GetSlotAsync(periodId, slotId, ct));
        Revision(revision, slot.Revision);
        ValidateSlot(period.ExamFromDate, period.ExamToDate, request);
        var slots = await _repository.GetSlotsAsync(periodId, ct);
        Require(!slots.Any(other => other.SlotId != slotId && other.StartsAt < request.EndsAt && request.StartsAt < other.EndsAt), "SLOT_OVERLAP", "Slots in one period cannot overlap.");
        slot.Name = request.Name.Trim(); slot.StartsAt = request.StartsAt.ToUniversalTime(); slot.EndsAt = request.EndsAt.ToUniversalTime(); slot.Revision = Guid.NewGuid(); slot.UpdatedAt = Now();
        Touch(period);
        Audit(period, actorId, "UpdateInvigilationSlot", new { slotId });
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(slot);
    });
    public async Task DeleteSlotAsync(Guid actorId, Guid periodId, Guid slotId, Guid revision, CancellationToken ct)
    {
        await Run(async () =>
        {
            await Actor(actorId, false, ct);
            await using var transaction = await _repository.BeginWriteAsync(ct);
            var period = Found(await _repository.GetPeriodAsync(periodId, ct));
            Draft(period);
            var slot = Found(await _repository.GetSlotAsync(periodId, slotId, ct));
            Revision(revision, slot.Revision);
            _repository.RemoveSlots([slot]);
            Touch(period);
            Audit(period, actorId, "DeleteInvigilationSlot", new { slotId });
            await _repository.SaveAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return true;
        });
    }
    private static void ValidateSlot(DateOnly from, DateOnly to, InvigilationSlotRequest request)
    {
        var first = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(request.StartsAt, Vietnam).DateTime);
        var last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(request.EndsAt, Vietnam).DateTime);
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim().Length <= 250 && request.StartsAt < request.EndsAt && first >= from && last <= to,
            "INVALID_SLOT", "Slot must have a name and lie within the period's Vietnam calendar dates.", InvigilationAvailabilityError.InvalidRequest);
    }
}
