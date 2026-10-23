using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using System.Text.Json;
using System.Security.Cryptography;
namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAuthoringService
{
    public async Task<ExamPaperDto> PublishExamPaperAsync(Guid id, string? tag, Guid actor, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var e = await Paper(id, true, ct); Match(tag, Tag(id, e.RowVersion));
        if (e.Status == ExamPaperStatus.Published) return View(e);
        Draft(e); Require(e.Questions.Count > 0, "An empty paper cannot be published.", ExamError.Conflict);
        var subject = e.ExamSubject; Require(subject.Subject.IsActive && await repository.TypeIsActiveAsync(subject.ExamTypeId, ct), "Subject or exam type is inactive.", ExamError.Conflict);
        Require(subject.PassScore <= e.Questions.Sum(q => q.MaxScore), "Pass score exceeds total score.", ExamError.Conflict);
        var totals = await repository.GetPublishedTotalsAsync(e.ExamSubjectId, id, ct);
        Require(totals.All(t => t == e.Questions.Sum(q => q.MaxScore)), "All published papers of an exam must have equal total scores.", ExamError.Conflict);
        foreach (var row in e.Questions)
        {
            Require(await repository.QuestionIsActiveAsync(row.QuestionId, ct), "A selected question has been withdrawn. Replace or remove it.", ExamError.Conflict);
            var frozen = Read(row); ValidateFrozen(frozen); Score(row.MaxScore);
            foreach (var audio in Assets(frozen)) Require(await storage.ExistsAsync(audio.Bucket, audio.ObjectKey, ct), "Snapshot audio is missing. Reselect the question before publishing.", ExamError.Conflict);
        }
        var before = View(e); e.Status = ExamPaperStatus.Published; e.PublishedAt = DateTimeOffset.UtcNow; Touch(e);
        subject.Status = ExamSubjectStatus.Ready; Touch(subject); Audit(actor, subject.Subject.UniversityId, "Publish", "ExamPaper", id, before, View(e));
        await Save(ct); if (tx != null) await tx.CommitAsync(ct); return View(e);
    }
    public async Task<ExamPaperDto> CreateExamPaperVersionAsync(Guid id, string? tag, Guid actor, CancellationToken ct)
    {
        var staged = new List<ExamAudio>(); bool committed = false;
        try
        {
            await using var tx = await Begin(ct); var old = await Paper(id, true, ct); Match(tag, Tag(id, old.RowVersion));
            Require(old.PublishedAt != null && old.ExamSubject.Status != ExamSubjectStatus.Archived, "Create versions from a previously published paper in a non-archived exam.", ExamError.Conflict);
            var latest = await repository.GetLatestVersionAsync(old.ExamSubjectId, old.PaperCode, ct);
            var paper = new ExamPaper { ExamSubjectId = old.ExamSubjectId, PaperCode = old.PaperCode, Name = old.Name, Version = latest + 1 };
            foreach (var row in old.Questions.OrderBy(q => q.DisplayOrder))
            {
                var next = new ExamQuestion { ExamPaperId = paper.ExamPaperId, QuestionId = row.QuestionId, DisplayOrder = row.DisplayOrder, MaxScore = row.MaxScore };
                var frozen = Read(row); var university = old.ExamSubject.Subject.UniversityId;
                var audio = await CopyAudio(frozen.Audio, university, paper.ExamPaperId, next.ExamQuestionId, "question", staged, ct); var options = new List<FrozenOption>();
                foreach (var option in frozen.Options) options.Add(option with { Audio = await CopyAudio(option.Audio, university, paper.ExamPaperId, next.ExamQuestionId, $"options/{option.OptionId}", staged, ct) });
                next.QuestionSnapshot = JsonSerializer.Serialize(frozen with { Audio = audio, Options = options }, Json); paper.Questions.Add(next);
            }
            repository.AddEntity(paper); Touch(old.ExamSubject); Audit(actor, old.ExamSubject.Subject.UniversityId, "CreateVersion", "ExamPaper", paper.ExamPaperId, new { sourcePaperId = id }, View(paper));
            await Save(ct); if (tx != null) await tx.CommitAsync(ct); committed = true; return View(paper);
        }
        finally { if (!committed) await Cleanup(staged); }
    }
    public async Task<ExamPaperDto> ArchiveExamPaperAsync(Guid id, string? tag, Guid actor, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var e = await Paper(id, true, ct); Match(tag, Tag(id, e.RowVersion));
        Require(e.PublishedAt != null, "Delete a Draft paper instead of archiving it.", ExamError.Conflict); var before = View(e); e.Status = ExamPaperStatus.Archived; Touch(e);
        Audit(actor, e.ExamSubject.Subject.UniversityId, "Archive", "ExamPaper", id, before, View(e)); await Save(ct); if (tx != null) await tx.CommitAsync(ct); return View(e);
    }
    public async Task DeleteExamPaperAsync(Guid id, string? tag, Guid actor, CancellationToken ct)
    {
        await using var tx = await Begin(ct); var e = await Paper(id, true, ct); Match(tag, Tag(id, e.RowVersion));
        Require(e.Status == ExamPaperStatus.Draft, "Only Draft papers can be deleted. Archive published papers.", ExamError.Conflict);
        foreach (var asset in e.Questions.SelectMany(q => Assets(Read(q)))) await storage.DeleteAsync(asset.Bucket, asset.ObjectKey, ct);
        Audit(actor, e.ExamSubject.Subject.UniversityId, "Delete", "ExamPaper", id, View(e), null); Touch(e.ExamSubject); repository.RemoveQuestions(e.Questions); repository.RemoveEntity(e);
        await Save(ct); if (tx != null) await tx.CommitAsync(ct);
    }
    private async Task<PreviewAudio> Url(ExamAudio a, CancellationToken ct)
    {
        Require(await storage.ExistsAsync(a.Bucket, a.ObjectKey, ct), "Snapshot audio object is missing.", ExamError.Conflict);
        var expires = DateTimeOffset.UtcNow.AddMinutes(10); return new(await storage.GetReadUrlAsync(a.Bucket, a.ObjectKey, expires, ct), expires);
    }
    private static void Shuffle<T>(List<T> list) { for (int i = list.Count - 1; i > 0; i--) { int j = RandomNumberGenerator.GetInt32(i + 1); (list[i], list[j]) = (list[j], list[i]); } }
    public async Task<ExamPreview> GetExamPreviewAsync(Guid id, bool simulateShuffle, CancellationToken ct)
    {
        var paper = await Paper(id, false, ct); var rows = paper.Questions.OrderBy(q => q.DisplayOrder).ToList(); if (simulateShuffle && paper.ExamSubject.ShuffleQuestions) Shuffle(rows);
        var result = new List<PreviewQuestion>();
        for (int i = 0; i < rows.Count; i++)
        {
            var q = Read(rows[i]); var options = q.Options.ToList(); if (simulateShuffle && paper.ExamSubject.ShuffleOptions) Shuffle(options);
            var previews = new List<PreviewOption>(); for (int n = 0; n < options.Count; n++) previews.Add(new(options[n].OptionId, (n + 1).ToString(), options[n].Content, options[n].IsCorrect, await Url(options[n].Audio, ct)));
            result.Add(new(rows[i].ExamQuestionId, i + 1, rows[i].MaxScore, q, await Url(q.Audio, ct), previews));
        }
        return new(id, paper.Version, paper.ExamSubject.DurationMinutes, rows.Sum(q => q.MaxScore), paper.ExamSubject.Instructions, result,
            "Author preview only. Student attempts must persist their own question and option order once; this preview does not create an attempt.");
    }
}
