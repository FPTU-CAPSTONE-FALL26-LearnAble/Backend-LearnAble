using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace LearnAble.BE.Repositories;

public partial class LearnAbleDbContext
{
    private async Task ValidateQuestionOwnerForWriteAsync(EntityEntry entry,
        Dictionary<Guid, (Guid Owner, QuestionPurpose Purpose)> owners, CancellationToken ct)
    {
        if (!RestrictSourceQuestions) { return; }
        Guid? id = entry.Entity switch
        {
            Question q => q.QuestionId,
            QuestionOption o => o.QuestionId,
            QuestionImage i => i.QuestionId,
            QuestionAudio a => a.QuestionId,
            QuestionAudioGeneration g => g.QuestionId,
            _ => null
        };
        if (entry.Entity is QuestionOptionAudio audio)
        {
            id = ChangeTracker.Entries<QuestionOption>().FirstOrDefault(x => x.Entity.OptionId == audio.OptionId)?.Entity.QuestionId
                ?? await QuestionOptions.IgnoreQueryFilters().Where(x => x.OptionId == audio.OptionId).Select(x => (Guid?)x.QuestionId).SingleOrDefaultAsync(ct);
        }
        if (!id.HasValue) { return; }
        if (!owners.TryGetValue(id.Value, out var owner))
        {
            var stored = await Questions.IgnoreQueryFilters().AsNoTracking().Where(x => x.QuestionId == id)
                .Select(x => new { x.CreatedBy, x.Purpose }).SingleOrDefaultAsync(ct)
                ?? throw new UniversityAccessException("Question not found.");
            owner = (stored.CreatedBy, stored.Purpose);
            owners.Add(id.Value, owner);
        }
        if (_universityContext?.Role != "Lecturer" || _universityContext.UserId != owner.Owner)
        { throw new UniversityAccessException("Only the owning Lecturer can change a question or its resources."); }
        if (entry.Entity is Question question && (question.CreatedBy != owner.Owner || question.Purpose != owner.Purpose))
        { throw new UniversityAccessException("Question ownership and Purpose cannot be changed. Create a copy instead."); }
    }
}
