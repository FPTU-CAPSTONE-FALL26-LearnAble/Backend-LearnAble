using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Enums;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Audio;
using System.Security.Cryptography;
using System.Text;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class QuestionImportService
{
    private static QuestionPurpose PaperPurpose(ExamPaper paper) => paper.ExamSubject.Purpose == "Practice" ? QuestionPurpose.Practice : QuestionPurpose.Official;
    private static QuestionImportDocument BindPurpose(QuestionImportDocument document, ExamPaper? paper)
    {
        if (paper is not null && document.Purpose.HasValue && document.Purpose.Value != PaperPurpose(paper))
        {
            return document with { Issues = document.Issues.Concat(new[] { new QuestionImportIssue(null, "Purpose", "PURPOSE_MISMATCH", "Workbook Purpose must match the target paper.", "Exam") }).ToList() };
        }
        return document with { Purpose = document.Purpose ?? (paper is null ? QuestionPurpose.Official : PaperPurpose(paper)) };
    }
    private async Task<ExamPaper?> ImportPaperAsync(Guid subjectId, Guid? paperId, bool locked, CancellationToken ct)
    {
        if (paperId is null) { return null; }
        var paper = _papers is null ? null : await _papers.GetPaperAsync(paperId.Value, locked, ct);
        if (paper is null || _access?.Role != "Lecturer" || paper.ExamSubject.CreatedBy != _access.UserId ||
            paper.ExamSubject.SubjectId != subjectId || paper.ExamSubject.Subject.UniversityId != _access.UniversityId)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Exam paper not found.");
        }
        if (paper.Status != LearnAble.BE.Repositories.Enums.ExamPaperStatus.Draft || paper.PublishedAt.HasValue)
        {
            throw new ExamAuthoringException(ExamError.Conflict, "Select an editable Draft paper.");
        }
        return paper;
    }

    private static QuestionImportValidationDto ValidateScenario(QuestionImportValidationDto result, QuestionImportDocument document, ExamPaper? paper)
    {
        var errors = result.Errors.ToList();
        var warnings = result.Warnings.ToList();
        if (paper is not null || document.Purpose == QuestionPurpose.Practice)
        {
            warnings.Add(new(null, "Purpose", "IMPORT_PURPOSE", $"Import Purpose: {document.Purpose}. Active Practice questions are shared with Lecturers in this university.", "Exam"));
        }
        var hasContent = !string.IsNullOrWhiteSpace(document.Scenario) || !string.IsNullOrWhiteSpace(document.Instructions);
        if (hasContent && paper is null)
        {
            errors.Add(new(null, "Scenario", "EXAM_PAPER_REQUIRED", "Select examPaperId to import Scenario or Instructions.", "Exam"));
        }
        if (document.HasExamSheet && paper is not null &&
            (paper.Scenario != document.Scenario || paper.Instructions != document.Instructions))
        {
            warnings.Add(new(null, "Scenario", "PAPER_CONTEXT_REPLACED", $"The selected paper's context will be replaced at revision {paper.RowVersion}.", "Exam"));
        }
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            result.WarningFingerprint + "|" + paper?.ExamPaperId + "|" + paper?.RowVersion + "|" +
            string.Join("|", warnings.Select(w => w.Code + w.Message))))).ToLowerInvariant();
        return result with
        {
            Errors = errors,
            Warnings = warnings,
            CanImport = result.CanImport && errors.Count == 0,
            RequiresWarningAcknowledgement = warnings.Count > 0,
            WarningFingerprint = fingerprint,
            Scenario = document.Scenario,
            Instructions = document.Instructions,
            Purpose = document.Purpose ?? QuestionPurpose.Official,
            PaperRevision = paper?.RowVersion
        };
    }
}
