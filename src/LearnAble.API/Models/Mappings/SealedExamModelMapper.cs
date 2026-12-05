using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.ResponseModel;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.API.Models.Mappings;
public static class SealedExamModelMapper
{
    public static SealedPaperMetadataResponseModel ToResponseModel(this SealedPaperMetadata v) => new(
            v.VersionId,
            v.PaperId,
            v.ExamSubjectId,
            v.SubjectId,
            v.ExamTypeId,
            v.Name,
            v.VersionNumber,
            v.QuestionCount,
            v.TotalScore,
            v.Status,
            v.SealedAt,
            v.PublishedToPoolAt,
            ETagHelper.Create(v.VersionId, v.Revision),
            v.SemesterId,
            v.DurationMinutes,
            v.PassScore,
            v.CameraRequired,
            v.ScoringPolicy
        );
    public static SealedPaperPreviewResponseModel ToResponseModel(this SealedPaperContent v) => new(
            v.VersionId,
            v.PaperId,
            v.DurationMinutes,
            v.PassScore,
            v.Questions.Select(q => new ExamQuestionResponseModel(q.ExamQuestionId, q.Snapshot.QuestionId, q.DisplayOrder, q.MaxScore, q.Snapshot.ToResponseModel())).ToList(),
            v.Instructions,
            v.Scenario is { } scenario ? new ExamScenarioResponseModel(scenario.Content, scenario.Instructions, scenario.PreserveQuestionOrder, null) : null
        );
}
