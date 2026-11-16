using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Questions;

public static class ExamImageRules
{
    public static bool Valid(FrozenQuestion question)
    {
        var images = question.Images ?? Array.Empty<ExamImage>();
        return EssayAnswerFormats.Valid(question.QuestionType, question.AnswerFormat, question.MaxWords) && question.SchemaVersion is 1 or 2 && (question.SchemaVersion != 1 || images.Count == 0) && images.Count <= 5 &&
            images.All(image => image is not null && image.ImageId != Guid.Empty && !string.IsNullOrWhiteSpace(image.Description) &&
                image.Description.Length <= 2000 && image.DisplayOrder > 0 && image.Width is > 0 and <= 8192 && image.Height is > 0 and <= 8192 &&
                (long)image.Width * image.Height <= 20000000 && image.Asset is not null &&
                image.Asset.ContentType is "image/jpeg" or "image/png" or "image/webp" &&
                image.Asset.SizeBytes is > 0 and <= 5242880 && !string.IsNullOrWhiteSpace(image.Asset.Bucket) &&
                !string.IsNullOrWhiteSpace(image.Asset.ObjectKey) && image.Asset.ContentSha256 is { Length: 64 } && image.Asset.ContentSha256.All(Uri.IsHexDigit)) &&
            images.Select(image => image.ImageId).Distinct().Count() == images.Count &&
            images.Select(image => image.DisplayOrder).Distinct().Count() == images.Count;
    }
}
