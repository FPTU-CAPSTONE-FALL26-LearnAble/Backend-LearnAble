using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.Services.DTOs;

public sealed record InvigilationPeriodRequest(Guid SemesterId, string Name, string? Description, DateOnly ExamFromDate,
    DateOnly ExamToDate, DateTimeOffset RegistrationOpensAt, DateTimeOffset RegistrationClosesAt);
public sealed record InvigilationSlotRequest(string Name, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
public sealed record InvigilationQuery(int Page = 1, int PageSize = 20, Guid? SemesterId = null, InvigilationPeriodStatus? Status = null,
    Guid? SlotId = null, Guid? LecturerId = null, string? Search = null, DateTimeOffset? StartsAt = null, DateTimeOffset? EndsAt = null);
public sealed record InvigilationPeriodDto(Guid PeriodId, Guid UniversityId, Guid SemesterId, string Name, string? Description,
    DateOnly ExamFromDate, DateOnly ExamToDate, DateTimeOffset RegistrationOpensAt, DateTimeOffset RegistrationClosesAt,
    InvigilationPeriodStatus Status, bool CanRegister, Guid CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    Guid Revision, int SlotCount, int RegistrationCount);
public sealed record InvigilationSlotDto(Guid SlotId, Guid PeriodId, string Name, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid Revision);
public sealed record InvigilationPeriodDetailDto(InvigilationPeriodDto Period, List<InvigilationSlotDto> Slots, List<Guid> SelectedSlotIds);
public sealed record InvigilationChoiceDto(Guid SlotId, DateTimeOffset RegisteredAt);
public sealed record LecturerAvailabilityDto(Guid PeriodId, Guid LecturerId, InvigilationPeriodStatus Status, bool CanRegister,
    List<Guid> SlotIds, List<InvigilationChoiceDto> Choices, Guid Revision);
public sealed record InvigilationRegistrationDto(Guid SlotId, Guid LecturerId, string UserCode, string Name, bool IsActive,
    Guid? DepartmentId, DateTimeOffset RegisteredAt);
