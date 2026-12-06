using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamResultModelMapper
{
    public static MarkingCompletionRequest ToServiceDto(this MarkingCompletionRequestModel model) => new(model.Completed!.Value, model.Note);
    public static ReviewExamResultRequest ToServiceDto(this ReviewExamResultRequestModel model) => new(model.Reviewed!.Value, model.Note);
    public static ExamResultReleaseResponseModel ToResponseModel(this ExamResultReleaseDto dto) => new(dto.ScheduleId, dto.Revision, dto.ReleasedAt, dto.ReleasedBy, dto.SubmittedResults);
    public static StudentExamResultResponseModel ToResponseModel(this StudentExamResultDto dto) => new(dto.ScheduleId, dto.AttemptId, dto.Status, dto.AutoScore, dto.ManualScore, dto.TotalScore, dto.MaxScore, dto.PassScore, dto.Passed, dto.ReleasedAt, dto.ReleasedBy);

    public static AssignExamGraderRequest ToServiceDto(this AssignExamGraderRequestModel model) => new(model.LecturerId, model.Note);
    public static GradeEssayRequest ToServiceDto(this GradeEssayRequestModel model) => new(model.Score!.Value, model.Feedback);
    public static GradingAssignmentResponseModel ToResponseModel(this GradingAssignmentDto dto) =>
        new(dto.AttemptId, dto.Revision, dto.LecturerId, dto.AssignedBy, dto.AssignedAt, dto.AssignmentNote);
    public static AssignedGradingAttemptResponseModel ToResponseModel(this AssignedGradingAttemptDto dto) =>
        new(dto.AttemptId, dto.Revision, dto.LecturerId, dto.AssignedBy, dto.AssignedAt, dto.AssignmentNote, dto.GradingStatus, dto.MarkingCompletedAt, dto.MarkingCompletedBy);
    public static AutoGradingResultResponseModel ToResponseModel(this AutoGradingResultDto dto) =>
        new(dto.ScheduleId, dto.Revision, dto.Graded, dto.Unchanged, dto.FinalizedExpired);
    public static ExamGradingDetailResponseModel ToResponseModel(this ExamGradingDetailDto dto) =>
        new(dto.AttemptId, dto.ScheduleId, dto.StudentId, dto.StudentName, dto.AttemptStatus, dto.GradingStatus,
            dto.AutoScore, dto.ManualScore, dto.TotalScore, dto.MaxScore, dto.Revision,
            dto.Questions.Select(q => new ExamQuestionGradeResponseModel(q.AttemptQuestionId, q.Position, q.QuestionType,
                q.Content, q.AnswerText, q.ReferenceAnswer, q.GradingCriteria, q.MaxScore, q.Score, q.GradingMethod,
                q.GradedBy, q.GradedAt, q.Feedback,
                q.Options.Select(o => new ExamGradingOptionResponseModel(o.OptionId, o.Position, o.Content, o.IsCorrect)).ToList(), q.SelectedOptionIds, (q.Images ?? Array.Empty<ExamImageView>()).Select(image => image.ToResponseModel()).ToList(), q.AnswerFormat)).ToList(), dto.ReviewedAt, dto.ReviewedBy, dto.ReviewNote, dto.RequiresMarkingConfirmation, dto.MarkingCompletedAt, dto.MarkingCompletedBy, dto.IntegrityStatus, dto.Scenario.ToResponseModel());
    public static ExamGradebookResponseModel ToResponseModel(this ExamGradebookDto dto) =>
        new(dto.ScheduleId, dto.Revision, dto.Registered, dto.Absent, dto.Active, dto.Submitted, dto.Ungraded, dto.NeedsManual,
            new PagedResponseModel<ExamGradebookItemResponseModel>
            {
                Items = dto.Results.Items.Select(r => new ExamGradebookItemResponseModel(r.EnrollmentId, r.StudentId,
                    r.UserCode, r.FullName, r.AttemptId, r.AttemptStatus, r.AutoScore, r.ManualScore, r.TotalScore,
                    r.MaxScore, r.GradingStatus, r.LecturerId, r.ReviewedAt, r.ReviewedBy, r.RequiresMarkingConfirmation, r.MarkingCompletedAt, r.MarkingCompletedBy, r.AttendanceStatus, r.ParticipationStatus, r.ParticipationLabel, r.IntegrityStatus)).ToList(),
                TotalCount = dto.Results.TotalCount, PageNumber = dto.Results.PageNumber, PageSize = dto.Results.PageSize,
                TotalPages = dto.Results.TotalPages, HasNextPage = dto.Results.HasNextPage, HasPreviousPage = dto.Results.HasPreviousPage
            }, dto.Unreviewed, dto.CanRelease, dto.BlockingReasons, dto.ReleasedAt, dto.ReleasedBy, dto.UnconfirmedMarking, dto.PendingIntegrityReviews, dto.Invalidated, dto.CanApproveAndRelease, dto.ApproveAndReleaseBlockingReasons);
    public static PagedResponseModel<AssignedGradingAttemptResponseModel> ToResponseModel(this PagedResult<AssignedGradingAttemptDto> dto) =>
        new() { Items = dto.Items.Select(a => a.ToResponseModel()).ToList(), TotalCount = dto.TotalCount, PageNumber = dto.PageNumber, PageSize = dto.PageSize,
            TotalPages = dto.TotalPages, HasNextPage = dto.HasNextPage, HasPreviousPage = dto.HasPreviousPage };
}
