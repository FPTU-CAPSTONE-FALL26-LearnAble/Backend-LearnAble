using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;

public static class ExamModelMapper
{
    public static ExamTypeRequest ToServiceDto(this ExamTypeRequestModel model) =>
        new(model.Code, model.Name, model.Description, model.IsActive);

    public static ExamTypeResponseModel ToResponseModel(this ExamTypeDto model) =>
        new(model.Id, model.Code, model.Name, model.Description, model.IsActive);

    public static ExamSubjectRequest ToServiceDto(this ExamSubjectRequestModel model) =>
        new(model.SubjectId, model.ExamTypeId, model.SemesterId, model.Name, model.Instructions, model.DurationMinutes, model.PassScore, model.ShuffleQuestions, model.ShuffleOptions, model.ScoringPolicy);

    public static ExamSubjectResponseModel ToResponseModel(this ExamSubjectDto model) =>
        new(model.ExamSubjectId, model.SubjectId, model.ExamTypeId, model.SemesterId, model.CreatedBy, model.Name, model.Instructions, model.DurationMinutes, model.PassScore, model.ShuffleQuestions, model.ShuffleOptions, model.ScoringPolicy, model.CameraRequired, model.CameraUnavailablePolicy, model.RecordingRetentionDays, model.MaxAttempts, model.Status, model.FeedbackPolicy, model.ResultsReleasedAt, model.ResultsReleasedBy, model.CreatedAt, model.UpdatedAt, model.ETag);

    public static ExamPaperRequest ToServiceDto(this ExamPaperRequestModel model) =>
        new(model.PaperCode, model.Name);

    public static ExamQuestionSelection ToServiceDto(this ExamQuestionSelectionModel model) =>
        new(model.QuestionId, model.MaxScore);

    public static SetExamQuestionsRequest ToServiceDto(this SetExamQuestionsRequestModel model) =>
        new(model.Questions.Select(x => x.ToServiceDto()).ToList());

    public static ExamPaperResponseModel ToResponseModel(this ExamPaperDto model) =>
        new(model.ExamPaperId, model.ExamSubjectId, model.PaperCode, model.Name, model.Version, model.Status, model.PublishedAt, model.CreatedAt, model.TotalScore, model.Questions.Select(x => x.ToResponseModel()).ToList(), model.ETag);

    public static ExamQuestionResponseModel ToResponseModel(this ExamQuestionDto model) =>
        new(model.ExamQuestionId, model.QuestionId, model.DisplayOrder, model.MaxScore, model.Snapshot.ToResponseModel());

    public static AvailableExamQuestionResponseModel ToResponseModel(this AvailableExamQuestion model) =>
        new(model.QuestionId, model.Content, model.QuestionType, model.Difficulty, model.DefaultScore, model.Eligible, model.Reasons);

    public static ExamAudioResponseModel ToResponseModel(this ExamAudio model) =>
        new(model.Bucket, model.ObjectKey, model.OriginalFileName, model.ContentType, model.SizeBytes, model.ContentSha256);

    public static FrozenOptionResponseModel ToResponseModel(this FrozenOption model) =>
        new(model.OptionId, model.Content, model.IsCorrect, model.OriginalDisplayOrder, model.Audio.ToResponseModel());

    public static FrozenQuestionResponseModel ToResponseModel(this FrozenQuestion model) =>
        new(model.SchemaVersion, model.CapturedAt, model.QuestionId, model.Content, model.QuestionType, model.Difficulty, model.AudioHintText, model.ReferenceAnswer, model.GradingCriteria, model.MaxWords, model.Audio.ToResponseModel(), model.Options.Select(x => x.ToResponseModel()).ToList());

    public static PreviewAudioResponseModel ToResponseModel(this PreviewAudio model) =>
        new(model.Url, model.ExpiresAt);

    public static PreviewOptionResponseModel ToResponseModel(this PreviewOption model) =>
        new(model.OptionId, model.Label, model.Content, model.IsCorrect, model.Audio.ToResponseModel());

    public static PreviewQuestionResponseModel ToResponseModel(this PreviewQuestion model) =>
        new(model.ExamQuestionId, model.DisplayOrder, model.MaxScore, model.Snapshot.ToResponseModel(), model.Audio.ToResponseModel(), model.Options.Select(x => x.ToResponseModel()).ToList());

    public static ExamPreviewResponseModel ToResponseModel(this ExamPreview model) =>
        new(model.ExamPaperId, model.Version, model.DurationMinutes, model.TotalScore, model.Instructions, model.Questions.Select(x => x.ToResponseModel()).ToList(), model.Message);

    public static ExamListQuery ToServiceDto(this ExamQueryRequestModel model) => new()
    {
        SubjectId = model.SubjectId,
        SemesterId = model.SemesterId,
        ExamTypeId = model.ExamTypeId,
        Search = model.Search,
        Status = model.Status,
        PageNumber = model.PageNumber,
        PageSize = model.PageSize
    };
    public static AvailableQuestionQuery ToServiceDto(this AvailableQuestionQueryRequestModel model) => new()
    {
        TopicId = model.TopicId,
        QuestionType = model.QuestionType,
        Difficulty = model.Difficulty,
        EligibleOnly = model.EligibleOnly,
        PageNumber = model.PageNumber,
        PageSize = model.PageSize,
        Search = model.Search
    };
    public static PagedResponseModel<ExamSubjectResponseModel> ToResponseModel(this PagedResult<ExamSubjectDto> result) => new()
    {
        Items = result.Items.Select(x => x.ToResponseModel()).ToList(),
        PageNumber = result.PageNumber,
        PageSize = result.PageSize,
        TotalCount = result.TotalCount,
        TotalPages = result.TotalPages,
        HasPreviousPage = result.HasPreviousPage,
        HasNextPage = result.HasNextPage
    };
    public static PagedResponseModel<AvailableExamQuestionResponseModel> ToResponseModel(this PagedResult<AvailableExamQuestion> result) => new()
    {
        Items = result.Items.Select(x => x.ToResponseModel()).ToList(),
        PageNumber = result.PageNumber,
        PageSize = result.PageSize,
        TotalCount = result.TotalCount,
        TotalPages = result.TotalPages,
        HasPreviousPage = result.HasPreviousPage,
        HasNextPage = result.HasNextPage
    };
}
