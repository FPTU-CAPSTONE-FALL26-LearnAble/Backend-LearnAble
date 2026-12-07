using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;

namespace LearnAble.BE.Services.Implementations;
public sealed partial class ExamSchedulingService : IExamSchedulingService
{
    private readonly IExamSchedulingRepository _repository;
    private readonly IExamScheduleNotificationService _notifications;
    private readonly IInvigilationSchedulingPolicy _availability;
    private readonly IQuestionImageStorage? _shiftImageStorage;
    private readonly IUniversityAccessContext? _access;
    private readonly TimeProvider _time;
    public ExamSchedulingService(IExamSchedulingRepository repository, IExamScheduleNotificationService notifications, IInvigilationSchedulingPolicy availability,
        IQuestionImageStorage? shiftImageStorage = null, IUniversityAccessContext? access = null, TimeProvider? time = null)
    {
        _repository = repository;
        _notifications = notifications;
        _availability = availability;
        _shiftImageStorage = shiftImageStorage;
        _access = access;
        _time = time ?? TimeProvider.System;
    }

    private static void Require(bool condition, string message, ExamSchedulingError error = ExamSchedulingError.InvalidRequest)
    {
        if (!condition)
        {
            throw new ExamSchedulingException(error, message);
        }
    }

    private static T Found<T>(T? entity)
        where T : class
    {
        return entity ?? throw new ExamSchedulingException(ExamSchedulingError.NotFound, "Resource not found in the university.");
    }

    private static void EnsureDraft(ExamSchedule schedule)
    {
        Require(schedule.Status == ExamScheduleStatus.Draft, "Only a Draft schedule can be edited. Cancel and create a replacement for a published schedule.", ExamSchedulingError.Conflict);
    }

    private async Task<T> WriteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await using var transaction = await _repository.BeginSchedulingAsync(cancellationToken);
        var result = await action();
        await _repository.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result;
    }

    private static void ValidateQuery(ExamSchedulingQuery query)
    {
        Require(query.Page > 0 && query.PageSize is >= 1 and <= 100, "Page must be positive and pageSize must be between 1 and 100.");
        Require(!query.From.HasValue || !query.To.HasValue || query.From < query.To, "from must be earlier than to.");
    }

    private static ExamSchedulingFilter Filter(ExamSchedulingQuery query)
    {
        ValidateQuery(query);
        return new ExamSchedulingFilter(query.Page, query.PageSize, query.From?.ToUniversalTime(), query.To?.ToUniversalTime(), query.RoomId, query.ExamSubjectId);
    }

    private static PagedResult<TDto> MapPage<TEntity, TDto>(Page<TEntity> page, ExamSchedulingQuery query, Func<TEntity, TDto> map)
    {
        return new PagedResult<TDto>
        {
            Items = page.Items.Select(map).ToList(),
            TotalCount = page.TotalCount,
            PageNumber = query.Page,
            PageSize = query.PageSize
        };
    }

    private static ExamRoomDto MapRoom(ExamRoom room)
    {
        return new(
            room.ExamRoomId,
            room.UniversityId,
            room.RoomCode,
            room.Name,
            room.Building,
            room.Floor,
            room.IsActive
        );
    }

    private static RoomSeatDto MapSeat(RoomSeat seat)
    {
        return new(
            seat.SeatId,
            seat.ExamRoomId,
            seat.SeatCode,
            seat.RowNumber,
            seat.ColumnNumber,
            seat.IsAvailable,
            seat.HasComputer,
            seat.HasCamera,
            seat.Notes
        );
    }

    private static ExamShiftDto MapShift(ExamShift shift)
    {
        return new(
            shift.ExamShiftId,
            shift.ExamRoomId,
            shift.ExamRoom.Name,
            shift.Name,
            shift.StartsAt,
            shift.EndsAt,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(shift.Status)
        );
    }

    private static ExamScheduleDto MapSchedule(ExamSchedule schedule)
    {
        return new(
            schedule.ExamScheduleId,
            schedule.ExamSubjectId,
            schedule.ExamSubject.Name,
            schedule.ExamShiftId,
            schedule.EffectiveRoomId,
            schedule.EffectiveRoom.Name,
            schedule.ExamShift.StartsAt,
            schedule.ExamShift.EndsAt,
            schedule.EntryOpensAt,
            schedule.EntryClosesAt,
            schedule.OpenedAt,
            schedule.OpenedBy,
            schedule.ClosedAt,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(schedule.Status),
            schedule.InvigilationSlotId
        );
    }

    private static ExamEnrollmentDto MapEnrollment(ExamEnrollment enrollment)
    {
        return new(
            enrollment.EnrollmentId,
            enrollment.ExamScheduleId,
            enrollment.StudentId,
            enrollment.Student.AppUser.FullName,
            enrollment.ExtraTimeMinutes,
            enrollment.AccommodationNotes,
            enrollment.RegisteredAt,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(enrollment.Status)
        );
    }

    private static InvigilatorAssignmentDto MapInvigilator(InvigilatorAssignment assignment)
    {
        return new(
            assignment.AssignmentId,
            assignment.ExamScheduleId,
            assignment.LecturerId,
            assignment.Lecturer.AppUser.FullName,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(assignment.AssignmentRole),
            assignment.AssignedAt,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(assignment.Status)
        );
    }

    private static ExamSeatAssignmentDto MapSheet(StudentExamSheet sheet)
    {
        return new(
            sheet.StudentExamSheetId,
            sheet.EnrollmentId,
            sheet.Enrollment.StudentId,
            sheet.SeatId,
            sheet.Seat.SeatCode,
            sheet.Seat.RowNumber,
            sheet.Seat.ColumnNumber,
            LearnAble.BE.Services.Mappings.EnumMapping.ToContract(sheet.AttendanceStatus)
        );
    }
}
