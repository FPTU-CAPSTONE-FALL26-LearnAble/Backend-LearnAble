using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed record ExamStudentImportContext(Guid ExamSubjectId, Guid UniversityId, string Name, ExamSubjectStatus Status, Guid CreatedBy = default, string Purpose = "Legacy");
public sealed record ExamStudentImportAccount(Guid UserId, string StudentCode, string FullName,
    UserRole Role, UserStatus Status, bool HasProfile, EnrollmentStatus? EnrollmentStatus);
