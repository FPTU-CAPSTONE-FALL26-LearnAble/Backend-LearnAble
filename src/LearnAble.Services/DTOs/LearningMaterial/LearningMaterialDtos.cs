using LearnAble.BE.Repositories.Enums;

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
    bool IsIndexed,
    MaterialStatus Status,
    DateTimeOffset UploadedAt,
    DateTimeOffset UpdatedAt);

public record CreateLearningMaterialRequest(
    Guid TopicId,
    string Title,
    string? Description,
    MaterialType MaterialType,
    string FileUrl,
    string FileName,
    string? MimeType,
    long? FileSizeBytes,
    int? PageCount,
    Guid UploadedBy,
    UserRole UploaderRole);

public record UpdateLearningMaterialRequest(
    string Title,
    string? Description,
    MaterialType MaterialType,
    string FileUrl,
    string FileName,
    string? MimeType,
    long? FileSizeBytes,
    int? PageCount);
