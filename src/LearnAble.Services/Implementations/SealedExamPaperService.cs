using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Storage;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class SealedExamPaperService(IExamPaperVersionRepository versions, IExamAuthoringRepository authoring,
    IExamPackageStorage storage, IExamPackageCipher cipher, IUniversityAccessContext access,
    IOptions<ExamSealingSettings> settings, ILogger<SealedExamPaperService> logger, IAudioTranscoder? transcoder = null) : ISealedExamPaperService, IExamSnapshotReader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly Dictionary<Guid, SealedPaperContent> _cache = new();
    private static ExamAuthoringException Conflict(string message) => new(ExamError.Conflict, message);
    private static void Require(bool ok, string message) { if (!ok) throw Conflict(message); }
    private Guid Lecturer()
    {
        if (access.Role != "Lecturer" || access.UserId is not Guid id) throw new AccessDeniedException("A Lecturer account is required.");
        return id;
    }
    private static void Revision(uint expected, uint actual)
    {
        if (expected != actual) throw new ExamAuthoringException(ExamError.PreconditionFailed, "Resource changed. Reload and retry.");
    }
    private static string Context(ExamPaperVersion v) => $"{v.UniversityId:D}/{v.PaperVersionId:D}";
    private static SealedPaperMetadata Map(ExamPaperVersion v) => new(v.PaperVersionId, v.ExamPaperId,
        v.ExamPaper.ExamSubjectId, v.ExamPaper.ExamSubject.SubjectId, v.ExamPaper.ExamSubject.ExamTypeId, v.ExamPaper.Name,
        v.VersionNumber, v.QuestionCount, v.TotalScore, v.Status.ToString(), v.SealedAt, v.PublishedToPoolAt, v.Revision, v.ExamPaper.ExamSubject.SemesterId, v.ExamPaper.ExamSubject.DurationMinutes, v.ExamPaper.ExamSubject.PassScore, v.ExamPaper.ExamSubject.CameraRequired, v.ExamPaper.ExamSubject.ScoringPolicy.ToString());
    private void Audit(Guid actor, ExamPaperVersion version, string action) => authoring.AddAudit(new AuditLog
    {
        ActorId = actor,
        EntityId = version.PaperVersionId,
        EntityType = "ExamPaperVersion",
        Action = action,
        Changes = JsonSerializer.Serialize(new { universityId = version.UniversityId, version.Status }, Json)
    });
    private async Task<ExamPaperVersion> Found(Guid id, CancellationToken ct) => await versions.GetAsync(id, ct)
        ?? throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");

    public async Task<PreviewAudio> PreviewAudioAsync(Guid paperId, Guid versionId, Guid questionId, Guid? optionId, CancellationToken ct)
    {
        var content = await PreviewAsync(paperId, versionId, ct);
        var question = content.Questions.SingleOrDefault(q => q.ExamQuestionId == questionId) ?? throw new ExamAuthoringException(ExamError.NotFound, "Question not found.");
        var audio = optionId.HasValue ? question.Snapshot.Options.SingleOrDefault(o => o.OptionId == optionId)?.Audio : question.Snapshot.Audio;
        if (audio is null) throw new ExamAuthoringException(ExamError.NotFound, "Audio not found.");
        var expires = DateTimeOffset.UtcNow.AddMinutes(10); return new(await AudioUrlAsync(audio, expires, ct), expires);
    }
    public async Task<ExamPaperDto> CreateDraftAsync(Guid paperId, Guid versionId, CancellationToken ct)
    {
        var actor = Lecturer(); var staged = new List<StoredExamObject>(); var committed = false;
        try
        {
            await using var tx = await authoring.BeginTransactionAsync(ct);
            var old = await Found(versionId, ct);
            if (old.SealedBy != actor || old.ExamPaperId != paperId) throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
            var content = await ReadAsync(versionId, ct);
            var exam = await authoring.GetSubjectAsync(old.ExamPaper.ExamSubjectId, true, ct);
            Require(exam is not null && exam.Status != ExamSubjectStatus.Archived, "Exam is archived.");
            var next = new ExamPaper
            {
                ExamSubjectId = exam!.ExamSubjectId,
                ExamSubject = exam,
                PaperCode = old.ExamPaper.PaperCode,
                Name = old.ExamPaper.Name,
                Version = await authoring.GetLatestVersionAsync(exam.ExamSubjectId, old.ExamPaper.PaperCode, ct) + 1
            };
            var dtos = new List<ExamQuestionDto>();
            async Task<ExamAudio> Duplicate(ExamAudio audio)
            {
                var copy = await storage.CopyAsync(audio.Bucket, audio.ObjectKey, settings.Value.Bucket,
                    $"exam-papers/{next.ExamPaperId}/draft-audio/{Guid.NewGuid():N}.mp3", ct, audio.StorageVersionId);
                staged.Add(copy); return audio with { Bucket = copy.Bucket, ObjectKey = copy.Key, StorageVersionId = copy.VersionId };
            }
            foreach (var row in content.Questions)
            {
                var audio = await Duplicate(row.Snapshot.Audio); var options = new List<FrozenOption>();
                foreach (var option in row.Snapshot.Options) options.Add(option with { Audio = await Duplicate(option.Audio) });
                var frozen = row.Snapshot with { Audio = audio, Options = options };
                var question = new ExamQuestion
                {
                    ExamPaperId = next.ExamPaperId,
                    QuestionId = frozen.QuestionId,
                    DisplayOrder = row.DisplayOrder,
                    MaxScore = row.MaxScore,
                    QuestionSnapshot = JsonSerializer.Serialize(frozen, Json)
                };
                next.Questions.Add(question); dtos.Add(new(question.ExamQuestionId, question.QuestionId, question.DisplayOrder, question.MaxScore, frozen));
            }
            authoring.AddPaper(next); authoring.Touch(exam); Audit(actor, old, "CreateDraftFromSealedVersion"); await authoring.SaveAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct); committed = true;
            return new(next.ExamPaperId, next.ExamSubjectId, next.PaperCode, next.Name, next.Version, LearnAble.BE.Services.Enums.ExamPaperStatus.Draft, null, next.CreatedAt, dtos.Sum(q => q.MaxScore), dtos, next.RowVersion);
        }
        finally
        {
            if (!committed) await Cleanup(staged);
        }
    }
    public async Task<SealedPaperMetadata> SealAsync(Guid paperId, uint expectedRevision, CancellationToken ct)
    {
        var actor = Lecturer();
        var staged = new List<StoredExamObject>(); var committed = false;
        try
        {
            await using var transaction = await authoring.BeginTransactionAsync(ct);
            var paper = await authoring.GetPaperAsync(paperId, true, ct);
            if (paper is null || paper.ExamSubject.CreatedBy != actor) throw new ExamAuthoringException(ExamError.NotFound, "Paper not found.");
            var previous = await versions.ForPaperAsync(paperId, ct);
            if (previous is not null) return Map(previous); // Immutable seal retry: never creates another package.
            Revision(expectedRevision, paper.RowVersion);
            Require(paper.ExamSubject.RequiresSealing && paper.Status == ExamPaperStatus.Draft, "Only an official Draft can be sealed.");
            Require(paper.Questions.Count is > 0 and <= 100, "Select 1-100 questions before sealing.");
            var total = paper.Questions.Sum(q => q.MaxScore);
            Require(paper.ExamSubject.PassScore <= total, "Pass score exceeds total score.");
            Require((await authoring.GetPublishedTotalsAsync(paper.ExamSubjectId, paperId, ct)).All(t => t == total), "All versions of an exam must have equal total scores.");
            Require(!string.IsNullOrWhiteSpace(settings.Value.Bucket), "Configure ExamSealing:Bucket and KmsKeyId.");
            var version = new ExamPaperVersion
            {
                ExamPaperId = paperId,
                ExamPaper = paper,
                UniversityId = paper.ExamSubject.Subject.UniversityId,
                SealedBy = actor,
                VersionNumber = paper.Version,
                QuestionCount = paper.Questions.Count,
                TotalScore = total,
                SealedAt = DateTimeOffset.UtcNow
            };
            var rows = new List<SealedPaperQuestion>();
            foreach (var row in paper.Questions.OrderBy(q => q.DisplayOrder))
            {
                var frozen = JsonSerializer.Deserialize<FrozenQuestion>(row.QuestionSnapshot, Json) ?? throw Conflict("Invalid snapshot.");
                Require(frozen.SchemaVersion == 1 && frozen.ExamTypeId == paper.ExamSubject.ExamTypeId && row.MaxScore > 0, "Invalid question snapshot.");
                Require(frozen.QuestionType == EssayType ? frozen.Options.Count == 0 : frozen.Options.Count >= 2, "Invalid question options.");
                Require(!string.IsNullOrWhiteSpace(frozen.Content) && frozen.Options.Select(o => o.OptionId).Distinct().Count() == frozen.Options.Count, "Invalid snapshot content.");
                if (frozen.QuestionType != EssayType)
                    Require(frozen.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Single ? frozen.Options.Count(o => o.IsCorrect) == 1 : frozen.Options.Count(o => o.IsCorrect) >= 2, "Invalid correct-answer count.");
                var questionAudio = await Copy(frozen.Audio, row.ExamQuestionId, "question", version, staged, ct);
                var choices = new List<FrozenOption>();
                foreach (var option in frozen.Options)
                    choices.Add(option with { Audio = await Copy(option.Audio, row.ExamQuestionId, option.OptionId.ToString("N"), version, staged, ct) });
                rows.Add(new(row.ExamQuestionId, row.DisplayOrder, row.MaxScore, frozen with { Audio = questionAudio, Options = choices }));
            }
            var exam = paper.ExamSubject;
            var content = new SealedPaperContent(1, version.PaperVersionId, version.UniversityId, paperId, exam.DurationMinutes,
                exam.PassScore, (LearnAble.BE.Services.Enums.ExamScoringPolicy)(int)exam.ScoringPolicy, exam.ShuffleQuestions, exam.ShuffleOptions, exam.Instructions, rows);
            var plaintext = JsonSerializer.SerializeToUtf8Bytes(content, Json);
            Require(plaintext.Length <= 16 * 1024 * 1024 - 28, "Sealed snapshot exceeds the supported package size.");
            ProtectedExamPackage encrypted;
            try { encrypted = await cipher.EncryptAsync(plaintext, Context(version), ct); }
            finally { CryptographicOperations.ZeroMemory(plaintext); }
            var stored = await storage.PutAsync(settings.Value.Bucket, $"exam-papers/{paperId}/versions/{version.PaperVersionId}/paper.enc", encrypted.Ciphertext, ct);
            staged.Add(stored);
            version.StorageBucket = stored.Bucket; version.EncryptedObjectKey = stored.Key; version.StorageVersionId = stored.VersionId;
            version.CiphertextSha256 = Convert.ToHexString(SHA256.HashData(encrypted.Ciphertext));
            version.KeyId = encrypted.KeyId; version.WrappedDataKey = encrypted.WrappedDataKey;
            versions.Add(version);
            foreach (var row in paper.Questions) row.QuestionSnapshot = JsonSerializer.Serialize(new { sealedVersion = version.PaperVersionId }, Json);
            paper.Status = ExamPaperStatus.Published; paper.PublishedAt = version.SealedAt;
            exam.Status = ExamSubjectStatus.Ready;
            authoring.Touch(paper); authoring.Touch(exam); Audit(actor, version, "SealExamPaper");
            await authoring.SaveAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            committed = true;
            return Map(version);
        }
        finally
        {
            if (!committed) await Cleanup(staged);
        }
    }
    private async Task Cleanup(IEnumerable<StoredExamObject> staged)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        foreach (var item in staged)
        {
            if (timeout.IsCancellationRequested) { logger.LogWarning("Staged exam cleanup timed out; storage reconciliation is required."); break; }
            try { await storage.DeleteAsync(item, timeout.Token); }
            catch (Exception ex) { logger.LogWarning("Staged exam cleanup required ({ErrorType}).", ex.GetType().Name); }
        }
    }
    private const LearnAble.BE.Services.Enums.QuestionType EssayType = LearnAble.BE.Services.Enums.QuestionType.Essay;
    private async Task<ExamAudio> Copy(ExamAudio source, Guid questionId, string part, ExamPaperVersion version, List<StoredExamObject> staged, CancellationToken ct)
    {
        if (source.ContentType == "audio/wav")
        {
            Require(transcoder is not null, "FFmpeg conversion is required for legacy WAV audio.");
            var wave = await storage.GetSourceAsync(source.Bucket, source.ObjectKey, source.StorageVersionId, ct);
            Require(Convert.ToHexString(SHA256.HashData(wave)).Equals(source.ContentSha256, StringComparison.OrdinalIgnoreCase), "Source audio integrity check failed.");
            byte[] mp3;
            try { mp3 = await transcoder!.WavToMp3Async(wave, ct); }
            catch (LearnAble.BE.Repositories.Exceptions.AudioEncodingException) { throw Conflict("WAV audio could not be converted to MP3. Check FFmpeg and retry."); }
            var converted = await storage.PutAsync(settings.Value.Bucket, $"exam-papers/{version.ExamPaperId}/versions/{version.PaperVersionId}/audio/{questionId}/{part}/{Guid.NewGuid():N}.mp3", mp3, ct);
            staged.Add(converted);
            return new(converted.Bucket, converted.Key, Path.ChangeExtension(source.OriginalFileName, ".mp3"), "audio/mpeg", mp3.LongLength,
                Convert.ToHexString(SHA256.HashData(mp3)).ToLowerInvariant(), converted.VersionId);
        }
        Require(source.ContentType == "audio/mpeg" && source.ContentSha256 is { Length: 64 } && source.ContentSha256.All(Uri.IsHexDigit), "Sealed audio must be a hashed MP3.");
        var item = await storage.CopyAsync(source.Bucket, source.ObjectKey, settings.Value.Bucket,
            $"exam-papers/{version.ExamPaperId}/versions/{version.PaperVersionId}/audio/{questionId}/{part}/{Guid.NewGuid():N}.mp3", ct, source.StorageVersionId);
        staged.Add(item);
        return source with { Bucket = item.Bucket, ObjectKey = item.Key, StorageVersionId = item.VersionId };
    }
    public async Task<SealedPaperMetadata> TransitionAsync(Guid paperId, Guid versionId, uint expectedRevision, bool handover, CancellationToken ct)
    {
        var actor = Lecturer();
        await using var tx = await authoring.BeginTransactionAsync(ct);
        var v = await Found(versionId, ct);
        if (v.ExamPaperId != paperId || v.SealedBy != actor) throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        Revision(expectedRevision, v.Revision);
        Require(handover ? v.Status is PaperVersionStatus.Sealed or PaperVersionStatus.Withdrawn : v.Status == PaperVersionStatus.Available,
            "Only an unreserved available version may be withdrawn or an unreserved sealed version handed over.");
        if (handover) await ReadAsync(v.PaperVersionId, ct);
        v.Status = handover ? PaperVersionStatus.Available : PaperVersionStatus.Withdrawn;
        if (handover) v.PublishedToPoolAt = DateTimeOffset.UtcNow;
        Audit(actor, v, handover ? "HandoverExamPaper" : "WithdrawExamPaper");
        await authoring.SaveAsync(ct); if (tx is not null) await tx.CommitAsync(ct);
        return Map(v);
    }
    public async Task<IReadOnlyList<SealedPaperMetadata>> ListAsync(bool pool, CancellationToken ct)
    {
        if (pool && access.Role != "Examiner") throw new AccessDeniedException("An Examiner account is required.");
        var rows = await versions.ListAsync(ct);
        return rows.Where(v => pool ? v.PublishedToPoolAt != null && v.Status != PaperVersionStatus.Withdrawn : v.SealedBy == Lecturer()).Select(Map).ToList();
    }
    public async Task<SealedPaperMetadata> GetAsync(Guid id, bool pool, CancellationToken ct)
    {
        var v = await Found(id, ct);
        if (pool ? access.Role != "Examiner" || v.PublishedToPoolAt is null || v.Status == PaperVersionStatus.Withdrawn : v.SealedBy != Lecturer())
            throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        return Map(v);
    }
    public async Task<SealedPaperContent> PreviewAsync(Guid paperId, Guid versionId, CancellationToken ct)
    {
        var v = await Found(versionId, ct);
        if (v.SealedBy != Lecturer() || v.ExamPaperId != paperId) throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        return await ReadAsync(versionId, ct);
    }
    public async Task<SealedPaperContent> ReadAsync(Guid id, CancellationToken ct)
    {
        if (_cache.TryGetValue(id, out var content)) return content;
        var v = await Found(id, ct);
        var ciphertext = await storage.GetAsync(new(v.StorageBucket, v.EncryptedObjectKey, v.StorageVersionId), ct);
        Require(Convert.ToHexString(SHA256.HashData(ciphertext)) == v.CiphertextSha256, "Sealed package integrity check failed.");
        byte[] plaintext;
        try { plaintext = await cipher.DecryptAsync(new(ciphertext, v.KeyId, v.WrappedDataKey), Context(v), ct); }
        catch (CryptographicException) { throw Conflict("Sealed package authentication failed."); }
        try
        {
            content = JsonSerializer.Deserialize<SealedPaperContent>(plaintext, Json) ?? throw Conflict("Invalid sealed package.");
            Require(content.FormatVersion == 1 && content.VersionId == id && content.PaperId == v.ExamPaperId && content.UniversityId == v.UniversityId && content.Questions.Count == v.QuestionCount,
                "Sealed package identity check failed.");
            _cache[id] = content; return content;
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }
    public async Task<FrozenQuestion> ReadQuestionAsync(string snapshot, Guid questionId, CancellationToken ct)
    {
        using var json = JsonDocument.Parse(snapshot);
        if (json.RootElement.TryGetProperty("sealedVersion", out var id))
            return (await ReadAsync(id.GetGuid(), ct)).Questions.Single(q => q.ExamQuestionId == questionId).Snapshot;
        return JsonSerializer.Deserialize<FrozenQuestion>(snapshot, Json) ?? throw Conflict("Invalid snapshot.");
    }
    public async Task ValidateAssetsAsync(SealedPaperContent content, CancellationToken ct)
    {
        foreach (var audio in content.Questions.SelectMany(q => new[] { q.Snapshot.Audio }.Concat(q.Snapshot.Options.Select(o => o.Audio))))
            Require(audio.StorageVersionId is not null && await storage.ExistsAsync(new(audio.Bucket, audio.ObjectKey, audio.StorageVersionId), ct), "Sealed audio is unavailable.");
    }
    public Task<string> AudioUrlAsync(ExamAudio audio, DateTimeOffset expires, CancellationToken ct) => storage.GetReadUrlAsync(new(audio.Bucket, audio.ObjectKey, audio.StorageVersionId ?? ""), expires, ct);
}
