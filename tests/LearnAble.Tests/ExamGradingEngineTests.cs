using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamGradingEngineTests
{
    private static readonly Guid A = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid B = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid C = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static FrozenQuestion Question(QuestionType type) => new(1, DateTimeOffset.UtcNow, Guid.NewGuid(), "Question", type,
        QuestionDifficulty.Medium, null, null, null, null!, type == QuestionType.Essay ? [] :
        [new FrozenOption(A, "A", true, 1, null!), new FrozenOption(B, "B", type == QuestionType.Multiple, 2, null!), new FrozenOption(C, "C", false, 3, null!)]);

    [Theory]
    [InlineData(QuestionType.Single, "A", 2)]
    [InlineData(QuestionType.Single, "B", 0)]
    [InlineData(QuestionType.Single, "", 0)]
    [InlineData(QuestionType.Multiple, "BA", 2)]
    [InlineData(QuestionType.Multiple, "A", 0)]
    [InlineData(QuestionType.Multiple, "ABC", 0)]
    [InlineData(QuestionType.Multiple, "", 0)]
    public void AllOrNothing_Uses_Exact_Option_Sets(QuestionType type, string choices, int expected)
    {
        var ids = choices.Select(c => c == 'A' ? A : c == 'B' ? B : C).ToArray();
        var score = new ExamGradingEngine().Grade(Question(type), 2, new AnswerPayloadDto(type, ids, null), ExamScoringPolicy.AllOrNothing);
        Assert.Equal((decimal)expected, score);
    }

    [Fact]
    public void Essay_Is_Pending_And_Missing_Choice_Answer_Is_Zero()
    {
        var engine = new ExamGradingEngine();
        Assert.Null(engine.Grade(Question(QuestionType.Essay), 2, null, ExamScoringPolicy.AllOrNothing));
        Assert.Equal(0, engine.Grade(Question(QuestionType.Single), 2, null, ExamScoringPolicy.AllOrNothing));
    }

    [Fact]
    public void Invalid_Snapshot_And_Unknown_Options_Are_Not_Silently_Scored_Zero()
    {
        var engine = new ExamGradingEngine();
        var question = Question(QuestionType.Single);
        Assert.Throws<ExamResultException>(() => engine.Grade(question with { Options = [] }, 2, null, ExamScoringPolicy.AllOrNothing));
        Assert.Throws<ExamResultException>(() => engine.Grade(question, 2, new AnswerPayloadDto(QuestionType.Single, [Guid.NewGuid()], null), ExamScoringPolicy.AllOrNothing));
        Assert.Throws<ExamResultException>(() => engine.Grade(question, 2, new AnswerPayloadDto(QuestionType.Single, [A, A], null), ExamScoringPolicy.AllOrNothing));
    }
}
