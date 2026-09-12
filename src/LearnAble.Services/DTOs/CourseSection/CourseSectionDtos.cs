using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record CourseSectionDto(
    Guid SectionId,
    Guid SubjectId,
    Guid SemesterId,
    Guid? LecturerId,
    UserRole LecturerRole,
    string SectionCode,
    short? Capacity,
    CourseSectionStatus Status,
    DateTimeOffset CreatedAt);

public record CreateCourseSectionRequest(
    Guid SubjectId,
    Guid SemesterId,
    Guid? LecturerId,
    string SectionCode,
    short? Capacity);

public record UpdateCourseSectionRequest(
    Guid? LecturerId,
    short? Capacity);
