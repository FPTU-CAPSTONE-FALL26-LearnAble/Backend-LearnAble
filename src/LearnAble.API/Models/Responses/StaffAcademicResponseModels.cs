using LearnAble.BE.Services.Enums;
namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record UniversityExamPolicyResponseModel(Guid UniversityId, int DefaultDurationMinutes, bool ShuffleQuestions, bool ShuffleOptions,
    ExamScoringPolicy ScoringPolicy, bool CameraRequired, CameraUnavailablePolicy CameraUnavailablePolicy,
    bool IsConfigured, Guid Revision, Guid? UpdatedBy, DateTimeOffset? UpdatedAt);
public sealed record CurriculumSubjectResponseModel(Guid SubjectId, string SubjectCode, string SubjectNameEn, string? SubjectNameVi, bool IsActive, short? SuggestedSemester = null);
public sealed record CurriculumSubjectsResponseModel(Guid CurriculumId, Guid Revision, IReadOnlyList<CurriculumSubjectResponseModel> Subjects);
public sealed record StudentAcademicResponseModel(Guid UserId, Guid MajorId, Guid CurriculumId, short IntakeYear, Guid AcademicRevision);
