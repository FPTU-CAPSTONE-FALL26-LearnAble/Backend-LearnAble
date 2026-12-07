using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;
namespace LearnAble.BE.API.Models.Mappings;
public static class PracticeModelMapper
{
    public static CreatePracticeSessionRequest ToServiceDto(this CreatePracticeSessionRequestModel m) => new(m.ExamPaperId, m.Name, m.OpensAt, m.ClosesAt, m.DurationMinutes);
    public static SetPracticeStudentsRequest ToServiceDto(this SetPracticeStudentsRequestModel m) => new(m.ExpectedRevision,
        m.Students?.Select(x => x is null ? null! : new PracticeStudentSelection(x.StudentId, x.ExtraTimeMinutes, x.AccommodationNotes)).ToList()!);
    public static PracticeTransitionRequest ToServiceDto(this PracticeTransitionRequestModel m) => new(m.ExpectedRevision, m.Action);
    public static PracticeReleaseRequest ToServiceDto(this PracticeReleaseRequestModel m) => new(m.ExpectedRevision, m.ShowAnswers);
    public static PracticeGradeRequest ToServiceDto(this PracticeGradeRequestModel m) => new(m.ExpectedRevision, m.Score, m.Feedback);
    public static PracticeSessionResponseModel ToResponseModel(this PracticeSessionDto m) => new(m.SessionId, m.ExamSubjectId, m.ExamPaperId, m.Name, m.Status, m.OpensAt, m.ClosesAt, m.DurationMinutes, m.Registered, m.Revision, m.ReleasedAt);
    public static PracticeResultRowResponseModel ToResponseModel(this PracticeResultRow m) => new(m.StudentId, m.StudentCode, m.StudentName, m.AttemptId, m.Participation, m.StartedAt, m.SubmittedAt, m.DeadlineAt, m.SubmissionReason, m.GradingStatus, m.AutoScore, m.ManualScore, m.TotalScore, m.MaxScore, m.ScoreOnTen, m.Passed);
    public static PracticeResultsResponseModel ToResponseModel(this PracticeResultsDto m) => new(m.Session.ToResponseModel(), m.Students.Select(ToResponseModel).ToList());
    private static ExamQuestionGradeResponseModel Grade(ExamQuestionGradeDto q) => new(q.AttemptQuestionId, q.Position, q.QuestionType, q.Content, q.AnswerText, q.ReferenceAnswer, q.GradingCriteria, q.MaxScore, q.Score, q.GradingMethod, q.GradedBy, q.GradedAt, q.Feedback,
        q.Options.Select(o => new ExamGradingOptionResponseModel(o.OptionId, o.Position, o.Content, o.IsCorrect)).ToList(), q.SelectedOptionIds, q.Images?.Select(x => x.ToResponseModel()).ToList(), q.AnswerFormat);
    public static PracticeGradingResponseModel ToResponseModel(this PracticeGradingDto m) => new(m.AttemptId, m.Revision, m.Questions.Select(Grade).ToList(), m.Scenario.ToResponseModel());
    public static PracticeStudentResultResponseModel ToResponseModel(this PracticeStudentResultDto m) => new(m.Result.ToResponseModel(), m.Review?.Select(Grade).ToList(), m.Scenario.ToResponseModel());
    public static PracticeAttemptResponseModel ToResponseModel(this PracticeAttemptDto m) => new(m.AttemptId, m.SessionId, m.Status, m.StartedAt, m.DeadlineAt, m.SubmittedAt, m.SubmissionReason, m.ServerNow,
        m.Questions.Select(q => new StudentQuestionResponseModel(q.AttemptQuestionId, q.QuestionType, q.Position, q.Content, q.MaxWords,
            q.Audio is null ? null : new PlaybackResponseModel(q.Audio.Url, q.Audio.ExpiresAt), q.Options.Select(o => new StudentOptionResponseModel(o.OptionId, o.Position, o.Label, o.Content, o.Audio is null ? null : new PlaybackResponseModel(o.Audio.Url, o.Audio.ExpiresAt))).ToList(),
            q.Images?.Select(x => x.ToResponseModel()).ToList(), q.AnswerFormat, q.Coding)).ToList(),
        m.Answers.Select(a => new StoredAnswerResponseModel(a.AttemptQuestionId, new AnswerPayloadResponseModel(a.Answer.Kind, a.Answer.SelectedOptionIds, a.Answer.Text, a.Answer.SourceCode, a.Answer.LanguageCode), a.Revision, a.LastOperationId, a.ServerSavedAt)).ToList(), m.Scenario.ToResponseModel(), m.AttemptNumber, m.Revision);
}
