using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.Services.DTOs;

public record UniversityExamPolicyRequest(int DefaultDurationMinutes, bool ShuffleQuestions, bool ShuffleOptions,
    ExamScoringPolicy ScoringPolicy, bool CameraRequired, CameraUnavailablePolicy CameraUnavailablePolicy);
public record UniversityExamPolicyDto(Guid UniversityId, int DefaultDurationMinutes, bool ShuffleQuestions, bool ShuffleOptions,
    ExamScoringPolicy ScoringPolicy, bool CameraRequired, CameraUnavailablePolicy CameraUnavailablePolicy,
    bool IsConfigured, Guid Revision, Guid? UpdatedBy, DateTimeOffset? UpdatedAt);
public record CurriculumSubjectDto(Guid SubjectId, string SubjectCode, string SubjectNameEn, string? SubjectNameVi, bool IsActive, short? SuggestedSemester = null);
public record CurriculumSubjectsDto(Guid CurriculumId, Guid Revision, IReadOnlyList<CurriculumSubjectDto> Subjects);
public record SetCurriculumSubjectsRequest(List<Guid> SubjectIds);
public record UpdateStudentAcademicRequest(Guid MajorId, Guid CurriculumId, short? IntakeYear);
public record StudentAcademicDto(Guid UserId, Guid MajorId, Guid CurriculumId, short IntakeYear, Guid AcademicRevision);
