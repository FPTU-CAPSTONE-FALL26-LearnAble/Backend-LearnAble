using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.Questions;

public static class EssayAnswerFormats
{
    public static string? Effective(QuestionType type, string? format) => type == QuestionType.Essay ? format ?? "Text" : null;
    public static bool Valid(QuestionType type, string? format, int? maxWords) =>
        type == QuestionType.Essay
            ? (format is null or "Text" or "PlantUml") && (format != "PlantUml" || maxWords is null)
            : format is null;
}
