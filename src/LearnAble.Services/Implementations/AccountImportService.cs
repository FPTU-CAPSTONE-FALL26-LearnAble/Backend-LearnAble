using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
namespace LearnAble.BE.Services.Implementations;

public sealed class AccountImportService(IAccountImportRepository repository, IUniversityAccessContext actor,
    IAccountImportProtector protector, TimeProvider time, IUserPhotoStorage? photos = null, IOptions<UserPhotoSettings>? photoSettings = null,
    IOptions<AccountImportMessagingOptions>? messaging = null) : IAccountImportService
{
    private static AccountImportException Error(AccountImportErrorKind kind, string code, string message) => new(kind, code, message);
    private async Task<Guid> AuthorizeAsync(string role, CancellationToken token, Guid? universityId = null)
    {
        var admin = actor.Role == "Admin" && actor.IsSystemAdministrator;
        if (!actor.UserId.HasValue || !(admin && role == "Staff" ||
            actor.Role == "Staff" && !actor.IsSystemAdministrator && (role is "Student" or "Lecturer" or "Examiner")))
        {
            throw Error(AccountImportErrorKind.Forbidden, "IMPORT_FORBIDDEN", "Admin imports Staff; Staff imports Student, Lecturer or Examiner in their university.");
        }
        if (!admin && universityId.HasValue && universityId != actor.UniversityId)
        { throw Error(AccountImportErrorKind.Forbidden, "IMPORT_FORBIDDEN", "Staff can only import into their university."); }
        var target = admin ? universityId : actor.UniversityId;
        if (!target.HasValue || target == Guid.Empty)
        { throw Error(AccountImportErrorKind.InvalidRequest, "UNIVERSITY_REQUIRED", "UniversityId is required."); }
        if (!await repository.ActorValidAsync(actor.UserId.Value, target.Value, actor.SecurityVersion ?? 0, role, token))
        { throw Error(AccountImportErrorKind.Forbidden, "IMPORT_FORBIDDEN", "An active authorized session and active target university are required."); }
        return target.Value;
    }
    public async Task<AccountImportFile> TemplateAsync(string role, CancellationToken token, Guid? universityId = null)
    {
        var target = await AuthorizeAsync(role, token, universityId); AccountImportWorkbook.Sheet(role);
        return AccountImportWorkbook.Template(role, await repository.ReferencesAsync(target, token));
    }
    public async Task<AccountImportBatchDto> PreviewAsync(string role, Stream content, CancellationToken token, Stream? photosZip = null, Guid? universityId = null)
    {
        var target = await AuthorizeAsync(role, token, universityId); AccountImportWorkbook.Sheet(role);
        using var buffer = new MemoryStream(); var chunk = new byte[81920]; int count;
        while ((count = await content.ReadAsync(chunk, token)) > 0)
        {
            if (buffer.Length + count > AccountImportWorkbook.MaxBytes) { throw Error(AccountImportErrorKind.InvalidRequest, "FILE_TOO_LARGE", "Maximum upload size is 50 MB."); }
            await buffer.WriteAsync(chunk.AsMemory(0, count), token);
        }
        var bytes = buffer.ToArray(); var rows = AccountImportWorkbook.Parse(role, bytes);
        var references = await repository.ReferencesAsync(target, token);
        var conflicts = await repository.ConflictsAsync(rows.Select(row => row.Values["UserCode"]).ToArray(), rows.Select(row => row.Values["Email"]).ToArray(), token);
        rows = AccountImportValidation.Validate(role, rows, references, conflicts, time.GetUtcNow());
        var embedded = await AccountImportWorkbookPhotos.ReadAsync(bytes, role, rows, photosZip is not null, token);
        var images = photosZip is null ? embedded : await AccountImportPhotoArchive.ReadAsync(photosZip, role, rows, token);
        var batch = new AccountImportBatch
        {
            UniversityId = target,
            CreatedBy = actor.UserId!.Value,
            ActorSecurityVersion = actor.SecurityVersion ?? 0,
            Role = role,
            SourceHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            TotalRows = rows.Count,
            ErrorRows = rows.Count(row => row.Errors.Count > 0),
            CreatedAt = time.GetUtcNow(),
            ExpiresAt = time.GetUtcNow().AddHours(24)
        };
        batch.Status = "Invalid"; // Not committable until every staged object has uploaded.
        batch.EncryptedRows = protector.Protect(batch.BatchId, "rows", JsonSerializer.Serialize(rows));
        foreach (var row in rows)
        {
            batch.Rows.Add(new AccountImportRow { RowNumber = row.RowNumber, Status = row.Errors.Count > 0 ? "Invalid" : "Preview", ErrorsJson = JsonSerializer.Serialize(row.Errors) });
        }
        foreach (var image in images)
        {
            batch.Photos.Add(new AccountImportPhoto
            {
                UniversityId = batch.UniversityId, RowNumber = image.Key, Bucket = photoSettings!.Value.BucketName,
                ObjectKey = $"{photoSettings.Value.KeyPrefix.Trim('/')}/{batch.UniversityId}/{batch.BatchId}/{Guid.NewGuid():N}.{image.Value.Extension}",
                ContentType = image.Value.ContentType, ContentSha256 = image.Value.Sha256,
                SizeBytes = image.Value.Content.LongLength, ExpiresAt = batch.ExpiresAt
            });
        }
        repository.AddBatch(batch); await repository.SaveAsync(token);
        foreach (var photo in batch.Photos)
        {
            using var data = new MemoryStream(images[photo.RowNumber!.Value].Content, false);
            await photos!.UploadAsync(photo.Bucket, photo.ObjectKey, data, photo.ContentType, token);
            photo.Status = "Ready"; photo.Revision = Guid.NewGuid();
        }
        batch.Status = batch.ErrorRows > 0 ? "Invalid" : "Preview";
        repository.Audit(batch, "PreviewAccountImport"); await repository.SaveAsync(token);
        return Map(batch);
    }
    private async Task<AccountImportBatch> FindAsync(Guid id, CancellationToken token)
    {
        if (!actor.UserId.HasValue || actor.Role is not ("Admin" or "Staff"))
        { throw Error(AccountImportErrorKind.Forbidden, "IMPORT_FORBIDDEN", "An authorized management session is required."); }
        var batch = await repository.GetAsync(id, actor.UserId.Value, actor.IsSystemAdministrator ? null : actor.UniversityId, token)
            ?? throw Error(AccountImportErrorKind.NotFound, "IMPORT_NOT_FOUND", "Import batch not found.");
        await AuthorizeAsync(batch.Role, token, batch.UniversityId);
        if (batch.ExpiresAt <= time.GetUtcNow() || batch.EncryptedRows is null) { throw Error(AccountImportErrorKind.Expired, "IMPORT_EXPIRED", "The import preview or result has expired. Upload a fresh workbook."); }
        return batch;
    }
    public async Task<UserPhotoDto> PhotoAsync(Guid batchId, int rowNumber, CancellationToken token)
    {
        var batch = await FindAsync(batchId, token);
        var photo = batch.Photos.SingleOrDefault(x => x.RowNumber == rowNumber && x.Status is "Ready" or "Attached")
            ?? throw Error(AccountImportErrorKind.NotFound, "PHOTO_NOT_FOUND", "Preview photo not found.");
        var expires = time.GetUtcNow().AddMinutes(5);
        return new(await photos!.GetReadUrlAsync(photo.Bucket, photo.ObjectKey, expires, token), expires, photo.Revision);
    }
    public async Task<AccountImportBatchDto> GetAsync(Guid batchId, CancellationToken token) => Map(await FindAsync(batchId, token));
    public async Task<AccountImportBatchDto> CommitAsync(Guid batchId, AccountImportCommitRequest request, CancellationToken token)
    {
        if (request.OperationId == Guid.Empty || request.ExpectedRevision == Guid.Empty) { throw Error(AccountImportErrorKind.InvalidRequest, "INVALID_IMPORT_OPERATION", "operationId and expectedRevision are required."); }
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
        if (messaging?.Value.UsesRabbitMq == true) repository.Enqueue(batch);
        repository.Audit(batch, "QueueAccountImport"); await repository.SaveAsync(token);
        if (transaction is not null) { await transaction.CommitAsync(token); }
        return Map(batch);
    }
    public async Task<AccountImportFile> ResultsAsync(Guid batchId, CancellationToken token) => AccountImportWorkbook.Results(Map(await FindAsync(batchId, token)));
    public async Task<AccountImportFile> CredentialsAsync(Guid batchId, CancellationToken token)
    {
        await using var transaction = await repository.BeginAsync(batchId, token);
        var batch = await FindAsync(batchId, token);
        if (batch.Status != "Committed") { throw Error(AccountImportErrorKind.Conflict, "IMPORT_NOT_COMMITTED", "The batch has not committed."); }
        throw Error(AccountImportErrorKind.Expired, "CREDENTIALS_EMAIL_ONLY", "Passwords are delivered by email. Use password recovery or an authorized reset if needed.");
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
                JsonSerializer.Deserialize<List<AccountImportError>>(row.ErrorsJson) ?? new(),
                row.ErrorsJson.Contains("Photo", StringComparison.Ordinal) ? "Invalid" : batch.Photos.SingleOrDefault(p => p.RowNumber == row.RowNumber)?.Status ?? "Missing")).ToList(), batch.UniversityId);
    }
}
