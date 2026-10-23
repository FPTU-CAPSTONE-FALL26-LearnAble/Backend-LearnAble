using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService
{
    public async Task<PagedResult<ExamRoomDto>> GetRoomsAsync(ExamSchedulingQuery query, CancellationToken cancellationToken)
    {
        ValidateQuery(query);
        return MapPage(await _repository.GetRoomsAsync(query.Page, query.PageSize, cancellationToken), query, MapRoom);
    }

    public async Task<ExamRoomDto> GetRoomAsync(Guid id, CancellationToken cancellationToken)
    {
        return MapRoom(Found(await _repository.GetRoomAsync(id, cancellationToken)));
    }

    private async Task ValidateRoomAsync(ExamRoomRequest request, Guid? id, CancellationToken cancellationToken)
    {
        Require(request.UniversityId != Guid.Empty, "University is required.");
        Require(!string.IsNullOrWhiteSpace(request.RoomCode) && request.RoomCode.Trim().Length <= 40, "Room code is required and cannot exceed 40 characters.");
        Require(!string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim().Length <= 250, "Room name is required and cannot exceed 250 characters.");
        Require(
            !await _repository.RoomCodeExistsAsync(request.UniversityId, request.RoomCode.Trim().ToUpperInvariant(), id, cancellationToken),
            "Room code already exists in the university.",
            ExamSchedulingError.Conflict
        );
    }

    public Task<ExamRoomDto> CreateRoomAsync(ExamRoomRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            await ValidateRoomAsync(request, null, cancellationToken);
            var room = new ExamRoom();
            ApplyRoom(room, request);
            _repository.AddRoom(room);
            return MapRoom(room);
        },
            cancellationToken
        );
    }

    public Task<ExamRoomDto> UpdateRoomAsync(Guid id, ExamRoomRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var room = Found(await _repository.GetRoomAsync(id, cancellationToken));
            Require(room.UniversityId == request.UniversityId, "A room cannot change university.");
            await ValidateRoomAsync(request, id, cancellationToken);
            Require(
                !await _repository.RoomHasActiveSchedulesAsync(id, cancellationToken),
                "A room used by an active schedule cannot be changed.",
                ExamSchedulingError.Conflict
            );
            ApplyRoom(room, request);
            return MapRoom(room);
        },
            cancellationToken
        );
    }

    private static void ApplyRoom(ExamRoom room, ExamRoomRequest request)
    {
        room.UniversityId = request.UniversityId;
        room.RoomCode = request.RoomCode.Trim().ToUpperInvariant();
        room.Name = request.Name.Trim();
        room.Building = request.Building?.Trim();
        room.Floor = request.Floor;
        room.IsActive = request.IsActive;
    }

    public async Task DeleteRoomAsync(Guid id, CancellationToken cancellationToken)
    {
        await WriteAsync(
            async () =>
        {
            var room = Found(await _repository.GetRoomAsync(id, cancellationToken));
            Require(!await _repository.RoomHasShiftsAsync(id, cancellationToken), "Room is referenced by a shift. Deactivate it instead.", ExamSchedulingError.Conflict);
            Require((await _repository.GetSeatsAsync(id, cancellationToken)).Count == 0, "Delete unused seats before deleting the room.", ExamSchedulingError.Conflict);
            _repository.RemoveRoom(room);
            return true;
        },
            cancellationToken
        );
    }

    public async Task<List<RoomSeatDto>> GetSeatsAsync(Guid roomId, CancellationToken cancellationToken)
    {
        Found(await _repository.GetRoomAsync(roomId, cancellationToken));
        return (await _repository.GetSeatsAsync(roomId, cancellationToken)).Select(MapSeat).ToList();
    }

    private async Task ValidateSeatAsync(Guid roomId, Guid? seatId, RoomSeatRequest request, CancellationToken cancellationToken)
    {
        Found(await _repository.GetRoomAsync(roomId, cancellationToken));
        Require(request.RowNumber > 0 && request.ColumnNumber > 0, "Seat row and column must be positive.");
        Require(!string.IsNullOrWhiteSpace(request.SeatCode) && request.SeatCode.Trim().Length <= 40, "Seat code is required and cannot exceed 40 characters.");
        var seats = await _repository.GetSeatsAsync(roomId, cancellationToken);
        Require(
            !seats.Any(x => x.SeatId != seatId && (x.SeatCode == request.SeatCode.Trim().ToUpperInvariant() || (x.RowNumber == request.RowNumber && x.ColumnNumber == request.ColumnNumber))),
            "Seat code or position already exists in the room.",
            ExamSchedulingError.Conflict
        );
    }

    public Task<RoomSeatDto> CreateSeatAsync(Guid roomId, RoomSeatRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            await ValidateSeatAsync(roomId, null, request, cancellationToken);
            var seat = new RoomSeat
            {
                ExamRoomId = roomId
            };
            ApplySeat(seat, request);
            _repository.AddSeat(seat);
            return MapSeat(seat);
        },
            cancellationToken
        );
    }

    public Task<RoomSeatDto> UpdateSeatAsync(Guid roomId, Guid seatId, RoomSeatRequest request, CancellationToken cancellationToken)
    {
        return WriteAsync(
            async () =>
        {
            var seat = Found(await _repository.GetSeatAsync(roomId, seatId, cancellationToken));
            await ValidateSeatAsync(roomId, seatId, request, cancellationToken);
            Require(
                !await _repository.RoomHasActiveSchedulesAsync(roomId, cancellationToken),
                "Seats of a room used by an active schedule cannot be changed.",
                ExamSchedulingError.Conflict
            );
            Require(!await _repository.SeatHasSheetsAsync(seatId, cancellationToken), "A previously assigned seat cannot be changed.", ExamSchedulingError.Conflict);
            ApplySeat(seat, request);
            return MapSeat(seat);
        },
            cancellationToken
        );
    }

    private static void ApplySeat(RoomSeat seat, RoomSeatRequest request)
    {
        seat.SeatCode = request.SeatCode.Trim().ToUpperInvariant();
        seat.RowNumber = request.RowNumber;
        seat.ColumnNumber = request.ColumnNumber;
        seat.IsAvailable = request.IsAvailable;
        seat.HasComputer = request.HasComputer;
        seat.HasCamera = request.HasCamera;
        seat.Notes = request.Notes?.Trim();
    }

    public async Task DeleteSeatAsync(Guid roomId, Guid seatId, CancellationToken cancellationToken)
    {
        await WriteAsync(
            async () =>
        {
            var seat = Found(await _repository.GetSeatAsync(roomId, seatId, cancellationToken));
            Require(!await _repository.SeatHasSheetsAsync(seatId, cancellationToken), "Seat is already referenced by an exam sheet.", ExamSchedulingError.Conflict);
            _repository.RemoveSeat(seat);
            return true;
        },
            cancellationToken
        );
    }
}
