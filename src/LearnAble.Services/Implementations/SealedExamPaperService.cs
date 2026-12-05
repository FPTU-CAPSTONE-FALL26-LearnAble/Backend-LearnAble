using LearnAble.BE.Services.Questions;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Settings;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;
public sealed class SealedExamPaperService : ISealedExamPaperService, IExamSnapshotReader
{
    private readonly IExamPaperScenarioService? _scenario;
    private readonly IExamPaperVersionRepository _versionRepository;
    private readonly IExamAuthoringRepository _authoringRepository;
    private readonly IExamPackageStorage _packageStorage;
    private readonly IExamPackageCipher _packageCipher;
    private readonly IUniversityAccessContext _accessContext;
    private readonly IOptions<SealedExamSettings> _sealingSettings;
    private readonly ILogger<SealedExamPaperService> _logger;
    public SealedExamPaperService(
        IExamPaperVersionRepository versionRepository,
        IExamAuthoringRepository authoringRepository,
        IExamPackageStorage packageStorage,
        IExamPackageCipher packageCipher,
        IUniversityAccessContext accessContext,
        IOptions<SealedExamSettings> sealingSettings,
        ILogger<SealedExamPaperService> logger,
        IExamPaperScenarioService? scenario = null
    )
    {
        _versionRepository = versionRepository;
        _authoringRepository = authoringRepository;
        _packageStorage = packageStorage;
        _packageCipher = packageCipher;
        _accessContext = accessContext;
        _sealingSettings = sealingSettings;
        _logger = logger;
        _scenario = scenario;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    private readonly Dictionary<Guid, SealedPaperContent> _cache = new();
    private static ExamAuthoringException Conflict(string message) => new(ExamError.Conflict, message);
    private static void Require(bool ok, string message)
    {
        if (!ok)
        {
            throw Conflict(message);
        }
    }

    private Guid GetCurrentLecturerId()
    {
        if (_accessContext.Role != "Lecturer" || _accessContext.UserId is not Guid versionId)
        {
            throw new AccessDeniedException("A Lecturer account is required.");
        }

        return versionId;
    }

    private static void EnsureRevision(uint expected, uint actual)
    {
        if (expected != actual)
        {
            throw new ExamAuthoringException(ExamError.PreconditionFailed, "Resource changed. Reload and retry.");
        }
    }

    private static string GetEncryptionContext(ExamPaperVersion version) => $"{version.UniversityId:D}/{version.PaperVersionId:D}";
    private static SealedPaperMetadata MapToDto(ExamPaperVersion version) => new(
            version.PaperVersionId,
            version.ExamPaperId,
            version.ExamPaper.ExamSubjectId,
            version.ExamPaper.ExamSubject.SubjectId,
            version.ExamPaper.ExamSubject.ExamTypeId,
            version.ExamPaper.Name,
            version.VersionNumber,
            version.QuestionCount,
            version.TotalScore,
            version.Status.ToString(),
            version.SealedAt,
            version.PublishedToPoolAt,
            version.Revision,
            version.ExamPaper.ExamSubject.SemesterId,
            version.ExamPaper.ExamSubject.DurationMinutes,
            version.ExamPaper.ExamSubject.PassScore,
            version.ExamPaper.ExamSubject.CameraRequired,
            version.ExamPaper.ExamSubject.ScoringPolicy.ToString()
        );
    private void AddAudit(Guid actor, ExamPaperVersion version, string action) => _authoringRepository.AddAudit(new AuditLog { ActorId = actor, EntityId = version.PaperVersionId, EntityType = "ExamPaperVersion", Action = action, Changes = JsonSerializer.Serialize(new { universityId = version.UniversityId, version.Status }, Json) });
    private async Task<ExamPaperVersion> GetVersionAsync(Guid versionId, CancellationToken cancellationToken)
    {
        var result = await _versionRepository.GetByIdAsync(versionId, cancellationToken);
        return result ?? throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
    }

    public async Task<PreviewAudio> PreviewAudioAsync(
        Guid paperId,
        Guid versionId,
        Guid questionId,
        Guid? optionId,
        CancellationToken cancellationToken
    )
    {
        var content = await PreviewAsync(paperId, versionId, cancellationToken);
        var question = content.Questions.SingleOrDefault(q => q.ExamQuestionId == questionId) ?? throw new ExamAuthoringException(ExamError.NotFound, "Question not found.");
        var audio = optionId.HasValue ? question.Snapshot.Options.SingleOrDefault(o => o.OptionId == optionId)?.Audio : question.Snapshot.Audio;
        if (audio is null)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Audio not found.");
        }

        var expires = DateTimeOffset.UtcNow.AddMinutes(10);
        return new(await AudioUrlAsync(audio, expires, cancellationToken), expires);
    }

