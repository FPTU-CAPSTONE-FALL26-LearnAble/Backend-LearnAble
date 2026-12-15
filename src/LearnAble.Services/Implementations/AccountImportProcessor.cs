using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging;
namespace LearnAble.BE.Services.Implementations;

public sealed class AccountImportProcessor(IAccountImportRepository repository, IAccountImportProtector protector,
    TimeProvider time, ILogger<AccountImportProcessor> logger, IUserPhotoStorage? photos = null, ICredentialEmailService? mail = null) : IAccountImportProcessor
{
    public async Task PurgeAsync(CancellationToken token)
    {
        await repository.PurgeAsync(time.GetUtcNow(), token);
        if (photos is null) { return; }
        foreach (var id in await repository.PhotoCleanupIdsAsync(time.GetUtcNow(), token))
        {
            try
            {
                repository.ClearTracking();
                await using var transaction = await repository.BeginAsync(null, token);
                var upload = await repository.PhotoForCleanupAsync(id, time.GetUtcNow(), token);
                if (upload is null) { continue; }
                await photos.DeleteAsync(upload.Bucket, upload.ObjectKey, token);
                upload.Status = "Deleted"; upload.Revision = Guid.NewGuid();
                await repository.SaveAsync(token);
                if (transaction is not null) { await transaction.CommitAsync(token); }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception error)
            {
                logger.LogWarning("User photo cleanup will be retried ({ErrorType}).", error.GetType().Name);
            }
        }
    }
    public async Task<bool> ProcessNextAsync(CancellationToken token)
    {
        var claimed = await repository.ClaimAsync(time.GetUtcNow(), token);
        return await ProcessAsync(claimed, false, token);
    }
    public async Task<bool> ProcessBatchAsync(Guid batchId, CancellationToken token)
    {
        var claimed = await repository.ClaimBatchAsync(batchId, time.GetUtcNow(), token);
        return await ProcessAsync(claimed, true, token);
    }
    private async Task<bool> ProcessAsync(AccountImportBatch? claimed, bool retryTransient, CancellationToken token)
    {
        if (claimed is null) { return false; }
        var batchId = claimed.BatchId; var leaseId = claimed.LeaseId!.Value;
        var errors = new Dictionary<int, string>();
        try
        {
            var inputs = JsonSerializer.Deserialize<List<AccountImportInputRow>>(protector.Unprotect(batchId, "rows", claimed.EncryptedRows!))!;
            var clean = inputs.Select(row => row with { Errors = new() }).ToList();
            // Reject already-stale batches before expensive password hashing. Validation
            // is repeated under the write lock below to cover changes during hashing.
            if (!await repository.ActorValidAsync(claimed.CreatedBy, claimed.UniversityId, claimed.ActorSecurityVersion, claimed.Role, token))
            { throw new InvalidOperationException("IMPORT_AUTHORIZATION_CHANGED"); }
            var initialReferences = await repository.ReferencesAsync(claimed.UniversityId, token);
            var initialConflicts = await repository.ConflictsAsync(clean.Select(row => row.Values["UserCode"]).ToArray(),
                clean.Select(row => row.Values["Email"]).ToArray(), token);
            var initialValidation = AccountImportValidation.Validate(claimed.Role, clean, initialReferences, initialConflicts, time.GetUtcNow());
            errors = initialValidation.Where(row => row.Errors.Count > 0).ToDictionary(row => row.RowNumber, row => JsonSerializer.Serialize(row.Errors));
            if (errors.Count > 0) { throw new InvalidOperationException("IMPORT_VALIDATION_CHANGED"); }
            // Password hashing is deliberately outside the database write transaction.
            var prepared = new (string Password, string Hash)[clean.Count];
            await Parallel.ForEachAsync(Enumerable.Range(0, clean.Count), new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = token }, (index, _) =>
            {
                var password = GeneratedPassword.Create();
                prepared[index] = (password, BCrypt.Net.BCrypt.HashPassword(password));
                return ValueTask.CompletedTask;
            });
            repository.ClearTracking();
            await using (var transaction = await repository.BeginAsync(batchId, token))
            {
                var batch = await repository.GetAsync(batchId, claimed.CreatedBy, claimed.UniversityId, token);
                if (batch is null || batch.Status != "Processing" || batch.LeaseId != leaseId || batch.LeaseUntil <= time.GetUtcNow()) { return true; }
                if (batch.ExpiresAt <= time.GetUtcNow() || !await repository.ActorValidAsync(batch.CreatedBy, batch.UniversityId, batch.ActorSecurityVersion, batch.Role, token)) { throw new InvalidOperationException("IMPORT_AUTHORIZATION_CHANGED"); }
                var references = await repository.ReferencesAsync(batch.UniversityId, token);
                var conflicts = await repository.ConflictsAsync(clean.Select(row => row.Values["UserCode"]).ToArray(), clean.Select(row => row.Values["Email"]).ToArray(), token);
                var validated = AccountImportValidation.Validate(batch.Role, clean, references, conflicts, time.GetUtcNow());
                errors = validated.Where(row => row.Errors.Count > 0).ToDictionary(row => row.RowNumber, row => JsonSerializer.Serialize(row.Errors));
                if (errors.Count > 0) { throw new InvalidOperationException("IMPORT_VALIDATION_CHANGED"); }
                foreach (var photo in batch.Photos)
                {
                    if (photo.Status != "Ready" || photos is null || !await photos.ExistsAsync(photo.Bucket, photo.ObjectKey, token))
                    { throw new InvalidOperationException("IMPORT_PHOTO_UNAVAILABLE"); }
                }
                for (var index = 0; index < validated.Count; index++)
                {
                    var input = validated[index]; string Value(string field) => input.Values.GetValueOrDefault(field, "");
                    DateOnly? Date(string field) => Value(field) == "" ? null : DateOnly.ParseExact(Value(field), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var user = new AppUser
                    {
                        UniversityId = batch.UniversityId,
                        UserCode = Value("UserCode"),
                        FullName = Value("FullName"),
                        Email = Value("Email"),
                        Phone = Value("Phone") == "" ? null : Value("Phone"),
                        Gender = Value("Gender") == "" ? null : Value("Gender"),
                        DateOfBirth = Date("DateOfBirth"),
                        PasswordHash = prepared[index].Hash,
                        Role = Enum.Parse<UserRole>(batch.Role),
                        MustChangePassword = false,
                        Status = UserStatus.Active,
                        Revision = Guid.NewGuid()
                    };
                    StudentProfile? student = null; LecturerProfile? lecturer = null;
                    if (batch.Role == "Student")
                    {
                        student = new StudentProfile
                        {
                            UserId = user.UserId,
                            MajorId = references.Majors.Single(major => major.Code == Value("MajorCode")).Id,
                            CurriculumId = references.Curricula.Single(curriculum => curriculum.Code == Value("CurriculumCode")).Id,
                            IntakeYear = Value("IntakeYear") == ""
                                ? checked((short)references.Curricula.Single(curriculum => curriculum.Code == Value("CurriculumCode")).IntakeYear)
                                : short.Parse(Value("IntakeYear"), CultureInfo.InvariantCulture),
                            AcademicRevision = Guid.NewGuid()
                        };
                    }
                    if (batch.Role == "Lecturer")
                    {
                        lecturer = new LecturerProfile
                        {
                            UserId = user.UserId,
                            DepartmentId = Value("DepartmentCode") == "" ? null : references.Departments.Single(department => department.Code == Value("DepartmentCode")).Id,
                            AcademicRank = Value("AcademicRank"),
                            OfficeRoom = Value("OfficeRoom"),
                            HireDate = Date("HireDate")
                        };
                    }
                    if (batch.Photos.SingleOrDefault(p => p.RowNumber == input.RowNumber) is { } photo)
                    {
                        photo.Status = "Attached"; photo.Revision = Guid.NewGuid();
                        user.Photo = new UserPhoto { UserId = user.UserId, UploadId = photo.PhotoId, Upload = photo,
                            UploadedBy = batch.CreatedBy, CreatedAt = time.GetUtcNow(), UpdatedAt = time.GetUtcNow() };
                    }
                    repository.AddUser(user, student, lecturer);
                    if (mail is not null) { repository.AddCredentialEmail(mail.Create(user, prepared[index].Password, "AccountCreated")); }
                    var outcome = batch.Rows.Single(row => row.RowNumber == input.RowNumber); outcome.UserId = user.UserId; outcome.Status = "Created"; outcome.ErrorsJson = "[]";
                }
                batch.Status = "Committed"; batch.CommittedAt = time.GetUtcNow(); batch.Revision = Guid.NewGuid(); batch.LeaseUntil = null;
                batch.CredentialsCiphertext = null;
                batch.CredentialsExpiresAt = null; batch.ErrorRows = 0;
                repository.Audit(batch, "CommitAccountImport"); await repository.SaveAsync(token);
                if (transaction is not null) { await transaction.CommitAsync(token); }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception exception)
        {
            // Never log parser values, generated passwords, hashes or ciphertext.
            logger.LogWarning("Account import {BatchId} failed ({ErrorType}); no partial batch is accepted.", batchId, exception.GetType().Name);
            if (retryTransient && exception is not InvalidOperationException && errors.Count == 0)
                await repository.RetryAsync(batchId, leaseId, time.GetUtcNow(), token);
            else
                await repository.RejectAsync(batchId, leaseId, errors.Count > 0 ? "VALIDATION_CHANGED" : "IMPORT_REJECTED", errors, token);
        }
        return true;
    }
}
