using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record ExamGradebookItemResponseModel(Guid EnrollmentId, Guid StudentId, string UserCode, string FullName,
    Guid? AttemptId, ExamAttemptStatus? AttemptStatus, decimal? AutoScore, decimal? ManualScore, decimal? TotalScore,
    decimal? MaxScore, ExamGradingStatus? GradingStatus, Guid? LecturerId, DateTimeOffset? ReviewedAt, Guid? ReviewedBy, bool RequiresMarkingConfirmation, DateTimeOffset? MarkingCompletedAt, Guid? MarkingCompletedBy, ExamAttendanceStatus? AttendanceStatus = null, string ParticipationStatus = "", string ParticipationLabel = "", string IntegrityStatus = "None");
public sealed record ExamGradebookResponseModel(Guid ScheduleId, Guid Revision, int Registered, int Absent, int Active,
    int Submitted, int Ungraded, int NeedsManual, PagedResponseModel<ExamGradebookItemResponseModel> Results, int Unreviewed, bool CanRelease, IReadOnlyList<string> BlockingReasons, DateTimeOffset? ReleasedAt, Guid? ReleasedBy, int UnconfirmedMarking, int PendingIntegrityReviews = 0, int Invalidated = 0,
    bool CanApproveAndRelease = false, IReadOnlyList<string>? ApproveAndReleaseBlockingReasons = null);
public sealed record ExamGradingOptionResponseModel(Guid OptionId, int Position, string Content, bool IsCorrect);
public sealed record ExamQuestionGradeResponseModel(Guid AttemptQuestionId, int Position, QuestionType QuestionType, string Content,
    string? AnswerText, string? ReferenceAnswer, string? GradingCriteria, decimal MaxScore, decimal? Score,
    ExamGradingMethod GradingMethod, Guid? GradedBy, DateTimeOffset? GradedAt, string? Feedback,
    IReadOnlyList<ExamGradingOptionResponseModel> Options, IReadOnlyList<Guid> SelectedOptionIds, IReadOnlyList<ExamImageViewResponseModel>? Images = null, string? AnswerFormat = null);
public sealed record ExamGradingDetailResponseModel(Guid AttemptId, Guid ScheduleId, Guid StudentId, string StudentName,
    ExamAttemptStatus AttemptStatus, ExamGradingStatus GradingStatus, decimal? AutoScore, decimal? ManualScore,
    decimal? TotalScore, decimal MaxScore, Guid Revision, IReadOnlyList<ExamQuestionGradeResponseModel> Questions, DateTimeOffset? ReviewedAt, Guid? ReviewedBy, string? ReviewNote, bool RequiresMarkingConfirmation, DateTimeOffset? MarkingCompletedAt, Guid? MarkingCompletedBy, string IntegrityStatus = "None", ExamScenarioResponseModel? Scenario = null);
public sealed record GradingAssignmentResponseModel(Guid AttemptId, Guid Revision, Guid? LecturerId, Guid? AssignedBy,
    DateTimeOffset? AssignedAt, string? AssignmentNote);
public sealed record AssignedGradingAttemptResponseModel(Guid AttemptId, Guid Revision, Guid? LecturerId, Guid? AssignedBy,
    DateTimeOffset? AssignedAt, string? AssignmentNote, ExamGradingStatus GradingStatus, DateTimeOffset? MarkingCompletedAt, Guid? MarkingCompletedBy);
public sealed record AutoGradingResultResponseModel(Guid ScheduleId, Guid Revision, int Graded, int Unchanged, int FinalizedExpired);
