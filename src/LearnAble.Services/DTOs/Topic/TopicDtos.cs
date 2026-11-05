namespace LearnAble.BE.Services.DTOs;

public record TopicDto(
    Guid TopicId,
    Guid SubjectId,
    string? TopicCode,
    string TopicName,
    string? Description,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateTopicRequest(
    Guid SubjectId,
    string? TopicCode,
    string TopicName,
    string? Description);

public record UpdateTopicRequest(
    string TopicName,
    string? Description);
