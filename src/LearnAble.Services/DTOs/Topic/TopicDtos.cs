namespace LearnAble.BE.Services.DTOs;

public record TopicDto(
    Guid TopicId,
    Guid SubjectId,
    Guid? SyllabusId,
    string? TopicCode,
    string TopicName,
    string? Description,
    short DisplayOrder,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateTopicRequest(
    Guid SubjectId,
    Guid? SyllabusId,
    string? TopicCode,
    string TopicName,
    string? Description,
    short DisplayOrder);

public record UpdateTopicRequest(
    string TopicName,
    string? Description,
    short DisplayOrder);
