using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using System.Text.Json;
using System.Security.Cryptography;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAuthoringService
{
    public async Task<ExamPaperDto> PublishExamPaperAsync(
        Guid id,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetPaperAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(!entity.ExamSubject.RequiresSealing, "Use the seal endpoint for official papers.", ExamError.Conflict);
        if (entity.Status == ExamPaperStatus.Published)
        {
            return MapToDto(entity);
        }

        EnsurePaperIsEditable(entity);
        Require(entity.Questions.Count > 0, "An empty paper cannot be published.", ExamError.Conflict);
        var subject = entity.ExamSubject;
        Require(subject.Subject.IsActive && await _repository.TypeIsActiveAsync(subject.ExamTypeId, cancellationToken), "Subject or exam type is inactive.", ExamError.Conflict);
        Require(subject.PassScore <= entity.Questions.Sum(q => q.MaxScore), "Pass score exceeds total score.", ExamError.Conflict);
        var totals = await _repository.GetPublishedTotalsAsync(entity.ExamSubjectId, id, cancellationToken);
        Require(totals.All(t => t == entity.Questions.Sum(q => q.MaxScore)), "All published papers of an exam must have equal total scores.", ExamError.Conflict);
        foreach (var row in entity.Questions)
        {
            Require(await _questions.QuestionIsActiveAsync(row.QuestionId, cancellationToken), "A selected question has been withdrawn. Replace or remove it.", ExamError.Conflict);
            var frozen = ReadSnapshot(row);
            ValidateSnapshot(frozen);
            Require((int)frozen.Purpose == (int)(subject.Purpose == "Practice" ? QuestionPurpose.Practice : QuestionPurpose.Official), "Question Purpose does not match the paper.", ExamError.Conflict);
            Require(frozen.ExamTypeId == subject.ExamTypeId && await _questions.QuestionMatchesExamTypeAsync(row.QuestionId, subject.ExamTypeId, cancellationToken), "Question exam type does not match, or a legacy Draft snapshot needs re-selection.", ExamError.Conflict);
            ValidateScore(row.MaxScore);
            foreach (var audio in GetSnapshotAssets(frozen))
            {
                Require(await _storage.ExistsAsync(audio.Bucket, audio.ObjectKey, cancellationToken), "Snapshot audio is missing. Reselect the question before publishing.", ExamError.Conflict);
            }
        }

        if (_scenario is not null)
        {
            entity.ScenarioSnapshot = JsonSerializer.Serialize(await _scenario.FreezeAsync(entity, cancellationToken), Json);
        }
        var before = MapToDto(entity);
        entity.Status = ExamPaperStatus.Published;
        entity.PublishedAt = DateTimeOffset.UtcNow;
        Touch(entity);
        subject.Status = ExamSubjectStatus.Ready;
        Touch(subject);
        AddAuditEntry(actor, subject.Subject.UniversityId, "Publish", "ExamPaper", id, before, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(entity);
    }

    public async Task<ExamPaperDto> CreateExamPaperVersionAsync(
        Guid id,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        var staged = new List<ExamAsset>();
        bool committed = false;
        try
        {
            await using var transaction = await BeginTransactionAsync(cancellationToken);
            var old = await GetPaperAsync(id, true, cancellationToken);
            EnsureRevision(expectedRevision, old.RowVersion);
            Require(old.PublishedAt != null && old.ExamSubject.Status != ExamSubjectStatus.Archived, "Create versions from a previously published paper in a non-archived exam.", ExamError.Conflict);
            var latest = await _repository.GetLatestVersionAsync(old.ExamSubjectId, old.PaperCode, cancellationToken);
            var paper = new ExamPaper
            {
                ExamSubjectId = old.ExamSubjectId,
                PaperCode = old.PaperCode,
                Name = old.Name,
                Scenario = old.Scenario,
                Instructions = old.Instructions,
                PreserveQuestionOrder = old.PreserveQuestionOrder,
                Version = latest + 1
            };
            foreach (var row in old.Questions.OrderBy(q => q.DisplayOrder))
            {
                var next = new ExamQuestion
                {
                    ExamPaperId = paper.ExamPaperId,
                    QuestionId = row.QuestionId,
                    DisplayOrder = row.DisplayOrder,
                    MaxScore = row.MaxScore
                };
                var frozen = ReadSnapshot(row);
                var university = old.ExamSubject.Subject.UniversityId;
                var audio = await CopySnapshotAudioAsync(frozen.Audio, university, paper.ExamPaperId, next.ExamQuestionId, "question", staged, cancellationToken);
                var options = new List<FrozenOption>();
                foreach (var option in frozen.Options)
                {
                    options.Add(option with { Audio = await CopySnapshotAudioAsync(option.Audio, university, paper.ExamPaperId, next.ExamQuestionId, $"options/{option.OptionId}", staged, cancellationToken) });
                }

                var images = new List<ExamImage>();
                foreach (var image in frozen.Images ?? Array.Empty<ExamImage>())
                {
                    images.Add(await _snapshots.CopyImageAsync(image, university, paper.ExamPaperId, next.ExamQuestionId, staged, cancellationToken));
                }
                next.QuestionSnapshot = JsonSerializer.Serialize(frozen with
                {
                    Audio = audio, Options = options, Images = images,
                    CodingInputAudio = frozen.CodingInputAudio is { } input ? await CopySnapshotAudioAsync(input, university, paper.ExamPaperId, next.ExamQuestionId, "coding-input", staged, cancellationToken) : null,
                    CodingOutputAudio = frozen.CodingOutputAudio is { } output ? await CopySnapshotAudioAsync(output, university, paper.ExamPaperId, next.ExamQuestionId, "coding-output", staged, cancellationToken) : null
                }, Json);
                paper.Questions.Add(next);
            }

            _repository.AddPaper(paper);
            Touch(old.ExamSubject);
            AddAuditEntry(actor, old.ExamSubject.Subject.UniversityId, "CreateVersion", "ExamPaper", paper.ExamPaperId, new { sourcePaperId = id }, MapToDto(paper));
            if (_scenario is not null) { await _scenario.QueueAsync(paper, cancellationToken); }
            await SaveChangesAsync(cancellationToken);
            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            committed = true;
            return MapToDto(paper);
        }
        finally
        {
            if (!committed)
            {
                await CleanupAssetsAsync(staged);
            }
        }
    }

    public async Task<ExamPaperDto> ArchiveExamPaperAsync(
        Guid id,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetPaperAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(!entity.ExamSubject.RequiresSealing, "Use the seal endpoint for official papers.", ExamError.Conflict);
        Require(!await _repository.HasSchedulesAsync(entity.ExamSubjectId, cancellationToken), "Exam has scheduled sessions. Its published papers cannot be archived.", ExamError.Conflict);
        Require(entity.PublishedAt != null, "Delete a Draft paper instead of archiving it.", ExamError.Conflict);
        var before = MapToDto(entity);
        entity.Status = ExamPaperStatus.Archived;
        Touch(entity);
        AddAuditEntry(actor, entity.ExamSubject.Subject.UniversityId, "Archive", "ExamPaper", id, before, MapToDto(entity));
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(entity);
    }

    public async Task DeleteExamPaperAsync(
        Guid id,
        uint? expectedRevision,
        Guid actor,
        CancellationToken cancellationToken
    )
    {
        RequireLecturerAuthor();
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var entity = await GetPaperAsync(id, true, cancellationToken);
        EnsureRevision(expectedRevision, entity.RowVersion);
        Require(entity.Status == ExamPaperStatus.Draft, "Only Draft papers can be deleted. Archive published papers.", ExamError.Conflict);
        var blocker = await _repository.PaperDeletionBlockerAsync(id, cancellationToken);
        Require(blocker is null, blocker ?? "Paper is in use.", ExamError.Conflict);
        var assets = entity.Questions.SelectMany(q => GetSnapshotAssets(ReadSnapshot(q)))
            .Where(asset => asset.ObjectKey.Contains($"/{id:D}/", StringComparison.OrdinalIgnoreCase))
            .Select(asset => (asset.Bucket, asset.ObjectKey)).ToList();
        var scenarioAudio = await _repository.PaperScenarioAudioAsync(id, cancellationToken);
        if (scenarioAudio is not null)
            assets.Add((scenarioAudio.Bucket, scenarioAudio.ObjectKey));

        AddAuditEntry(actor, entity.ExamSubject.Subject.UniversityId, "Delete", "ExamPaper", id, MapToDto(entity), null);
        Touch(entity.ExamSubject);
        _repository.EnqueueAssetCleanup(assets);
        _repository.RemoveQuestions(entity.Questions);
        _repository.RemovePaper(entity);
        await SaveChangesAsync(cancellationToken);
        if (transaction != null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task<PreviewAudio> CreateAudioPreviewAsync(ExamAudio a, CancellationToken cancellationToken)
    {
        Require(await _storage.ExistsAsync(a.Bucket, a.ObjectKey, cancellationToken), "Snapshot audio object is missing.", ExamError.Conflict);
        var expires = DateTimeOffset.UtcNow.AddMinutes(10);
        return new(await _storage.GetReadUrlAsync(a.Bucket, a.ObjectKey, expires, cancellationToken), expires);
    }

    private static void ShuffleItems<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public async Task<ExamPreview> GetExamPreviewAsync(Guid id, bool simulateShuffle, CancellationToken cancellationToken)
    {
        var paper = await GetPaperAsync(id, false, cancellationToken);
        var rows = paper.Questions.OrderBy(q => q.DisplayOrder).ToList();
        if (simulateShuffle && paper.ExamSubject.ShuffleQuestions && !paper.PreserveQuestionOrder)
        {
            ShuffleItems(rows);
        }

        var result = new List<PreviewQuestion>();
        for (int i = 0; i < rows.Count; i++)
        {
            var q = ReadSnapshot(rows[i]);
            var options = q.Options.ToList();
            if (simulateShuffle && paper.ExamSubject.ShuffleOptions)
            {
                ShuffleItems(options);
            }

            var previews = new List<PreviewOption>();
            for (int n = 0; n < options.Count; n++)
            {
                previews.Add(new(
            options[n].OptionId,
            (n + 1).ToString(),
            options[n].Content,
            options[n].IsCorrect,
            await CreateAudioPreviewAsync(options[n].Audio, cancellationToken)
        ));
            }

            var images = new List<ExamImageView>();
            foreach (var image in q.Images ?? Array.Empty<ExamImage>())
            {
                var expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
                Require(await _storage.ExistsAsync(image.Asset.Bucket, image.Asset.ObjectKey, cancellationToken), "Snapshot image is missing.", ExamError.Conflict);
                images.Add(new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType,
                    await _storage.GetReadUrlAsync(image.Asset.Bucket, image.Asset.ObjectKey, expiresAt, cancellationToken), expiresAt));
            }
            result.Add(new(
            rows[i].ExamQuestionId,
            i + 1,
            rows[i].MaxScore,
            q,
            await CreateAudioPreviewAsync(q.Audio, cancellationToken),
            previews,
            images
        ));
        }

        var scenarioPreview = await Exams.ExamScenarioPlayback.ReadAsync(paper.ScenarioSnapshot, async audio =>
        {
            var expires = DateTimeOffset.UtcNow.AddMinutes(10);
            return new AttemptPlaybackDto(await _storage.GetReadUrlAsync(audio.Bucket, audio.ObjectKey, expires, cancellationToken), expires);
        });
        if (scenarioPreview is null)
        {
            var audio = _scenario is null ? null : (await _scenario.GetAudioAsync(id, false, cancellationToken)).Audio;
            scenarioPreview = new ExamScenarioView(paper.Scenario, paper.Instructions, paper.PreserveQuestionOrder, audio);
        }
        return new(
            id,
            paper.Version,
            paper.ExamSubject.DurationMinutes,
            rows.Sum(q => q.MaxScore),
            paper.Instructions ?? paper.ExamSubject.Instructions,
            result,
            "Author preview only. Student attempts must persist their own question and option order once; this preview does not create an attempt.",
            scenarioPreview
        );
    }
}
