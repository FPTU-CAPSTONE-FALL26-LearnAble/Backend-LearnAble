using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LearnAble.BE.Repositories.Implementations;

public sealed class QuestionImageRepository : GenericRepository<QuestionImage>, IQuestionImageRepository
{
    public QuestionImageRepository(LearnAbleDbContext context) : base(context)
    {
    }

    public async Task<IRepositoryTransaction?> BeginWriteAsync(Guid questionId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return null;
        }
        var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Shared with approval/snapshot creation: a source file cannot disappear while being copied.
            await ExamSchedulingWriteLock.AcquireAsync(Context, cancellationToken);
            await Context.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM question WHERE question_id = {questionId} FOR UPDATE", cancellationToken);
            return new RepositoryTransaction(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public Task<Question?> GetQuestionAsync(Guid questionId, bool tracked, CancellationToken cancellationToken)
    {
        var query = Context.Questions.Include(question => question.Topic).ThenInclude(topic => topic.Subject)
            .Include(question => question.Images).AsQueryable();
        if (!tracked)
        {
            query = query.AsNoTracking();
        }
        return query.SingleOrDefaultAsync(question => question.QuestionId == questionId, cancellationToken);
    }

    public async Task PrepareOrderAsync(Guid questionId, CancellationToken cancellationToken)
    {
        if (!Context.Database.IsRelational())
        {
            return;
        }
        // Move all slots out of the final range inside the transaction; swaps never violate the unique index.
        await Context.Database.ExecuteSqlInterpolatedAsync($"UPDATE question_image SET display_order = display_order + 100 WHERE question_id = {questionId}", cancellationToken);
        foreach (var entry in Context.ChangeTracker.Entries<QuestionImage>().Where(entry => entry.Entity.QuestionId == questionId))
        {
            var order = entry.Property(image => image.DisplayOrder);
            // EF's uniqueness dependency graph must see the slots now stored by the SQL update.
            order.OriginalValue += 100;
            order.IsModified = true;
        }
    }

    public void AddImage(QuestionImage image)
    {
        Context.QuestionImages.Add(image);
    }

    public void RemoveImage(QuestionImage image)
    {
        Context.QuestionImages.Remove(image);
    }

    public void AddAudit(AuditLog audit)
    {
        Context.AuditLogs.Add(audit);
    }
}
