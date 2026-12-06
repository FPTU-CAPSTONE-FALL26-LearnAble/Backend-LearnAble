namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record AccountImportErrorResponseModel(string Field, string Code);
public sealed record AccountImportRowResponseModel(int RowNumber, Dictionary<string, string> Values, string Status,
    Guid? UserId, IReadOnlyList<AccountImportErrorResponseModel> Errors, string? PhotoStatus = null);
public sealed record AccountImportBatchResponseModel(Guid BatchId, string Role, string Status, Guid Revision, int TotalRows,
    int ErrorRows, DateTimeOffset ExpiresAt, string? FailureCode, DateTimeOffset? CredentialsExpiresAt,
    bool CredentialsAvailable, IReadOnlyList<AccountImportRowResponseModel> Rows, Guid? UniversityId = null);
