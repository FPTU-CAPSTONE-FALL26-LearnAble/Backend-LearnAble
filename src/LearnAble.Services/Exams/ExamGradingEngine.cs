using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Exams;

public sealed class ExamGradingEngine : IExamGradingEngine
{
    public string Version => "mcq-all-or-nothing-v1";

    public decimal? Grade(FrozenQuestion question, decimal maxScore, AnswerPayloadDto? answer, ExamScoringPolicy policy)
    {
        void Require(bool valid)
        {
            if (!valid)
            {
                throw new ExamResultException(ExamResultError.Conflict, "INVALID_GRADING_DATA", "Frozen question, answer or scoring configuration is invalid. No score was assigned.");
            }
        }
        Require(policy == ExamScoringPolicy.AllOrNothing && maxScore > 0 && decimal.Round(maxScore, 2) == maxScore);
        Require(Enum.IsDefined(question.QuestionType) && question.Options is not null);
        Require(ExamImageRules.Valid(question) && question.QuestionId != Guid.Empty && !string.IsNullOrWhiteSpace(question.Content));
        Require(question.Options.All(option => option is not null && option.OptionId != Guid.Empty && !string.IsNullOrWhiteSpace(option.Content)));
        Require(answer is null || answer.Kind == question.QuestionType);
        if (question.QuestionType == QuestionType.Essay)
        {
            Require(question.Options.Count == 0 && (answer?.SelectedOptionIds is null || answer.SelectedOptionIds.Count == 0));
            return null;
        }
        Require(question.Options.Count >= 2 && question.Options.Select(o => o.OptionId).Distinct().Count() == question.Options.Count);
        var correct = question.Options.Where(o => o.IsCorrect).Select(o => o.OptionId).ToHashSet();
        Require(question.QuestionType == QuestionType.Single ? correct.Count == 1 : correct.Count >= 2);
        var selected = answer?.SelectedOptionIds ?? Array.Empty<Guid>();
        Require(string.IsNullOrEmpty(answer?.Text) && selected.Distinct().Count() == selected.Count);
        Require(selected.All(id => question.Options.Any(o => o.OptionId == id)));
        Require(question.QuestionType != QuestionType.Single || selected.Count <= 1);
        return correct.SetEquals(selected) ? maxScore : 0m;
    }
}
