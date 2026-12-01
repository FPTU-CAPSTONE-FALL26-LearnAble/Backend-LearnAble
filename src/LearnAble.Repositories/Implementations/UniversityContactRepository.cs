using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;
public sealed class UniversityContactRepository(LearnAbleDbContext db) : IUniversityContactRepository
{
    public async Task<Page<UniversityContactRequest>> ListAsync(string? search, UniversityContactStatus? status, int page, int size, CancellationToken ct)
    {
        var query = db.Set<UniversityContactRequest>().AsNoTracking();
        if (status.HasValue) { query = query.Where(x => x.Status == status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(x => x.UniversityName.ToLower().Contains(term) || x.ContactName.ToLower().Contains(term) || x.ContactEmail.ToLower().Contains(term));
        }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.RequestId).Skip((page - 1) * size).Take(size).ToListAsync(ct);
        return new(rows, total);
    }
    public Task<UniversityContactRequest?> FindAsync(Guid id, CancellationToken ct) => db.Set<UniversityContactRequest>().SingleOrDefaultAsync(x => x.RequestId == id, ct);
    public void Add(UniversityContactRequest request) => db.Add(request);
    public void Audit(AuditLog log) => db.Add(log);
    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException error) { throw new RepositoryException(PersistenceFailure.Concurrency, inner: error); }
        catch (DbUpdateException error) { throw new RepositoryException(PersistenceFailure.Storage, inner: error); }
    }
}
