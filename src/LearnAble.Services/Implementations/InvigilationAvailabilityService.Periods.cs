using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class InvigilationAvailabilityService
{
    public Task<PagedResult<InvigilationPeriodDto>> GetPeriodsAsync(Guid actorId, bool lecturerView, InvigilationQuery query, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, lecturerView, ct);
        var page = await _repository.GetPeriodsAsync(lecturerView, Filter(query), ct);
        return Page(page.Items.Select(row => Map(row.Period, row.SlotCount, row.RegistrationCount)).ToList(), page.TotalCount, query);
    });
    public Task<InvigilationPeriodDetailDto> GetPeriodAsync(Guid actorId, Guid id, bool lecturerView, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, lecturerView, ct);
        var period = Found(await _repository.GetPeriodAsync(id, ct));
        Require(!lecturerView || period.Status != InvigilationPeriodStatus.Draft, "RESOURCE_NOT_FOUND", "Period not found.", InvigilationAvailabilityError.NotFound);
        var slots = await _repository.GetSlotsAsync(id, ct);
        var count = await _repository.GetRegistrationsAsync(id, Filter(new InvigilationQuery(PageSize: 1)), ct);
        var own = lecturerView ? await _repository.GetOwnAsync(id, actorId, ct) : [];
        return new InvigilationPeriodDetailDto(Map(period, slots.Count, count.TotalCount), slots.Select(Map).ToList(), own.Select(choice => choice.SlotId).ToList());
    });
    public Task<InvigilationPeriodDto> CreatePeriodAsync(Guid actorId, InvigilationPeriodRequest request, CancellationToken ct) => Run(async () =>
    {
        var actor = await Actor(actorId, false, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var semester = Found(await _repository.GetSemesterAsync(request.SemesterId, ct));
        ValidatePeriod(request, semester);
        var period = new InvigilationRegistrationPeriod { UniversityId = actor.UniversityId!.Value, CreatedBy = actorId, CreatedAt = Now(), UpdatedAt = Now() };
        Apply(period, request);
        _repository.AddPeriod(period);
        Audit(period, actorId, "CreateInvigilationPeriod", new { period.Name });
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(period, 0, 0);
    });
    public Task<InvigilationPeriodDto> UpdatePeriodAsync(Guid actorId, Guid id, Guid revision, InvigilationPeriodRequest request, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var period = Found(await _repository.GetPeriodAsync(id, ct));
        Draft(period);
        Revision(revision, period.Revision);
        var semester = Found(await _repository.GetSemesterAsync(request.SemesterId, ct)); ValidatePeriod(request, semester);
        var slots = await _repository.GetSlotsAsync(id, ct);
        foreach (var slot in slots) ValidateSlot(request.ExamFromDate, request.ExamToDate, new(slot.Name, slot.StartsAt, slot.EndsAt));
        Apply(period, request);
        Touch(period);
        Audit(period, actorId, "UpdateInvigilationPeriod", new { period.Name });
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return Map(period, slots.Count, 0);
    });
    public async Task DeletePeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct)
    {
        await Run(async () =>
        {
            await Actor(actorId, false, ct);
            await using var transaction = await _repository.BeginWriteAsync(ct);
            var period = Found(await _repository.GetPeriodAsync(id, ct));
            Draft(period);
            Revision(revision, period.Revision);
            _repository.RemoveSlots(await _repository.GetSlotsAsync(id, ct));
            _repository.RemovePeriod(period);
            Audit(period, actorId, "DeleteInvigilationPeriod", new { period.Name });
            await _repository.SaveAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return true;
        });
    }
    public Task<InvigilationPeriodDto> OpenPeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct) => ChangeStatus(actorId, id, revision, InvigilationPeriodStatus.Open, ct);
    public Task<InvigilationPeriodDto> ClosePeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct) => ChangeStatus(actorId, id, revision, InvigilationPeriodStatus.Closed, ct);
    public Task<InvigilationPeriodDto> CancelPeriodAsync(Guid actorId, Guid id, Guid revision, CancellationToken ct) => ChangeStatus(actorId, id, revision, InvigilationPeriodStatus.Cancelled, ct);
    private Task<InvigilationPeriodDto> ChangeStatus(Guid actorId, Guid id, Guid revision, InvigilationPeriodStatus next, CancellationToken ct) => Run(async () =>
    {
        await Actor(actorId, false, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var period = Found(await _repository.GetPeriodAsync(id, ct));
        Revision(revision, period.Revision);
        var slots = await _repository.GetSlotsAsync(id, ct);
        if (next == InvigilationPeriodStatus.Open)
        {
            Draft(period);
            Require(slots.Count > 0 && period.RegistrationClosesAt > Now(), "PERIOD_NOT_READY", "Add future slots and a future registration deadline before opening.");
            Require(slots.All(slot => slot.StartsAt > Now() && period.RegistrationClosesAt < slot.StartsAt), "INVALID_REGISTRATION_DEADLINE", "Registration must close before the first future slot starts.");
        }
        else if (next == InvigilationPeriodStatus.Closed)
            Require(period.Status == InvigilationPeriodStatus.Open, "PERIOD_NOT_OPEN", "Only Open periods can be closed.");
        else
        {
            Require(period.Status != InvigilationPeriodStatus.Cancelled, "PERIOD_CANCELLED", "Period is already cancelled.");
            Require(!await _repository.HasReservedWorkAsync(id, ct), "PERIOD_IN_USE", "Resolve active exam assignments before cancelling this period.");
        }
        period.Status = next;
        Touch(period);
        Audit(period, actorId, "ChangeInvigilationPeriodStatus", new { status = next.ToString() });
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        var registrations = await _repository.GetRegistrationsAsync(id, Filter(new InvigilationQuery(PageSize: 1)), ct);
        return Map(period, slots.Count, registrations.TotalCount);
    });
    private static void Apply(InvigilationRegistrationPeriod period, InvigilationPeriodRequest request)
    {
        period.SemesterId = request.SemesterId;
        period.Name = request.Name.Trim();
        period.Description = request.Description;
        period.ExamFromDate = request.ExamFromDate;
        period.ExamToDate = request.ExamToDate;
        period.RegistrationOpensAt = request.RegistrationOpensAt.ToUniversalTime();
        period.RegistrationClosesAt = request.RegistrationClosesAt.ToUniversalTime();
    }
    private static void ValidatePeriod(InvigilationPeriodRequest request, Semester semester)
    {
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim().Length <= 250 && request.Description?.Length is not > 4000 &&
            request.ExamFromDate <= request.ExamToDate && request.ExamFromDate >= semester.StartDate && request.ExamToDate <= semester.EndDate &&
            request.RegistrationOpensAt < request.RegistrationClosesAt,
            "INVALID_PERIOD", "Invalid name, registration window or exam dates outside the semester.", InvigilationAvailabilityError.InvalidRequest);
    }
}
