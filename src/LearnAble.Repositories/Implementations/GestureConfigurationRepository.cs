using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class GestureConfigurationRepository : GenericRepository<GestureSetting>, IGestureConfigurationRepository
{
    public GestureConfigurationRepository(LearnAbleDbContext context) : base(context) { }

    public Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken cancellationToken)
    {
        return Context.AppUsers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(user => user.UserId == actorId, cancellationToken);
    }

    public Task<GestureSetting?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        return Context.GestureSettings.AsNoTracking().Include(setting => setting.Bindings)
            .OrderByDescending(setting => setting.Version).FirstOrDefaultAsync(cancellationToken);
    }

    public Task<GestureSetting?> GetVersionAsync(long version, CancellationToken cancellationToken)
    {
        return Context.GestureSettings.AsNoTracking().Include(setting => setting.Bindings)
            .SingleOrDefaultAsync(setting => setting.Version == version, cancellationToken);
    }

    public async Task<Page<GestureVersionRow>> GetHistoryAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = Context.GestureSettings.AsNoTracking();
        var count = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(setting => setting.Version).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(setting => new GestureVersionRow(setting.SettingId, setting.Version, setting.IsEnabled,
                setting.UpdatedBy, setting.UpdatedAt, setting.Bindings.Count)).ToListAsync(cancellationToken);
        return new(rows, count);
    }

    public async Task<GestureEditState> GetEditStateAsync(CancellationToken cancellationToken)
    {
        // Global policy: a room in ANY school blocks this system-wide configuration.
        var opened = await Context.ExamSchedules.IgnoreQueryFilters().CountAsync(schedule => schedule.Status == ExamScheduleStatus.Open, cancellationToken);
        var active = await Context.ExamAttempts.IgnoreQueryFilters().CountAsync(attempt => attempt.Status == ExamAttemptStatus.Active, cancellationToken);
        return new(opened, active);
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational()) return null;
        var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public void AddSetting(GestureSetting setting) => Context.GestureSettings.Add(setting);
    public void AddAudit(AuditLog audit) => Context.AuditLogs.Add(audit);
    public async Task SaveAsync(CancellationToken cancellationToken) => await SaveChangesAsync(cancellationToken);
}
