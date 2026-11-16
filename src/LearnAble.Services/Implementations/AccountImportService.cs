using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Implementations;

public sealed class AccountImportService(IAccountImportRepository repository, IUniversityAccessContext actor,
    IAccountImportProtector protector, TimeProvider time) : IAccountImportService
{
    private static AccountImportException Error(AccountImportErrorKind kind, string code, string message) => new(kind, code, message);
    private async Task AuthorizeAsync(CancellationToken token)
    {
        if (actor.Role != "Staff" || actor.IsSystemAdministrator || !actor.UserId.HasValue || !actor.UniversityId.HasValue ||
            !await repository.ActorValidAsync(actor.UserId.Value, actor.UniversityId.Value, actor.SecurityVersion ?? 0, token))
        {
            throw Error(AccountImportErrorKind.Forbidden, "IMPORT_FORBIDDEN", "An active Staff session in the university is required.");
        }
    }
    public async Task<AccountImportFile> TemplateAsync(string role, CancellationToken token)
    {
        await AuthorizeAsync(token); AccountImportWorkbook.Sheet(role);
        return AccountImportWorkbook.Template(role, await repository.ReferencesAsync(actor.UniversityId!.Value, token));
    }
    public async Task<AccountImportBatchDto> PreviewAsync(string role, Stream content, CancellationToken token)
    {
        await AuthorizeAsync(token); AccountImportWorkbook.Sheet(role);
        using var buffer = new MemoryStream(); var chunk = new byte[81920]; int count;
        while ((count = await content.ReadAsync(chunk, token)) > 0)
        {
            if (buffer.Length + count > AccountImportWorkbook.MaxBytes) { throw Error(AccountImportErrorKind.InvalidRequest, "FILE_TOO_LARGE", "Maximum upload size is 5 MB."); }
            await buffer.WriteAsync(chunk.AsMemory(0, count), token);
        }
        var bytes = buffer.ToArray(); var rows = AccountImportWorkbook.Parse(role, bytes);
        var references = await repository.ReferencesAsync(actor.UniversityId!.Value, token);
        var conflicts = await repository.ConflictsAsync(rows.Select(row => row.Values["UserCode"]).ToArray(), rows.Select(row => row.Values["Email"]).ToArray(), token);
        rows = AccountImportValidation.Validate(role, rows, references, conflicts, time.GetUtcNow());
        var batch = new AccountImportBatch
        {
            UniversityId = actor.UniversityId.Value,
            CreatedBy = actor.UserId!.Value,
            ActorSecurityVersion = actor.SecurityVersion ?? 0,
            Role = role,
            SourceHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            TotalRows = rows.Count,
            ErrorRows = rows.Count(row => row.Errors.Count > 0),
            CreatedAt = time.GetUtcNow(),
            ExpiresAt = time.GetUtcNow().AddHours(24)
        };
        batch.Status = batch.ErrorRows > 0 ? "Invalid" : "Preview";
        batch.EncryptedRows = protector.Protect(batch.BatchId, "rows", JsonSerializer.Serialize(rows));
        foreach (var row in rows)
        {
            batch.Rows.Add(new AccountImportRow { RowNumber = row.RowNumber, Status = row.Errors.Count > 0 ? "Invalid" : "Preview", ErrorsJson = JsonSerializer.Serialize(row.Errors) });
        }
        repository.AddBatch(batch); repository.Audit(batch, "PreviewAccountImport"); await repository.SaveAsync(token);
        return Map(batch);
    }
    private async Task<AccountImportBatch> FindAsync(Guid id, CancellationToken token)
    {
        await AuthorizeAsync(token);
        var batch = await repository.GetAsync(id, actor.UserId!.Value, actor.UniversityId!.Value, token)
            ?? throw Error(AccountImportErrorKind.NotFound, "IMPORT_NOT_FOUND", "Import batch not found.");
        if (batch.ExpiresAt <= time.GetUtcNow() || batch.EncryptedRows is null) { throw Error(AccountImportErrorKind.Expired, "IMPORT_EXPIRED", "The import preview or result has expired. Upload a fresh workbook."); }
        return batch;
    }
    public async Task<AccountImportBatchDto> GetAsync(Guid batchId, CancellationToken token) => Map(await FindAsync(batchId, token));
    public async Task<AccountImportBatchDto> CommitAsync(Guid batchId, AccountImportCommitRequest request, CancellationToken token)
    {
        if (request.OperationId == Guid.Empty || request.ExpectedRevision == Guid.Empty) { throw Error(AccountImportErrorKind.InvalidRequest, "INVALID_IMPORT_OPERATION", "operationId and expectedRevision are required."); }
        await AuthorizeAsync(token);
        await using var transaction = await repository.BeginAsync(batchId, token);
        var batch = await FindAsync(batchId, token);
        if (batch.OperationId.HasValue)
        {
            if (batch.OperationId != request.OperationId) { throw Error(AccountImportErrorKind.Conflict, "IMPORT_ALREADY_SUBMITTED", "This batch was already submitted with a different operationId."); }
            return Map(batch);
        }
        if (batch.Revision != request.ExpectedRevision) { throw Error(AccountImportErrorKind.PreconditionFailed, "IMPORT_CHANGED", "Reload the preview before confirming."); }
        if (batch.Status != "Preview" || batch.ErrorRows != 0) { throw Error(AccountImportErrorKind.Conflict, "IMPORT_HAS_ERRORS", "Only an error-free preview can be committed."); }
        // Bind the job to the current confirming session, not a potentially older preview session.
        batch.ActorSecurityVersion = actor.SecurityVersion ?? 0;
        batch.Status = "Queued"; batch.OperationId = request.OperationId; batch.Revision = Guid.NewGuid();
        repository.Audit(batch, "QueueAccountImport"); await repository.SaveAsync(token);
        if (transaction is not null) { await transaction.CommitAsync(token); }
        return Map(batch);
    }
    public async Task<AccountImportFile> ResultsAsync(Guid batchId, CancellationToken token) => AccountImportWorkbook.Results(Map(await FindAsync(batchId, token)));
    public async Task<AccountImportFile> CredentialsAsync(Guid batchId, CancellationToken token)
    {
        await AuthorizeAsync(token);
        await using var transaction = await repository.BeginAsync(batchId, token);
        var batch = await FindAsync(batchId, token);
        if (batch.Status != "Committed") { throw Error(AccountImportErrorKind.Conflict, "IMPORT_NOT_COMMITTED", "The batch has not committed."); }
        if (batch.CredentialsConsumedAt.HasValue || batch.CredentialsExpiresAt <= time.GetUtcNow() || batch.CredentialsCiphertext is null)
        {
            throw Error(AccountImportErrorKind.Expired, "CREDENTIALS_UNAVAILABLE", "Credentials are expired or already downloaded. Use the authorized password reset flow.");
        }
        List<AccountImportCredential> credentials;
        try { credentials = JsonSerializer.Deserialize<List<AccountImportCredential>>(protector.Unprotect(batchId, "credentials", batch.CredentialsCiphertext))!; }
        catch (CryptographicException) { throw Error(AccountImportErrorKind.Expired, "CREDENTIALS_UNAVAILABLE", "Credential encryption keys are unavailable. Use the authorized password reset flow."); }
        var file = AccountImportWorkbook.Credentials(batchId, credentials);
        batch.CredentialsCiphertext = null; batch.CredentialsConsumedAt = time.GetUtcNow(); batch.Revision = Guid.NewGuid();
        repository.Audit(batch, "DownloadAccountImportCredentials"); await repository.SaveAsync(token);
        if (transaction is not null) { await transaction.CommitAsync(token); }
        return file;
    }
    private AccountImportBatchDto Map(AccountImportBatch batch)
    {
        List<AccountImportInputRow> inputs;
        try { inputs = JsonSerializer.Deserialize<List<AccountImportInputRow>>(protector.Unprotect(batch.BatchId, "rows", batch.EncryptedRows!))!; }
        catch (CryptographicException) { throw Error(AccountImportErrorKind.Expired, "PREVIEW_UNAVAILABLE", "Preview encryption keys are unavailable. Upload a fresh workbook."); }
        var lookup = inputs.ToDictionary(row => row.RowNumber);
        return new(batch.BatchId, batch.Role, batch.Status, batch.Revision, batch.TotalRows, batch.ErrorRows, batch.ExpiresAt, batch.FailureCode,
            batch.CredentialsExpiresAt, batch.Status == "Committed" && batch.CredentialsCiphertext is not null && batch.CredentialsExpiresAt > time.GetUtcNow() && !batch.CredentialsConsumedAt.HasValue,
            batch.Rows.OrderBy(row => row.RowNumber).Select(row => new AccountImportRowDto(row.RowNumber,
                lookup.GetValueOrDefault(row.RowNumber)?.Values ?? new(), row.Status, row.UserId,
                JsonSerializer.Deserialize<List<AccountImportError>>(row.ErrorsJson) ?? new())).ToList());
    }
}
