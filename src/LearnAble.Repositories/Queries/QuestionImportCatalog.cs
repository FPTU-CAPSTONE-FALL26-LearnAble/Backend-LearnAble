using System.Text;
using System.Text.RegularExpressions;

namespace LearnAble.BE.Repositories.Queries;

public sealed record QuestionImportTopic(Guid TopicId, string? Code, string Name, bool IsActive);
public sealed record QuestionImportExamType(Guid ExamTypeId, string Code, string Name, bool IsActive);
public sealed record QuestionImportCatalog(Guid SubjectId, string Code, string Name, bool IsActive,
    IReadOnlyList<QuestionImportTopic> Topics, IReadOnlyList<QuestionImportExamType> ExamTypes);
public sealed record QuestionImportCandidate(Guid TopicId, Guid ExamTypeId, string NormalizedContent, LearnAble.BE.Repositories.Enums.QuestionPurpose Purpose = LearnAble.BE.Repositories.Enums.QuestionPurpose.Official);

public static class QuestionImportText
{
    public static string Normalize(string content)
    {
        return Regex.Replace(content.Normalize(NormalizationForm.FormC), @"\s+", " ", RegexOptions.None,
            TimeSpan.FromSeconds(1)).Trim();
    }
}
