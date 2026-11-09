using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Execution;
using LearnAble.BE.Services.Gestures;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;

public sealed class GestureConfigurationService : IGestureConfigurationService
{
    private readonly IGestureConfigurationRepository _repository;
    private readonly IUniversityAccessContext _scope;
    private readonly IGestureCatalog _catalog;
    private readonly TimeProvider _time;

    public GestureConfigurationService(IGestureConfigurationRepository repository, IUniversityAccessContext scope, IGestureCatalog catalog, TimeProvider time)
    {
        _repository = repository;
        _scope = scope;
        _catalog = catalog;
        _time = time;
    }

    public Task<GestureConfigurationDto> GetCurrentAsync(CancellationToken ct) => RunAsync(async () =>
    {
        await ActorAsync(false, ct);
        return Map(Found(await _repository.GetCurrentAsync(ct)));
    });

    public Task<GestureConfigurationDto> GetVersionAsync(long version, CancellationToken ct) => RunAsync(async () =>
    {
        await ActorAsync(false, ct);
        Require(version > 0, GestureConfigurationError.InvalidRequest, "INVALID_VERSION", "Version must be positive.");
        return Map(Found(await _repository.GetVersionAsync(version, ct)));
    });

    public Task<GestureCatalogDto> GetCatalogAsync(CancellationToken ct) => RunAsync(async () =>
    {
        await ActorAsync(false, ct);
        return new GestureCatalogDto(_catalog.Gestures, _catalog.Actions);
    });

    public Task<GestureEditStatusDto> GetEditStatusAsync(CancellationToken ct) => RunAsync(async () =>
    {
        await ActorAsync(true, ct);
        return MapState(await _repository.GetEditStateAsync(ct));
    });

    public Task<PagedResult<GestureVersionDto>> GetHistoryAsync(int page, int pageSize, CancellationToken ct) => RunAsync(async () =>
    {
        await ActorAsync(true, ct);
        Require(page is > 0 and <= 100000 && pageSize is > 0 and <= 100, GestureConfigurationError.InvalidRequest, "INVALID_PAGE", "Invalid pagination.");
        var result = await _repository.GetHistoryAsync(page, pageSize, ct);
        return new PagedResult<GestureVersionDto>
        {
            Items = result.Items.Select(row => new GestureVersionDto(row.SettingId, row.Version, row.IsEnabled, row.UpdatedBy, row.UpdatedAt, row.BindingCount)).ToList(),
            TotalCount = result.TotalCount, PageNumber = page, PageSize = pageSize
        };
    });

    public Task<GestureConfigurationDto> UpdateAsync(GestureConfigurationRequest request, GestureRevisionDto expected, CancellationToken ct) => RunAsync(async () =>
    {
        await ActorAsync(true, ct);
        await using var transaction = await _repository.BeginWriteAsync(ct);
        var actor = await ActorAsync(true, ct);
        var current = Found(await _repository.GetCurrentAsync(ct));
        Require(current.SettingId == expected.SettingId && current.Version == expected.Version,
            GestureConfigurationError.PreconditionFailed, "RESOURCE_CHANGED", "Reload the current configuration and retry.");
        var state = MapState(await _repository.GetEditStateAsync(ct));
        Require(state.CanEdit, GestureConfigurationError.Conflict, "EXAM_OPERATIONS_IN_PROGRESS",
            "Gesture configuration is locked: " + string.Join(", ", state.BlockingReasons));
        var normalized = GestureConfigurationRules.Normalize(request, _catalog);
        var before = Map(current);
        if (GestureConfigurationRules.SameContent(before, normalized))
        {
            if (transaction is not null) await transaction.CommitAsync(ct);
            return before;
        }
        Require(current.Version < long.MaxValue, GestureConfigurationError.Conflict, "VERSION_LIMIT_REACHED", "The version limit has been reached.");
        var now = _time.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % 10));
        var next = new GestureSetting
        {
            Version = current.Version + 1, IsEnabled = normalized.IsEnabled, PreferredHand = normalized.PreferredHand,
            ConfidenceThreshold = normalized.ConfidenceThreshold, HoldDurationMs = normalized.HoldDurationMs,
            CooldownMs = normalized.CooldownMs, RequireRelease = normalized.RequireRelease, UpdatedAt = now, UpdatedBy = actor.UserId
        };
        foreach (var binding in normalized.Bindings)
        {
            next.Bindings.Add(new GestureBinding { SettingId = next.SettingId, GestureCode = binding.GestureCode,
                ActionCode = binding.ActionCode, IsEnabled = binding.IsEnabled, UpdatedBy = actor.UserId, UpdatedAt = now });
        }
        var after = Map(next);
        _repository.AddSetting(next);
        _repository.AddAudit(new AuditLog
        {
            ActorId = actor.UserId, Action = "UpdateGestureConfiguration", EntityType = "GestureConfiguration", EntityId = next.SettingId,
            OccurredAt = now, Changes = JsonSerializer.Serialize(new { scope = "System", fromVersion = current.Version, toVersion = next.Version, before, after })
        });
        await _repository.SaveAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return after;
    });

    private async Task<AppUser> ActorAsync(bool admin, CancellationToken ct)
    {
        var actor = _scope.UserId.HasValue ? await _repository.GetActorAsync(_scope.UserId.Value, ct) : null;
        Require(actor is not null && actor.Status == UserStatus.Active && Enum.IsDefined(actor.Role) &&
            (actor.Role == UserRole.Admin ? _scope.IsSystemAdministrator : !_scope.IsSystemAdministrator && actor.UniversityId == _scope.UniversityId) &&
            (!admin || actor.Role == UserRole.Admin), GestureConfigurationError.Forbidden, "FORBIDDEN", "An active authorized account is required.");
        return actor!;
    }

    private static GestureSetting Found(GestureSetting? setting) => setting ??
        throw new GestureConfigurationException(GestureConfigurationError.NotFound, "CONFIGURATION_NOT_FOUND", "Gesture configuration not found. Apply the configuration migration.");

    private static GestureConfigurationDto Map(GestureSetting setting) => new(setting.SettingId, setting.Version, setting.IsEnabled,
        setting.PreferredHand, setting.ConfidenceThreshold, setting.HoldDurationMs, setting.CooldownMs, setting.RequireRelease, setting.UpdatedAt,
        setting.Bindings.OrderBy(binding => binding.GestureCode, StringComparer.Ordinal)
            .Select(binding => new GestureBindingDto(binding.BindingId, binding.GestureCode, binding.ActionCode, binding.IsEnabled)).ToList());

    private static GestureEditStatusDto MapState(GestureEditState state)
    {
        var blockers = new List<string>();
        if (state.OpenScheduleCount > 0) blockers.Add("OPEN_EXAM_SCHEDULES");
        if (state.ActiveAttemptCount > 0) blockers.Add("ACTIVE_ATTEMPTS");
        return new(blockers.Count == 0, state.OpenScheduleCount, state.ActiveAttemptCount, blockers);
    }

    private static void Require(bool valid, GestureConfigurationError error, string code, string message)
    {
        if (!valid) throw new GestureConfigurationException(error, code, message);
    }

    private static async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        T result = default!;
        await ServiceExceptionBoundary.ExecuteAsync(async () => result = await action());
        return result;
    }
}
