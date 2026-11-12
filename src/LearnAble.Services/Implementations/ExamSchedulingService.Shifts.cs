using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService
{
    public async Task<PagedResult<ExamShiftDto>> GetShiftsAsync(ExamSchedulingQuery query, CancellationToken cancellationToken)
    {
        return MapPage(await _repository.GetShiftsAsync(Filter(query), cancellationToken), query, MapShift);
    }

    public async Task<ExamShiftDto> GetShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        return MapShift(Found(await _repository.GetShiftAsync(id, cancellationToken)));
    }

    private async Task<ExamRoom> ValidateShiftAsync(ExamShiftRequest request, Guid? id, CancellationToken cancellationToken)
    {
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim().Length <= 250, "Shift name is required and cannot exceed 250 characters.");
        Require(request.StartsAt < request.EndsAt, "Shift start must be earlier than its end.");
        Require(request.StartsAt > DateTimeOffset.UtcNow, "A shift must start in the future.");
        var room = Found(await _repository.GetRoomAsync(request.ExamRoomId, cancellationToken));
        Require(room.IsActive, "Room is inactive.", ExamSchedulingError.Conflict);
        Require(
            !await _repository.ShiftOverlapsAsync(request.ExamRoomId, request.StartsAt.ToUniversalTime(), request.EndsAt.ToUniversalTime(), id, cancellationToken),
            "Room has another overlapping shift.",
            ExamSchedulingError.Conflict
        );
        return room;
    }

    public Task<ExamShiftDto> CreateShiftAsync(ExamShiftRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var room = await ValidateShiftAsync(request, null, cancellationToken);
            var shift = new ExamShift
            {
                ExamRoomId = room.ExamRoomId,
                ExamRoom = room
            };
            ApplyShift(shift, request);
            _repository.AddShift(shift);
            return MapShift(shift);
        },
            cancellationToken
        );
    }

    public Task<ExamShiftDto> UpdateShiftAsync(Guid id, ExamShiftRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var shift = Found(await _repository.GetShiftAsync(id, cancellationToken));
            Require(!shift.SharedExamSubjectId.HasValue, "Use the shared shift lifecycle endpoint.", ExamSchedulingError.Conflict);
            Require(shift.Status == ExamShiftStatus.Planned, "Only a planned shift can be edited.", ExamSchedulingError.Conflict);
            Require(
                !await _repository.ShiftHasSchedulesAsync(id, cancellationToken),
                "A referenced shift cannot be edited. Delete the Draft schedule first.",
                ExamSchedulingError.Conflict
            );
            var room = await ValidateShiftAsync(request, id, cancellationToken);
            shift.ExamRoom = room;
            shift.ExamRoomId = room.ExamRoomId;
            ApplyShift(shift, request);
            return MapShift(shift);
        },
            cancellationToken
        );
    }

    private static void ApplyShift(ExamShift shift, ExamShiftRequest request)
    {
        shift.Name = request.Name.Trim();
        shift.StartsAt = request.StartsAt.ToUniversalTime();
        shift.EndsAt = request.EndsAt.ToUniversalTime();
    }

    public async Task DeleteShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        await WriteAsync(
            async () =>
        {
            var shift = Found(await _repository.GetShiftAsync(id, cancellationToken));
            Require(!shift.SharedExamSubjectId.HasValue, "Use the shared shift lifecycle endpoint.", ExamSchedulingError.Conflict);
            Require(!await _repository.ShiftHasSchedulesAsync(id, cancellationToken), "Shift is referenced by a schedule.", ExamSchedulingError.Conflict);
            _repository.RemoveShift(shift);
            return true;
        },
            cancellationToken
        );
    }

    public Task<ExamShiftDto> CancelShiftAsync(Guid id, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var shift = Found(await _repository.GetShiftAsync(id, cancellationToken));
            Require(!shift.SharedExamSubjectId.HasValue, "Use the shared shift lifecycle endpoint.", ExamSchedulingError.Conflict);
            Require(
                !await _repository.ShiftHasActiveSchedulesAsync(id, cancellationToken),
                "Cancel referenced schedules before cancelling the shift.",
                ExamSchedulingError.Conflict
            );
            Require(shift.Status != ExamShiftStatus.Completed, "A completed shift cannot be cancelled.", ExamSchedulingError.Conflict);
            shift.Status = ExamShiftStatus.Cancelled;
            return MapShift(shift);
        },
            cancellationToken
        );
    }
}
