using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;
using LearnAble.BE.Services.Questions.Import;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class QuestionImportService : IQuestionImportService
{
    private readonly IQuestionImportRepository _repository;
    private readonly IQuestionImportWorkbook _workbook;
    private readonly IQuestionAudioGenerationScheduler? _audioGeneration;
    private readonly IUniversityAccessContext? _access;
    private readonly IExamAuthoringRepository? _papers;
    private readonly IExamPaperScenarioService? _scenarios;
    public QuestionImportService(
        IQuestionImportRepository repository,
        IQuestionImportWorkbook workbook,
        IQuestionAudioGenerationScheduler? audioGeneration = null,
        IUniversityAccessContext? access = null,
        IExamAuthoringRepository? papers = null,
        IExamPaperScenarioService? scenarios = null
    )
    {
        _repository = repository;
        _workbook = workbook;
        _audioGeneration = audioGeneration;
        _access = access;
        _papers = papers; _scenarios = scenarios;
    }

    public Task<QuestionImportFile> GetTemplateAsync(Guid subjectId, CancellationToken cancellationToken, Guid? examPaperId = null, QuestionPurpose? purpose = null)
    {
        return RunAsync(async () =>
        {
            var catalog = await RequireCatalogAsync(subjectId, cancellationToken);
            var paper = await ImportPaperAsync(subjectId, examPaperId, false, cancellationToken);
            if (paper?.Scenario?.Length > 32767)
            {
                throw new InvalidRequestException("The scenario exceeds the Excel cell limit of 32767 characters. Edit this paper through the API.");
            }
            if (purpose.HasValue && !Enum.IsDefined(purpose.Value)) { throw new InvalidRequestException("Invalid Purpose."); }
            var targetPurpose = paper is null ? purpose ?? QuestionPurpose.Official : PaperPurpose(paper);
            if (paper is not null && purpose.HasValue && purpose.Value != targetPurpose) { throw new InvalidRequestException("Purpose does not match the target paper."); }
            return _workbook.CreateTemplate(CreateTemplate(catalog) with { Scenario = paper?.Scenario, Instructions = paper?.Instructions, Purpose = targetPurpose });
        });
    }

    public Task<QuestionImportValidationDto> ValidateAsync(
        Guid subjectId,
        string fileName,
        Stream input,
        CancellationToken cancellationToken,
        Guid? examPaperId = null
    )
    {
        return RunAsync(async () =>
        {
            var catalog = await RequireCatalogAsync(subjectId, cancellationToken);
            var document = await _workbook.ReadAsync(fileName, input, cancellationToken);
            var paper = await ImportPaperAsync(subjectId, examPaperId, false, cancellationToken);
            document = BindPurpose(document, paper);
            return ValidateScenario(await InspectAsync(subjectId, document, catalog, cancellationToken), document, paper);
        });
    }

    public Task<QuestionImportResultDto> ImportAsync(
        QuestionImportRequest request,
        string fileName,
        Stream input,
        CancellationToken cancellationToken
    )
    {
        return RunAsync(async () =>
        {
            if (_access is not null && (_access.UserId != request.ActorId || _access.Role != "Lecturer"))
            {
                throw new AccessDeniedException("Only the signed-in Lecturer can import questions.");
            }

            // Authorize before parsing or acquiring locks on any supplied identifiers.
            await RequireCatalogAsync(request.SubjectId, cancellationToken);
            if (!await _repository.IsLecturerAsync(request.ActorId, cancellationToken))
            {
                throw new AccessDeniedException("Only an active Lecturer in this university can import questions.");
            }

            var document = await _workbook.ReadAsync(fileName, input, cancellationToken);
            if (!document.FileSha256.Equals(request.ExpectedFileSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new QuestionImportConflictException("The file differs from the validated workbook. Validate this file again.");
            }

            // Lock only IDs used in question rows, not arbitrary unused catalog mappings.
            var topicIds = document.Rows.Where(r => document.Topics.ContainsKey(r.Cells[0].Trim())).Select(r => document.Topics[r.Cells[0].Trim()]).Distinct().Order().ToArray();
            var typeIds = document.Rows.Where(r => document.ExamTypes.ContainsKey(r.Cells[1].Trim())).Select(r => document.ExamTypes[r.Cells[1].Trim()]).Distinct().Order().ToArray();
            await using var transaction = await _repository.BeginImportAsync(request.SubjectId, request.ActorId, topicIds, typeIds, cancellationToken);
            var catalog = await RequireCatalogAsync(request.SubjectId, cancellationToken);
            if (!await _repository.IsLecturerAsync(request.ActorId, cancellationToken))
            {
                throw new AccessDeniedException("Lecturer membership has changed. Sign in again.");
            }

            var paper = await ImportPaperAsync(request.SubjectId, request.ExamPaperId, true, cancellationToken);
            document = BindPurpose(document, paper);
            var validation = ValidateScenario(await InspectAsync(request.SubjectId, document, catalog, cancellationToken), document, paper);
            if (!validation.CanImport)
            {
                throw new QuestionImportValidationException(validation);
            }

            if (validation.RequiresWarningAcknowledgement && (!request.AcknowledgeWarnings || !validation.WarningFingerprint.Equals(request.ExpectedWarningFingerprint, StringComparison.OrdinalIgnoreCase)))
            {
                throw new QuestionImportConflictException("Review the current duplicate/catalog warnings and explicitly acknowledge them before importing.");
            }

            if (paper is not null && document.HasExamSheet)
            {
                if (request.ExpectedPaperRevision is null || request.ExpectedPaperRevision != paper.RowVersion)
                {
                    throw new ExamAuthoringException(request.ExpectedPaperRevision is null ? ExamError.PreconditionRequired : ExamError.PreconditionFailed, "Supply the current paper revision returned by validation.");
                }
                paper.Scenario = document.Scenario;
                paper.Instructions = document.Instructions;
                paper.PreserveQuestionOrder = true;
                await _scenarios!.QueueAsync(paper, cancellationToken);
                _papers!.Touch(paper);
            }
            var questions = validation.Rows.Select(row => CreateQuestion(row, request.ActorId, validation.Purpose)).ToList();
            if (_audioGeneration is not null)
            {
                // Every question and option is queued as Pending in the same import transaction.
                foreach (var question in questions)
                {
                    await _audioGeneration.QueueNewAsync(question.QuestionId, null, question.Content, cancellationToken);
                    foreach (var segment in Questions.QuestionSpokenText.CodingSegments(question.CodingConfigurationJson))
                    {
                        await _audioGeneration.QueueCodingAsync(question.QuestionId, segment.Segment, segment.Text, cancellationToken);
                    }
                    foreach (var option in question.Options)
                    {
                        await _audioGeneration.QueueNewAsync(question.QuestionId, option.OptionId, option.Content, cancellationToken);
                    }
                }
            }

            await _repository.SaveBatchAsync(questions, cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            var items = questions.Select((question, index) => new QuestionImportItemDto(validation.Rows[index].RowNumber, question.QuestionId, question.Options.Count)).ToList();
            return new QuestionImportResultDto(request.SubjectId, questions.Count, questions.Sum(q => q.Options.Count), QuestionStatus.Draft, items);
        });
    }

    private async Task<QuestionImportCatalog> RequireCatalogAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        var catalog = await _repository.GetCatalogAsync(subjectId, cancellationToken);
        if (catalog is null)
        {
            throw new EntityNotFoundException("Subject", subjectId);
        }

        if (!catalog.IsActive || !catalog.Topics.Any(t => t.IsActive) || !catalog.ExamTypes.Any(t => t.IsActive))
        {
            throw new QuestionImportConflictException("Choose an active subject with at least one active topic and active exam type.");
        }

        if (catalog.Topics.Count > 10000 || catalog.ExamTypes.Count > 10000)
        {
            throw new QuestionImportConflictException("This subject's catalog exceeds the supported template limit.");
        }

        return catalog;
    }

    private async Task<QuestionImportValidationDto> InspectAsync(
        Guid subjectId,
        QuestionImportDocument document,
        QuestionImportCatalog catalog,
        CancellationToken cancellationToken
    )
    {
        var errors = document.Issues.ToList();
        var warnings = new List<QuestionImportIssue>();
        if (document.SubjectId != subjectId)
        {
            errors.Add(new QuestionImportIssue(null, "Subject", "SUBJECT_MISMATCH", "This workbook was downloaded for a different subject."));
        }

        var rows = document.Rows.Select(row => QuestionImportRules.ValidateRow(row, document, catalog, errors)).ToList();
        QuestionImportCodingRules.Attach(document, rows, errors);
        var invalidRows = errors.Where(e => e.Sheet is null && e.RowNumber.HasValue).Select(e => e.RowNumber!.Value).ToHashSet();
        var validRows = rows.Where(r => !invalidRows.Contains(r.RowNumber)).ToList();
        var candidates = validRows.Select(row => Candidate(row, document.Purpose ?? QuestionPurpose.Official)).ToList();
        var existing = await _repository.FindDuplicatesAsync(candidates, cancellationToken);
        var repeated = candidates.GroupBy(c => c).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        var current = CreateTemplate(catalog);
        foreach (var row in validRows)
        {
            var key = Candidate(row, document.Purpose ?? QuestionPurpose.Official);
            if (repeated.Contains(key))
            {
                warnings.Add(new QuestionImportIssue(row.RowNumber, "Question Content", "DUPLICATE_IN_FILE", "Matching question text appears more than once in this Topic and Exam Type."));
            }

            if (existing.Contains(key))
            {
                warnings.Add(new QuestionImportIssue(row.RowNumber, "Question Content", "DUPLICATE_IN_BANK", "Matching question text already exists in this Topic and Exam Type."));
            }

            if (current.Topics.Single(t => t.Id == row.TopicId).Label != row.Topic || current.ExamTypes.Single(t => t.Id == row.ExamTypeId).Label != row.ExamType)
            {
                warnings.Add(new QuestionImportIssue(row.RowNumber, "Topic / Exam Type", "CATALOG_LABEL_CHANGED", $"A catalog label changed. Current selection: {current.Topics.Single(t => t.Id == row.TopicId).Label}; {current.ExamTypes.Single(t => t.Id == row.ExamTypeId).Label}. Review this selection."));
            }
        }

        var warningText = string.Join("\n", warnings.Select(w => $"{w.RowNumber}|{w.Column}|{w.Code}|{w.Message}"));
        var warningFingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(warningText))).ToLowerInvariant();
        return new QuestionImportValidationDto(document.TemplateVersion, document.FileSha256, subjectId, rows.Count, validRows.Count, rows.Count - validRows.Count, errors.Count == 0 && rows.Count > 0, warnings.Count > 0, rows, errors, warnings, warningFingerprint);
    }

    private static QuestionImportCandidate Candidate(QuestionImportRowDto row, QuestionPurpose purpose)
    {
        return new QuestionImportCandidate(row.TopicId!.Value, row.ExamTypeId!.Value, QuestionImportText.Normalize(row.Content), (LearnAble.BE.Repositories.Enums.QuestionPurpose)(int)purpose);
    }

    private static QuestionImportTemplate CreateTemplate(QuestionImportCatalog catalog)
    {
        var topics = UniqueChoices(catalog.Topics.Where(t => t.IsActive).Select(topic => new QuestionImportChoice($"{topic.Name}{(string.IsNullOrWhiteSpace(topic.Code) ? "" : $" ({topic.Code})")}", topic.TopicId)));
        var types = UniqueChoices(catalog.ExamTypes.Where(t => t.IsActive).Select(type => new QuestionImportChoice($"{type.Name} ({type.Code})", type.ExamTypeId)));
        return new QuestionImportTemplate(catalog.SubjectId, catalog.Code, catalog.Name, topics, types);
    }

    private static IReadOnlyList<QuestionImportChoice> UniqueChoices(IEnumerable<QuestionImportChoice> source)
    {
        var choices = source.ToList();
        var counts = choices.GroupBy(choice => choice.Label).ToDictionary(group => group.Key, group => group.Count());
        var used = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<QuestionImportChoice>();
        foreach (var choice in choices)
        {
            var label = choice.Label;
            var suffix = 1;
            if (counts[label] > 1)
            {
                label = $"{choice.Label} [{suffix}]";
            }

            while (!used.Add(label))
            {
                label = $"{choice.Label} [{++suffix}]";
            }

            result.Add(new QuestionImportChoice(label, choice.Id));
        }

        return result;
    }

    private static Question CreateQuestion(QuestionImportRowDto row, Guid actorId, QuestionPurpose purpose)
    {
        var question = new Question
        {
            Purpose = (LearnAble.BE.Repositories.Enums.QuestionPurpose)(int)purpose,
            TopicId = row.TopicId!.Value,
            ExamTypeId = row.ExamTypeId!.Value,
            CreatedBy = actorId,
            CreatorRole = UserRole.Lecturer.ToPersistence(),
            Content = row.Content,
            QuestionType = row.QuestionType!.Value.ToPersistence(),
            Difficulty = row.Difficulty!.Value.ToPersistence(),
            DefaultScore = row.DefaultScore!.Value,
            Status = QuestionStatus.Draft.ToPersistence(),
            ReferenceAnswer = row.ReferenceAnswer,
            GradingCriteria = row.GradingCriteria,
            MaxWords = row.MaxWords,
            AnswerFormat = row.AnswerFormat,
            CodingConfigurationJson = row.Coding is null ? null : Coding.CodingQuestionRules.Write(row.Coding)
        };
        foreach (var option in row.Options)
        {
            question.Options.Add(new QuestionOption { QuestionId = question.QuestionId, Content = option.Content, IsCorrect = option.IsCorrect, DisplayOrder = (short)(option.Letter[0] - 'A' + 1) });
        }

        return question;
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> operation)
    {
        T result = default !;
        await ServiceExceptionBoundary.ExecuteAsync(async () =>
        {
            result = await operation();
        });
        return result;
    }
}
