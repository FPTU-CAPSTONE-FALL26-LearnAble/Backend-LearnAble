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
        var local = Context.QuestionAudioGenerations.Local.FirstOrDefault(e => e.QuestionId == questionId && e.OptionId == optionId);
        if (local is not null)
        {
            return Task.FromResult<QuestionAudioGeneration?>(local);
        }

        return optionId.HasValue
            ? GetQueryable().FirstOrDefaultAsync(e => e.OptionId == optionId, ct)
            : GetQueryable().FirstOrDefaultAsync(e => e.QuestionId == questionId && e.OptionId == null, ct);
    }

    public async Task<List<AudioSegmentData>> GetSegmentsAsync(AudioSegmentFilter filter, CancellationToken ct)
    {
        var query = Context.Questions.AsNoTracking();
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
            .Select(q => new { q.QuestionId, q.Content }).ToListAsync(ct);
        var ids = questions.Select(q => q.QuestionId).ToList();
        var images = await Context.QuestionImages.AsNoTracking().Where(image => ids.Contains(image.QuestionId)).OrderBy(image => image.DisplayOrder).ToListAsync(ct);
        var imagesByQuestion = images.ToLookup(image => image.QuestionId);
        var options = await Context.QuestionOptions.AsNoTracking().Where(o => ids.Contains(o.QuestionId))
            .OrderBy(o => o.DisplayOrder).Select(o => new { o.OptionId, o.QuestionId, o.Content, o.DisplayOrder }).ToListAsync(ct);
        var optionIds = options.Select(o => o.OptionId).ToList();
        var questionAudio = (await Context.QuestionAudios.AsNoTracking().Where(a => ids.Contains(a.QuestionId))
            .Select(a => a.QuestionId).ToListAsync(ct)).ToHashSet();
        var optionAudio = (await Context.QuestionOptionAudios.AsNoTracking().Where(a => optionIds.Contains(a.OptionId))
            .Select(a => a.OptionId).ToListAsync(ct)).ToHashSet();
        var generations = await Context.QuestionAudioGenerations.AsNoTracking().Where(g => ids.Contains(g.QuestionId)).ToListAsync(ct);
        var questionGenerations = generations.Where(g => g.OptionId == null).GroupBy(g => g.QuestionId).ToDictionary(g => g.Key, g => g.First());
        var optionGenerations = generations.Where(g => g.OptionId != null).GroupBy(g => g.OptionId!.Value).ToDictionary(g => g.Key, g => g.First());
        var optionsByQuestion = options.ToLookup(o => o.QuestionId);
        var segments = new List<AudioSegmentData>();
        foreach (var question in questions)
        {
            segments.Add(new AudioSegmentData(question.QuestionId, null, null, question.Content,
                questionAudio.Contains(question.QuestionId), questionGenerations.GetValueOrDefault(question.QuestionId)) { Images = imagesByQuestion[question.QuestionId].ToList() });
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
