using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class InvigilationSchedulingPolicy : IInvigilationSchedulingPolicy
{
    private readonly IInvigilationAvailabilityRepository _repository;
    private readonly IExamSchedulingRepository _scheduling;
    private readonly IUniversityAccessContext _scope;
    public InvigilationSchedulingPolicy(IInvigilationAvailabilityRepository repository, IExamSchedulingRepository scheduling, IUniversityAccessContext scope)
    {
        _repository = repository; _scheduling = scheduling;
        _scope = scope;
    }
    public async Task<InvigilationSelectionCheckDto> CheckAsync(Guid slotId, Guid examSubjectId, DateTimeOffset startsAt, DateTimeOffset endsAt,
        List<Guid> lecturerIds, Guid? exceptScheduleId, CancellationToken ct)
    {
        var actor = _scope.UserId.HasValue ? await _repository.GetActorAsync(_scope.UserId.Value, ct) : null;
        if (actor is null || actor.Role != UserRole.Examiner || actor.Status != UserStatus.Active || _scope.IsSystemAdministrator || actor.UniversityId != _scope.UniversityId)
            throw new AccessDeniedException("An active Examiner in this university is required.");
        var slot = await _repository.GetPolicySlotAsync(slotId, ct)
            ?? throw new InvigilationAvailabilityException(InvigilationAvailabilityError.NotFound, "SLOT_NOT_FOUND", "Slot not found in this university.");
        var exam = await _scheduling.GetExamSubjectAsync(examSubjectId, ct)
            ?? throw new InvigilationAvailabilityException(InvigilationAvailabilityError.NotFound, "EXAM_NOT_FOUND", "Exam not found in this university.");
        var issues = new List<BulkScheduleIssueDto>();
        if (slot.Period.Status is not (InvigilationPeriodStatus.Open or InvigilationPeriodStatus.Closed))
            issues.Add(new("PERIOD_NOT_USABLE", "InvigilationSlot", slotId, null, "The registration period is Draft or Cancelled."));
        if (slot.Period.UniversityId != exam.Subject.UniversityId || slot.Period.SemesterId != exam.SemesterId)
            issues.Add(new("AVAILABILITY_SEMESTER_MISMATCH", "InvigilationSlot", slotId, null, "The exam and registration period must belong to the same school and semester."));
        if (startsAt < slot.StartsAt || startsAt >= endsAt || endsAt > slot.EndsAt ||
            !ExamScheduleTimeRules.WithinSemester(startsAt, endsAt, exam.Semester.StartDate, exam.Semester.EndDate))
            issues.Add(new("OUTSIDE_AVAILABILITY_SLOT", "InvigilationSlot", slotId, null, "The whole shift must fit the selected availability slot and semester."));
        var selected = await _repository.GetSelectedAsync(slotId, lecturerIds, ct);
        foreach (var id in lecturerIds.Distinct())
        {
            if (!selected.Any(choice => choice.LecturerId == id && choice.Lecturer.AppUser.Role == UserRole.Lecturer && choice.Lecturer.AppUser.Status == UserStatus.Active))
                issues.Add(new("LECTURER_NOT_AVAILABLE", "Lecturer", id, null, "The selected active Lecturer must have registered for this slot."));
        }
        foreach (var reservation in await _repository.GetReservationsAsync(lecturerIds, startsAt, endsAt, exceptScheduleId, ct))
            issues.Add(new("LECTURER_OVERLAP", "Lecturer", reservation.LecturerId, reservation.ScheduleId, "The Lecturer has an overlapping invigilation assignment."));
        var source = new
        {
            slotId,
            slot.Revision,
            periodRevision = slot.Period.Revision,
            selected = selected.OrderBy(choice => choice.LecturerId).Select(choice => new { choice.LecturerId, choice.Revision })
        };
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(source)))).ToLowerInvariant();
        return new(issues.Count == 0, fingerprint, issues);
    }
}
