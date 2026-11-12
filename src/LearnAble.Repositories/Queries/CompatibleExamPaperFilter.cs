using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;
public sealed record CompatibleExamPaperFilter(
    Guid UniversityId,
    Guid SubjectId,
    Guid ExamTypeId,
    Guid SemesterId,
    int DurationMinutes,
    decimal TotalScore,
    decimal PassScore,
    ExamScoringPolicy ScoringPolicy,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    bool CameraRequired,
    CameraUnavailablePolicy CameraUnavailablePolicy
);
