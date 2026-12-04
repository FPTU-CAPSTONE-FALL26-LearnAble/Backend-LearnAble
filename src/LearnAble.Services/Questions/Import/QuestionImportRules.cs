using System.Globalization;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.Questions.Import;

public static class QuestionImportRules
{
    public static QuestionImportRowDto ValidateRow(QuestionImportRawRow row, QuestionImportDocument document,
        QuestionImportCatalog catalog, List<QuestionImportIssue> errors)
    {
        var values = row.Cells;
        void Error(int column, string code, string message)
        {
            errors.Add(new QuestionImportIssue(row.RowNumber, QuestionImportWorkbook.Headers[column], code, message));
        }
        for (var column = 0; column < values.Count; column++)
        {
            if (values[column].Length > 32767)
            {
                Error(column, "TEXT_TOO_LONG", "Text cannot exceed 32,767 characters per cell.");
            }
        }
        Guid? topicId = null;
        if (!document.Topics.TryGetValue(values[0].Trim(), out var mappedTopic) ||
            !catalog.Topics.Any(t => t.TopicId == mappedTopic && t.IsActive))
        {
            Error(0, "INVALID_TOPIC", "Choose a current active topic belonging to this subject.");
        }
        else
        {
            topicId = mappedTopic;
        }
        Guid? examTypeId = null;
        if (!document.ExamTypes.TryGetValue(values[1].Trim(), out var mappedType) ||
            !catalog.ExamTypes.Any(t => t.ExamTypeId == mappedType && t.IsActive))
        {
            Error(1, "INVALID_EXAM_TYPE", "Choose a current active exam type.");
        }
        else
        {
            examTypeId = mappedType;
        }
        if (string.IsNullOrWhiteSpace(values[2]))
        {
            Error(2, "REQUIRED", "Question Content is required.");
        }
        QuestionType? questionType = ParseEnum<QuestionType>(values[3]);
        if (questionType == QuestionType.Coding && document.TemplateVersion < QuestionImportWorkbook.Version)
        {
            questionType = null;
        }
        if (questionType is null)
        {
            Error(3, "INVALID_TYPE", "Choose Single, Multiple, Essay or Coding. Coding requires the v5 template.");
        }
        QuestionDifficulty? difficulty = ParseEnum<QuestionDifficulty>(values[4]);
        if (difficulty is null)
        {
            Error(4, "INVALID_DIFFICULTY", "Choose Easy, Medium or Hard.");
        }
        decimal? score = null;
        if (!decimal.TryParse(values[5].Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsedScore) ||
            parsedScore < 0 || parsedScore > 99.99m || decimal.Round(parsedScore, 2) != parsedScore)
        {
            Error(5, "INVALID_SCORE", "Enter a score from 0 to 99.99 with at most two decimal places.");
        }
        else
        {
            score = parsedScore;
        }
        var correct = values[12].Trim().Length == 0
            ? Array.Empty<string>()
            : values[12].Split(',').Select(letter => letter.Trim().ToUpperInvariant()).ToArray();
        if (correct.Any(letter => letter.Length != 1 || letter[0] < 'A' || letter[0] > 'F') ||
            correct.Distinct().Count() != correct.Length)
        {
            Error(12, "INVALID_CORRECT_OPTIONS", "Use distinct letters A-F separated by commas, for example A,B,D.");
        }
        var options = new List<QuestionImportOptionDto>();
        var gap = false;
        for (var index = 0; index < 6; index++)
        {
            var letter = ((char)('A' + index)).ToString();
            if (string.IsNullOrWhiteSpace(values[6 + index]))
            {
                gap = true;
                if (correct.Contains(letter))
                {
                    Error(12, "OPTION_NOT_FOUND", $"Option {letter} is marked correct but contains no text.");
                }
                continue;
            }
            if (gap)
            {
                Error(6 + index, "OPTION_GAP", "Fill consecutive options starting at A without gaps.");
            }
            options.Add(new QuestionImportOptionDto(letter, values[6 + index], correct.Contains(letter)));
        }
        var reference = Optional(values[13]);
        var criteria = Optional(values[14]);
        int? maxWords = null;
        if (!string.IsNullOrWhiteSpace(values[15]))
        {
            if (!int.TryParse(values[15].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var limit) || limit <= 0)
            {
                Error(15, "INVALID_MAX_WORDS", "Max Words must be a positive whole number.");
            }
            else
            {
                maxWords = limit;
            }
        }
        var rawFormat = values.Count > 16 ? values[16].Trim() : "";
        string? answerFormat = null;
        if (questionType == QuestionType.Essay)
        {
            answerFormat = rawFormat == "" || rawFormat.Equals("Text", StringComparison.OrdinalIgnoreCase) ? "Text" :
                rawFormat.Equals("PlantUml", StringComparison.OrdinalIgnoreCase) ? "PlantUml" : null;
            if (answerFormat is null)
            {
                Error(16, "INVALID_ANSWER_FORMAT", "Choose Text or PlantUml for Essay.");
            }
            if (answerFormat == "PlantUml" && maxWords.HasValue)
            {
                Error(15, "PLANTUML_MAX_WORDS", "Leave Max Words blank for PlantUml.");
            }
            if (options.Count != 0 || correct.Length != 0)
            {
                Error(12, "ESSAY_OPTIONS", "Essay questions cannot have options or correct letters.");
            }
        }
        else if (questionType == QuestionType.Coding)
        {
            if (options.Count != 0 || correct.Length != 0)
            {
                Error(12, "CODING_OPTIONS", "Coding questions cannot have options or correct letters.");
            }
            if (reference is not null || criteria is not null || maxWords.HasValue || rawFormat != "")
            {
                Error(13, "CODING_ESSAY_FIELDS", "Leave the Essay fields blank for Coding.");
            }
        }
        else if (questionType is not null)
        {
            if (rawFormat != "")
            {
                Error(16, "ESSAY_FORMAT_ONLY", "Answer Format is only supported for Essay.");
            }
            if (options.Count < 2)
            {
                Error(6, "TOO_FEW_OPTIONS", "Choice questions need at least two options.");
            }
            if ((questionType == QuestionType.Single && correct.Length != 1) ||
                (questionType == QuestionType.Multiple && correct.Length < 2))
            {
                Error(12, "CORRECT_COUNT", "Single needs exactly one correct option; Multiple needs at least two.");
            }
            if (reference is not null || criteria is not null || !string.IsNullOrWhiteSpace(values[15]))
            {
                Error(13, "ESSAY_FIELDS", "Reference Answer, Grading Criteria and Max Words are only supported for Essay.");
            }
        }
        return new QuestionImportRowDto(row.RowNumber, values[0].Trim(), topicId, values[1].Trim(), examTypeId,
            values[2], questionType, difficulty, score, options, reference, criteria, maxWords, answerFormat);
    }

    private static T? ParseEnum<T>(string value) where T : struct, Enum
    {
        var name = Enum.GetNames<T>().FirstOrDefault(n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null ? null : Enum.Parse<T>(name);
    }

    private static string? Optional(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
