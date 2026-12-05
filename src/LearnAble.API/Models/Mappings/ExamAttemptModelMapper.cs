using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
// Validators guarantee required values before these mappings run.
public static class ExamAttemptModelMapper
{
    public static AnswerPayloadDto ToServiceDto(this AnswerPayloadRequestModel model)
    {
        return new AnswerPayloadDto(model.Kind!.Value, model.SelectedOptionIds, model.Text, model.SourceCode, model.LanguageCode);
    }

    public static AnswerOperationDto ToServiceDto(this SaveAnswerRequestModel model, Guid attemptQuestionId)
    {
        return new AnswerOperationDto(model.OperationId!.Value, attemptQuestionId, model.BaseRevision!.Value, model.Revision!.Value, model.Answer!.ToServiceDto());
    }

    public static AnswerOperationDto ToServiceDto(this FinalAnswerRequestModel model)
    {
        return new AnswerOperationDto(model.OperationId!.Value, model.AttemptQuestionId!.Value, model.BaseRevision!.Value, model.Revision!.Value, model.Answer!.ToServiceDto());
    }

    public static SubmitAttemptRequest ToServiceDto(this SubmitAttemptRequestModel model)
    {
        return new SubmitAttemptRequest(model.OperationId!.Value, model.FinalAnswers!.Select(x => x.ToServiceDto()).ToList());
    }

    private static AnswerPayloadResponseModel ToResponseModel(this AnswerPayloadDto dto)
    {
        return new AnswerPayloadResponseModel(dto.Kind, dto.SelectedOptionIds, dto.Text, dto.SourceCode, dto.LanguageCode);
    }

    private static PlaybackResponseModel? ToResponseModel(this AttemptPlaybackDto? dto)
    {
        return dto is null ? null : new PlaybackResponseModel(dto.Url, dto.ExpiresAt);
    }

    public static ExamReceiptResponseModel ToResponseModel(this ExamReceiptDto dto)
    {
        return new ExamReceiptResponseModel(
            dto.ReceiptId,
            dto.AttemptId,
            dto.Status,
            dto.Reason,
            dto.SubmittedAt,
            dto.FinalizedAt,
            dto.DeadlineAt,
            dto.AnswerRevisions.Select(x => new AnswerRevisionResponseModel(x.AttemptQuestionId, x.Revision)).ToList(),
            dto.AnswerDigest,
            dto.DigestVersion
        );
    }

    public static ExamAttemptSessionResponseModel ToResponseModel(this ExamAttemptSessionDto dto)
    {
        return new ExamAttemptSessionResponseModel(
            dto.AttemptId,
            dto.EnrollmentId,
            dto.ExamScheduleId,
            dto.ExamPaperId,
            dto.PaperVersion,
            dto.Status,
            dto.StartedAt,
            dto.DeadlineAt,
            dto.ServerNow,
            dto.RemainingSeconds,
            dto.DurationMinutes,
            dto.ExtraTimeMinutes,
            dto.SnapshotVersion,
            dto.Questions.Select(q => new StudentQuestionResponseModel(
                q.AttemptQuestionId,
                q.QuestionType,
                q.Position,
                q.Content,
                q.MaxWords,
                q.Audio.ToResponseModel(),
                q.Options.Select(o => new StudentOptionResponseModel(o.OptionId, o.Position, o.Label, o.Content, o.Audio.ToResponseModel())).ToList(),
                (q.Images ?? Array.Empty<ExamImageView>()).Select(image => image.ToResponseModel()).ToList(), q.AnswerFormat, q.Coding
            )).ToList(),
            dto.Answers.Select(a => new StoredAnswerResponseModel(a.AttemptQuestionId, a.Answer.ToResponseModel(), a.Revision, a.LastOperationId, a.ServerSavedAt)).ToList(),
            dto.Receipt?.ToResponseModel(), dto.Scenario.ToResponseModel()
        );
    }

    public static SaveAnswerResponseModel ToResponseModel(this SaveAnswerResultDto dto)
    {
        return new SaveAnswerResponseModel(dto.AttemptId, dto.AttemptQuestionId, dto.OperationId, dto.AcceptedRevision, dto.ServerSavedAt, dto.ServerNow, dto.DeadlineAt, dto.Status);
    }

    public static SubmitAttemptResponseModel ToResponseModel(this SubmitAttemptResultDto dto)
    {
        return new SubmitAttemptResponseModel(
            dto.Receipt.ToResponseModel(),
            dto.FinalAnswerResults.Select(x => new FinalAnswerResultResponseModel(x.OperationId, x.Outcome, x.AcceptedRevision, x.Reason)).ToList(),
            dto.ServerNow
        );
    }

    public static OperationStatusListResponseModel ToResponseModel(this OperationStatusResultDto dto)
    {
        return new OperationStatusListResponseModel(
            dto.AttemptId,
            dto.Operations.Select(x => new OperationStatusResponseModel(x.OperationId, x.Found, x.OperationType, x.AcceptedRevision, x.ProcessedAt)).ToList(),
            dto.ServerNow
        );
    }
}
