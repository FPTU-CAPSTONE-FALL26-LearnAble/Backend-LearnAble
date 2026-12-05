using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;
public class QuestionRepository : GenericRepository<Question>, IQuestionRepository
{
    private readonly LearnAble.BE.Repositories.Tenancy.IUniversityContext? _access;
    public QuestionRepository(LearnAbleDbContext context, LearnAble.BE.Repositories.Tenancy.IUniversityContext? access = null) : base(context)
    {
        _access = access;
    }

    // Question consumers need image descriptions when composing or confirming narration.
    public override Task<Question?> GetByIdAsync(Guid id)
    {
        return GetQueryable().Where(q => _access == null || !_access.EnforceQuestionOwnership || (q.CreatedBy == _access.UserId && _access.Role == "Lecturer"))
            .Include(question => question.Images).Include(question => question.ExamType)
            .SingleOrDefaultAsync(question => question.QuestionId == id);
    }

    public Task<ExamType?> GetExamTypeAsync(Guid examTypeId)
    {
        return Context.ExamTypes.SingleOrDefaultAsync(x => x.ExamTypeId == examTypeId);
    }

    public Task<bool> HasPaperReferencesAsync(Guid questionId)
    {
        return Context.ExamQuestions.AnyAsync(x => x.QuestionId == questionId);
    }

    public Task<bool> QuestionMatchesExamTypeAsync(Guid questionId, Guid examTypeId, CancellationToken cancellationToken, QuestionPurpose? purpose = null)
    {
        return Context.Questions.AnyAsync(x => x.QuestionId == questionId && x.ExamTypeId == examTypeId && x.ExamType.IsActive && (!purpose.HasValue || x.Purpose == purpose), cancellationToken);
    }

    public async Task<Page<Question>> GetPageAsync(QuestionFilter filter, CancellationToken ct = default)
    {
        var query = GetQueryable().AsNoTracking().Include(q => q.ExamType).Include(q => q.Images).Include(q => q.Options).AsQueryable();
        if (filter.Purpose.HasValue) { query = query.Where(q => q.Purpose == filter.Purpose); }
        // ---- Search: Content ----
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(q => q.Content.ToLower().Contains(term));
        }

        if (filter.ExamTypeId.HasValue)
        {
            query = query.Where(q => q.ExamTypeId == filter.ExamTypeId);
        }

        // ---- Filter ----
        if (filter.TopicId.HasValue)
        {
            query = query.Where(q => q.TopicId == filter.TopicId.Value);
        }

        if (filter.CreatedBy.HasValue)
        {
            query = query.Where(q => q.CreatedBy == filter.CreatedBy.Value);
        }

        if (filter.QuestionType.HasValue)
        {
            query = query.Where(q => q.QuestionType == filter.QuestionType.Value);
        }

        if (filter.Difficulty.HasValue)
        {
            query = query.Where(q => q.Difficulty == filter.Difficulty.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(q => q.Status == filter.Status.Value);
        }

        // ---- Sort: prefix "-" for descending ----
        var sortInput = string.IsNullOrWhiteSpace(filter.SortBy) ? "-CreatedAt" : filter.SortBy.Trim();
        var isDescending = sortInput.StartsWith('-');
        var sortField = (isDescending ? sortInput[1..] : sortInput).ToLower();
        query = sortField switch
        {
            "content" => isDescending ? query.OrderByDescending(q => q.Content) : query.OrderBy(q => q.Content),
            "difficulty" => isDescending ? query.OrderByDescending(q => q.Difficulty) : query.OrderBy(q => q.Difficulty),
            "defaultscore" => isDescending ? query.OrderByDescending(q => q.DefaultScore) : query.OrderBy(q => q.DefaultScore),
            _ => isDescending ? query.OrderByDescending(q => q.CreatedAt) : query.OrderBy(q => q.CreatedAt)};
        // ---- Paging ----
        var totalCount = await query.CountAsync(ct);
        var items = await query.OrderByStable(x => x.QuestionId).Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new Page<Question>(items, totalCount);
    }

    public Task<Question?> GetWithOptionsAsync(Guid id)
    {
        return GetQueryable().Include(q => q.ExamType).Include(q => q.Images).Include(question => question.Options).FirstOrDefaultAsync(question => question.QuestionId == id);
    }

    public Task<bool> HasOptionsAsync(Guid id)
    {
        return GetQueryable().AnyAsync(question => question.QuestionId == id && question.Options.Any());
    }

