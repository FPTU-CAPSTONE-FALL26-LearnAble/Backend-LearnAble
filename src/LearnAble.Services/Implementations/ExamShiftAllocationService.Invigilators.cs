using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class ExamShiftAllocationService
{
    private async Task<List<Guid>> GetRequiredSlotsAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        var schedules = await _shifts.GetSchedulesAsync(shiftId, cancellationToken);
        var slots = schedules.Where(schedule => schedule.InvigilationSlotId.HasValue)
            .Select(schedule => schedule.InvigilationSlotId!.Value).Distinct().Order().ToList();
        foreach (var slotId in slots)
        {
            var schedule = schedules.First(item => item.InvigilationSlotId == slotId);
            var check = await _availability.CheckAsync(slotId, schedule.ExamSubjectId, schedule.ExamShift.StartsAt,
                schedule.ExamShift.EndsAt, [], schedule.ExamScheduleId, cancellationToken);
            if (!check.IsValid)
            {
                throw new ExamShiftAllocationException(check.Issues[0].Code, check.Issues[0].Message);
            }
        }
        return slots;
    }

    public Task<PagedResult<ExamInvigilatorCandidateDto>> GetCandidatesAsync(Guid shiftId, ExamInvigilatorQuery query, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            if (query.Page < 1 || query.Page > 100000 || query.PageSize is < 1 or > 100 || query.Search?.Length > 200)
            {
                throw new InvalidRequestException("Use a positive page, pageSize 1..100 and search of at most 200 characters.");
            }
            var shift = await GetShiftAsync(shiftId, cancellationToken);
            RequireEditable(shift);
            var slots = await GetRequiredSlotsAsync(shiftId, cancellationToken);
            var result = await _repository.GetCandidatesAsync(shift.StartsAt, shift.EndsAt, slots,
                query.Page, query.PageSize, query.Search, cancellationToken);
            return new PagedResult<ExamInvigilatorCandidateDto>
            {
                Items = result.Items.Select(account => new ExamInvigilatorCandidateDto(account.UserId, account.UserCode, account.FullName, account.DepartmentId)).ToList(),
                PageNumber = query.Page,
                PageSize = query.PageSize,
                TotalCount = result.TotalCount
            };
        });
    }

    public Task<ExamInvigilatorImportFile> GetTemplateAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var shift = await GetShiftAsync(shiftId, cancellationToken);
            RequireEditable(shift);
            return _workbook.CreateTemplate();
        });
    }

    public Task<ExamInvigilatorImportValidationDto> ValidateImportAsync(Guid shiftId, string fileName, Stream input, CancellationToken cancellationToken)
    {
        return RunAsync(async () =>
        {
            var shift = await GetShiftAsync(shiftId, cancellationToken);
            RequireEditable(shift);
            var document = await _workbook.ReadAsync(fileName, input, cancellationToken);
            var codes = document.Rows.Where(row => row.LecturerCode.Length is > 0 and <= 20)
                .Select(row => row.LecturerCode.ToUpperInvariant()).Distinct(StringComparer.Ordinal).ToList();
            var slots = await GetRequiredSlotsAsync(shiftId, cancellationToken);
            var accounts = await _repository.FindAccountsAsync(codes, shift.StartsAt, shift.EndsAt, slots, cancellationToken);
            var lookup = accounts.ToLookup(account => account.UserCode, StringComparer.OrdinalIgnoreCase);
            var duplicates = document.Rows.GroupBy(row => row.LecturerCode, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var rows = new List<ExamInvigilatorImportRowDto>();
            foreach (var row in document.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var errors = row.Errors.ToList();
                if (duplicates.Contains(row.LecturerCode))
                {
                    errors.Add(new(row.RowNumber, "Lecturer Code", "DUPLICATE_LECTURER", "This code appears more than once in the workbook."));
                }
                var matches = lookup[row.LecturerCode].ToList();
                var account = matches.Count == 1 ? matches[0] : null;
                if (row.LecturerCode.Length is > 0 and <= 20)
                {
                    var issue = AccountIssue(matches, account);
                    if (issue is not null)
                    {
                        errors.Add(new(row.RowNumber, "Lecturer Code", issue.Value.Code, issue.Value.Message));
                    }
                }
                var valid = errors.Count == 0 && account is not null;
                rows.Add(new(row.RowNumber, row.LecturerCode, valid ? account!.UserId : null, valid ? account!.FullName : null, valid, errors));
            }
            var allErrors = document.Errors.Concat(rows.SelectMany(row => row.Errors)).ToList();
            var validCount = rows.Count(row => row.IsValid);
            return new ExamInvigilatorImportValidationDto(shiftId, document.FileSha256, rows.Count, validCount, rows.Count - validCount,
                rows.Count > 0 && allErrors.Count == 0, rows, allErrors);
        });
    }

    private static (string Code, string Message)? AccountIssue(List<ExamInvigilatorAccount> matches, ExamInvigilatorAccount? account)
    {
        if (matches.Count == 0)
        {
            return ("LECTURER_NOT_FOUND", "Code was not found in this university.");
        }
        if (matches.Count > 1)
        {
            return ("AMBIGUOUS_LECTURER_CODE", "Multiple accounts match this code. Ask Staff to correct them.");
        }
        if (account!.Role != UserRole.Lecturer)
        {
            return ("NOT_LECTURER", "The matching account is not a Lecturer.");
        }
        if (account.Status != UserStatus.Active)
        {
            return ("LECTURER_INACTIVE", "The Lecturer account is inactive.");
        }
        if (!account.HasProfile)
        {
            return ("LECTURER_PROFILE_MISSING", "The Lecturer account has no LecturerProfile.");
        }
        if (account.HasConflict)
        {
            return ("LECTURER_OVERLAP", "The Lecturer has an overlapping assignment.");
        }
        if (!account.IsRegistered)
        {
            return ("LECTURER_NOT_AVAILABLE", "The Lecturer has not registered for every availability slot linked to this shift.");
        }
        return null;
    }
}
