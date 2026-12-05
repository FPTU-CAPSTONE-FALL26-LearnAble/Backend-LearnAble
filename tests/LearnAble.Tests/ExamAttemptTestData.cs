using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Tests;

// Builds a published paper whose frozen snapshots look like ExamAuthoringService output,
// including grading secrets that must never reach students.
internal static class ExamAttemptTestData
{
    public const string ReferenceAnswerSecret = "REFERENCE-ANSWER-SECRET";
    public const string GradingCriteriaSecret = "GRADING-CRITERIA-SECRET";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public sealed record Paper(Guid PaperId, Guid SingleId, Guid MultipleId, Guid EssayId,
        IReadOnlyList<Guid> SingleOptions, IReadOnlyList<Guid> MultipleOptions);

    public static Paper AddPublishedPaper(LearnAbleDbContext db, ExamSubject exam, ExamType type, AppUser creator,
        ExamPaperStatus status = ExamPaperStatus.Published)
    {
        var topic = new Topic { SubjectId = exam.SubjectId, TopicName = "Attempt topic " + Guid.NewGuid().ToString("N")[..6] };
        var paper = new ExamPaper { ExamSubjectId = exam.ExamSubjectId, PaperCode = "P" + Guid.NewGuid().ToString("N")[..10], Name = "Attempt paper",
            Status = status, PublishedAt = status == ExamPaperStatus.Published ? DateTimeOffset.UtcNow : null };
        db.AddRange(topic, paper);
        (Guid Id, List<Guid> Options) Add(QuestionType kind, int order, int optionCount, int correct)
        {
            var question = new Question { ExamTypeId = type.ExamTypeId, TopicId = topic.TopicId, CreatedBy = creator.UserId, CreatorRole = creator.Role,
                Purpose = exam.Purpose == "Practice" ? QuestionPurpose.Practice : QuestionPurpose.Official,
                Content = $"{kind} question", QuestionType = kind, Status = QuestionStatus.Active };
            var options = Enumerable.Range(1, optionCount)
                .Select(i => new FrozenOption(Guid.NewGuid(), $"{kind} option {i}", i <= correct, i, Audio($"{kind}-{i}"))).ToList();
            var essay = kind == QuestionType.Essay;
            var frozen = new FrozenQuestion(1, DateTimeOffset.UtcNow, question.QuestionId, question.Content,
                (LearnAble.BE.Services.Enums.QuestionType)(int)kind, LearnAble.BE.Services.Enums.QuestionDifficulty.Medium,
                essay ? ReferenceAnswerSecret : null, essay ? GradingCriteriaSecret : null, essay ? 500 : null, Audio($"{kind}-question"), options, type.ExamTypeId);
            frozen = frozen with { Purpose = (LearnAble.BE.Services.Enums.QuestionPurpose)(int)question.Purpose };
            var examQuestion = new ExamQuestion { ExamPaperId = paper.ExamPaperId, QuestionId = question.QuestionId, DisplayOrder = order,
                MaxScore = 2, QuestionSnapshot = JsonSerializer.Serialize(frozen, Json) };
            db.AddRange(question, examQuestion);
            return (examQuestion.ExamQuestionId, options.Select(x => x.OptionId).ToList());
        }
        var single = Add(QuestionType.Single, 1, 3, 1);
        var multiple = Add(QuestionType.Multiple, 2, 4, 2);
        var essayQuestion = Add(QuestionType.Essay, 3, 0, 0);
        return new Paper(paper.ExamPaperId, single.Id, multiple.Id, essayQuestion.Id, single.Options, multiple.Options);
    }

    private static ExamAudio Audio(string name) =>
        new("exam-private-bucket", $"exam/private/{name}.mp3", $"{name}.mp3", "audio/mpeg", 128, null);
}
