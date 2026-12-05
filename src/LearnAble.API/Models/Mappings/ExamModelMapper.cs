using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
public static class ExamModelMapper
{
    public static ExamTypeRequest ToServiceDto(this ExamTypeRequestModel model)
    {
        return new(
            model.Code,
            model.Name,
            model.Description,
            model.IsActive
        );
    }

    public static ExamTypeResponseModel ToResponseModel(this ExamTypeDto model)
    {
        return new(
            model.ExamTypeId,
            model.Code,
            model.Name,
            model.Description,
            model.IsActive,
            model.UniversityId
        );
    }

    public static ExamSubjectRequest ToServiceDto(this ExamSubjectRequestModel model)
    {
        return new(
            model.SubjectId,
            model.ExamTypeId,
            model.SemesterId,
            model.Name,
            model.Instructions,
            model.DurationMinutes,
            model.PassScore,
            model.ShuffleQuestions,
            model.ShuffleOptions,
            model.ScoringPolicy,
            model.CameraRequired,
            model.CameraUnavailablePolicy,
            model.Purpose
        );
    }

    public static ExamSubjectResponseModel ToResponseModel(this ExamSubjectDto model)
    {
        return new(
            model.ExamSubjectId,
            model.SubjectId,
            model.ExamTypeId,
            model.SemesterId,
            model.CreatedBy,
            model.Name,
            model.Instructions,
            model.DurationMinutes,
            model.PassScore,
            model.ShuffleQuestions,
            model.ShuffleOptions,
            model.ScoringPolicy,
            model.CameraRequired,
            model.CameraUnavailablePolicy,
            model.RecordingRetentionDays,
            model.MaxAttempts,
            model.Status,
            model.ResultsReleasedAt,
            model.ResultsReleasedBy,
            model.CreatedAt,
            model.UpdatedAt,
            ETagHelper.Create(model.ExamSubjectId, model.Revision),
            model.RequiresSealing,
            model.Purpose
        );
    }

    public static ExamPaperRequest ToServiceDto(this ExamPaperRequestModel model)
    {
        return new(model.PaperCode, model.Name, model.Scenario, model.Instructions, model.PreserveQuestionOrder);
    }

    public static ExamQuestionSelection ToServiceDto(this ExamQuestionSelectionModel model)
    {
        return new(model.QuestionId, model.MaxScore);
    }

    public static SetExamQuestionsRequest ToServiceDto(this SetExamQuestionsRequestModel model)
    {
        return new(model.Questions.Select(x => x.ToServiceDto()).ToList());
    }

    public static ExamPaperResponseModel ToResponseModel(this ExamPaperDto model)
    {
        return new(
            model.ExamPaperId,
            model.ExamSubjectId,
            model.PaperCode,
            model.Name,
            model.Version,
            model.Status,
            model.PublishedAt,
            model.CreatedAt,
            model.TotalScore,
            model.Questions.Select(x => x.ToResponseModel()).ToList(),
            ETagHelper.Create(model.ExamPaperId, model.Revision), model.Scenario, model.Instructions, model.PreserveQuestionOrder
        );
    }

    public static ExamQuestionResponseModel ToResponseModel(this ExamQuestionDto model)
    {
        return new(
            model.ExamQuestionId,
            model.QuestionId,
            model.DisplayOrder,
            model.MaxScore,
            model.Snapshot.ToResponseModel()
        );
    }

    public static AvailableExamQuestionResponseModel ToResponseModel(this AvailableExamQuestion model)
    {
        return new(
            model.QuestionId,
            model.Content,
            model.QuestionType,
            model.Difficulty,
            model.DefaultScore,
            model.Eligible,
            model.Reasons,
            model.ExamTypeId,
            model.AnswerFormat
        );
    }

    public static ExamAudioResponseModel ToResponseModel(this ExamAudio model)
    {
        return new(
            model.Bucket,
            model.ObjectKey,
            model.OriginalFileName,
            model.ContentType,
            model.SizeBytes,
            model.ContentSha256
        );
    }

    public static FrozenOptionResponseModel ToResponseModel(this FrozenOption model)
    {
        return new(
            model.OptionId,
            model.Content,
            model.IsCorrect,
            model.OriginalDisplayOrder,
            model.Audio.ToResponseModel()
        );
    }

    public static FrozenQuestionResponseModel ToResponseModel(this FrozenQuestion model)
    {
        return new(
            model.SchemaVersion,
            model.CapturedAt,
            model.QuestionId,
            model.Content,
            model.QuestionType,
            model.Difficulty,
            model.ReferenceAnswer,
            model.GradingCriteria,
            model.MaxWords,
            model.Audio.ToResponseModel(),
            model.Options.Select(x => x.ToResponseModel()).ToList(),
            model.ExamTypeId,
            (model.Images ?? Array.Empty<ExamImage>()).Select(image => new SnapshotImageResponseModel(image.ImageId,
                image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType)).ToList(),
            LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(model.QuestionType, model.AnswerFormat)
        );
    }

    public static ExamImageViewResponseModel ToResponseModel(this ExamImageView image)
    {
        return new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.ContentType, image.Url, image.ExpiresAt);
    }

    public static PreviewAudioResponseModel ToResponseModel(this PreviewAudio model)
    {
        return new(model.Url, model.ExpiresAt);
    }

    public static PreviewOptionResponseModel ToResponseModel(this PreviewOption model)
    {
        return new(
            model.OptionId,
            model.Label,
            model.Content,
            model.IsCorrect,
            model.Audio.ToResponseModel()
        );
    }

    public static PreviewQuestionResponseModel ToResponseModel(this PreviewQuestion model)
    {
        return new(
            model.ExamQuestionId,
            model.DisplayOrder,
            model.MaxScore,
            model.Snapshot.ToResponseModel(),
            model.Audio.ToResponseModel(),
            model.Options.Select(x => x.ToResponseModel()).ToList(),
            (model.Images ?? Array.Empty<ExamImageView>()).Select(image => image.ToResponseModel()).ToList()
        );
    }

    public static ExamPreviewResponseModel ToResponseModel(this ExamPreview model)
    {
        return new(
            model.ExamPaperId,
            model.Version,
            model.DurationMinutes,
            model.TotalScore,
            model.Instructions,
            model.Questions.Select(x => x.ToResponseModel()).ToList(),
            model.Message, model.Scenario.ToResponseModel()
        );
    }

    public static ExamListQuery ToServiceDto(this ExamQueryRequestModel model)
    {
        return new()
        {
            SubjectId = model.SubjectId,
            SemesterId = model.SemesterId,
            ExamTypeId = model.ExamTypeId,
            Search = model.Search,
            Status = model.Status,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize
        };
    }

    public static AvailableQuestionQuery ToServiceDto(this AvailableQuestionQueryRequestModel model)
    {
        return new()
        {
            TopicId = model.TopicId,
            QuestionType = model.QuestionType,
            Difficulty = model.Difficulty,
            EligibleOnly = model.EligibleOnly,
            PageNumber = model.PageNumber,
            PageSize = model.PageSize,
            Search = model.Search
        };
    }

    public static PagedResponseModel<ExamSubjectResponseModel> ToResponseModel(this PagedResult<ExamSubjectDto> result)
    {
        return new()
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

    public static PagedResponseModel<AvailableExamQuestionResponseModel> ToResponseModel(this PagedResult<AvailableExamQuestion> result)
    {
        return new()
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
}
