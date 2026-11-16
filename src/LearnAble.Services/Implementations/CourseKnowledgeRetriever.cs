using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class CourseKnowledgeRetriever(IAssistantRepository repository, IOptions<LearningAssistantSettings> options) : IKnowledgeRetriever
{
    public async Task<IReadOnlyList<AssistantEvidence>> SearchAsync(Guid studentId, Guid universityId, Guid subjectId,
        float[] embedding, Guid? materialId, int? slideNumber, CancellationToken ct)
    {
        var settings = options.Value;
        if (!await repository.HasCourseAccessAsync(studentId, universityId, subjectId, ct))
        {
            throw new LearningAssistantException(AssistantError.Forbidden, "Subject is not available in your curriculum.");
        }
        var chunks = await repository.GetChunksAsync(studentId, universityId, subjectId, materialId,
            settings.EmbeddingModel, settings.MaxCandidateChunks, ct);
        if (chunks.Count > settings.MaxCandidateChunks)
        {
            throw new LearningAssistantException(AssistantError.Unavailable, "The course index exceeds the configured retrieval capacity.");
        }
        return chunks.Where(c => c.UniversityId == universityId && c.SubjectId == subjectId &&
                c.Material.UniversityId == universityId && c.Material.TopicId != Guid.Empty &&
                c.Material.Revision == c.DocumentVersion && c.Content.Length <= 8000)
            .Select(c => new AssistantEvidence(new AssistantSourceDto($"course_{c.Id:N}", "course_material", c.Material.Title,
                $"/api/v1/learningmaterials/{c.MaterialId}", c.MaterialId, c.Id, c.DocumentVersion, c.PageNumber, c.SlideNumber),
                c.Content, Cosine(embedding, c.Embedding)))
            .Where(c => c.Score >= settings.MinimumSimilarity)
            .OrderByDescending(c => c.Score + (slideNumber.HasValue && c.Source.SlideNumber.HasValue
                ? 0.05 / (1 + Math.Abs((long)c.Source.SlideNumber.Value - slideNumber.Value)) : 0))
            .ThenBy(c => c.Source.Id).Take(settings.TopK).ToList();
    }

    public static double Cosine(float[] a, float[] b)
    {
        if (a.Length == 0 || a.Length != b.Length || a.Any(v => !float.IsFinite(v)) || b.Any(v => !float.IsFinite(v))) return -1;
        double dot = 0, aa = 0, bb = 0;
        for (var i = 0; i < a.Length; i++) { dot += (double)a[i] * b[i]; aa += (double)a[i] * a[i]; bb += (double)b[i] * b[i]; }
        return aa == 0 || bb == 0 ? -1 : dot / Math.Sqrt(aa * bb);
    }
}

