using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class InvigilationAvailabilityService
{
    public Task<LecturerAvailabilityDto> GetOwnAsync(Guid actorId, Guid periodId, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, true, ct);
        var period = Found(await _repository.GetPeriodAsync(periodId, ct));
        Require(period.Status != InvigilationPeriodStatus.Draft, "RESOURCE_NOT_FOUND", "Period not found.", InvigilationAvailabilityError.NotFound);
        return MapOwn(period, actorId, await _repository.GetOwnAsync(periodId, actorId, ct));
    });
    public Task<LecturerAvailabilityDto> SetOwnAsync(Guid actorId, Guid periodId, Guid revision, List<Guid> slotIds, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, true, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var period = Found(await _repository.GetPeriodAsync(periodId, ct));
        Require(period.Status != InvigilationPeriodStatus.Draft, "RESOURCE_NOT_FOUND", "Period not found.", InvigilationAvailabilityError.NotFound);
        Require(CanRegister(period), "REGISTRATION_CLOSED", "Registration is not currently open.");
        Require(slotIds is { Count: <= 1000 } && !slotIds.Contains(Guid.Empty) && slotIds.Distinct().Count() == slotIds.Count,
            "INVALID_SELECTION", "Supply unique nonempty slot IDs (at most 1000).", InvigilationAvailabilityError.InvalidRequest);
        var choices = await _repository.GetOwnAsync(periodId, actorId, ct);
        Revision(revision, MapOwn(period, actorId, choices).Revision);
        var slots = await _repository.GetSlotsAsync(periodId, ct);
        Require(slotIds.All(id => slots.Any(slot => slot.SlotId == id)), "SLOT_NOT_FOUND", "A selected slot was not found in this period.", InvigilationAvailabilityError.NotFound);
        var added = slots.Where(slot => slotIds.Contains(slot.SlotId) && choices.All(choice => choice.SlotId != slot.SlotId)).ToList();
        var removed = choices.Where(choice => !slotIds.Contains(choice.SlotId)).ToList();
        if (added.Count > 0 || removed.Count > 0)
        {
            var reservations = await _repository.GetReservationsAsync([actorId], slots.Min(slot => slot.StartsAt), slots.Max(slot => slot.EndsAt), null, ct);
            var removedSlots = slots.Where(slot => removed.Any(choice => choice.SlotId == slot.SlotId));
            Require(!removedSlots.Any(slot => reservations.Any(reservation => reservation.StartsAt < slot.EndsAt && slot.StartsAt < reservation.EndsAt)),
                "AVAILABILITY_IN_USE", "A slot supports an existing assignment. Ask the Examiner to change the assignment first.");
            Require(!added.Any(slot => reservations.Any(reservation => reservation.StartsAt < slot.EndsAt && slot.StartsAt < reservation.EndsAt)),
                "LECTURER_OVERLAP", "A new selection overlaps an existing invigilation assignment.");
            _repository.RemoveAvailability(removed);
            var created = added.Select(slot => new LecturerInvigilationAvailability { SlotId = slot.SlotId, LecturerId = actorId, RegisteredAt = Now() }).ToList();
            _repository.AddAvailability(created);
            choices = choices.Except(removed).Concat(created).ToList();
            Audit(period, actorId, "SetInvigilationAvailability", new { lecturerId = actorId, added = added.Select(slot => slot.SlotId), removed = removed.Select(choice => choice.SlotId) });
            await _repository.SaveAsync(ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        return MapOwn(period, actorId, choices);
    });
    public Task<PagedResult<InvigilationRegistrationDto>> GetRegistrationsAsync(Guid actorId, Guid periodId, InvigilationQuery query, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct); Found(await _repository.GetPeriodAsync(periodId, ct));
        var result = await _repository.GetRegistrationsAsync(periodId, Filter(query), ct);
        return Page(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });
    public Task<PagedResult<InvigilationRegistrationDto>> GetCandidatesAsync(Guid actorId, Guid periodId, Guid slotId, InvigilationQuery query, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct);
        var filter = Filter(query);
        var slot = Found(await _repository.GetSlotAsync(periodId, slotId, ct));
        Require(slot.Period.Status is InvigilationPeriodStatus.Open or InvigilationPeriodStatus.Closed, "PERIOD_NOT_USABLE", "Only Open/Closed periods can supply candidates.");
        var from = query.StartsAt?.ToUniversalTime() ?? slot.StartsAt;
        var to = query.EndsAt?.ToUniversalTime() ?? slot.EndsAt;
        Require(from >= slot.StartsAt && from < to && to <= slot.EndsAt && from > Now(), "INVALID_CANDIDATE_WINDOW", "Candidate window must be future and contained in the slot.", InvigilationAvailabilityError.InvalidRequest);
        var result = await _repository.GetCandidatesAsync(slotId, from, to, filter, ct);
        return Page(result.Items.Select(Map).ToList(), result.TotalCount, query);
    });
}
