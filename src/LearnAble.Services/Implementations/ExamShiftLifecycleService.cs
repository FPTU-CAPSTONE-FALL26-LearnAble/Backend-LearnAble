using System.Security.Cryptography;
using System.Text.Json;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Exams;
using LearnAble.BE.Services.Interfaces;
namespace LearnAble.BE.Services.Implementations;

public sealed class ExamShiftLifecycleService(IExamShiftLifecycleRepository repository, IExamSchedulingRepository scheduling,
    IExamAuthoringRepository authoring, IExamSchedulingService validation, IExamSnapshotReader snapshots,
    IExamScheduleNotificationService notifications, IUniversityAccessContext access, TimeProvider time) : IExamShiftLifecycleService
{
    private static void Require(bool condition, string message)
    { if (!condition) throw new ExamAuthoringException(ExamError.Conflict, message); }
    private Guid Actor()
    {
        if (access.Role != "Examiner" || access.UserId is not Guid actor) throw new AccessDeniedException("An Examiner account is required.");
        return actor;
    }
    private static void Revision(ExamShift shift, uint expected)
    { if (shift.Revision != expected) throw new ExamAuthoringException(ExamError.PreconditionFailed, "Shift changed. Reload and retry."); }
    private async Task<ExamShift> Shift(Guid id, CancellationToken ct)
    {
        Actor();
        var shift = await repository.GetAsync(id, ct);
        if (shift?.SharedExamSubjectId is null) throw new ExamAuthoringException(ExamError.NotFound, "Shared shift not found.");
        return shift;
    }
    private async Task<SharedExamShiftDto> Map(ExamShift shift, CancellationToken ct) => new(shift.ExamShiftId, shift.Name, shift.StartsAt, shift.EndsAt,
        shift.PublishedAt, shift.OpenedAt, shift.Status == ExamShiftStatus.Cancelled ? "Cancelled" : shift.Status == ExamShiftStatus.Completed ? "Closed" : shift.OpenedAt.HasValue ? "Open" : shift.PublishedAt.HasValue ? "Published" : "Draft", shift.Revision, (await repository.RoomsAsync(shift.ExamShiftId, ct)).Select(s => s.ExamScheduleId).ToList(), shift.SharedExamSubjectId!.Value);
    private static ShiftPaperSelectionDto Map(ExamShiftPaperSelection s) => new(s.SelectionId, s.ExamShiftId, s.PaperVersionId, s.OperationId, s.SelectedAt, s.ReleasedAt, s.ConsumedAt);
    private void Audit(ExamShift shift, string action) => authoring.AddAudit(new AuditLog
    {
        ActorId = Actor(),
        EntityId = shift.ExamShiftId,
        EntityType = "ExamShift",
        Action = action,
        Changes = JsonSerializer.Serialize(new { universityId = access.UniversityId })
    });
    private async Task Save(ExamShift shift, string action, IRepositoryTransaction? tx, CancellationToken ct)
    { repository.Touch(shift); Audit(shift, action); await authoring.SaveAsync(ct); if (tx is not null) await tx.CommitAsync(ct); }
    private async Task<ExamShiftPaperSelection> Active(Guid id, CancellationToken ct) =>
        (await repository.SelectionsAsync(id, ct)).SingleOrDefault(s => s.ReleasedAt is null)
        ?? throw new ExamAuthoringException(ExamError.Conflict, "Reserve a paper version for the shift first.");
    public async Task<SharedExamShiftDto> CreateAsync(SharedExamShiftRequest request, CancellationToken ct)
    {
        Actor();
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Length <= 250, "A shift name of at most 250 characters is required.");
        Require(request.RoomIds is { Count: > 0 and <= 100 } && request.RoomIds.Distinct().Count() == request.RoomIds.Count, "Select 1-100 distinct rooms.");
        Require(request.StartsAt > time.GetUtcNow() && request.StartsAt < request.EndsAt, "Shift must start in the future and end later.");
        Require(ExamScheduleTimeRules.EntryWindowFits(request.StartsAt, request.EndsAt, request.EntryOpensAt, request.EntryClosesAt), "Entry window must fit the shift.");
        await using var tx = await scheduling.BeginSchedulingAsync(ct);
        var (exam, rooms) = await Prepare(request, null, ct);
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
        repository.Add(shift);
        foreach (var room in rooms) repository.Add(new ExamSchedule
        {
            ExamShiftId = shift.ExamShiftId,
            ExamShift = shift,
            ExamSubjectId = exam.ExamSubjectId,
            ExamSubject = exam,
            RoomId = room.ExamRoomId,
            Room = room,
            EntryOpensAt = request.EntryOpensAt.ToUniversalTime(),
            EntryClosesAt = request.EntryClosesAt.ToUniversalTime()
        });
        await Save(shift, "CreateSharedShift", tx, ct); return await Map(shift, ct);
    }
    private async Task<(ExamSubject Exam, List<ExamRoom> Rooms)> Prepare(SharedExamShiftRequest request, Guid? exceptShift, CancellationToken ct)
    {
        Actor();
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Length <= 250, "A shift name of at most 250 characters is required.");
        Require(request.RoomIds is { Count: > 0 and <= 100 } && request.RoomIds.All(id => id != Guid.Empty) && request.RoomIds.Distinct().Count() == request.RoomIds.Count, "Select distinct rooms.");
        Require(request.StartsAt > time.GetUtcNow() && request.StartsAt < request.EndsAt, "Shift must start in the future.");
        Require(ExamScheduleTimeRules.EntryWindowFits(request.StartsAt, request.EndsAt, request.EntryOpensAt, request.EntryClosesAt), "Entry window must fit the shift.");
        var exam = await scheduling.GetExamSubjectAsync(request.ExamSubjectId, ct);
        Require(exam is not null && exam.RequiresSealing && exam.Status == ExamSubjectStatus.Ready, "Select an official exam with sealed versions.");
        Require(ExamScheduleTimeRules.DurationFits(request.EndsAt, request.EntryClosesAt, exam!.DurationMinutes, 0), "Shift must fit full duration after entry closes.");
        Require(ExamScheduleTimeRules.WithinSemester(request.StartsAt, request.EndsAt, exam.Semester.StartDate, exam.Semester.EndDate), "Shift must fit the semester.");
        var rooms = new List<ExamRoom>();
        foreach (var roomId in request.RoomIds!)
        {
            var room = await scheduling.GetRoomAsync(roomId, ct);
            Require(room is not null && room.IsActive && room.UniversityId == exam.Subject.UniversityId, "An active room in this university is required.");
            Require(!await repository.RoomConflictAsync(roomId, request.StartsAt, request.EndsAt, exceptShift, ct), "Room has an overlapping schedule.");
            rooms.Add(room!);
        }
        return (exam, rooms);
    }
    public async Task<IReadOnlyList<SharedShiftRoomPreviewDto>> PreviewAsync(SharedExamShiftRequest request, CancellationToken ct)
    {
        var (_, rooms) = await Prepare(request, null, ct);
        var result = new List<SharedShiftRoomPreviewDto>();
        foreach (var room in rooms)
        {
            var seats = await scheduling.GetSeatsAsync(room.ExamRoomId, ct);
            result.Add(new(room.ExamRoomId, room.Name, seats.Count(s => s.IsAvailable && s.HasComputer), seats.Count(s => s.IsAvailable && s.HasComputer && s.HasCamera)));
        }
        return result;
    }
    public async Task<SharedExamShiftDto> UpdateAsync(Guid id, SharedExamShiftRequest request, uint revision, CancellationToken ct)
    {
        await using var tx = await scheduling.BeginSchedulingAsync(ct); var shift = await Shift(id, ct); Revision(shift, revision);
        Require(shift.PublishedAt is null && shift.Status == ExamShiftStatus.Planned, "Only an unpublished shift may be configured.");
        Require(shift.SharedExamSubjectId == request.ExamSubjectId, "Create another shift to change its exam.");
        var (exam, rooms) = await Prepare(request, id, ct);
        var schedules = await repository.RoomsAsync(id, ct);
        foreach (var schedule in schedules)
            Require((await scheduling.GetEnrollmentsAsync(schedule.ExamScheduleId, ct)).Count == 0 && (await scheduling.GetInvigilatorsAsync(schedule.ExamScheduleId, ct)).Count == 0,
                "Configure rooms and timing before assigning students and invigilators.");
        foreach (var schedule in schedules.Where(s => !rooms.Any(r => r.ExamRoomId == s.EffectiveRoomId))) scheduling.RemoveSchedule(schedule);
        foreach (var room in rooms)
        {
            var schedule = schedules.SingleOrDefault(s => s.EffectiveRoomId == room.ExamRoomId);
            if (schedule is null)
            {
                schedule = new ExamSchedule { ExamShiftId = id, ExamShift = shift, ExamSubjectId = exam.ExamSubjectId, ExamSubject = exam, RoomId = room.ExamRoomId, Room = room };
                repository.Add(schedule);
            }
            schedule.EntryOpensAt = request.EntryOpensAt.ToUniversalTime(); schedule.EntryClosesAt = request.EntryClosesAt.ToUniversalTime();
        }
        shift.ExamRoomId = rooms[0].ExamRoomId; shift.ExamRoom = rooms[0]; shift.Name = request.Name.Trim(); shift.StartsAt = request.StartsAt.ToUniversalTime(); shift.EndsAt = request.EndsAt.ToUniversalTime();
        await Save(shift, "ConfigureSharedShift", tx, ct); return await Map(shift, ct);
    }
    public async Task<SharedExamShiftDto> GetAsync(Guid id, CancellationToken ct) => await Map(await Shift(id, ct), ct);
    public async Task<ShiftPaperSelectionDto?> SelectionAsync(Guid id, CancellationToken ct)
    { await Shift(id, ct); var active = (await repository.SelectionsAsync(id, ct)).SingleOrDefault(s => s.ReleasedAt is null); return active is null ? null : Map(active); }
    public async Task<ShiftPaperSelectionDto> ReserveAsync(Guid id, Guid operationId, uint revision, CancellationToken ct)
    {
        Require(operationId != Guid.Empty, "An operationId is required.");
        await using var tx = await scheduling.BeginSchedulingAsync(ct); var shift = await Shift(id, ct);
        var history = await repository.SelectionsAsync(id, ct);
        var retry = history.SingleOrDefault(s => s.OperationId == operationId);
        if (retry is not null) return Map(retry); // Includes released history; an old retry never randomizes again.
        Revision(shift, revision);
        Require(shift.PublishedAt is null && shift.Status == ExamShiftStatus.Planned, "Only unpublished planned shifts can reserve a version.");
        Require(history.All(s => s.ReleasedAt is not null), "This shift already has a reserved version.");
        var candidates = await repository.CandidatesAsync(shift.SharedExamSubjectId!.Value, ct);
        Require(candidates.Count > 0, "No unused compatible version is available.");
        var version = candidates[RandomNumberGenerator.GetInt32(candidates.Count)];
        var schedules = await repository.RoomsAsync(id, ct);
        foreach (var schedule in schedules)
            Require((await scheduling.GetEnrollmentsAsync(schedule.ExamScheduleId, ct)).Count == 0 && (await scheduling.GetInvigilatorsAsync(schedule.ExamScheduleId, ct)).Count == 0 && schedule.InvigilationSlotId is null,
                "Reserve the version before assigning students and invigilators.");
        shift.SharedExamSubjectId = version.ExamPaper.ExamSubjectId; shift.SharedExamSubject = version.ExamPaper.ExamSubject;
        foreach (var schedule in schedules) { schedule.ExamSubjectId = version.ExamPaper.ExamSubjectId; schedule.ExamSubject = version.ExamPaper.ExamSubject; }
        var selection = new ExamShiftPaperSelection
        {
            ExamShiftId = id,
            ExamShift = shift,
            PaperVersionId = version.PaperVersionId,
            PaperVersion = version,
            SelectedBy = Actor(),
            OperationId = operationId,
            SelectedAt = time.GetUtcNow()
        };
        version.Status = PaperVersionStatus.Reserved; repository.Add(selection);
        await Save(shift, "ReserveShiftPaper", tx, ct); return Map(selection);
    }
    public async Task<SharedExamShiftDto> ReleaseAsync(Guid id, uint revision, CancellationToken ct)
    {
        await using var tx = await scheduling.BeginSchedulingAsync(ct); var shift = await Shift(id, ct); Revision(shift, revision);
        Require(shift.PublishedAt is null && shift.OpenedAt is null && shift.Status == ExamShiftStatus.Planned, "Release is allowed only before publishing.");
        var selection = await Active(id, ct); Require(selection.ConsumedAt is null, "A used version cannot be released.");
        selection.ReleasedAt = time.GetUtcNow(); selection.PaperVersion.Status = PaperVersionStatus.Available;
        await Save(shift, "ReleaseShiftPaper", tx, ct); return await Map(shift, ct);
    }
    public async Task<SharedExamShiftDto> PublishAsync(Guid id, uint revision, CancellationToken ct)
    {
        await using var tx = await scheduling.BeginSchedulingAsync(ct); var shift = await Shift(id, ct);
        if (shift.PublishedAt is not null) return await Map(shift, ct);
        Revision(shift, revision); Require(shift.Status == ExamShiftStatus.Planned, "Shift is not planned.");
        var selected = await Active(id, ct); Require(selected.PaperVersion.Status == PaperVersionStatus.Reserved, "Version is not reserved.");
        var rooms = await repository.RoomsAsync(id, ct); Require(rooms.Count > 0, "A shift needs rooms.");
        foreach (var schedule in rooms)
        {
            var check = await validation.ValidateScheduleAsync(schedule.ExamScheduleId, ct);
            Require(check.IsValid, string.Join(" ", check.Errors));
        }
        // Validate every room before changing any status or staging notifications.
        foreach (var schedule in rooms) { schedule.Status = ExamScheduleStatus.Published; await notifications.StagePublishedAsync(schedule.ExamScheduleId, true, ct); }
        shift.PublishedAt = time.GetUtcNow(); await Save(shift, "PublishSharedShift", tx, ct); return await Map(shift, ct);
    }
    public async Task<SharedExamShiftDto> OpenAsync(Guid id, uint revision, CancellationToken ct)
    {
        Actor();
        // Read and authenticate package before acquiring the write lock; recheck its immutable identity under lock.
        var initial = await Active(id, ct); var content = await snapshots.ReadAsync(initial.PaperVersionId, ct);
        await snapshots.ValidateAssetsAsync(content, ct);
        repository.ResetTracking();
        await using var tx = await scheduling.BeginSchedulingAsync(ct); var shift = await Shift(id, ct);
        if (shift.OpenedAt is not null) return await Map(shift, ct);
        Revision(shift, revision);
        Require(shift.PublishedAt is not null && shift.Status == ExamShiftStatus.Planned, "Publish the shift before opening.");
        var selected = await Active(id, ct); Require(selected.PaperVersionId == content.VersionId && selected.ConsumedAt is null && selected.PaperVersion.Status == PaperVersionStatus.Reserved, "Paper selection changed or was consumed.");
        var now = time.GetUtcNow(); var rooms = await repository.RoomsAsync(id, ct); Require(rooms.Count > 0, "A shift needs rooms.");
        foreach (var schedule in rooms)
            Require(schedule.Status == ExamScheduleStatus.Published && schedule.EffectiveRoom.IsActive && now >= shift.StartsAt && now >= schedule.EntryOpensAt && now < schedule.EntryClosesAt && now < shift.EndsAt,
                "Every room must be published, active and within the opening window.");
        foreach (var schedule in rooms)
        { schedule.Status = ExamScheduleStatus.Open; schedule.OpenedAt = now; schedule.OpenedBy = Actor(); schedule.ExamPaperId = selected.PaperVersion.ExamPaperId; }
        selected.ConsumedAt = now; selected.PaperVersion.Status = PaperVersionStatus.Consumed;
        shift.OpenedAt = now; shift.OpenedBy = Actor(); await Save(shift, "OpenSharedShift", tx, ct); return await Map(shift, ct);
    }
    public async Task<SharedExamShiftDto> CancelAsync(Guid id, uint revision, CancellationToken ct)
    {
        await using var tx = await scheduling.BeginSchedulingAsync(ct); var shift = await Shift(id, ct);
        if (shift.Status == ExamShiftStatus.Cancelled) return await Map(shift, ct);
        Revision(shift, revision); Require(shift.OpenedAt is null, "An opened shift must be closed through room operations; its version remains consumed.");
        foreach (var schedule in await repository.RoomsAsync(id, ct))
        {
            Require(schedule.OpenedAt is null, "An opened room cannot be cancelled.");
            schedule.Status = ExamScheduleStatus.Cancelled;
            foreach (var e in await scheduling.GetEnrollmentsAsync(schedule.ExamScheduleId, ct)) e.Status = ExamEnrollmentStatus.Cancelled;
            foreach (var a in await scheduling.GetInvigilatorsAsync(schedule.ExamScheduleId, ct)) a.Status = InvigilatorAssignmentStatus.Cancelled;
        }
        var active = (await repository.SelectionsAsync(id, ct)).SingleOrDefault(s => s.ReleasedAt is null);
        if (active is not null) { Require(active.ConsumedAt is null, "A consumed version cannot return to the pool."); active.ReleasedAt = time.GetUtcNow(); active.PaperVersion.Status = PaperVersionStatus.Available; }
        shift.Status = ExamShiftStatus.Cancelled; await Save(shift, "CancelSharedShift", tx, ct); return await Map(shift, ct);
    }
}
