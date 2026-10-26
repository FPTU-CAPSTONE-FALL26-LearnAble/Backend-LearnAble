using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;
public record LearningMaterialDto(
    Guid MaterialId,
    Guid TopicId,
    Guid UploadedBy,
    UserRole UploaderRole,
    string Title,
    string? Description,
    MaterialType MaterialType,
    string FileUrl,
    string FileName,
    string? MimeType,
    long? FileSizeBytes,
    int? PageCount,
    OcrStatus OcrStatus,
    bool IsTtsReady,
    IndexingStatus IndexingStatus,
    MaterialStatus Status,
    DateTimeOffset UploadedAt,
    DateTimeOffset UpdatedAt,
    bool HasManagedFile = false,
    string? ProcessingError = null
);
public record CreateLearningMaterialRequest(Guid TopicId, string Title, string? Description, Guid UploadedBy, UserRole UploaderRole);
public record UpdateLearningMaterialRequest(string Title, string? Description);
