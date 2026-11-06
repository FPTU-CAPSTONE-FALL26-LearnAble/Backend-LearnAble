using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;

namespace LearnAble.BE.Repositories.Queries;

public sealed record InvigilationFilter(int Page, int PageSize, Guid? SemesterId, InvigilationPeriodStatus? Status,
    Guid? SlotId, Guid? LecturerId, string? Search);
public sealed record InvigilationPeriodRow(InvigilationRegistrationPeriod Period, int SlotCount, int RegistrationCount);
public sealed record InvigilationRegistrationRow(Guid SlotId, Guid LecturerId, string UserCode, string Name,
    bool IsActive, Guid? DepartmentId, DateTimeOffset RegisteredAt, Guid Revision);
public sealed record InvigilationReservation(Guid LecturerId, Guid ScheduleId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);
