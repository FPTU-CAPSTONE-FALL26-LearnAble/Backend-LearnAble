using LearnAble.BE.Services.Enums;

namespace LearnAble.BE.API.Models.ResponseModel;

public sealed record InvigilationPeriodResponseModel(Guid PeriodId, Guid UniversityId, Guid SemesterId, string Name, string? Description,
    DateOnly ExamFromDate, DateOnly ExamToDate, DateTimeOffset RegistrationOpensAt, DateTimeOffset RegistrationClosesAt,
    InvigilationPeriodStatus Status, bool CanRegister, Guid CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    Guid Revision, int SlotCount, int RegistrationCount);
public sealed record InvigilationSlotResponseModel(Guid SlotId, Guid PeriodId, string Name, DateTimeOffset StartsAt, DateTimeOffset EndsAt, Guid Revision);
public sealed record InvigilationPeriodDetailResponseModel(InvigilationPeriodResponseModel Period, List<InvigilationSlotResponseModel> Slots, List<Guid> SelectedSlotIds);
public sealed record InvigilationChoiceResponseModel(Guid SlotId, DateTimeOffset RegisteredAt);
public sealed record LecturerAvailabilityResponseModel(Guid PeriodId, Guid LecturerId, InvigilationPeriodStatus Status, bool CanRegister,
    List<Guid> SlotIds, List<InvigilationChoiceResponseModel> Choices, Guid Revision);
public sealed record InvigilationRegistrationResponseModel(Guid SlotId, Guid LecturerId, string UserCode, string Name, bool IsActive,
    Guid? DepartmentId, DateTimeOffset RegisteredAt);
