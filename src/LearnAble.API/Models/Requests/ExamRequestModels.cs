using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;
public record ExamTypeRequestModel(string Code, string Name, string? Description = null, bool IsActive = true);
public record ExamSubjectRequestModel(
    Guid SubjectId,
    Guid ExamTypeId,
    Guid SemesterId,
    string Name,
    string? Instructions = null,
    int DurationMinutes = 60,
    decimal PassScore = 0,
    bool ShuffleQuestions = false,
    bool ShuffleOptions = false,
    ExamScoringPolicy ScoringPolicy = ExamScoringPolicy.AllOrNothing,
    bool CameraRequired = false,
    CameraUnavailablePolicy CameraUnavailablePolicy = CameraUnavailablePolicy.Block,
    string Purpose = "Official"
);
public record ExamPaperRequestModel(string PaperCode, string Name, string? Scenario = null, string? Instructions = null, bool? PreserveQuestionOrder = null);
public record ExamQuestionSelectionModel(Guid QuestionId, decimal? MaxScore = null);
public record SetExamQuestionsRequestModel(List<ExamQuestionSelectionModel> Questions);
public class ExamQueryRequestModel
{
    public Guid? SubjectId { get; set; }
    public Guid? SemesterId { get; set; }
    public Guid? ExamTypeId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }

    private int _page = 1, _size = 20;
    public int PageNumber { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _size; set => _size = Math.Clamp(value, 1, 100); }
}

public class AvailableQuestionQueryRequestModel
{
    public string? Search { get; set; }

    private int _page = 1, _size = 20;
    public int PageNumber { get => _page; set => _page = Math.Max(1, value); }
    public int PageSize { get => _size; set => _size = Math.Clamp(value, 1, 100); }
    public Guid? TopicId { get; set; }
    public QuestionType? QuestionType { get; set; }
    public QuestionDifficulty? Difficulty { get; set; }
    public bool EligibleOnly { get; set; } = true;
}
