using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Services.Questions;

public static class QuestionSpokenText
{
    internal const string CodingInput = "CodingInput";
    internal const string CodingOutput = "CodingOutput";

    internal static IEnumerable<(string Segment, string Text)> CodingSegments(string? configuration)
    {
        if (Coding.CodingQuestionRules.Read(configuration) is { } coding)
        {
            yield return (CodingInput, $"Input: {coding.InputDescription.Trim()}");
            yield return (CodingOutput, $"Output: {coding.OutputDescription.Trim()}");
        }
    }

    internal static string ForSegment(Question question, QuestionOption? option, string segment) =>
        option?.Content ?? (segment == "Question" ? Compose(question) :
            CodingSegments(question.CodingConfigurationJson).FirstOrDefault(part => part.Segment == segment).Text ?? "");

    public static string Compose(Question question)
    {
        return Compose(question.Content, question.Images);
    }

    public static string Compose(string content, IEnumerable<QuestionImage> images)
    {
        var descriptions = images.OrderBy(image => image.DisplayOrder)
            .Select((image, index) => $"Mô tả hình {index + 1}: {image.Description.Trim()}").ToList();
        return descriptions.Count == 0 ? content.Trim() : string.Join("\n\n", new[] { content.Trim() }.Concat(descriptions));
    }
}
