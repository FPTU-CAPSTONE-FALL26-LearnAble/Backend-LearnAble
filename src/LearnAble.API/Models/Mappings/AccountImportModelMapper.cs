using LearnAble.BE.Services.DTOs;
using LearnAble.BE.API.Models.ResponseModel;
namespace LearnAble.BE.API.Models.Mappings;

public static class AccountImportModelMapper
{
    public static AccountImportBatchResponseModel ToResponseModel(this AccountImportBatchDto batch)
    {
        return new(batch.BatchId, batch.Role, batch.Status, batch.Revision, batch.TotalRows, batch.ErrorRows, batch.ExpiresAt,
            batch.FailureCode, batch.CredentialsExpiresAt, batch.CredentialsAvailable, batch.Rows.Select(row =>
                new AccountImportRowResponseModel(row.RowNumber, row.Values, row.Status, row.UserId,
                    row.Errors.Select(error => new AccountImportErrorResponseModel(error.Field, error.Code)).ToList(), row.PhotoStatus)).ToList(), batch.UniversityId);
    }
}
