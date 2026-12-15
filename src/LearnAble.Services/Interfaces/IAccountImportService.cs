using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.Services.Interfaces;

public interface IAccountImportService
{
    Task<AccountImportFile> TemplateAsync(string role, CancellationToken token, Guid? universityId = null);
    Task<AccountImportBatchDto> PreviewAsync(string role, Stream content, CancellationToken token, Stream? photosZip = null, Guid? universityId = null);
    Task<UserPhotoDto> PhotoAsync(Guid batchId, int rowNumber, CancellationToken token);
    Task<AccountImportBatchDto> GetAsync(Guid batchId, CancellationToken token);
    Task<AccountImportBatchDto> CommitAsync(Guid batchId, AccountImportCommitRequest request, CancellationToken token);
    Task<AccountImportFile> ResultsAsync(Guid batchId, CancellationToken token);
    Task<AccountImportFile> CredentialsAsync(Guid batchId, CancellationToken token);
}
public interface IAccountImportProtector
{
    string Protect(Guid batchId, string kind, string value);
    string Unprotect(Guid batchId, string kind, string value);
}
public interface IAccountImportProcessor
{
    Task<bool> ProcessNextAsync(CancellationToken token);
    Task<bool> ProcessBatchAsync(Guid batchId, CancellationToken token);
    Task PurgeAsync(CancellationToken token);
}
