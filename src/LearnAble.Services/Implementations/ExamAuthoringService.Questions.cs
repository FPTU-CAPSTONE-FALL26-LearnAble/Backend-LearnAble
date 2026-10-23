using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Repositories.Interfaces;
using Microsoft.Extensions.Logging;
namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAuthoringService
{
    private async Task<(Question Question, List<QuestionOption> Options, ExamAudio? Audio, Dictionary<Guid, ExamAudio> Audios, List<string> Errors)> Inspect(Guid id, bool requireActive, CancellationToken ct)
    {
        var bank = await repository.GetBankQuestionAsync(id, ct) ?? throw new ExamAuthoringException(ExamError.NotFound, "Question not found.");
        var q = bank.Question; var options = bank.Options; var qa = bank.Audio; var oa = bank.OptionAudios;
        var errors = new List<string>();
        if (requireActive && q.Status != QuestionStatus.Active) errors.Add("Question must be Active.");
        if (!q.Topic.IsActive || !q.Topic.Subject.IsActive) errors.Add("Subject/topic is inactive.");
        if (!Enum.IsDefined(q.QuestionType)) errors.Add("Unsupported question type.");
        if (string.IsNullOrWhiteSpace(q.Content)) errors.Add("Question content is required.");
        if (q.QuestionType == QuestionType.Essay)
        { if (options.Count != 0) errors.Add("Essay cannot have options."); if (q.MaxWords is <= 0) errors.Add("Essay maxWords must be positive."); }
        else
        {
            if (options.Count < 2) errors.Add("Choice questions need at least two options.");
            var correct = options.Count(o => o.IsCorrect);
            if (q.QuestionType == QuestionType.Single && correct != 1) errors.Add("Single needs exactly one correct option.");
            if (q.QuestionType == QuestionType.Multiple && correct < 2) errors.Add("Multiple needs at least two correct options.");
            if (options.Any(o => string.IsNullOrWhiteSpace(o.Content))) errors.Add("Option content is required.");
            if (options.Any(o => oa.All(a => a.OptionId != o.OptionId))) errors.Add("Every option needs audio.");
        }
        if (qa == null) errors.Add("Question needs audio.");
        return (q, options, qa is null ? null : new(qa.Bucket, qa.ObjectKey, qa.OriginalFileName, qa.ContentType, qa.SizeBytes, qa.ContentSha256),
            oa.ToDictionary(a => a.OptionId, a => new ExamAudio(a.Bucket, a.ObjectKey, a.OriginalFileName, a.ContentType, a.SizeBytes, a.ContentSha256)), errors);
    }
    public async Task<PagedResult<AvailableExamQuestion>> GetAvailableQuestionsAsync(Guid paperId, AvailableQuestionQuery r, CancellationToken ct)
    {
        var paper = await Paper(paperId, false, ct);
        if (r.QuestionType.HasValue) Require(Enum.IsDefined(r.QuestionType.Value), "Invalid question type.");
        if (r.Difficulty.HasValue) Require(Enum.IsDefined(r.Difficulty.Value), "Invalid difficulty.");
        // Eligibility is checked before pagination so totals/pages describe eligible rows.
        var ids = await repository.GetBankQuestionIdsAsync(new(paper.ExamSubject.SubjectId, r.TopicId, r.QuestionType, r.Difficulty, r.Search), ct);
        var result = new List<AvailableExamQuestion>();
        foreach (var id in ids)
        {
            var item = await Inspect(id, true, ct); if (paper.Questions.Any(x => x.QuestionId == id)) item.Errors.Add("Already selected in this paper.");
            if (!r.EligibleOnly || item.Errors.Count == 0) result.Add(new(id, item.Question.Content, item.Question.QuestionType, item.Question.Difficulty, item.Question.DefaultScore, item.Errors.Count == 0, item.Errors));
        }
        return new() { Items = result.Skip((r.PageNumber - 1) * r.PageSize).Take(r.PageSize).ToList(), TotalCount = result.Count, PageNumber = r.PageNumber, PageSize = r.PageSize };
    }
    private async Task<ExamAudio> CopyAudio(ExamAudio source, Guid university, Guid paper, Guid question, string part, List<ExamAudio> staged, CancellationToken ct)
    {
        var key = $"{settings.Value.KeyPrefix.Trim('/')}/{university}/{paper}/{question}/{part}/{Guid.NewGuid():N}.mp3";
        var copy = source with { Bucket = settings.Value.BucketName, ObjectKey = key };
        // Track even ambiguous failed copies so a lost S3 response cannot leave an untracked new key.
        staged.Add(copy); await storage.CopyAsync(source.Bucket, source.ObjectKey, copy.Bucket, copy.ObjectKey, ct); return copy;
    }
    private async Task<FrozenQuestion> Freeze(Guid id, Guid subject, Guid university, Guid paper, Guid eq, List<ExamAudio> staged, CancellationToken ct)
    {
        var item = await Inspect(id, true, ct); Require(item.Question.Topic.SubjectId == subject, "Question must belong to the exam subject.");
        Require(item.Errors.Count == 0, $"Question {id}: {string.Join(" ", item.Errors)}", ExamError.Conflict);
        var audio = await CopyAudio(item.Audio!, university, paper, eq, "question", staged, ct); var options = new List<FrozenOption>();
        foreach (var o in item.Options)
            options.Add(new(o.OptionId, o.Content, o.IsCorrect, o.DisplayOrder, await CopyAudio(item.Audios[o.OptionId], university, paper, eq, $"options/{o.OptionId}", staged, ct)));
        var q = item.Question; return new(1, DateTimeOffset.UtcNow, id, q.Content, q.QuestionType, q.Difficulty, q.AudioHintText, q.ReferenceAnswer, q.GradingCriteria, q.MaxWords, audio, options);
    }
    private static IEnumerable<ExamAudio> Assets(FrozenQuestion snapshot) => new[] { snapshot.Audio }.Concat(snapshot.Options.Select(o => o.Audio));
    private async Task Cleanup(IEnumerable<ExamAudio> assets)
    {
        foreach (var a in assets)
            try { await storage.DeleteAsync(a.Bucket, a.ObjectKey, CancellationToken.None); }
            catch (Exception) { logger.LogWarning("Exam audio cleanup required: {Bucket}/{Key}", a.Bucket, a.ObjectKey); }
    }
    public async Task<ExamPaperDto> SetExamQuestionsAsync(Guid id, SetExamQuestionsRequest request, string? tag, Guid actor, CancellationToken ct)
    {
        Require(request.Questions is not null && request.Questions.Count <= 100 && request.Questions.All(q => q is not null), "Provide at most 100 questions.");
        Require(request.Questions!.Select(q => q.QuestionId).Distinct().Count() == request.Questions.Count, "Duplicate question IDs.");
        var staged = new List<ExamAudio>(); var removedAssets = new List<ExamAudio>(); bool committed = false;
        try
        {
            await using var tx = await Begin(ct); var paper = await Paper(id, true, ct); Match(tag, Tag(id, paper.RowVersion)); Draft(paper); var before = View(paper);
            var existing = paper.Questions.ToDictionary(q => q.QuestionId); var selected = new List<ExamQuestion>();
            foreach (var item in request.Questions)
            {
                Require(item.QuestionId != Guid.Empty, "QuestionId is required.");
                if (!existing.TryGetValue(item.QuestionId, out var eq))
                {
                    eq = new ExamQuestion { ExamPaperId = id, QuestionId = item.QuestionId };
                    eq.QuestionSnapshot = JsonSerializer.Serialize(await Freeze(item.QuestionId, paper.ExamSubject.SubjectId, paper.ExamSubject.Subject.UniversityId, id, eq.ExamQuestionId, staged, ct), Json);
                    eq.MaxScore = item.MaxScore ?? (await repository.GetDefaultScoreAsync(item.QuestionId, ct));
                }
                else eq.MaxScore = item.MaxScore ?? eq.MaxScore;
                Score(eq.MaxScore); selected.Add(eq);
            }
            var removed = paper.Questions.Where(q => selected.All(x => x.ExamQuestionId != q.ExamQuestionId)).ToList();
            removedAssets.AddRange(removed.SelectMany(q => Assets(Read(q))));
            try { await repository.PrepareQuestionOrderAsync(paper, ct); }
            catch (ExamPersistenceException ex) { throw new ExamAuthoringException(ex.IsConcurrency ? ExamError.PreconditionFailed : ExamError.Conflict, ex.Message); }
            repository.RemoveQuestions(removed);
            for (int i = 0; i < selected.Count; i++) { selected[i].DisplayOrder = i + 1; repository.TrackQuestion(selected[i]); }
            paper.Questions = selected; Touch(paper); Audit(actor, paper.ExamSubject.Subject.UniversityId, "SetQuestions", "ExamPaper", id, before, View(paper));
            await Save(ct); if (tx != null) await tx.CommitAsync(ct); committed = true;
            await Cleanup(removedAssets); return View(paper);
        }
        finally { if (!committed) await Cleanup(staged); }
    }
    private static void ValidateFrozen(FrozenQuestion q)
    {
        Require(q.SchemaVersion == 1 && !string.IsNullOrWhiteSpace(q.Content), "Invalid snapshot.", ExamError.Conflict);
        if (q.QuestionType == QuestionType.Essay) Require(q.Options.Count == 0 && q.MaxWords is not <= 0, "Invalid Essay snapshot.", ExamError.Conflict);
        else
        {
            Require(q.Options.Count >= 2 && q.Options.Select(o => o.OptionId).Distinct().Count() == q.Options.Count, "Invalid choice snapshot.", ExamError.Conflict);
            Require(q.QuestionType == QuestionType.Single ? q.Options.Count(o => o.IsCorrect) == 1 : q.QuestionType == QuestionType.Multiple && q.Options.Count(o => o.IsCorrect) >= 2, "Invalid correct-answer count in snapshot.", ExamError.Conflict);
        }
        Require(Assets(q).All(a => !string.IsNullOrWhiteSpace(a.Bucket) && !string.IsNullOrWhiteSpace(a.ObjectKey)), "Snapshot audio is missing.", ExamError.Conflict);
    }
    public async Task ActivateQuestionAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var item = await Inspect(id, false, ct); Require(item.Question.Status != QuestionStatus.Archived, "Archived questions cannot be activated directly.", ExamError.Conflict);
        Require(item.Errors.Count == 0, string.Join(" ", item.Errors), ExamError.Conflict);
        foreach (var audio in new[] { item.Audio! }.Concat(item.Audios.Values)) Require(await storage.ExistsAsync(audio.Bucket, audio.ObjectKey, ct), "Question/option audio object is missing.", ExamError.Conflict);
        item.Question.Status = QuestionStatus.Active; item.Question.UpdatedAt = DateTimeOffset.UtcNow; await Save(ct); if (tx != null) await tx.CommitAsync(ct);
    }
}
