using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Services.DTOs;

public record StudentProfileDto(
    Guid StudentProfileId,
    Guid UserId,
    UserRole UserRole,
    Guid MajorId,
    Guid? SpecializationId,
    Guid CurriculumId,
    short IntakeYear,
    short CurrentSemester,
    EnrollmentStatus EnrollmentStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record CreateStudentProfileRequest(
    Guid UserId,
    Guid MajorId,
    Guid? SpecializationId,
    Guid CurriculumId,
    short IntakeYear,
    short CurrentSemester);

public record UpdateStudentProfileRequest(
    Guid? SpecializationId,
    short CurrentSemester);