    public async Task<PreviewAudio> PreviewScenarioAudioAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken)
    {
        var content = await PreviewAsync(paperId, versionId, cancellationToken);
        var audio = content.Scenario?.Audio ?? throw new ExamAuthoringException(ExamError.NotFound, "Scenario audio not found.");
        var expires = DateTimeOffset.UtcNow.AddMinutes(10);
        return new(await AudioUrlAsync(audio, expires, cancellationToken), expires);
    }

    public async Task<ExamPaperDto> CreateDraftAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken)
    {
        var actor = GetCurrentLecturerId();
        var staged = new List<StoredExamObject>();
        var committed = false;
        try
        {
            await using var transaction = await _authoringRepository.BeginTransactionAsync(cancellationToken);
            var old = await GetVersionAsync(versionId, cancellationToken);
            if (old.SealedBy != actor || old.ExamPaperId != paperId)
            {
                throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
            }

            var content = await ReadAsync(versionId, cancellationToken);
            var exam = await _authoringRepository.GetSubjectAsync(old.ExamPaper.ExamSubjectId, true, cancellationToken);
            Require(exam is not null && exam.Status != ExamSubjectStatus.Archived, "Exam is archived.");
            var next = new ExamPaper
            {
                ExamSubjectId = exam!.ExamSubjectId,
                ExamSubject = exam,
                PaperCode = old.ExamPaper.PaperCode,
                Name = old.ExamPaper.Name,
                Scenario = content.Scenario?.Content,
                Instructions = content.Instructions,
                PreserveQuestionOrder = content.Scenario?.PreserveQuestionOrder ?? !content.ShuffleQuestions,
                Version = await _authoringRepository.GetLatestVersionAsync(exam.ExamSubjectId, old.ExamPaper.PaperCode, cancellationToken) + 1
            };
            var dtos = new List<ExamQuestionDto>();
            async Task<ExamAudio> Duplicate(ExamAudio audio)
            {
                var extension = audio.ContentType == "audio/wav" ? "wav" : "mp3";
                var copy = await _packageStorage.CopyAsync(audio.Bucket, audio.ObjectKey, _sealingSettings.Value.Bucket, $"exam-papers/{next.ExamPaperId}/draft-audio/{Guid.NewGuid():N}.{extension}", cancellationToken, audio.StorageVersionId);
                staged.Add(copy);
                return audio with
                {
                    Bucket = copy.Bucket,
                    ObjectKey = copy.Key,
                    StorageVersionId = copy.VersionId
                };
            }

            foreach (var row in content.Questions)
            {
                var audio = await Duplicate(row.Snapshot.Audio);
                var options = new List<FrozenOption>();
                foreach (var option in row.Snapshot.Options)
                {
                    options.Add(option with { Audio = await Duplicate(option.Audio) });
                }

                var images = new List<ExamImage>();
                foreach (var image in row.Snapshot.Images ?? Array.Empty<ExamImage>())
                {
                    var copy = await _packageStorage.CopyAsync(image.Asset.Bucket, image.Asset.ObjectKey, _sealingSettings.Value.Bucket,
                        $"exam-papers/{next.ExamPaperId}/draft-images/{Guid.NewGuid():N}", cancellationToken, image.Asset.StorageVersionId);
                    staged.Add(copy);
                    images.Add(image with { Asset = image.Asset with { Bucket = copy.Bucket, ObjectKey = copy.Key, StorageVersionId = copy.VersionId } });
                }
                var frozen = row.Snapshot with
                {
                    Audio = audio,
                    CodingInputAudio = row.Snapshot.CodingInputAudio is { } input ? await Duplicate(input) : null,
                    CodingOutputAudio = row.Snapshot.CodingOutputAudio is { } output ? await Duplicate(output) : null,
                    Options = options,
                    Images = images,
                    ExamTypeId = exam.ExamTypeId
                };
                var question = new ExamQuestion
                {
                    ExamPaperId = next.ExamPaperId,
                    QuestionId = frozen.QuestionId,
                    DisplayOrder = row.DisplayOrder,
                    MaxScore = row.MaxScore,
                    QuestionSnapshot = JsonSerializer.Serialize(frozen, Json)
                };
                next.Questions.Add(question);
                dtos.Add(new(
            question.ExamQuestionId,
            question.QuestionId,
            question.DisplayOrder,
            question.MaxScore,
            frozen
        ));
            }

            _authoringRepository.AddPaper(next);
            if (_scenario is not null) { await _scenario.QueueAsync(next, cancellationToken); }
            _authoringRepository.Touch(exam);
            AddAudit(actor, old, "CreateDraftFromSealedVersion");
            await _authoringRepository.SaveAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            committed = true;
            return new(
            next.ExamPaperId,
            next.ExamSubjectId,
            next.PaperCode,
            next.Name,
            next.Version,
            LearnAble.BE.Services.Enums.ExamPaperStatus.Draft,
            null,
            next.CreatedAt,
            dtos.Sum(q => q.MaxScore),
            dtos,
            next.RowVersion, next.Scenario, next.Instructions, next.PreserveQuestionOrder
        );
        }
        finally
        {
            if (!committed)
            {
                await CleanupStagedObjectsAsync(staged);
            }
        }
    }

    public async Task<SealedPaperMetadata> SealAsync(Guid paperId, uint expectedRevision, CancellationToken cancellationToken)
    {
        var actor = GetCurrentLecturerId();
        var staged = new List<StoredExamObject>();
        var committed = false;
        try
        {
            await using var transaction = await _authoringRepository.BeginTransactionAsync(cancellationToken);
            var paper = await _authoringRepository.GetPaperAsync(paperId, true, cancellationToken);
            if (paper is null || paper.ExamSubject.CreatedBy != actor)
            {
                throw new ExamAuthoringException(ExamError.NotFound, "Paper not found.");
            }

            var previous = await _versionRepository.GetByPaperIdAsync(paperId, cancellationToken);
            if (previous is not null)
            {
                return MapToDto(previous); // Immutable seal retry: never creates another package.
            }

            EnsureRevision(expectedRevision, paper.RowVersion);
            Require(paper.ExamSubject.RequiresSealing && paper.Status == ExamPaperStatus.Draft, "Only an official Draft can be sealed.");
            Require(paper.Questions.Count is> 0 and <= 100, "Select 1-100 questions before sealing.");
            var total = paper.Questions.Sum(q => q.MaxScore);
            Require(paper.ExamSubject.PassScore <= total, "Pass score exceeds total score.");
            Require((await _authoringRepository.GetPublishedTotalsAsync(paper.ExamSubjectId, paperId, cancellationToken)).All(t => t == total), "All versions of an exam must have equal total scores.");
            Require(!string.IsNullOrWhiteSpace(_sealingSettings.Value.Bucket), "Configure ExamSealing:Bucket.");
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
                Require(ExamImageRules.Valid(frozen) && frozen.ExamTypeId == paper.ExamSubject.ExamTypeId && frozen.Purpose == LearnAble.BE.Services.Enums.QuestionPurpose.Official && row.MaxScore > 0, "Invalid question snapshot.");
                var coding = frozen.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Coding;
                var hasChoices = frozen.QuestionType != EssayType && !coding;
                Require(hasChoices ? frozen.Options.Count >= 2 : frozen.Options.Count == 0, "Invalid question options.");
                Require(!coding || Coding.CodingQuestionRules.IsValid(frozen.Coding), "Invalid Coding snapshot.");
                Require(!coding || (frozen.CodingInputAudio is not null && frozen.CodingOutputAudio is not null), "Coding Input and Output audio are required. Refresh the question snapshot before sealing.");
                Require(!string.IsNullOrWhiteSpace(frozen.Content) && frozen.Options.Select(o => o.OptionId).Distinct().Count() == frozen.Options.Count, "Invalid snapshot content.");
                if (hasChoices)
                {
                    Require(frozen.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Single ? frozen.Options.Count(o => o.IsCorrect) == 1 : frozen.Options.Count(o => o.IsCorrect) >= 2, "Invalid correct-answer count.");
                }

                var questionAudio = await CopySnapshotAudioAsync(frozen.Audio, row.ExamQuestionId, "question", version, staged, cancellationToken);
                var choices = new List<FrozenOption>();
                foreach (var option in frozen.Options)
                {
                    choices.Add(option with { Audio = await CopySnapshotAudioAsync(option.Audio, row.ExamQuestionId, option.OptionId.ToString("N"), version, staged, cancellationToken) });
                }

                var images = new List<ExamImage>();
                foreach (var image in frozen.Images ?? Array.Empty<ExamImage>())
                {
                    var copy = await _packageStorage.CopyAsync(image.Asset.Bucket, image.Asset.ObjectKey, _sealingSettings.Value.Bucket,
                        $"exam-papers/{version.ExamPaperId}/versions/{version.PaperVersionId}/images/{row.ExamQuestionId}/{Guid.NewGuid():N}", cancellationToken, image.Asset.StorageVersionId);
                    staged.Add(copy);
                    images.Add(image with { Asset = image.Asset with { Bucket = copy.Bucket, ObjectKey = copy.Key, StorageVersionId = copy.VersionId } });
                }
                rows.Add(new(
            row.ExamQuestionId,
            row.DisplayOrder,
            row.MaxScore,
            frozen with
            {
                Audio = questionAudio, Options = choices, Images = images,
                CodingInputAudio = frozen.CodingInputAudio is { } input ? await CopySnapshotAudioAsync(input, row.ExamQuestionId, "coding-input", version, staged, cancellationToken) : null,
                CodingOutputAudio = frozen.CodingOutputAudio is { } output ? await CopySnapshotAudioAsync(output, row.ExamQuestionId, "coding-output", version, staged, cancellationToken) : null
            }
        ));
            }

            var exam = paper.ExamSubject;
            var scenario = _scenario is null ? null : await _scenario.FreezeAsync(paper, cancellationToken);
            if (scenario?.Audio is { } scenarioAudio)
            {
                scenario = scenario with { Audio = await CopySnapshotAudioAsync(scenarioAudio, paperId, "scenario", version, staged, cancellationToken) };
            }
            var content = new SealedPaperContent(1, version.PaperVersionId, version.UniversityId, paperId, exam.DurationMinutes, exam.PassScore, (LearnAble.BE.Services.Enums.ExamScoringPolicy)(int)exam.ScoringPolicy, exam.ShuffleQuestions && !paper.PreserveQuestionOrder, exam.ShuffleOptions, paper.Instructions ?? exam.Instructions, rows, scenario);
            // Official paper context is stored only inside the encrypted package.
            paper.ScenarioSnapshot = null;
            var plaintext = JsonSerializer.SerializeToUtf8Bytes(content, Json);
            Require(plaintext.Length <= 16 * 1024 * 1024 - 28, "Sealed snapshot exceeds the supported package size.");
            ProtectedExamPackage encrypted;
            try
            {
                encrypted = await _packageCipher.EncryptAsync(plaintext, GetEncryptionContext(version), cancellationToken);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plaintext);
            }

            var stored = await _packageStorage.PutAsync(_sealingSettings.Value.Bucket, $"exam-papers/{paperId}/versions/{version.PaperVersionId}/paper.enc", encrypted.Ciphertext, cancellationToken);
            staged.Add(stored);
            version.StorageBucket = stored.Bucket;
            version.EncryptedObjectKey = stored.Key;
            version.StorageVersionId = stored.VersionId;
            version.CiphertextSha256 = Convert.ToHexString(SHA256.HashData(encrypted.Ciphertext));
            version.KeyId = encrypted.KeyId;
            version.WrappedDataKey = encrypted.WrappedDataKey;
            _versionRepository.AddVersion(version);
            foreach (var row in paper.Questions)
            {
                row.QuestionSnapshot = JsonSerializer.Serialize(new { sealedVersion = version.PaperVersionId }, Json);
            }

            paper.Status = ExamPaperStatus.Published;
            paper.PublishedAt = version.SealedAt;
            paper.Scenario = null;
            paper.Instructions = null;
            exam.Status = ExamSubjectStatus.Ready;
            _authoringRepository.Touch(paper);
            _authoringRepository.Touch(exam);
            AddAudit(actor, version, "SealExamPaper");
            await _authoringRepository.SaveAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            committed = true;
            return MapToDto(version);
        }
        finally
        {
            if (!committed)
            {
                await CleanupStagedObjectsAsync(staged);
            }
        }
    }

    private async Task CleanupStagedObjectsAsync(IEnumerable<StoredExamObject> staged)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        foreach (var item in staged)
        {
            if (timeout.IsCancellationRequested)
            {
                _logger.LogWarning("Staged exam cleanup timed out; storage reconciliation is required.");
                break;
            }

            try
            {
                await _packageStorage.DeleteAsync(item, timeout.Token);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Staged exam cleanup required ({ErrorType}).", ex.GetType().Name);
            }
        }
    }

    private const LearnAble.BE.Services.Enums.QuestionType EssayType = LearnAble.BE.Services.Enums.QuestionType.Essay;
    private async Task<ExamAudio> CopySnapshotAudioAsync(
        ExamAudio source,
        Guid questionId,
        string part,
        ExamPaperVersion version,
        List<StoredExamObject> staged,
        CancellationToken cancellationToken
    )
    {
        Require((source.ContentType == "audio/mpeg" || source.ContentType == "audio/wav") && source.ContentSha256 is { Length: 64 } && source.ContentSha256.All(Uri.IsHexDigit), "Sealed audio must be hashed WAV or MP3 audio.");
        var extension = source.ContentType == "audio/wav" ? "wav" : "mp3";
        var item = await _packageStorage.CopyAsync(source.Bucket, source.ObjectKey, _sealingSettings.Value.Bucket, $"exam-papers/{version.ExamPaperId}/versions/{version.PaperVersionId}/audio/{questionId}/{part}/{Guid.NewGuid():N}.{extension}", cancellationToken, source.StorageVersionId);
        staged.Add(item);
        return source with
        {
            Bucket = item.Bucket,
            ObjectKey = item.Key,
            StorageVersionId = item.VersionId
        };
    }

    public async Task<SealedPaperMetadata> TransitionAsync(
        Guid paperId,
        Guid versionId,
        uint expectedRevision,
        bool handover,
        CancellationToken cancellationToken
    )
    {
        var actor = GetCurrentLecturerId();
        await using var transaction = await _authoringRepository.BeginTransactionAsync(cancellationToken);
        var version = await GetVersionAsync(versionId, cancellationToken);
        if (version.ExamPaperId != paperId || version.SealedBy != actor)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        }

        EnsureRevision(expectedRevision, version.Revision);
        Require(handover ? version.Status is PaperVersionStatus.Sealed or PaperVersionStatus.Withdrawn : version.Status == PaperVersionStatus.Available, "Only an unreserved available version may be withdrawn or an unreserved sealed version handed over.");
        if (handover)
        {
            await ReadAsync(version.PaperVersionId, cancellationToken);
        }

        version.Status = handover ? PaperVersionStatus.Available : PaperVersionStatus.Withdrawn;
        if (handover)
        {
            version.PublishedToPoolAt = DateTimeOffset.UtcNow;
        }

        AddAudit(actor, version, handover ? "HandoverExamPaper" : "WithdrawExamPaper");
        await _authoringRepository.SaveAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return MapToDto(version);
    }

    public async Task<IReadOnlyList<SealedPaperMetadata>> ListAsync(bool pool, CancellationToken cancellationToken)
    {
        if (pool)
        {
            if (_accessContext.Role != "Examiner")
            {
                throw new AccessDeniedException("An Examiner account is required.");
            }

            var availableVersions = await _versionRepository.GetVersionsAsync(cancellationToken);
            return availableVersions.Where(version => version.PublishedToPoolAt.HasValue && version.Status != PaperVersionStatus.Withdrawn).Select(MapToDto).ToList();
        }

        var lecturerId = GetCurrentLecturerId();
        var ownedVersions = await _versionRepository.GetVersionsAsync(cancellationToken);
        return ownedVersions.Where(version => version.SealedBy == lecturerId).Select(MapToDto).ToList();
    }

    public async Task<SealedPaperMetadata> GetOwnedVersionAsync(
        Guid paperId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var metadata = await GetAsync(versionId, false, cancellationToken);
        if (metadata.PaperId != paperId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        }
        return metadata;
    }

    public async Task<SealedPaperMetadata> GetAsync(Guid versionId, bool pool, CancellationToken cancellationToken)
    {
        var version = await GetVersionAsync(versionId, cancellationToken);
        bool canReadVersion;
        if (pool)
        {
            canReadVersion = _accessContext.Role == "Examiner" && version.PublishedToPoolAt.HasValue && version.Status != PaperVersionStatus.Withdrawn;
        }
        else
        {
            canReadVersion = version.SealedBy == GetCurrentLecturerId();
        }

        if (!canReadVersion)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        }

        return MapToDto(version);
    }

    public async Task<SealedPaperContent> PreviewAsync(Guid paperId, Guid versionId, CancellationToken cancellationToken)
    {
        var version = await GetVersionAsync(versionId, cancellationToken);
        if (version.SealedBy != GetCurrentLecturerId() || version.ExamPaperId != paperId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Version not found.");
        }

        return await ReadAsync(versionId, cancellationToken);
    }

    public async Task<SealedPaperContent> ReadAsync(Guid versionId, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(versionId, out var content))
        {
            return content;
        }

        var version = await GetVersionAsync(versionId, cancellationToken);
        var ciphertext = await _packageStorage.GetAsync(new(version.StorageBucket, version.EncryptedObjectKey, version.StorageVersionId), cancellationToken);
        Require(Convert.ToHexString(SHA256.HashData(ciphertext)) == version.CiphertextSha256, "Sealed package integrity check failed.");
        byte[] plaintext;
        try
        {
            plaintext = await _packageCipher.DecryptAsync(new(ciphertext, version.KeyId, version.WrappedDataKey), GetEncryptionContext(version), cancellationToken);
        }
        catch (CryptographicException)
        {
            throw Conflict("Sealed package authentication failed.");
        }

        try
        {
            content = JsonSerializer.Deserialize<SealedPaperContent>(plaintext, Json) ?? throw Conflict("Invalid sealed package.");
            Require(content.FormatVersion == 1 && content.VersionId == versionId && content.PaperId == version.ExamPaperId && content.UniversityId == version.UniversityId && content.Questions.Count == version.QuestionCount, "Sealed package identity check failed.");
            _cache[versionId] = content;
            return content;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public async Task<FrozenQuestion> ReadQuestionAsync(string snapshot, Guid questionId, CancellationToken cancellationToken)
    {
        using var json = JsonDocument.Parse(snapshot);
        if (json.RootElement.TryGetProperty("sealedVersion", out var versionId))
        {
            return (await ReadAsync(versionId.GetGuid(), cancellationToken)).Questions.Single(q => q.ExamQuestionId == questionId).Snapshot;
        }

        return JsonSerializer.Deserialize<FrozenQuestion>(snapshot, Json) ?? throw Conflict("Invalid snapshot.");
    }

    public async Task ValidateAssetsAsync(SealedPaperContent content, CancellationToken cancellationToken)
    {
        if (content.Scenario?.Audio is { } scenarioAudio)
        {
            Require(scenarioAudio.StorageVersionId is not null && await _packageStorage.ExistsAsync(new(scenarioAudio.Bucket, scenarioAudio.ObjectKey, scenarioAudio.StorageVersionId), cancellationToken), "Scenario audio is unavailable.");
        }
        foreach (var audio in content.Questions.SelectMany(q => new[] { q.Snapshot.Audio, q.Snapshot.CodingInputAudio, q.Snapshot.CodingOutputAudio }.OfType<ExamAudio>().Concat(q.Snapshot.Options.Select(o => o.Audio))))
        {
            Require(audio.StorageVersionId is not null && await _packageStorage.ExistsAsync(new(audio.Bucket, audio.ObjectKey, audio.StorageVersionId), cancellationToken), "Sealed audio is unavailable.");
        }
        foreach (var question in content.Questions)
        {
            Require(ExamImageRules.Valid(question.Snapshot), "Invalid snapshot image metadata.");
            foreach (var image in question.Snapshot.Images ?? Array.Empty<ExamImage>())
            {
                Require(image.Asset.StorageVersionId is not null && await _packageStorage.ExistsAsync(new(image.Asset.Bucket, image.Asset.ObjectKey, image.Asset.StorageVersionId), cancellationToken), "Sealed image is unavailable.");
            }
        }
    }

    public Task<string> AssetUrlAsync(ExamAsset asset, DateTimeOffset expires, CancellationToken cancellationToken)
    {
        return _packageStorage.GetReadUrlAsync(new(asset.Bucket, asset.ObjectKey, asset.StorageVersionId ?? ""), expires, cancellationToken);
    }

    public async Task<ExamImageView> PreviewImageAsync(Guid paperId, Guid versionId, Guid questionId, Guid imageId, CancellationToken cancellationToken)
    {
        var content = await PreviewAsync(paperId, versionId, cancellationToken);
        var question = content.Questions.SingleOrDefault(question => question.ExamQuestionId == questionId) ?? throw new ExamAuthoringException(ExamError.NotFound, "Question not found.");
        var image = (question.Snapshot.Images ?? Array.Empty<ExamImage>()).SingleOrDefault(image => image.ImageId == imageId) ?? throw new ExamAuthoringException(ExamError.NotFound, "Image not found.");
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
        return new(image.ImageId, image.Description, image.DisplayOrder, image.Width, image.Height, image.Asset.ContentType,
            await AssetUrlAsync(image.Asset, expiresAt, cancellationToken), expiresAt);
    }

    public Task<string> AudioUrlAsync(ExamAudio audio, DateTimeOffset expires, CancellationToken cancellationToken) => _packageStorage.GetReadUrlAsync(new(audio.Bucket, audio.ObjectKey, audio.StorageVersionId ?? ""), expires, cancellationToken);
}
