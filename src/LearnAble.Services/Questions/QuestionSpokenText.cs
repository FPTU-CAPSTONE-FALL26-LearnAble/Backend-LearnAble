using LearnAble.BE.Repositories.Entities;

namespace LearnAble.BE.Services.Questions;

public static class QuestionSpokenText
{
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
