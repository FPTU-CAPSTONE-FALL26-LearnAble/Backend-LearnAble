using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Implementations;
public sealed class UniversityContactService(IUniversityContactRepository repository, IUniversityAccessContext access, TimeProvider time) : IUniversityContactService
{
    private void Admin()
    {
        if (!access.IsSystemAdministrator || access.Role != "Admin" || access.UserId is null)
        {
            throw new UniversityContactException(UniversityContactError.Forbidden, "FORBIDDEN", "System administrator access is required.");
        }
    }
    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => { result = await action(); });
        return result;
    }
    public Task<UniversityContactReceiptDto> CreateAsync(CreateUniversityContactDto request, CancellationToken ct) => Run(async () =>
    {
        var now = time.GetUtcNow();
        var row = new UniversityContactRequest
        {
            UniversityName = request.UniversityName.Trim(), ContactName = request.ContactName.Trim(),
            ContactEmail = request.ContactEmail.Trim(), ContactPhone = request.ContactPhone.Trim(), Message = request.Message.Trim(),
            CreatedAt = now, UpdatedAt = now
        };
        repository.Add(row);
        await repository.SaveAsync(ct);
        return new UniversityContactReceiptDto(row.RequestId, UniversityContactStatus.New, row.CreatedAt);
    });
    public Task<PagedResult<UniversityContactDto>> ListAsync(string? search, UniversityContactStatus? status, int page, int size, CancellationToken ct) => Run(async () =>
    {
        Admin();
        if (page is < 1 or > 100000 || size is < 1 or > 100 || search?.Length > 200 || status.HasValue && !Enum.IsDefined(status.Value))
        {
            throw new UniversityContactException(UniversityContactError.InvalidRequest, "INVALID_QUERY", "Invalid search, status or pagination.");
        }
        var rows = await repository.ListAsync(search, status.HasValue ? (LearnAble.BE.Repositories.Enums.UniversityContactStatus)(int)status.Value : null, page, size, ct);
        return new PagedResult<UniversityContactDto> { Items = rows.Items.Select(Map).ToList(), TotalCount = rows.TotalCount, PageNumber = page, PageSize = size };
    });
    public Task<UniversityContactDto> GetAsync(Guid id, CancellationToken ct) => Run(async () =>
    {
        Admin();
        return Map(await FindAsync(id, ct));
    });
    public Task<UniversityContactDto> UpdateAsync(Guid id, Guid revision, UpdateUniversityContactDto request, CancellationToken ct) => Run(async () =>
    {
        Admin();
        if (!Enum.IsDefined(request.Status) || request.AdminNote?.Length > 4000)
        {
            throw new UniversityContactException(UniversityContactError.InvalidRequest, "INVALID_UPDATE", "Invalid status or note.");
        }
        var row = await FindAsync(id, ct);
        if (revision != row.Revision) { throw Changed(); }
        var previous = row.Status;
        row.Status = (LearnAble.BE.Repositories.Enums.UniversityContactStatus)(int)request.Status;
        row.AdminNote = string.IsNullOrWhiteSpace(request.AdminNote) ? null : request.AdminNote.Trim();
        row.UpdatedAt = time.GetUtcNow(); row.UpdatedBy = access.UserId; row.Revision = Guid.NewGuid();
        repository.Audit(new AuditLog
        {
            ActorId = access.UserId!.Value, EntityId = id, EntityType = "UniversityContactRequest", Action = "UpdateUniversityContactRequest",
            OccurredAt = row.UpdatedAt, Changes = JsonSerializer.Serialize(new { previousStatus = previous.ToString(), status = row.Status.ToString(), row.Revision })
        });
        try { await repository.SaveAsync(ct); }
        catch (LearnAble.BE.Repositories.Exceptions.RepositoryException error) when (error.Failure == LearnAble.BE.Repositories.Exceptions.PersistenceFailure.Concurrency) { throw Changed(); }
        return Map(row);
    });
    private async Task<UniversityContactRequest> FindAsync(Guid id, CancellationToken ct) => await repository.FindAsync(id, ct)
        ?? throw new UniversityContactException(UniversityContactError.NotFound, "REQUEST_NOT_FOUND", "Contact request not found.");
    private static UniversityContactException Changed() => new(UniversityContactError.PreconditionFailed, "REQUEST_CHANGED", "Request changed. Reload and retry.");
    private static UniversityContactDto Map(UniversityContactRequest x) => new(x.RequestId, x.UniversityName, x.ContactName, x.ContactEmail,
        x.ContactPhone, x.Message, (UniversityContactStatus)(int)x.Status, x.AdminNote, x.CreatedAt, x.UpdatedAt, x.UpdatedBy, x.Revision);
}
