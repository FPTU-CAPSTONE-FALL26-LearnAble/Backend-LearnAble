namespace LearnAble.BE.Repositories.Enums;

public enum CredentialEmailValidationResult
{
    Valid,
    LeaseLost,
    AccountUnavailable,
    UniversityInactive,
    SecurityVersionChanged,
    RecipientChanged,
    Expired
}
