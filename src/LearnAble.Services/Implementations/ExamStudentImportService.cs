using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class ExamStudentImportService : IExamStudentImportService
{
    private readonly IExamStudentImportRepository _repository;
    private readonly IExamStudentImportWorkbook _workbook;
    private readonly IUniversityAccessContext _scope;

    public ExamStudentImportService(IExamStudentImportRepository repository, IExamStudentImportWorkbook workbook, IUniversityAccessContext scope)
    {
        _repository = repository;
        _workbook = workbook;
        _scope = scope;
    }

    public Task<ExamStudentImportFile> GetTemplateAsync(Guid examSubjectId, Guid actorId, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            await RequireExamAsync(examSubjectId, actorId, cancellationToken);
            return _workbook.CreateTemplate();
        });
    }

    public Task<ExamStudentImportValidationDto> ValidateAsync(Guid examSubjectId, Guid actorId, string fileName, Stream input, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            await RequireExamAsync(examSubjectId, actorId, cancellationToken);
            var document = await _workbook.ReadAsync(fileName, input, cancellationToken);
            var codes = document.Rows.Where(row => row.StudentCode.Length is > 0 and <= 20)
                .Select(row => row.StudentCode.ToUpperInvariant()).Distinct(StringComparer.Ordinal).ToList();
            var accounts = await _repository.FindAccountsAsync(codes, cancellationToken);
            var lookup = accounts.ToLookup(account => account.StudentCode, StringComparer.OrdinalIgnoreCase);
            var duplicates = document.Rows.Where(row => row.StudentCode.Length > 0)
                .GroupBy(row => row.StudentCode, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var rows = new List<ExamStudentImportRowDto>(document.Rows.Count);
            foreach (var row in document.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var errors = row.Errors.ToList();
                if (duplicates.Contains(row.StudentCode))
                {
                    errors.Add(Issue(row, "DUPLICATE_STUDENT", "This student code appears more than once in the workbook."));
                }
                var matches = lookup[row.StudentCode].ToList();
                var account = matches.Count == 1 ? matches[0] : null;
                if (row.StudentCode.Length is > 0 and <= 20)
                {
                    if (matches.Count == 0)
                    {
                        errors.Add(Issue(row, "STUDENT_NOT_FOUND", "Student code was not found in this university."));
                    }
                    else if (matches.Count > 1)
                    {
                        errors.Add(Issue(row, "AMBIGUOUS_STUDENT_CODE", "More than one account matches this code. Ask Staff to correct the accounts."));
                    }
                    else if (account!.Role != UserRole.Student)
                    {
                        errors.Add(Issue(row, "NOT_STUDENT", "The matching account is not a Student."));
                    }
                    else if (account.Status != UserStatus.Active)
                    {
                        errors.Add(Issue(row, "STUDENT_INACTIVE", "The Student account is inactive."));
                    }
                    else if (!account.HasProfile)
                    {
                        errors.Add(Issue(row, "STUDENT_PROFILE_MISSING", "The Student account has no StudentProfile."));
                    }
                    else if (account.EnrollmentStatus != EnrollmentStatus.Studying)
                    {
                        errors.Add(Issue(row, "STUDENT_NOT_STUDYING", "The Student is not currently Studying."));
                    }
                }
                var valid = errors.Count == 0 && account is not null;
                rows.Add(new(row.RowNumber, row.StudentCode, valid ? account!.UserId : null, valid ? account!.FullName : null,
                    row.ExtraTimeMinutes, row.AccommodationNotes, valid, errors));
            }
            var allErrors = document.Errors.Concat(rows.SelectMany(row => row.Errors)).ToList();
            var validRows = rows.Count(row => row.IsValid);
            return new ExamStudentImportValidationDto(examSubjectId, document.FileSha256, rows.Count, validRows, rows.Count - validRows,
                rows.Count > 0 && allErrors.Count == 0, rows, allErrors);
        });
    }

    private async Task RequireExamAsync(Guid examSubjectId, Guid actorId, CancellationToken cancellationToken)
    {
        var actor = await _repository.GetActorAsync(actorId, cancellationToken);
        if (actor is null || actor.Role is not (UserRole.Examiner or UserRole.Lecturer) || actor.Status != UserStatus.Active ||
            _scope.IsSystemAdministrator || _scope.UserId != actorId || _scope.UniversityId != actor.UniversityId)
        {
            throw new AccessDeniedException("An active Examiner in this university is required.");
        }
        var exam = await _repository.GetExamAsync(examSubjectId, cancellationToken);
        if (exam is null || exam.UniversityId != actor.UniversityId)
        {
            throw new EntityNotFoundException("ExamSubject", examSubjectId);
        }
        if (actor.Role == UserRole.Lecturer && (exam.Purpose != "Practice" || exam.CreatedBy != actorId))
            throw new EntityNotFoundException("Practice exam", examSubjectId);
        if (actor.Role == UserRole.Examiner && exam.Purpose == "Practice")
            throw new AccessDeniedException("Practice rosters belong to the Lecturer.");
        if (exam.Status == ExamSubjectStatus.Archived)
        {
            throw new ExamSchedulingException(ExamSchedulingError.Conflict, "An archived exam cannot accept a student import.");
        }
    }

    private static ExamStudentImportIssueDto Issue(ExamStudentImportSourceRow row, string code, string message)
    {
        return new(row.RowNumber, "Student Code", code, message);
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await action());
        return result;
    }
}
