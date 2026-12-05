namespace LearnAble.BE.Services.DTOs;

public sealed record AccountImportError(string Field, string Code);
public sealed record AccountImportInputRow(int RowNumber, Dictionary<string, string> Values, List<AccountImportError> Errors);
public sealed record AccountImportRowDto(int RowNumber, Dictionary<string, string> Values, string Status, Guid? UserId, IReadOnlyList<AccountImportError> Errors, string? PhotoStatus = null);
public sealed record AccountImportBatchDto(Guid BatchId, string Role, string Status, Guid Revision, int TotalRows,
    int ErrorRows, DateTimeOffset ExpiresAt, string? FailureCode, DateTimeOffset? CredentialsExpiresAt,
    bool CredentialsAvailable, IReadOnlyList<AccountImportRowDto> Rows);
public sealed record AccountImportCommitRequest(Guid OperationId, Guid ExpectedRevision);
public sealed record AccountImportFile(byte[] Content, string ContentType, string FileName);
// Credential values are only used for encrypted storage and the dedicated one-time download, never a JSON response.
public sealed record AccountImportCredential(string UserCode, string Email, string TemporaryPassword);
