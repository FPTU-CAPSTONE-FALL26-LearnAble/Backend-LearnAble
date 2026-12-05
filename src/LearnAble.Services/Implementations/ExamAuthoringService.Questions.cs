using LearnAble.BE.Repositories.Exceptions;
using LearnAble.BE.Services.Questions;
using LearnAble.BE.Services.Exceptions;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Repositories.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamAuthoringService
{
    private async Task<QuestionInspection> InspectQuestionAsync(Guid id, bool requireActive, CancellationToken cancellationToken)
    {
        var bank = await _questions.GetBankQuestionAsync(id, cancellationToken) ?? throw new ExamAuthoringException(ExamError.NotFound, "Question not found.");
        return QuestionEligibility.Inspect(bank, requireActive);
    }

    public async Task<PagedResult<AvailableExamQuestion>> GetAvailableQuestionsAsync(Guid paperId, AvailableQuestionQuery request, CancellationToken cancellationToken)
    {
        RequireLecturerAuthor();
        var paper = await GetPaperAsync(paperId, false, cancellationToken);
        if (request.QuestionType.HasValue)
        {
            Require(Enum.IsDefined(request.QuestionType.Value), "Invalid question type.");
        }

        if (request.Difficulty.HasValue)
        {
            Require(Enum.IsDefined(request.Difficulty.Value), "Invalid difficulty.");
        }

        // Eligibility is checked before pagination so totals/pages describe eligible rows.
        var candidates = await _questions.GetBankQuestionsAsync(
            new(
            paper.ExamSubject.SubjectId,
            paper.ExamSubject.ExamTypeId,
            request.TopicId,
            LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.QuestionType),
            LearnAble.BE.Services.Mappings.EnumMapping.ToPersistence(request.Difficulty),
            request.Search,
            paper.ExamSubject.Purpose == "Practice" ? QuestionPurpose.Practice : QuestionPurpose.Official
        ),
            cancellationToken
        );
        var result = new List<AvailableExamQuestion>();
        foreach (var candidate in candidates)
        {
            var item = QuestionEligibility.Inspect(candidate, true);
            var id = item.Question.QuestionId;
            if (paper.Questions.Any(x => x.QuestionId == id))
            {
                item.Errors.Add("Already selected in this paper.");
            }

            if (!request.EligibleOnly || item.Errors.Count == 0)
            {
                result.Add(new(
                    id,
                    item.Question.Content,
                    LearnAble.BE.Services.Mappings.EnumMapping.ToContract(item.Question.QuestionType),
                    LearnAble.BE.Services.Mappings.EnumMapping.ToContract(item.Question.Difficulty),
                    item.Question.DefaultScore,
                    item.Errors.Count == 0,
                    item.Errors,
                    item.Question.ExamTypeId,
                    LearnAble.BE.Services.Questions.EssayAnswerFormats.Effective(LearnAble.BE.Services.Mappings.EnumMapping.ToContract(item.Question.QuestionType), item.Question.AnswerFormat)
                ));
            }
        }

        return new()
        {
            Items = result.Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToList(),
            TotalCount = result.Count,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        };
    }

    private Task<ExamAudio> CopySnapshotAudioAsync(
        ExamAudio source,
        Guid university,
        Guid paper,
        Guid question,
        string part,
        List<ExamAsset> staged,
        CancellationToken cancellationToken
    )
    {
        return _snapshots.CopyAudioAsync(source, university, paper, question, part, staged, cancellationToken);
    }

    private async Task<FrozenQuestion> CreateQuestionSnapshotAsync(
        Guid id,
        Guid subject,
        Guid examType,
        Guid university,
        Guid paper,
        Guid examQuestion,
        List<ExamAsset> staged,
        CancellationToken cancellationToken
    )
    {
        var item = await InspectQuestionAsync(id, true, cancellationToken);
        Require(item.Question.ExamTypeId == examType, "Question must belong to the exam type.");
        Require(item.Question.Topic.SubjectId == subject, "Question must belong to the exam subject.");
        Require(item.Errors.Count == 0, $"Question {id}: {string.Join(" ", item.Errors)}", ExamError.Conflict);
        return await _snapshots.CreateAsync(item, university, paper, examQuestion, staged, cancellationToken);
    }

    private static IEnumerable<ExamAsset> GetSnapshotAssets(FrozenQuestion snapshot)
    {
        return new ExamAsset[] { snapshot.Audio }.Concat(snapshot.Options.Select(option => option.Audio))
            .Concat(new[] { snapshot.CodingInputAudio, snapshot.CodingOutputAudio }.OfType<ExamAudio>())
            .Concat((snapshot.Images ?? Array.Empty<ExamImage>()).Select(image => image.Asset));
    }

    private Task CleanupAssetsAsync(IEnumerable<ExamAsset> assets)
    {
        return _snapshots.CleanupAsync(assets);
    }

    public async Task<ExamPaperDto> SetExamQuestionsAsync(Guid id, SetExamQuestionsRequest request, uint? expectedRevision, Guid actor, CancellationToken cancellationToken)
    {
        RequireLecturerAuthor();
        Require(request.Questions is not null && request.Questions.Count <= 100 && request.Questions.All(q => q is not null), "Provide at most 100 questions.");
        Require(request.Questions!.Select(q => q.QuestionId).Distinct().Count() == request.Questions.Count, "Duplicate question IDs.");
        var staged = new List<ExamAsset>();
        var removedAssets = new List<ExamAsset>();
        bool committed = false;
        try
        {
            await using var transaction = await BeginTransactionAsync(cancellationToken);
            var paper = await GetPaperAsync(id, true, cancellationToken);
            EnsureRevision(expectedRevision, paper.RowVersion);
            EnsurePaperIsEditable(paper);
            var before = MapToDto(paper);
            var existing = paper.Questions.ToDictionary(q => q.QuestionId);
            var selected = new List<ExamQuestion>();
            foreach (var item in request.Questions)
            {
                Require(item.QuestionId != Guid.Empty, "QuestionId is required.");
                Require(
                    await _questions.QuestionMatchesExamTypeAsync(item.QuestionId, paper.ExamSubject.ExamTypeId, cancellationToken, paper.ExamSubject.Purpose == "Practice" ? QuestionPurpose.Practice : QuestionPurpose.Official),
                    "Question does not belong to the exam type or its type is inactive.",
                    ExamError.Conflict
                );
                if (!existing.TryGetValue(item.QuestionId, out var examQuestion))
                {
                    examQuestion = new ExamQuestion
                    {
                        ExamPaperId = id,
                        QuestionId = item.QuestionId
                    };
                    examQuestion.QuestionSnapshot = JsonSerializer.Serialize(
                        await CreateQuestionSnapshotAsync(
                        item.QuestionId,
                        paper.ExamSubject.SubjectId,
                        paper.ExamSubject.ExamTypeId,
                        paper.ExamSubject.Subject.UniversityId,
                        id,
                        examQuestion.ExamQuestionId,
                        staged,
                        cancellationToken
                    ),
                        Json
                    );
                    examQuestion.MaxScore = item.MaxScore ?? (await _questions.GetDefaultScoreAsync(item.QuestionId, cancellationToken));
                }
                else
                {
                    if (ReadSnapshot(examQuestion).ExamTypeId != paper.ExamSubject.ExamTypeId || (int)ReadSnapshot(examQuestion).Purpose != (int)(paper.ExamSubject.Purpose == "Practice" ? QuestionPurpose.Practice : QuestionPurpose.Official))
                    {
                        removedAssets.AddRange(GetSnapshotAssets(ReadSnapshot(examQuestion)));
                        examQuestion.QuestionSnapshot = JsonSerializer.Serialize(
                            await CreateQuestionSnapshotAsync(
                            item.QuestionId,
                            paper.ExamSubject.SubjectId,
                            paper.ExamSubject.ExamTypeId,
                            paper.ExamSubject.Subject.UniversityId,
                            id,
                            examQuestion.ExamQuestionId,
                            staged,
                            cancellationToken
                        ),
                            Json
                        );
                    }

                    examQuestion.MaxScore = item.MaxScore ?? examQuestion.MaxScore;
                }

                ValidateScore(examQuestion.MaxScore);
                selected.Add(examQuestion);
            }

            var removed = paper.Questions.Where(q => selected.All(x => x.ExamQuestionId != q.ExamQuestionId)).ToList();
            removedAssets.AddRange(removed.SelectMany(q => GetSnapshotAssets(ReadSnapshot(q))));
            try
            {
                await _repository.PrepareQuestionOrderAsync(paper, cancellationToken);
            }
            catch (ExamPersistenceException ex)
            {
                throw new ExamAuthoringException(ex.IsConcurrency ? ExamError.PreconditionFailed : ExamError.Conflict, ex.Message);
            }

            _repository.RemoveQuestions(removed);
            for (int i = 0; i < selected.Count; i++)
            {
                selected[i].DisplayOrder = i + 1;
                _repository.TrackQuestion(selected[i]);
            }

            paper.Questions = selected;
            Touch(paper);
            AddAuditEntry(actor, paper.ExamSubject.Subject.UniversityId, "SetQuestions", "ExamPaper", id, before, MapToDto(paper));
            await SaveChangesAsync(cancellationToken);
            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            committed = true;
            await CleanupAssetsAsync(removedAssets);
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

    private static void ValidateSnapshot(FrozenQuestion q)
    {
        Require(ExamImageRules.Valid(q) && !string.IsNullOrWhiteSpace(q.Content), "Invalid snapshot.", ExamError.Conflict);
        if (q.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Essay)
        {
            Require(q.Options.Count == 0 && q.MaxWords is not <= 0, "Invalid Essay snapshot.", ExamError.Conflict);
        }
        else if (q.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Coding)
        {
            Require(q.Options.Count == 0 && Coding.CodingQuestionRules.IsValid(q.Coding),
                "Invalid Coding snapshot.", ExamError.Conflict);
        }
        else
        {
            Require(q.Options.Count >= 2 && q.Options.Select(o => o.OptionId).Distinct().Count() == q.Options.Count, "Invalid choice snapshot.", ExamError.Conflict);
            Require(
                q.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Single ? q.Options.Count(o => o.IsCorrect) == 1 : q.QuestionType == LearnAble.BE.Services.Enums.QuestionType.Multiple && q.Options.Count(o => o.IsCorrect) >= 2,
                "Invalid correct-answer count in snapshot.",
                ExamError.Conflict
            );
        }

        Require(
            GetSnapshotAssets(q).All(a => !string.IsNullOrWhiteSpace(a.Bucket) && !string.IsNullOrWhiteSpace(a.ObjectKey)),
            "Snapshot audio is missing.",
            ExamError.Conflict
        );
    }
}
