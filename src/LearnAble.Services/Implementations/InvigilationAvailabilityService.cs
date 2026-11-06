using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Mappings;

namespace LearnAble.BE.Services.Implementations;

public sealed partial class InvigilationAvailabilityService : IInvigilationAvailabilityService
{
    private readonly IInvigilationAvailabilityRepository _repository;
    private readonly IUniversityAccessContext _scope;
    private readonly TimeProvider _time;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeZoneInfo Vietnam = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
    public InvigilationAvailabilityService(IInvigilationAvailabilityRepository repository, IUniversityAccessContext scope, TimeProvider time)
    {
        _repository = repository;
        _scope = scope; _time = time;
    }
    private DateTimeOffset Now()
    {
        var now = _time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % 10));
    }
    private async Task<AppUser> Actor(Guid id, bool lecturer, CancellationToken ct)
    {
        var actor = await _repository.GetActorAsync(id, ct);
        Require(actor is not null && actor.UserId == _scope.UserId && !_scope.IsSystemAdministrator && actor.UniversityId == _scope.UniversityId &&
            actor.Status == UserStatus.Active && actor.Role == (lecturer ? UserRole.Lecturer : UserRole.Examiner),
            "FORBIDDEN", "An active account with the required role in this university is required.", InvigilationAvailabilityError.Forbidden);
        if (lecturer) Require(await _repository.HasLecturerProfileAsync(id, ct), "LECTURER_PROFILE_REQUIRED", "Lecturer profile is required.");
        return actor!;
    }
    private static void Require(bool condition, string code, string message, InvigilationAvailabilityError error = InvigilationAvailabilityError.Conflict)
    {
        if (!condition) throw new InvigilationAvailabilityException(error, code, message);
    }
    private static T Found<T>(T? value) where T : class => value ?? throw new InvigilationAvailabilityException(InvigilationAvailabilityError.NotFound, "RESOURCE_NOT_FOUND", "Resource not found in this university.");
    private static void Revision(Guid expected, Guid actual) => Require(expected == actual, "RESOURCE_CHANGED", "Resource changed. Reload and retry.", InvigilationAvailabilityError.PreconditionFailed);
    private static void Draft(InvigilationRegistrationPeriod period) => Require(period.Status == InvigilationPeriodStatus.Draft, "PERIOD_NOT_DRAFT", "Only Draft periods and slots can be edited or deleted.");
    private bool CanRegister(InvigilationRegistrationPeriod period) => period.Status == InvigilationPeriodStatus.Open && period.RegistrationOpensAt <= Now() && Now() < period.RegistrationClosesAt;
    private void Touch(InvigilationRegistrationPeriod period) { period.Revision = Guid.NewGuid();
    period.UpdatedAt = Now(); }
    private void Audit(InvigilationRegistrationPeriod period, Guid actor, string action, object changes) => _repository.AddAudit(new AuditLog
    {
        ActorId = actor,
        Action = action,
        EntityType = "InvigilationPeriod",
        EntityId = period.PeriodId,
        OccurredAt = Now(),
        Changes = JsonSerializer.Serialize(new { universityId = period.UniversityId, changes }, Json)
    });
    private InvigilationPeriodDto Map(InvigilationRegistrationPeriod period, int slots, int registrations) => new(period.PeriodId, period.UniversityId, period.SemesterId,
        period.Name, period.Description, period.ExamFromDate, period.ExamToDate, period.RegistrationOpensAt, period.RegistrationClosesAt, period.Status.ToContract(),
        CanRegister(period), period.CreatedBy, period.CreatedAt, period.UpdatedAt, period.Revision, slots, registrations);
    private static InvigilationSlotDto Map(InvigilationRegistrationSlot slot) => new(slot.SlotId, slot.PeriodId, slot.Name, slot.StartsAt, slot.EndsAt, slot.Revision);
    private static InvigilationRegistrationDto Map(InvigilationRegistrationRow row) => new(row.SlotId, row.LecturerId, row.UserCode, row.Name, row.IsActive, row.DepartmentId, row.RegisteredAt);
    private LecturerAvailabilityDto MapOwn(InvigilationRegistrationPeriod period, Guid lecturerId, List<LecturerInvigilationAvailability> choices)
    {
        var state = new { period.Revision, lecturerId, choices = choices.OrderBy(choice => choice.SlotId).Select(choice => new { choice.SlotId, choice.Revision }) };
        var token = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(state, Json))).AsSpan(0, 16));
        return new(period.PeriodId, lecturerId, period.Status.ToContract(), CanRegister(period), choices.Select(choice => choice.SlotId).Order().ToList(),
            choices.OrderBy(choice => choice.SlotId).Select(choice => new InvigilationChoiceDto(choice.SlotId, choice.RegisteredAt)).ToList(), token);
    }
    private static InvigilationFilter Filter(InvigilationQuery query)
    {
        Require(query.Page is > 0 and <= 100000 && query.PageSize is >= 1 and <= 100 && query.Search?.Length is not > 100 &&
            (!query.Status.HasValue || Enum.IsDefined(query.Status.Value)) && query.StartsAt.HasValue == query.EndsAt.HasValue,
            "INVALID_QUERY", "Invalid pagination, status or candidate time window.", InvigilationAvailabilityError.InvalidRequest);
        return new(query.Page, query.PageSize, query.SemesterId, query.Status?.ToPersistence(), query.SlotId, query.LecturerId, query.Search);
    }
    private static PagedResult<T> Page<T>(List<T> items, int count, InvigilationQuery query) => new() { Items = items, TotalCount = count, PageNumber = query.Page, PageSize = query.PageSize };
    private static async Task<T> Run<T>(Func<Task<T>> action)
    {
        T value = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => value = await action());
        return value;
    }
}
