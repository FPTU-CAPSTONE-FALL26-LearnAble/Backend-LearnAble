using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed partial class InvigilationAvailabilityRepository : GenericRepository<InvigilationRegistrationPeriod>, IInvigilationAvailabilityRepository
{
    public InvigilationAvailabilityRepository(LearnAbleDbContext context) : base(context) { }
    public Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken ct) => Context.AppUsers.AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId, ct);
    public Task<bool> HasLecturerProfileAsync(Guid lecturerId, CancellationToken ct) => Context.LecturerProfiles.AnyAsync(lecturer => lecturer.UserId == lecturerId, ct);
    public Task<InvigilationRegistrationSlot?> GetPolicySlotAsync(Guid slotId, CancellationToken ct) => Context.InvigilationSlots.AsNoTracking().Include(slot => slot.Period).SingleOrDefaultAsync(slot => slot.SlotId == slotId, ct);
    public Task<List<LecturerInvigilationAvailability>> GetSelectedAsync(Guid slotId, List<Guid> lecturerIds, CancellationToken ct) => Context.InvigilationAvailabilities.AsNoTracking()
        .Include(choice => choice.Lecturer).ThenInclude(lecturer => lecturer.AppUser).Where(choice => choice.SlotId == slotId && lecturerIds.Contains(choice.LecturerId)).ToListAsync(ct);
    public Task<Semester?> GetSemesterAsync(Guid semesterId, CancellationToken ct) => Context.Semesters.AsNoTracking().SingleOrDefaultAsync(semester => semester.SemesterId == semesterId, ct);

    public async Task<IRepositoryTransaction?> BeginWriteAsync(CancellationToken ct)
    {
        if (!Context.Database.IsRelational()) return null;
        var transaction = await Context.Database.BeginTransactionAsync(ct);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, ct);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<Page<InvigilationPeriodRow>> GetPeriodsAsync(bool lecturerView, InvigilationFilter filter, CancellationToken ct)
    {
        var query = Context.InvigilationPeriods.AsNoTracking().AsQueryable();
        if (lecturerView) query = query.Where(period => period.Status != InvigilationPeriodStatus.Draft);
        if (filter.SemesterId.HasValue) query = query.Where(period => period.SemesterId == filter.SemesterId);
        if (filter.Status.HasValue) query = query.Where(period => period.Status == filter.Status);
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToUpperInvariant();
            query = query.Where(period => period.Name.ToUpper().Contains(term));
        }
        var count = await query.CountAsync(ct);
        var items = await query.OrderByDescending(period => period.CreatedAt).ThenBy(period => period.PeriodId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(period => new InvigilationPeriodRow(period,
                Context.InvigilationSlots.Count(slot => slot.PeriodId == period.PeriodId),
                Context.InvigilationAvailabilities.Count(choice => choice.Slot.PeriodId == period.PeriodId))).ToListAsync(ct);
        return new(items, count);
    }
    public Task<InvigilationRegistrationPeriod?> GetPeriodAsync(Guid id, CancellationToken ct) => Context.InvigilationPeriods.Include(period => period.Semester).SingleOrDefaultAsync(period => period.PeriodId == id, ct);
    public Task<List<InvigilationRegistrationSlot>> GetSlotsAsync(Guid periodId, CancellationToken ct) => Context.InvigilationSlots.Where(slot => slot.PeriodId == periodId).OrderBy(slot => slot.StartsAt).ThenBy(slot => slot.SlotId).ToListAsync(ct);
    public Task<InvigilationRegistrationSlot?> GetSlotAsync(Guid periodId, Guid slotId, CancellationToken ct) => Context.InvigilationSlots.Include(slot => slot.Period).ThenInclude(period => period.Semester).SingleOrDefaultAsync(slot => slot.PeriodId == periodId && slot.SlotId == slotId, ct);
    public Task<List<LecturerInvigilationAvailability>> GetOwnAsync(Guid periodId, Guid lecturerId, CancellationToken ct) => Context.InvigilationAvailabilities.Where(choice => choice.Slot.PeriodId == periodId && choice.LecturerId == lecturerId).OrderBy(choice => choice.SlotId).ToListAsync(ct);

    public Task<List<InvigilationReservation>> GetReservationsAsync(List<Guid> lecturerIds, DateTimeOffset startsAt, DateTimeOffset endsAt, Guid? exceptScheduleId, CancellationToken ct) =>
        Context.InvigilatorAssignments.AsNoTracking().Where(assignment => lecturerIds.Contains(assignment.LecturerId) && assignment.Status == InvigilatorAssignmentStatus.Assigned &&
            assignment.ExamScheduleId != exceptScheduleId && assignment.ExamSchedule.Status != ExamScheduleStatus.Cancelled && assignment.ExamSchedule.Status != ExamScheduleStatus.Closed &&
            assignment.ExamSchedule.ExamShift.StartsAt < endsAt && startsAt < assignment.ExamSchedule.ExamShift.EndsAt)
            .Select(assignment => new InvigilationReservation(assignment.LecturerId, assignment.ExamScheduleId, assignment.ExamSchedule.ExamShift.StartsAt, assignment.ExamSchedule.ExamShift.EndsAt)).ToListAsync(ct);

    public async Task<bool> HasReservedWorkAsync(Guid periodId, CancellationToken ct)
    {
        if (await Context.ExamSchedules.AnyAsync(schedule => schedule.InvigilationSlotId != null && schedule.InvigilationSlot!.PeriodId == periodId &&
            schedule.Status != ExamScheduleStatus.Cancelled && schedule.Status != ExamScheduleStatus.Closed, ct)) return true;
        return await Context.InvigilationAvailabilities.AnyAsync(choice => choice.Slot.PeriodId == periodId &&
            Context.InvigilatorAssignments.Any(assignment => assignment.LecturerId == choice.LecturerId && assignment.Status == InvigilatorAssignmentStatus.Assigned &&
                assignment.ExamSchedule.Status != ExamScheduleStatus.Cancelled && assignment.ExamSchedule.Status != ExamScheduleStatus.Closed &&
                assignment.ExamSchedule.ExamShift.StartsAt < choice.Slot.EndsAt && choice.Slot.StartsAt < assignment.ExamSchedule.ExamShift.EndsAt), ct);
    }
    public void AddPeriod(InvigilationRegistrationPeriod period) => Context.InvigilationPeriods.Add(period);
    public void RemovePeriod(InvigilationRegistrationPeriod period) => Context.InvigilationPeriods.Remove(period);
    public void AddSlots(IEnumerable<InvigilationRegistrationSlot> slots) => Context.InvigilationSlots.AddRange(slots);
    public void RemoveSlots(IEnumerable<InvigilationRegistrationSlot> slots) => Context.InvigilationSlots.RemoveRange(slots);
    public void AddAvailability(IEnumerable<LecturerInvigilationAvailability> choices) => Context.InvigilationAvailabilities.AddRange(choices);
    public void RemoveAvailability(IEnumerable<LecturerInvigilationAvailability> choices) => Context.InvigilationAvailabilities.RemoveRange(choices);
    public void AddAudit(AuditLog audit) => Context.AuditLogs.Add(audit);
    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);
}
