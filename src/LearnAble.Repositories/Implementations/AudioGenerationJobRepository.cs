using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

/// <summary>
/// The background worker has no HTTP request and therefore no university. It uses its own context without
/// a request scope (the same mode as offline tooling), so it can process every university's queue. All values
/// it writes come from the generation row itself; it never accepts identifiers from a client.
/// </summary>
public sealed class AudioGenerationJobRepository : IAudioGenerationJobRepository, IDisposable, IAsyncDisposable
{
    private readonly LearnAbleDbContext _context;
    private readonly GenericRepository<QuestionAudioGeneration> _generations;

    public AudioGenerationJobRepository(DbContextOptions<LearnAbleDbContext> options)
    {
        _context = new LearnAbleDbContext(options);
        _generations = new GenericRepository<QuestionAudioGeneration>(_context);
    }

    public Task<List<Guid>> GetDueIdsAsync(DateTimeOffset now, int take, CancellationToken ct)
    {
        return _context.QuestionAudioGenerations.AsNoTracking()
            .Where(g => g.LocalRequestedBy == null && ((g.Status == AudioGenerationStatus.Pending && g.NextAttemptAt <= now) ||
                (g.Status == AudioGenerationStatus.Processing && g.LockedUntil != null && g.LockedUntil < now)))
            .OrderBy(g => g.NextAttemptAt).ThenBy(g => g.CreatedAt).ThenBy(g => g.GenerationId)
            .Select(g => g.GenerationId).Take(take).ToListAsync(ct);
    }

    public async Task<AudioGenerationWorkItem?> GetWorkItemAsync(Guid generationId, CancellationToken ct)
    {
        var generation = await _context.QuestionAudioGenerations.SingleOrDefaultAsync(g => g.GenerationId == generationId, ct);
        if (generation is null)
        {
            return null;
        }

        var question = await _context.Questions.Include(question => question.Images).SingleOrDefaultAsync(q => q.QuestionId == generation.QuestionId, ct);
        if (question is null)
        {
            return null;
        }

        QuestionOption? option = null;
        QuestionOptionAudio? optionAudio = null;
        QuestionAudio? questionAudio = null;
        if (generation.OptionId.HasValue)
        {
            option = await _context.QuestionOptions.SingleOrDefaultAsync(o => o.OptionId == generation.OptionId && o.QuestionId == generation.QuestionId, ct);
            if (option is null)
            {
                return null;
            }

            optionAudio = await _context.QuestionOptionAudios.SingleOrDefaultAsync(a => a.OptionId == option.OptionId, ct);
        }
        else
        {
            questionAudio = await _context.QuestionAudios.SingleOrDefaultAsync(a => a.QuestionId == question.QuestionId && a.Segment == generation.Segment, ct);
        }

        return new AudioGenerationWorkItem(generation, question, option, questionAudio, optionAudio);
    }

    public void AddAudio(QuestionAudio audio)
    {
        _context.QuestionAudios.Add(audio);
    }

    public void AddAudio(QuestionOptionAudio audio)
    {
        _context.QuestionOptionAudios.Add(audio);
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        return _generations.SaveChangesAsync(ct);
    }

    public void Dispose()
    {
        _context.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        return _context.DisposeAsync();
    }
}
