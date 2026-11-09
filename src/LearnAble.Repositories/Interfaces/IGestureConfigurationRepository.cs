using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Queries;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IGestureConfigurationRepository
{
    Task<AppUser?> GetActorAsync(Guid actorId, CancellationToken cancellationToken);
    Task<GestureSetting?> GetCurrentAsync(CancellationToken cancellationToken);
    Task<GestureSetting?> GetVersionAsync(long version, CancellationToken cancellationToken);
    Task<Page<GestureVersionRow>> GetHistoryAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<GestureEditState> GetEditStateAsync(CancellationToken cancellationToken);
    Task<IRepositoryTransaction?> BeginWriteAsync(CancellationToken cancellationToken);
    void AddSetting(GestureSetting setting);
    void AddAudit(AuditLog audit);
    Task SaveAsync(CancellationToken cancellationToken);
}
