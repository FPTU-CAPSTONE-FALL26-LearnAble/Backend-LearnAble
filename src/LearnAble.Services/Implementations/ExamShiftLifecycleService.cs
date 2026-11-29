using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamShiftLifecycleService : IExamShiftLifecycleService
{
    private readonly IExamShiftLifecycleRepository _shiftRepository;
    private readonly IExamSchedulingRepository _schedulingRepository;
    private readonly IExamAuthoringRepository _authoringRepository;
    private readonly IExamSchedulingService _schedulingService;
    private readonly IExamSnapshotReader _snapshotReader;
    private readonly IExamScheduleNotificationService _notificationService;
    private readonly IUniversityAccessContext _accessContext;
    private readonly TimeProvider _timeProvider;
    private readonly IExamRoomChangePublisher? _changes;
    private readonly IExamAttemptFinalizationService? _attemptFinalizer;
    private readonly IExamAttendanceFinalizationService? _attendanceFinalizer;
    private readonly IQuestionImageStorage? _imageStorage;
    private readonly string _imageBucket;
    private readonly ILogger<ExamShiftLifecycleService>? _logger;
    public ExamShiftLifecycleService(
        IExamShiftLifecycleRepository shiftRepository,
        IExamSchedulingRepository schedulingRepository,
        IExamAuthoringRepository authoringRepository,
        IExamSchedulingService schedulingService,
        IExamSnapshotReader snapshotReader,
        IExamScheduleNotificationService notificationService,
        IUniversityAccessContext accessContext,
        TimeProvider timeProvider,
        IExamRoomChangePublisher? changes = null,
        IExamAttemptFinalizationService? attemptFinalizer = null,
        IExamAttendanceFinalizationService? attendanceFinalizer = null,
        IQuestionImageStorage? imageStorage = null,
        IOptions<QuestionImageSettings>? imageSettings = null,
        ILogger<ExamShiftLifecycleService>? logger = null
    )
    {
        _shiftRepository = shiftRepository;
        _schedulingRepository = schedulingRepository;
        _authoringRepository = authoringRepository;
        _schedulingService = schedulingService;
        _snapshotReader = snapshotReader;
        _notificationService = notificationService;
        _accessContext = accessContext;
        _timeProvider = timeProvider;
        _changes = changes;
        _attemptFinalizer = attemptFinalizer;
        _attendanceFinalizer = attendanceFinalizer;
        _imageStorage = imageStorage;
        _imageBucket = (imageSettings?.Value ?? new QuestionImageSettings()).BucketName;
        _logger = logger;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new ExamAuthoringException(ExamError.Conflict, message);
        }
    }

    private Guid GetCurrentExaminerId()
    {
        if (_accessContext.Role != "Examiner" || _accessContext.UserId is not Guid actor)
        {
            throw new AccessDeniedException("An Examiner account is required.");
        }

        return actor;
    }

    private static void EnsureRevision(ExamShift shift, uint expected)
    {
        if (shift.Revision != expected)
        {
            throw new ExamAuthoringException(ExamError.PreconditionFailed, "Shift changed. Reload and retry.");
        }
    }

    private async Task<ExamShift> GetSharedShiftAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        GetCurrentExaminerId();
        var shift = await _shiftRepository.GetShiftAsync(shiftId, cancellationToken);
        if (shift?.SharedExamSubjectId is null)
        {
            throw new ExamAuthoringException(ExamError.NotFound, "Shared shift not found.");
        }

        return shift;
    }

    private async Task<SharedExamShiftDto> MapShiftToDtoAsync(ExamShift shift, CancellationToken cancellationToken)
    {
        var result = await _shiftRepository.GetSchedulesAsync(shift.ExamShiftId, cancellationToken);
        return new(
            shift.ExamShiftId,
            shift.Name,
            shift.StartsAt,
            shift.EndsAt,
            shift.PublishedAt,
            shift.OpenedAt,
            GetShiftStatus(shift),
            shift.Revision,
            result.Select(s => s.ExamScheduleId).ToList(),
            shift.SharedExamSubjectId!.Value,
            await _shiftRepository.HasImageAsync(shift.ExamShiftId, cancellationToken)
        );
    }

    private static string GetShiftStatus(ExamShift shift)
    {
        if (shift.Status == ExamShiftStatus.Cancelled)
        {
            return "Cancelled";
        }

        if (shift.Status == ExamShiftStatus.Completed)
        {
            return "Closed";
        }

        if (shift.OpenedAt.HasValue)
        {
            return "Open";
        }

        if (shift.PublishedAt.HasValue)
        {
            return "Published";
        }

        return "Draft";
    }

    private static ShiftPaperSelectionDto MapToDto(ExamShiftPaperSelection s) => new(
            s.SelectionId,
            s.ExamShiftId,
            s.PaperVersionId,
            s.OperationId,
            s.SelectedAt,
            s.ReleasedAt,
            s.ConsumedAt
        );
    private void AddAudit(ExamShift shift, string action) => _authoringRepository.AddAudit(new AuditLog { ActorId = GetCurrentExaminerId(), EntityId = shift.ExamShiftId, EntityType = "ExamShift", Action = action, Changes = JsonSerializer.Serialize(new { universityId = _accessContext.UniversityId }) });
    private async Task SaveChangesAsync(
        ExamShift shift,
        string action,
        IRepositoryTransaction? transaction,
        CancellationToken cancellationToken
    )
    {
        _shiftRepository.TouchShift(shift);
        AddAudit(shift, action);
        await _authoringRepository.SaveAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task<ExamShiftPaperSelection> GetActiveSelectionAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        var result = await _shiftRepository.GetPaperSelectionsAsync(shiftId, cancellationToken);
        return result.SingleOrDefault(s => s.ReleasedAt is null) ?? throw new ExamAuthoringException(ExamError.Conflict, "Reserve a paper version for the shift first.");
    }

    public async Task<SharedExamShiftDto> CreateAsync(SharedExamShiftRequest request, CancellationToken cancellationToken)
    {
        GetCurrentExaminerId();
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Length <= 250, "A shift name of at most 250 characters is required.");
        Require(request.RoomIds is { Count: > 0 and <= 100 } && request.RoomIds.Distinct().Count() == request.RoomIds.Count, "Select 1-100 distinct rooms.");
        Require(request.StartsAt > _timeProvider.GetUtcNow() && request.StartsAt < request.EndsAt, "Shift must start in the future and end later.");
        Require(ExamScheduleTimeRules.EntryWindowFits(request.StartsAt, request.EndsAt, request.EntryOpensAt, request.EntryClosesAt), "Entry window must fit the shift.");
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var(exam, rooms) = await ValidateConfigurationAsync(request, null, cancellationToken);
        var shift = new ExamShift
        {
            SharedExamSubjectId = exam.ExamSubjectId,
            SharedExamSubject = exam,
            ExamRoomId = rooms[0].ExamRoomId,
            ExamRoom = rooms[0],
            Name = request.Name.Trim(),
            StartsAt = request.StartsAt.ToUniversalTime(),
            EndsAt = request.EndsAt.ToUniversalTime()
        };
        _shiftRepository.AddShift(shift);
        foreach (var room in rooms)
        {
            _shiftRepository.AddSchedule(new ExamSchedule
            {
                AttendancePolicyVersion = 1,
                ExamShiftId = shift.ExamShiftId,
                ExamShift = shift,
                ExamSubjectId = exam.ExamSubjectId,
                ExamSubject = exam,
                RoomId = room.ExamRoomId,
                Room = room,
                EntryOpensAt = request.EntryOpensAt.ToUniversalTime(),
                EntryClosesAt = request.EntryClosesAt.ToUniversalTime()
            });
        }

        await SaveChangesAsync(shift, "CreateSharedShift", transaction, cancellationToken);
        return await MapShiftToDtoAsync(shift, cancellationToken);
    }

    private async Task<(ExamSubject Exam, List<ExamRoom> Rooms)> ValidateConfigurationAsync(SharedExamShiftRequest request, Guid? exceptShift, CancellationToken cancellationToken)
    {
        GetCurrentExaminerId();
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Length <= 250, "A shift name of at most 250 characters is required.");
        Require(request.RoomIds is { Count: > 0 and <= 100 } && request.RoomIds.All(shiftId => shiftId != Guid.Empty) && request.RoomIds.Distinct().Count() == request.RoomIds.Count, "Select distinct rooms.");
        Require(request.StartsAt > _timeProvider.GetUtcNow() && request.StartsAt < request.EndsAt, "Shift must start in the future.");
        Require(ExamScheduleTimeRules.EntryWindowFits(request.StartsAt, request.EndsAt, request.EntryOpensAt, request.EntryClosesAt), "Entry window must fit the shift.");
        var exam = await _schedulingRepository.GetExamSubjectAsync(request.ExamSubjectId, cancellationToken);
        Require(exam is not null && exam.RequiresSealing && exam.Status == ExamSubjectStatus.Ready, "Select an official exam with sealed versions.");
        Require(ExamScheduleTimeRules.DurationFits(request.EndsAt, request.EntryClosesAt, exam!.DurationMinutes, 0), "Shift must fit full duration after entry closes.");
        Require(ExamScheduleTimeRules.WithinSemester(request.StartsAt, request.EndsAt, exam.Semester.StartDate, exam.Semester.EndDate), "Shift must fit the semester.");
        var rooms = new List<ExamRoom>();
        foreach (var roomId in request.RoomIds!)
        {
            var room = await _schedulingRepository.GetRoomAsync(roomId, cancellationToken);
            Require(room is not null && room.IsActive && room.UniversityId == exam.Subject.UniversityId, "An active room in this university is required.");
            Require(!await _shiftRepository.HasRoomConflictAsync(roomId, request.StartsAt, request.EndsAt, exceptShift, cancellationToken), "Room has an overlapping schedule.");
            rooms.Add(room!);
        }

        return (exam, rooms);
    }

    public async Task<IReadOnlyList<SharedShiftRoomPreviewDto>> PreviewAsync(SharedExamShiftRequest request, CancellationToken cancellationToken)
    {
        var(_, rooms) = await ValidateConfigurationAsync(request, null, cancellationToken);
        var result = new List<SharedShiftRoomPreviewDto>();
        foreach (var room in rooms)
        {
            var seats = await _schedulingRepository.GetSeatsAsync(room.ExamRoomId, cancellationToken);
            result.Add(new(
            room.ExamRoomId,
            room.Name,
            seats.Count(s => s.IsAvailable && s.HasComputer),
            seats.Count(s => s.IsAvailable && s.HasComputer && s.HasCamera)
        ));
        }

        return result;
    }

    public async Task<SharedExamShiftDto> UpdateAsync(
        Guid shiftId,
        SharedExamShiftRequest request,
        uint revision,
        CancellationToken cancellationToken
    )
    {
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        EnsureRevision(shift, revision);
        Require(shift.PublishedAt is null && shift.Status == ExamShiftStatus.Planned, "Only an unpublished shift may be configured.");
        Require(shift.SharedExamSubjectId == request.ExamSubjectId, "Create another shift to change its exam.");
        var(exam, rooms) = await ValidateConfigurationAsync(request, shiftId, cancellationToken);
        var schedules = await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken);
        foreach (var schedule in schedules)
        {
            Require((await _schedulingRepository.GetEnrollmentsAsync(schedule.ExamScheduleId, cancellationToken)).Count == 0 && (await _schedulingRepository.GetInvigilatorsAsync(schedule.ExamScheduleId, cancellationToken)).Count == 0, "Configure rooms and timing before assigning students and invigilators.");
        }

        foreach (var schedule in schedules.Where(s => !rooms.Any(r => r.ExamRoomId == s.EffectiveRoomId)))
        {
            _schedulingRepository.RemoveSchedule(schedule);
        }

        foreach (var room in rooms)
        {
            var schedule = schedules.SingleOrDefault(s => s.EffectiveRoomId == room.ExamRoomId);
            if (schedule is null)
            {
                schedule = new ExamSchedule
                {
                    AttendancePolicyVersion = 1,
                    ExamShiftId = shiftId,
                    ExamShift = shift,
                    ExamSubjectId = exam.ExamSubjectId,
                    ExamSubject = exam,
                    RoomId = room.ExamRoomId,
                    Room = room
                };
                _shiftRepository.AddSchedule(schedule);
            }

            schedule.EntryOpensAt = request.EntryOpensAt.ToUniversalTime();
            schedule.EntryClosesAt = request.EntryClosesAt.ToUniversalTime();
        }

        shift.ExamRoomId = rooms[0].ExamRoomId;
        shift.ExamRoom = rooms[0];
        shift.Name = request.Name.Trim();
        shift.StartsAt = request.StartsAt.ToUniversalTime();
        shift.EndsAt = request.EndsAt.ToUniversalTime();
        await SaveChangesAsync(shift, "ConfigureSharedShift", transaction, cancellationToken);
        return await MapShiftToDtoAsync(shift, cancellationToken);
    }

    public async Task<SharedExamShiftDto> GetAsync(Guid shiftId, CancellationToken cancellationToken) => await MapShiftToDtoAsync(await GetSharedShiftAsync(shiftId, cancellationToken), cancellationToken);
    public async Task<ShiftPaperSelectionDto?> SelectionAsync(Guid shiftId, CancellationToken cancellationToken)
    {
        await GetSharedShiftAsync(shiftId, cancellationToken);
        var active = (await _shiftRepository.GetPaperSelectionsAsync(shiftId, cancellationToken)).SingleOrDefault(s => s.ReleasedAt is null);
        return active is null ? null : MapToDto(active);
    }

    public async Task<ShiftPaperSelectionDto> ReserveAsync(
        Guid shiftId,
        Guid operationId,
        uint revision,
        CancellationToken cancellationToken
    )
    {
        Require(operationId != Guid.Empty, "An operationId is required.");
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        var history = await _shiftRepository.GetPaperSelectionsAsync(shiftId, cancellationToken);
        var retry = history.SingleOrDefault(s => s.OperationId == operationId);
        if (retry is not null)
        {
            return MapToDto(retry); // Includes released history; an old retry never randomizes again.
        }

        EnsureRevision(shift, revision);
        Require(shift.PublishedAt is null && shift.Status == ExamShiftStatus.Planned, "Only unpublished planned shifts can reserve a version.");
        Require(history.All(s => s.ReleasedAt is not null), "This shift already has a reserved version.");
        var referenceExam = await _schedulingRepository.GetExamSubjectAsync(shift.SharedExamSubjectId!.Value, cancellationToken);
        var referenceTotalScore = await _shiftRepository.GetReferenceTotalScoreAsync(shift.SharedExamSubjectId.Value, cancellationToken);
        Require(referenceExam is not null && referenceTotalScore.HasValue, "A sealed reference exam is required.");
        var compatibilityFilter = new CompatibleExamPaperFilter(referenceExam!.Subject.UniversityId, referenceExam.SubjectId, referenceExam.ExamTypeId, referenceExam.SemesterId, referenceExam.DurationMinutes, referenceTotalScore!.Value, referenceExam.PassScore, referenceExam.ScoringPolicy, referenceExam.ShuffleQuestions, referenceExam.ShuffleOptions, referenceExam.CameraRequired, referenceExam.CameraUnavailablePolicy);
        var candidates = await _shiftRepository.GetAvailablePaperVersionsAsync(compatibilityFilter, cancellationToken);
        Require(candidates.Count > 0, "No unused compatible version is available.");
        var version = candidates[RandomNumberGenerator.GetInt32(candidates.Count)];
        var schedules = await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken);
        foreach (var schedule in schedules)
        {
            Require((await _schedulingRepository.GetEnrollmentsAsync(schedule.ExamScheduleId, cancellationToken)).Count == 0 && (await _schedulingRepository.GetInvigilatorsAsync(schedule.ExamScheduleId, cancellationToken)).Count == 0 && schedule.InvigilationSlotId is null, "Reserve the version before assigning students and invigilators.");
        }

        shift.SharedExamSubjectId = version.ExamPaper.ExamSubjectId;
        shift.SharedExamSubject = version.ExamPaper.ExamSubject;
        foreach (var schedule in schedules)
        {
            schedule.ExamSubjectId = version.ExamPaper.ExamSubjectId;
            schedule.ExamSubject = version.ExamPaper.ExamSubject;
        }

        var selection = new ExamShiftPaperSelection
        {
            ExamShiftId = shiftId,
            ExamShift = shift,
            PaperVersionId = version.PaperVersionId,
            PaperVersion = version,
            SelectedBy = GetCurrentExaminerId(),
            OperationId = operationId,
            SelectedAt = _timeProvider.GetUtcNow()
        };
        version.Status = PaperVersionStatus.Reserved;
        _shiftRepository.AddPaperSelection(selection);
        await SaveChangesAsync(shift, "ReserveShiftPaper", transaction, cancellationToken);
        return MapToDto(selection);
    }

    public async Task<SharedExamShiftDto> ReleaseAsync(Guid shiftId, uint revision, CancellationToken cancellationToken)
    {
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        EnsureRevision(shift, revision);
        Require(shift.PublishedAt is null && shift.OpenedAt is null && shift.Status == ExamShiftStatus.Planned, "Release is allowed only before publishing.");
        var selection = await GetActiveSelectionAsync(shiftId, cancellationToken);
        Require(selection.ConsumedAt is null, "A used version cannot be released.");
        selection.ReleasedAt = _timeProvider.GetUtcNow();
        selection.PaperVersion.Status = PaperVersionStatus.Available;
        await SaveChangesAsync(shift, "ReleaseShiftPaper", transaction, cancellationToken);
        return await MapShiftToDtoAsync(shift, cancellationToken);
    }

    public async Task<SharedExamShiftDto> PublishAsync(Guid shiftId, uint revision, CancellationToken cancellationToken)
    {
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        if (shift.PublishedAt is not null)
        {
            return await MapShiftToDtoAsync(shift, cancellationToken);
        }

        EnsureRevision(shift, revision);
        Require(shift.Status == ExamShiftStatus.Planned, "Shift is not planned.");
        var selected = await GetActiveSelectionAsync(shiftId, cancellationToken);
        Require(selected.PaperVersion.Status == PaperVersionStatus.Reserved, "Version is not reserved.");
        var rooms = await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken);
        Require(rooms.Count > 0, "A shift needs rooms.");
        foreach (var schedule in rooms)
        {
            var check = await _schedulingService.ValidateScheduleAsync(schedule.ExamScheduleId, cancellationToken);
            Require(check.IsValid, string.Join(" ", check.Errors));
        }

        // Validate every room before changing any status or staging notifications.
        foreach (var schedule in rooms)
        {
            schedule.AttendancePolicyVersion = 1;
            schedule.Status = ExamScheduleStatus.Published;
            await _notificationService.StagePublishedAsync(schedule.ExamScheduleId, true, cancellationToken);
        }

        shift.PublishedAt = _timeProvider.GetUtcNow();
        await SaveChangesAsync(shift, "PublishSharedShift", transaction, cancellationToken);
        return await MapShiftToDtoAsync(shift, cancellationToken);
    }

    public async Task<SharedExamShiftDto> OpenAsync(Guid shiftId, uint revision, CancellationToken cancellationToken)
    {
        GetCurrentExaminerId();
        // Read and authenticate package before acquiring the write lock; recheck its immutable identity under lock.
        var initial = await GetActiveSelectionAsync(shiftId, cancellationToken);
        var content = await _snapshotReader.ReadAsync(initial.PaperVersionId, cancellationToken);
        await _snapshotReader.ValidateAssetsAsync(content, cancellationToken);
        _shiftRepository.ClearTracking();
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        if (shift.OpenedAt is not null)
        {
            return await MapShiftToDtoAsync(shift, cancellationToken);
        }

        EnsureRevision(shift, revision);
        Require(shift.PublishedAt is not null && shift.Status == ExamShiftStatus.Planned, "Publish the shift before opening.");
        var selected = await GetActiveSelectionAsync(shiftId, cancellationToken);
        Require(selected.PaperVersionId == content.VersionId && selected.ConsumedAt is null && selected.PaperVersion.Status == PaperVersionStatus.Reserved, "Paper selection changed or was consumed.");
        var now = _timeProvider.GetUtcNow();
        var rooms = await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken);
        Require(rooms.Count > 0, "A shift needs rooms.");
        foreach (var schedule in rooms)
        {
            Require(schedule.Status == ExamScheduleStatus.Published && schedule.EffectiveRoom.IsActive && now >= shift.StartsAt && now >= schedule.EntryOpensAt && now < schedule.EntryClosesAt && now < shift.EndsAt, "Every room must be published, active and within the opening window.");
        }

        foreach (var schedule in rooms)
        {
            schedule.Status = ExamScheduleStatus.Open;
            schedule.OpenedAt = now;
            schedule.OpenedBy = GetCurrentExaminerId();
            schedule.ExamPaperId = selected.PaperVersion.ExamPaperId;
        }

        selected.ConsumedAt = now;
        selected.PaperVersion.Status = PaperVersionStatus.Consumed;
        shift.OpenedAt = now;
        shift.OpenedBy = GetCurrentExaminerId();
        await SaveChangesAsync(shift, "OpenSharedShift", transaction, cancellationToken);
        foreach (var schedule in rooms)
        {
            _changes?.Publish(schedule.ExamScheduleId, ExamRoomChangeKind.RoomOpened);
        }
        return await MapShiftToDtoAsync(shift, cancellationToken);
    }

    public async Task<SharedExamShiftDto> EndEarlyAsync(Guid shiftId, uint revision, CancellationToken cancellationToken)
    {
        Require(_attemptFinalizer is not null && _attendanceFinalizer is not null,
            "Exam finalization is unavailable.");
        var examinerId = GetCurrentExaminerId();
        List<Guid> scheduleIds;
        await using (var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken))
        {
            var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
            if (shift.SharedExamSubject?.Subject?.UniversityId != _accessContext.UniversityId)
            {
                throw new ExamAuthoringException(ExamError.NotFound, "Shared shift not found.");
            }
            var schedules = await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken);
            Require(schedules.Count > 0, "The shift has no exam rooms.");
            scheduleIds = schedules.Select(schedule => schedule.ExamScheduleId).ToList();
            if (shift.Status == ExamShiftStatus.Completed && schedules.All(schedule => schedule.Status == ExamScheduleStatus.Closed))
            {
                return await MapShiftToDtoAsync(shift, cancellationToken);
            }

            if (shift.Status != ExamShiftStatus.Completed)
            {
                EnsureRevision(shift, revision);
                var now = _timeProvider.GetUtcNow();
                now = now.AddTicks(-(now.Ticks % 10));
                Require(shift.Status == ExamShiftStatus.Planned && shift.OpenedAt.HasValue &&
                    schedules.All(schedule => schedule.Status == ExamScheduleStatus.Open),
                    "Only a fully opened shift can be ended early.");
                Require(now > shift.StartsAt && now < shift.EndsAt,
                    "The shift must be in progress to end it early.");
                var attempts = await _shiftRepository.GetActiveAttemptsAsync(shiftId, cancellationToken);
                Require(attempts.All(attempt => now > attempt.StartedAt),
                    "A newly started attempt is still being saved. Retry shortly.");
                shift.EndsAt = now;
                shift.Status = ExamShiftStatus.Completed;
                foreach (var attempt in attempts)
                {
                    attempt.DeadlineAt = attempt.DeadlineAt < now ? attempt.DeadlineAt : now;
                    attempt.ShiftEndsAt = now;
                }

                await SaveChangesAsync(shift, "EndSharedShiftEarly", transaction, cancellationToken);
            }
        }

        // The shortened deadlines stop new writes before submissions are finalized.
        // Repeating this phase is safe if a worker or an earlier request already finalized a student.
        foreach (var scheduleId in scheduleIds)
        {
            await _attemptFinalizer!.FinalizeExpiredAsync(scheduleId, examinerId, cancellationToken);
            await _attendanceFinalizer!.FinalizeAsync(scheduleId, cancellationToken);
        }

        await using (var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken))
        {
            var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
            if (shift.SharedExamSubject?.Subject?.UniversityId != _accessContext.UniversityId)
            {
                throw new ExamAuthoringException(ExamError.NotFound, "Shared shift not found.");
            }
            var schedules = await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken);
            var activeAttempts = await _shiftRepository.GetActiveAttemptsAsync(shiftId, cancellationToken);
            Require(shift.Status == ExamShiftStatus.Completed && activeAttempts.Count == 0,
                "Active attempts must be submitted before closing the shift.");
            if (schedules.All(schedule => schedule.Status == ExamScheduleStatus.Closed))
            {
                return await MapShiftToDtoAsync(shift, cancellationToken);
            }

            Require(schedules.All(schedule => schedule.Status is ExamScheduleStatus.Open or ExamScheduleStatus.Closed),
                "Only opened exam rooms can be closed.");
            var now = _timeProvider.GetUtcNow();
            now = now.AddTicks(-(now.Ticks % 10));
            foreach (var schedule in schedules.Where(schedule => schedule.Status == ExamScheduleStatus.Open))
            {
                schedule.Status = ExamScheduleStatus.Closed;
                schedule.ClosedAt = now;
                _authoringRepository.AddAudit(new AuditLog
                {
                    ActorId = examinerId,
                    EntityId = schedule.ExamScheduleId,
                    EntityType = "ExamSchedule",
                    Action = "CloseExamRoomAfterEarlyEnd",
                    Changes = JsonSerializer.Serialize(new { universityId = _accessContext.UniversityId, shiftId })
                });
            }

            await SaveChangesAsync(shift, "CompleteSharedShiftEarly", transaction, cancellationToken);
            foreach (var schedule in schedules)
            {
                _changes?.Publish(schedule.ExamScheduleId, ExamRoomChangeKind.RoomClosed);
            }
            return await MapShiftToDtoAsync(shift, cancellationToken);
        }
    }

    public async Task<SharedExamShiftDto> CancelAsync(Guid shiftId, uint revision, CancellationToken cancellationToken)
    {
        await using var transaction = await _schedulingRepository.BeginSchedulingAsync(cancellationToken);
        var shift = await GetSharedShiftAsync(shiftId, cancellationToken);
        if (shift.Status == ExamShiftStatus.Cancelled)
        {
            return await MapShiftToDtoAsync(shift, cancellationToken);
        }

        EnsureRevision(shift, revision);
        Require(shift.OpenedAt is null, "An opened shift must be closed through room operations; its version remains consumed.");
        foreach (var schedule in await _shiftRepository.GetSchedulesAsync(shiftId, cancellationToken))
        {
            Require(schedule.OpenedAt is null, "An opened room cannot be cancelled.");
            schedule.Status = ExamScheduleStatus.Cancelled;
            foreach (var e in await _schedulingRepository.GetEnrollmentsAsync(schedule.ExamScheduleId, cancellationToken))
            {
                e.Status = ExamEnrollmentStatus.Cancelled;
            }

            foreach (var a in await _schedulingRepository.GetInvigilatorsAsync(schedule.ExamScheduleId, cancellationToken))
            {
                a.Status = InvigilatorAssignmentStatus.Cancelled;
            }
        }

        var active = (await _shiftRepository.GetPaperSelectionsAsync(shiftId, cancellationToken)).SingleOrDefault(s => s.ReleasedAt is null);
        if (active is not null)
        {
            Require(active.ConsumedAt is null, "A consumed version cannot return to the pool.");
            active.ReleasedAt = _timeProvider.GetUtcNow();
            active.PaperVersion.Status = PaperVersionStatus.Available;
        }

        shift.Status = ExamShiftStatus.Cancelled;
        await SaveChangesAsync(shift, "CancelSharedShift", transaction, cancellationToken);
        return await MapShiftToDtoAsync(shift, cancellationToken);
    }
}
