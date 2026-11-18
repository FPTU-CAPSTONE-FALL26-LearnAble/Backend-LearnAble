using System.Text.Json.Serialization;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.RequestModel;

// Unknown properties are rejected so callers cannot smuggle owner, time or status fields.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class OpenExamRoomRequestModel
{
    public Guid? ExamPaperId { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class AnswerPayloadRequestModel
{
    public QuestionType? Kind { get; set; }
    public List<Guid>? SelectedOptionIds { get; set; }
    public string? Text { get; set; }
    public string? SourceCode { get; set; }
    public string? LanguageCode { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SaveAnswerRequestModel
{
    public Guid? OperationId { get; set; }
    public long? BaseRevision { get; set; }
    public long? Revision { get; set; }
    public AnswerPayloadRequestModel? Answer { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class FinalAnswerRequestModel
{
    public Guid? OperationId { get; set; }
    public Guid? AttemptQuestionId { get; set; }
    public long? BaseRevision { get; set; }
    public long? Revision { get; set; }
    public AnswerPayloadRequestModel? Answer { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class SubmitAttemptRequestModel
{
    public Guid? OperationId { get; set; }
    public List<FinalAnswerRequestModel>? FinalAnswers { get; set; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class OperationStatusRequestModel
{
    public List<Guid>? OperationIds { get; set; }
}
