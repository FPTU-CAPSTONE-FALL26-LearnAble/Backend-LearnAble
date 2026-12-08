using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Repositories.Interfaces;

public interface IDesktopReleaseRepository
{
    Task<List<DesktopRelease>> ListAsync(CancellationToken ct);
    Task<DesktopRelease?> FindAsync(Guid id, CancellationToken ct);
    Task<DesktopRelease?> PublishedAsync(string platform, CancellationToken ct);
    Task<bool> VersionExistsAsync(string platform, string version, CancellationToken ct);
    Task<IRepositoryTransaction?> BeginAsync(CancellationToken ct);
    void Add(DesktopRelease release);
    Task SaveAsync(CancellationToken ct);
}
