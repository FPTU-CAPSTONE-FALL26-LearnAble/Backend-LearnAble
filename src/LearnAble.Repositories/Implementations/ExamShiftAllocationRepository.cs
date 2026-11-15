using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class ExamShiftAllocationRepository : IExamShiftAllocationRepository
{
    private readonly LearnAbleDbContext _context;

    public ExamShiftAllocationRepository(LearnAbleDbContext context)
    {
        _context = context;
    }

    public async Task<AuditLog?> GetReceiptAsync(Guid requestId, Guid actorId, Guid universityId, CancellationToken cancellationToken)
    {
        var query = _context.AuditLogs.AsNoTracking();
        if (!_context.Database.IsRelational())
        {
            query = query.IgnoreQueryFilters();
        }
        var receipt = await query.SingleOrDefaultAsync(audit => audit.EntityId == requestId && audit.ActorId == actorId &&
            audit.EntityType == "ExamShiftAllocation" && audit.Action == "AllocateSharedShift", cancellationToken);
        if (receipt is null)
        {
            return null;
        }
        using var content = JsonDocument.Parse(receipt.Changes);
        if (content.RootElement.GetProperty("universityId").GetGuid() != universityId)
        {
            return null;
        }
        // Keep a receipt from another shift visible so request-ID reuse can be rejected by the service.
        return receipt;
    }

    private IQueryable<ExamInvigilatorAccount> Accounts(DateTimeOffset startsAt, DateTimeOffset endsAt, IReadOnlyList<Guid> slotIds)
    {
        var slots = slotIds.Distinct().ToArray();
        return _context.AppUsers.AsNoTracking().Select(user => new ExamInvigilatorAccount
        {
            UserId = user.UserId,
            UserCode = user.UserCode,
            FullName = user.FullName,
            Role = user.Role,
            Status = user.Status,
            HasProfile = _context.LecturerProfiles.Any(profile => profile.UserId == user.UserId),
            DepartmentId = _context.LecturerProfiles.Where(profile => profile.UserId == user.UserId)
                .Select(profile => profile.DepartmentId).FirstOrDefault(),
            HasConflict = _context.InvigilatorAssignments.Any(assignment => assignment.LecturerId == user.UserId &&
                assignment.Status == InvigilatorAssignmentStatus.Assigned && assignment.ExamSchedule.Status != ExamScheduleStatus.Cancelled &&
                assignment.ExamSchedule.Status != ExamScheduleStatus.Closed && assignment.ExamSchedule.ExamShift.Status != ExamShiftStatus.Cancelled &&
                assignment.ExamSchedule.ExamShift.StartsAt < endsAt && startsAt < assignment.ExamSchedule.ExamShift.EndsAt),
            IsRegistered = _context.InvigilationAvailabilities.Count(choice => choice.LecturerId == user.UserId && slots.Contains(choice.SlotId)) == slots.Length
        });
    }

    public async Task<Page<ExamInvigilatorAccount>> GetCandidatesAsync(DateTimeOffset startsAt, DateTimeOffset endsAt,
        IReadOnlyList<Guid> slotIds, int page, int pageSize, string? search, CancellationToken cancellationToken)
    {
        var query = Accounts(startsAt, endsAt, slotIds).Where(account => account.Role == UserRole.Lecturer &&
            account.Status == UserStatus.Active && account.HasProfile && !account.HasConflict && account.IsRegistered);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            query = query.Where(account => account.UserCode.ToUpper().Contains(term) || account.FullName.ToUpper().Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(account => account.UserCode).ThenBy(account => account.UserId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new Page<ExamInvigilatorAccount>(items, total);
    }

    public async Task<List<ExamInvigilatorAccount>> FindAccountsAsync(IReadOnlyList<string> codes, DateTimeOffset startsAt,
        DateTimeOffset endsAt, IReadOnlyList<Guid> slotIds, CancellationToken cancellationToken)
    {
        var accounts = new List<ExamInvigilatorAccount>();
        foreach (var batch in codes.Chunk(1000))
        {
            accounts.AddRange(await Accounts(startsAt, endsAt, slotIds)
                .Where(account => batch.Contains(account.UserCode.ToUpper())).ToListAsync(cancellationToken));
        }
        return accounts;
    }
}