    public async Task<BankQuestionData?> GetBankQuestionAsync(Guid id, CancellationToken ct)
    {
        var question = await Context.Questions.Include(q => q.Images).Include(q => q.ExamType).Include(e => e.Topic).ThenInclude(e => e.Subject).FirstOrDefaultAsync(e => e.QuestionId == id, ct);
        if (question is null)
        {
            return null;
        }

        var options = await Context.QuestionOptions.Where(e => e.QuestionId == id).OrderBy(e => e.DisplayOrder).ToListAsync(ct);
        var questionAudios = await Context.QuestionAudios.AsNoTracking().Where(e => e.QuestionId == id).ToListAsync(ct);
        var audio = questionAudios.SingleOrDefault(e => e.Segment == "Question");
        var ids = options.Select(e => e.OptionId).ToList();
        var audios = await Context.QuestionOptionAudios.AsNoTracking().Where(e => ids.Contains(e.OptionId)).ToListAsync(ct);
        var generations = await Context.QuestionAudioGenerations.AsNoTracking().Where(e => e.QuestionId == id).ToListAsync(ct);
        return new(question, options, audio, audios) { AudioGenerations = generations, CodingAudio = questionAudios.Where(e => e.Segment != "Question").ToList() };
    }

    public async Task<List<BankQuestionData>> GetBankQuestionsAsync(QuestionBankFilter filter, CancellationToken ct)
    {
        var query = Context.Questions.AsNoTracking().Where(question => question.Topic.SubjectId == filter.SubjectId && question.ExamTypeId == filter.ExamTypeId && question.Status == QuestionStatus.Active && question.Purpose == filter.Purpose);
        if (filter.TopicId.HasValue)
        {
            query = query.Where(question => question.TopicId == filter.TopicId);
        }

        if (filter.QuestionType.HasValue)
        {
            query = query.Where(question => question.QuestionType == filter.QuestionType);
        }

        if (filter.Difficulty.HasValue)
        {
            query = query.Where(question => question.Difficulty == filter.Difficulty);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            query = query.Where(question => question.Content.Contains(filter.Search));
        }

        var questions = await query.Include(question => question.Images).Include(question => question.ExamType).Include(question => question.Topic).ThenInclude(topic => topic.Subject).OrderBy(question => question.CreatedAt).ThenBy(question => question.QuestionId).ToListAsync(ct);
        var ids = questions.Select(question => question.QuestionId).ToList();
        var options = await Context.QuestionOptions.AsNoTracking().Where(option => ids.Contains(option.QuestionId)).OrderBy(option => option.DisplayOrder).ToListAsync(ct);
        var questionAudios = await Context.QuestionAudios.AsNoTracking().Where(audio => ids.Contains(audio.QuestionId)).ToListAsync(ct);
        var optionIds = options.Select(option => option.OptionId).ToList();
        var optionAudios = await Context.QuestionOptionAudios.AsNoTracking().Where(audio => optionIds.Contains(audio.OptionId)).ToListAsync(ct);
        var generations = await Context.QuestionAudioGenerations.AsNoTracking().Where(generation => ids.Contains(generation.QuestionId)).ToListAsync(ct);
        var generationsByQuestion = generations.ToLookup(generation => generation.QuestionId);
        var optionsByQuestion = options.ToLookup(option => option.QuestionId);
        var audioByQuestion = questionAudios.ToLookup(audio => audio.QuestionId);
        var audioByOption = optionAudios.ToDictionary(audio => audio.OptionId);
        return questions.Select(question =>
        {
            var choices = optionsByQuestion[question.QuestionId].ToList();
            return new BankQuestionData(
                question,
                choices,
                audioByQuestion[question.QuestionId].SingleOrDefault(audio => audio.Segment == "Question"),
                choices.Where(option => audioByOption.ContainsKey(option.OptionId)).Select(option => audioByOption[option.OptionId]).ToList()
            )
            {
                AudioGenerations = generationsByQuestion[question.QuestionId].ToList(),
                CodingAudio = audioByQuestion[question.QuestionId].Where(audio => audio.Segment != "Question").ToList()
            };
        }).ToList();
    }

    public Task<decimal> GetDefaultScoreAsync(Guid id, CancellationToken ct)
    {
        return Context.Questions.Where(e => e.QuestionId == id).Select(e => e.DefaultScore).SingleAsync(ct);
    }

    public Task<bool> QuestionIsActiveAsync(Guid id, CancellationToken ct)
    {
        return Context.Questions.AnyAsync(e => e.QuestionId == id && e.Status == QuestionStatus.Active, ct);
    }

    public Task<bool> HasScheduledExamReferenceAsync(Guid questionId, CancellationToken cancellationToken)
    {
        return Context.ExamQuestions.AnyAsync(
            question => question.QuestionId == questionId && Context.ExamSchedules.Any(schedule => schedule.ExamSubjectId == question.ExamPaper.ExamSubjectId && schedule.Status != ExamScheduleStatus.Cancelled),
            cancellationToken
        );
    }

    public async Task<IRepositoryTransaction?> BeginApprovalAsync(CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }

        var transaction = await Context.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken);
        try
        {
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public void UpdateApprovalState(Question question)
    {
        // Force Draft even if this request loaded Draft before another request approved it.
        Context.Entry(question).Property(entity => entity.Status).IsModified = true;
        Context.Entry(question).Property(entity => entity.UpdatedAt).IsModified = true;
    }
}
