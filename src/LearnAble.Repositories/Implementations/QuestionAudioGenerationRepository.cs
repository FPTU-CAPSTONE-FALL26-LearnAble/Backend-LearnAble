using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class QuestionAudioGenerationRepository : GenericRepository<QuestionAudioGeneration>, IQuestionAudioGenerationRepository
{
    public QuestionAudioGenerationRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public Task<QuestionAudioGeneration?> GetSegmentAsync(Guid questionId, Guid? optionId, CancellationToken ct)
    {
        // Include rows staged in this unit of work (for example a question created in the same request).
        var local = Context.QuestionAudioGenerations.Local.FirstOrDefault(e => e.QuestionId == questionId && e.OptionId == optionId && e.Segment == "Question");
        if (local is not null)
        {
            return Task.FromResult<QuestionAudioGeneration?>(local);
        }

        return optionId.HasValue
            ? GetQueryable().FirstOrDefaultAsync(e => e.OptionId == optionId, ct)
            : GetQueryable().FirstOrDefaultAsync(e => e.QuestionId == questionId && e.OptionId == null && e.Segment == "Question", ct);
    }

    public Task<QuestionAudioGeneration?> GetCodingSegmentAsync(Guid questionId, string segment, CancellationToken ct) =>
        GetQueryable().SingleOrDefaultAsync(e => e.QuestionId == questionId && e.OptionId == null && e.Segment == segment, ct);

    public async Task<List<AudioSegmentData>> GetSegmentsAsync(AudioSegmentFilter filter, CancellationToken ct)
    {
        var query = Context.Questions.AsNoTracking();
        if (filter.CreatedBy.HasValue) { query = query.Where(q => q.CreatedBy == filter.CreatedBy); }
        if (filter.QuestionId.HasValue)
        {
            query = query.Where(q => q.QuestionId == filter.QuestionId);
        }
        else
        {
            query = query.Where(q => q.Status != QuestionStatus.Archived);
        }

        if (filter.SubjectId.HasValue)
        {
            query = query.Where(q => q.Topic.SubjectId == filter.SubjectId);
        }

        if (filter.TopicId.HasValue)
        {
            query = query.Where(q => q.TopicId == filter.TopicId);
        }

        if (filter.ExamTypeId.HasValue)
        {
            query = query.Where(q => q.ExamTypeId == filter.ExamTypeId);
        }

        var questions = await query.OrderBy(q => q.CreatedAt).ThenBy(q => q.QuestionId)
            .Select(q => new { q.QuestionId, q.Content, q.CodingConfigurationJson }).ToListAsync(ct);
        var ids = questions.Select(q => q.QuestionId).ToList();
        var images = await Context.QuestionImages.AsNoTracking().Where(image => ids.Contains(image.QuestionId)).OrderBy(image => image.DisplayOrder).ToListAsync(ct);
        var imagesByQuestion = images.ToLookup(image => image.QuestionId);
        var options = await Context.QuestionOptions.AsNoTracking().Where(o => ids.Contains(o.QuestionId))
            .OrderBy(o => o.DisplayOrder).Select(o => new { o.OptionId, o.QuestionId, o.Content, o.DisplayOrder }).ToListAsync(ct);
        var optionIds = options.Select(o => o.OptionId).ToList();
        var questionAudio = (await Context.QuestionAudios.AsNoTracking().Where(a => ids.Contains(a.QuestionId))
            .Select(a => new { a.QuestionId, a.Segment, a.ObjectKey }).ToListAsync(ct)).ToDictionary(a => (a.QuestionId, a.Segment));
        var optionAudio = (await Context.QuestionOptionAudios.AsNoTracking().Where(a => optionIds.Contains(a.OptionId))
            .Select(a => a.OptionId).ToListAsync(ct)).ToHashSet();
        var generations = await Context.QuestionAudioGenerations.AsNoTracking().Where(g => ids.Contains(g.QuestionId)).ToListAsync(ct);
        var questionGenerations = generations.Where(g => g.OptionId == null).ToDictionary(g => (g.QuestionId, g.Segment));
        var optionGenerations = generations.Where(g => g.OptionId != null).GroupBy(g => g.OptionId!.Value).ToDictionary(g => g.Key, g => g.First());
        var optionsByQuestion = options.ToLookup(o => o.QuestionId);
        var segments = new List<AudioSegmentData>();
        foreach (var question in questions)
        {
            segments.Add(new AudioSegmentData(question.QuestionId, null, null, question.Content,
                questionAudio.ContainsKey((question.QuestionId, "Question")), questionGenerations.GetValueOrDefault((question.QuestionId, "Question"))) { Images = imagesByQuestion[question.QuestionId].ToList() });
            if (question.CodingConfigurationJson is not null)
            {
                foreach (var segment in new[] { "CodingInput", "CodingOutput" })
                {
                    var key = (question.QuestionId, segment);
                    var generation = questionGenerations.GetValueOrDefault(key);
                    var audio = questionAudio.GetValueOrDefault(key);
                    segments.Add(new AudioSegmentData(question.QuestionId, null, null, question.CodingConfigurationJson,
                        audio is not null && generation?.AudioStorageKey == audio.ObjectKey, generation) { Segment = segment });
                }
            }
            segments.AddRange(optionsByQuestion[question.QuestionId].Select(option => new AudioSegmentData(question.QuestionId, option.OptionId,
                option.DisplayOrder, option.Content, optionAudio.Contains(option.OptionId), optionGenerations.GetValueOrDefault(option.OptionId))));
        }

        return segments;
    }

    public Task<List<QuestionAudioGeneration>> GetTrackedAsync(IReadOnlyCollection<Guid> generationIds, CancellationToken ct)
    {
        return GetQueryable().Where(e => generationIds.Contains(e.GenerationId)).ToListAsync(ct);
    }

    public Task<bool> QuestionExistsAsync(Guid questionId, CancellationToken ct)
    {
        return Context.Questions.AnyAsync(q => q.QuestionId == questionId, ct);
    }
}
