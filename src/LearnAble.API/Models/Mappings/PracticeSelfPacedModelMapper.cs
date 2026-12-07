using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class PracticeSelfPacedModelMapper
{
    public static PracticeProgressResponseModel ToResponseModel(this PracticeProgressDto m) => new(m.TotalAttempts, m.SubmittedAttempts, m.AbandonedAttempts,
        m.LatestAttemptId, m.LatestScore, m.BestAttemptId, m.BestScore, m.MaxScore);
    public static PracticeActivityQuery ToServiceDto(this PracticeActivityQueryModel m) => new(m.Page, m.PageSize, m.Search, m.SubjectId);
    public static PracticeActivityResponseModel ToResponseModel(this PracticeActivityDto m) => new(m.ActivityId, m.ExamPaperId, m.SubjectId, m.SubjectCode, m.Name,
        m.Status, m.DurationMinutes, m.AccessScope, m.ShowAnswers, m.QuestionCount, m.MaxScore, m.Revision, m.CanStart, m.StartBlockingReason, m.ActiveAttemptId);
    public static PracticeAttemptHistoryResponseModel ToResponseModel(this PracticeAttemptHistoryDto m) => new(m.AttemptId, m.AttemptNumber, m.Status,
        m.StartedAt, m.DeadlineAt, m.SubmittedAt, m.Revision, m.Result.ToResponseModel());
    public static PracticeAnswerSavedResponseModel ToResponseModel(this PracticeAnswerSavedDto m) => new(m.AttemptId, m.QuestionId, m.OperationId,
        m.AcceptedRevision, m.ServerSavedAt, m.ServerNow, m.DeadlineAt, m.Revision);
}
