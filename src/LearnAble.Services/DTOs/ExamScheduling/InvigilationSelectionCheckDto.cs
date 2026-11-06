namespace LearnAble.BE.Services.DTOs;

public sealed record InvigilationSelectionCheckDto(bool IsValid, string Fingerprint, List<BulkScheduleIssueDto> Issues);
