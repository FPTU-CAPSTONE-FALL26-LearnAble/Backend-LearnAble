using System.Text.Json;
using LearnAble.BE.Repositories.Exceptions;
using Npgsql;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;
namespace LearnAble.BE.Repositories.Implementations;

// Explicitly scoped parameters are required: the persisted worker has no HTTP tenant context.
public sealed class AccountImportRepository : IAccountImportRepository, IAsyncDisposable
{
    private readonly LearnAbleDbContext _database;
    private IQueryable<AccountImportPhoto> CleanupPhotos(DateTimeOffset now) => _database.Set<AccountImportPhoto>()
        .Where(x => (x.Status == "DeletePending" || ((x.Status == "Pending" || x.Status == "Ready") && x.ExpiresAt <= now)) &&
            (x.Batch == null || x.Batch.Status != "Processing" || x.Batch.LeaseUntil < now) &&
            !_database.Set<UserPhoto>().Any(p => p.UploadId == x.PhotoId));
    public Task<List<Guid>> PhotoCleanupIdsAsync(DateTimeOffset now, CancellationToken ct) =>
        CleanupPhotos(now).OrderBy(x => x.ExpiresAt).Select(x => x.PhotoId).Take(100).ToListAsync(ct);
    public Task<AccountImportPhoto?> PhotoForCleanupAsync(Guid id, DateTimeOffset now, CancellationToken ct) =>
        CleanupPhotos(now).SingleOrDefaultAsync(x => x.PhotoId == id, ct);
    public AccountImportRepository(DbContextOptions<LearnAbleDbContext> options)
    {
        _database = new LearnAbleDbContext(options);
    }
    public Task<bool> ActorValidAsync(Guid userId, Guid universityId, long securityVersion, string importRole, CancellationToken token) =>
        _database.AppUsers.AnyAsync(user => user.UserId == userId &&
            (importRole == "Staff" ? user.Role == UserRole.Admin :
                (importRole == "Student" || importRole == "Lecturer" || importRole == "Examiner") && user.Role == UserRole.Staff && user.UniversityId == universityId) &&
            user.Status == UserStatus.Active && !user.MustChangePassword && user.SecurityVersion == securityVersion &&
            _database.Universities.Any(university => university.UniversityId == universityId && university.Status == UniversityStatus.Active), token);
    public async Task<AccountImportReferences> ReferencesAsync(Guid universityId, CancellationToken token)
    {
        if (_database.Database.IsRelational() && _database.Database.CurrentTransaction is not null)
        {
            // Hold catalog rows stable through final validation and account/profile insertion.
            await _database.Database.ExecuteSqlInterpolatedAsync($"SELECT department_id FROM department WHERE university_id={universityId} FOR SHARE", token);
            await _database.Database.ExecuteSqlInterpolatedAsync($"SELECT m.major_id FROM major m JOIN department d ON d.department_id=m.department_id WHERE d.university_id={universityId} FOR SHARE OF m", token);
            await _database.Database.ExecuteSqlInterpolatedAsync($"SELECT c.curriculum_id FROM curriculum c JOIN major m ON m.major_id=c.major_id JOIN department d ON d.department_id=m.department_id WHERE d.university_id={universityId} FOR SHARE OF c", token);
        }
        var majors = await _database.Majors.AsNoTracking().Where(major => major.Department.UniversityId == universityId && major.IsActive && major.Department.IsActive)
            .Select(major => new ImportMajor(major.MajorId, major.MajorCode)).ToListAsync(token);
        var curricula = await _database.Curriculums.AsNoTracking().Where(curriculum => curriculum.Major.Department.UniversityId == universityId &&
            curriculum.Status == CurriculumStatus.Active && curriculum.Major.IsActive && curriculum.Major.Department.IsActive)
            .Select(curriculum => new ImportCurriculum(curriculum.CurriculumId, curriculum.CurriculumCode, curriculum.MajorId, curriculum.IntakeYear)).ToListAsync(token);
        var departments = await _database.Departments.AsNoTracking().Where(department => department.UniversityId == universityId && department.IsActive)
            .Select(department => new ImportDepartment(department.DepartmentId, department.DepartmentCode)).ToListAsync(token);
        return new(majors, curricula, departments);
    }
    public async Task<AccountImportConflicts> ConflictsAsync(string[] codes, string[] emails, CancellationToken token)
    {
        // Account codes and email uniqueness are global in the current schema. Return no owners or foreign-school details.
        var matches = await _database.AppUsers.AsNoTracking().Where(user => codes.Contains(user.UserCode) || emails.Contains(user.Email.Trim().ToLower()))
            .Select(user => new { user.UserCode, user.Email }).ToListAsync(token);
        return new(matches.Select(user => user.UserCode).ToList(), matches.Select(user => user.Email.Trim().ToLowerInvariant()).ToList());
    }
    public Task<AccountImportBatch?> GetAsync(Guid id, Guid userId, Guid? universityId, CancellationToken token) =>
        _database.Set<AccountImportBatch>().Include(batch => batch.Rows).Include(batch => batch.Photos).SingleOrDefaultAsync(batch => batch.BatchId == id &&
            batch.CreatedBy == userId && (!universityId.HasValue || batch.UniversityId == universityId), token);
    public async Task<IRepositoryTransaction?> BeginAsync(Guid? batchId, CancellationToken token)
    {
        if (!_database.Database.IsRelational()) { return null; }
        var transaction = await _database.Database.BeginTransactionAsync(token);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(_database, token);
            if (batchId.HasValue)
            {
                await _database.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM account_import_batch WHERE batch_id={batchId.Value} FOR UPDATE", token);
            }
            return new RepositoryTransaction(transaction);
        }
        catch { await transaction.DisposeAsync(); throw; }
    }
    public void AddBatch(AccountImportBatch batch) => _database.Add(batch);
    public void AddCredentialEmail(CredentialEmail email) => _database.Add(email);
    public void AddUser(AppUser user, StudentProfile? student, LecturerProfile? lecturer)
    {
        _database.Add(user);
        if (student is not null) { _database.Add(student); }
        if (lecturer is not null) { _database.Add(lecturer); }
    }
    public void Audit(AccountImportBatch batch, string action) => _database.AuditLogs.Add(new AuditLog
    {
        ActorId = batch.CreatedBy,
        EntityType = "AccountImport",
        EntityId = batch.BatchId,
        Action = action,
        Changes = JsonSerializer.Serialize(new { universityId = batch.UniversityId, batch.Role, batch.TotalRows, batch.ErrorRows, batch.SourceHash }),
        OccurredAt = DateTimeOffset.UtcNow
    });
    public async Task SaveAsync(CancellationToken token)
    {
        try { await _database.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException exception) { throw new RepositoryException(PersistenceFailure.Concurrency, inner: exception); }
        catch (DbUpdateException exception)
        {
            var postgres = exception.GetBaseException() as PostgresException;
            var failure = postgres?.SqlState switch
            {
                "23505" => PersistenceFailure.UniqueConstraint,
                "23503" => PersistenceFailure.ForeignKey,
                "23514" => PersistenceFailure.CheckConstraint,
                "40001" or "40P01" => PersistenceFailure.Concurrency,
                _ => PersistenceFailure.Storage
            };
            throw new RepositoryException(failure, postgres?.ConstraintName, exception);
        }
    }
    public void ClearTracking() => _database.ChangeTracker.Clear();
    public void Enqueue(AccountImportBatch batch) => _database.Set<AccountImportDispatch>().Add(new() { BatchId = batch.BatchId, AvailableAt = DateTimeOffset.UtcNow });

    public async Task<List<AccountImportDispatch>> DispatchesAsync(DateTimeOffset now, CancellationToken ct)
    {
        // Reconcile old queued jobs and abandoned leases when switching providers or restarting.
        var ids = await _database.Set<AccountImportBatch>().Where(b => b.ExpiresAt > now &&
            (b.Status == "Queued" || b.Status == "Processing" && b.LeaseUntil < now))
            .Select(b => b.BatchId).Take(100).ToListAsync(ct);
        foreach (var id in ids)
        {
            var dispatch = await _database.Set<AccountImportDispatch>().SingleOrDefaultAsync(x => x.BatchId == id, ct);
            if (dispatch is null) _database.Add(new AccountImportDispatch { BatchId = id, AvailableAt = now });
            else if (!dispatch.DeadLetter && dispatch.PublishedAt < now.AddMinutes(-11)) dispatch.PublishedAt = null;
        }
        await SaveAsync(ct);
        return await _database.Set<AccountImportDispatch>().AsNoTracking().Where(x => x.PublishedAt == null && x.AvailableAt <= now)
            .OrderBy(x => x.AvailableAt).Take(20).ToListAsync(ct);
    }

    public async Task MarkPublishedAsync(Guid messageId, int attempt, DateTimeOffset now, CancellationToken ct)
    {
        // Conditional update must not overwrite a retry scheduled by a fast consumer.
        if (_database.Database.IsRelational())
            await _database.Set<AccountImportDispatch>().Where(x => x.MessageId == messageId && x.Attempts == attempt).ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishedAt, now), ct);
        else
        {
            var dispatch = await _database.Set<AccountImportDispatch>().SingleOrDefaultAsync(x => x.MessageId == messageId, ct);
            if (dispatch is not null && dispatch.Attempts == attempt) { dispatch.PublishedAt = now; await SaveAsync(ct); }
        }
    }

    public async Task RetryAsync(Guid batchId, Guid leaseId, DateTimeOffset now, CancellationToken ct)
    {
        ClearTracking();
        await using var transaction = await BeginAsync(batchId, ct);
        var batch = await _database.Set<AccountImportBatch>().Include(b => b.Rows).Include(b => b.Photos).SingleAsync(b => b.BatchId == batchId, ct);
        if (batch.Status != "Processing" || batch.LeaseId != leaseId) return;
        var dispatch = await _database.Set<AccountImportDispatch>().SingleAsync(x => x.BatchId == batchId, ct);
        dispatch.PublishedAt = null;
        dispatch.Attempts++;
        dispatch.DeadLetter = batch.ProcessingAttempts >= 4 || batch.ExpiresAt <= now;
        dispatch.AvailableAt = now.AddSeconds(dispatch.DeadLetter ? 0 : new[] { 15, 60, 300 }[Math.Min(batch.ProcessingAttempts - 1, 2)]);
        batch.Status = dispatch.DeadLetter ? "Rejected" : "Queued";
        batch.FailureCode = dispatch.DeadLetter ? "IMPORT_RETRIES_EXHAUSTED" : null;
        batch.LeaseUntil = null;
        batch.Revision = Guid.NewGuid();
        if (dispatch.DeadLetter) FinalizeFailedBatch(batch);
        await SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
    }

    public async Task<AccountImportBatch?> ClaimBatchAsync(Guid batchId, DateTimeOffset now, CancellationToken ct)
    {
        await using var transaction = await BeginAsync(batchId, ct);
        ClearTracking();
        var batch = await _database.Set<AccountImportBatch>().Include(b => b.Rows).Include(b => b.Photos).SingleOrDefaultAsync(b => b.BatchId == batchId, ct);
        if (batch is null || batch.ExpiresAt <= now || !(batch.Status == "Queued" || batch.Status == "Processing" && batch.LeaseUntil < now)) return null;
        var scheduled = await _database.Set<AccountImportDispatch>().AsNoTracking().SingleOrDefaultAsync(x => x.BatchId == batchId, ct);
        if (scheduled is not null && (scheduled.DeadLetter || scheduled.AvailableAt > now)) return null;
        if (batch.ProcessingAttempts >= 4)
        {
            var dispatch = await _database.Set<AccountImportDispatch>().SingleAsync(x => x.BatchId == batchId, ct);
            dispatch.DeadLetter = true; dispatch.PublishedAt = null; dispatch.AvailableAt = now; dispatch.Attempts++;
            batch.Status = "Rejected"; batch.FailureCode = "IMPORT_RETRIES_EXHAUSTED"; batch.LeaseUntil = null; batch.Revision = Guid.NewGuid();
            FinalizeFailedBatch(batch);
            await SaveAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return null;
        }
        batch.ProcessingAttempts++;
        batch.Status = "Processing"; batch.LeaseId = Guid.NewGuid(); batch.LeaseUntil = now.AddMinutes(10); batch.Revision = Guid.NewGuid();
        await SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return batch;
    }
    private static void FinalizeFailedBatch(AccountImportBatch batch)
    {
        batch.ErrorRows = batch.TotalRows;
        foreach (var row in batch.Rows)
        {
            row.Status = "NotCreated";
            row.ErrorsJson = "[{\"Field\":\"Row\",\"Code\":\"IMPORT_RETRIES_EXHAUSTED\"}]";
        }
        foreach (var photo in batch.Photos.Where(p => p.Status is not "Attached" and not "Deleted"))
        {
            photo.Status = "DeletePending";
            photo.Revision = Guid.NewGuid();
        }
    }
    public async Task<AccountImportBatch?> ClaimAsync(DateTimeOffset now, CancellationToken token)
    {
        var id = await _database.Set<AccountImportBatch>().AsNoTracking().Where(batch => batch.ExpiresAt > now &&
            (batch.Status == "Queued" || (batch.Status == "Processing" && batch.LeaseUntil < now)))
            .OrderBy(batch => batch.CreatedAt).Select(batch => (Guid?)batch.BatchId).FirstOrDefaultAsync(token);
        if (!id.HasValue) { return null; }
        await using var transaction = await BeginAsync(id, token);
        _database.ChangeTracker.Clear();
        var batch = await _database.Set<AccountImportBatch>().Include(batch => batch.Rows).Include(batch => batch.Photos).SingleAsync(batch => batch.BatchId == id, token);
        if (batch.ExpiresAt <= now || !(batch.Status == "Queued" || batch.Status == "Processing" && batch.LeaseUntil < now)) { return null; }
        batch.Status = "Processing"; batch.LeaseId = Guid.NewGuid(); batch.LeaseUntil = now.AddMinutes(10); batch.Revision = Guid.NewGuid();
        try
        {
            await SaveAsync(token);
            if (transaction is not null) { await transaction.CommitAsync(token); }
            return batch;
        }
        catch (RepositoryException exception) when (exception.Failure == PersistenceFailure.Concurrency) { return null; }
    }
    public async Task RejectAsync(Guid batchId, Guid leaseId, string code, Dictionary<int, string> rowErrors, CancellationToken token)
    {
        _database.ChangeTracker.Clear();
        await using var transaction = await BeginAsync(batchId, token);
        var batch = await _database.Set<AccountImportBatch>().Include(batch => batch.Rows).Include(batch => batch.Photos).SingleAsync(batch => batch.BatchId == batchId, token);
        if (batch.Status != "Processing" || batch.LeaseId != leaseId) { return; }
        batch.Status = "Rejected"; batch.FailureCode = code; batch.Revision = Guid.NewGuid();
        batch.CredentialsCiphertext = null; batch.LeaseUntil = null;
        foreach (var row in batch.Rows)
        {
            row.Status = "NotCreated";
            row.ErrorsJson = rowErrors.GetValueOrDefault(row.RowNumber) ?? "[{\"Field\":\"Row\",\"Code\":\"BATCH_REJECTED\"}]";
        }
        batch.ErrorRows = batch.TotalRows;
        foreach (var photo in batch.Photos.Where(x => x.Status != "Attached" && x.Status != "Deleted"))
        {
            photo.Status = "DeletePending"; photo.Revision = Guid.NewGuid();
        }
        Audit(batch, "RejectAccountImport");
        await SaveAsync(token);
        if (transaction is not null) { await transaction.CommitAsync(token); }
    }
    public async Task PurgeAsync(DateTimeOffset now, CancellationToken token)
    {
        var ids = await _database.Set<AccountImportBatch>().AsNoTracking().Where(batch =>
            (batch.ExpiresAt <= now && batch.EncryptedRows != null && (batch.Status != "Processing" || batch.LeaseUntil < now)) ||
            (batch.CredentialsExpiresAt <= now && batch.CredentialsCiphertext != null)).Select(batch => batch.BatchId).Take(50).ToListAsync(token);
        foreach (var id in ids)
        {
            await using var transaction = await BeginAsync(id, token);
            _database.ChangeTracker.Clear();
            var batch = await _database.Set<AccountImportBatch>().SingleAsync(batch => batch.BatchId == id, token);
            if (batch.ExpiresAt <= now && (batch.Status != "Processing" || batch.LeaseUntil < now))
            {
                batch.EncryptedRows = null; batch.Status = batch.Status == "Committed" ? "Committed" : "Expired";
            }
            if (batch.CredentialsExpiresAt <= now) { batch.CredentialsCiphertext = null; }
            batch.Revision = Guid.NewGuid(); await SaveAsync(token);
            if (transaction is not null) { await transaction.CommitAsync(token); }
        }
    }
    public ValueTask DisposeAsync() => _database.DisposeAsync();
}
