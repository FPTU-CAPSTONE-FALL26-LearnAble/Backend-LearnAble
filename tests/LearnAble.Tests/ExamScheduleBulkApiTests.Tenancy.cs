using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Tenancy;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed partial class ExamScheduleBulkApiTests
{
    private sealed record BulkScope(Guid? UniversityId, bool IsSystemAdministrator = false) : IUniversityContext;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pending_Parent_Graph_Cannot_Bypass_University_Or_Seat_Room_Validation(bool foreignRoom)
    {
        var s = await Setup();
        Guid shiftRoom;
        Guid seatId;
        await using (var setup = new LearnAbleDbContext(_factory.DatabaseOptions))
        {
            var school = await setup.Universities.FirstAsync(school => school.UniversityId != s.Examiner.UniversityId);
            var foreign = new ExamRoom { UniversityId = school.UniversityId, RoomCode = Guid.NewGuid().ToString("N")[..12], Name = "Foreign" };
            setup.Add(foreign);
            await setup.SaveChangesAsync();
            shiftRoom = foreignRoom ? foreign.ExamRoomId : s.Request.RoomIds[0];
            seatId = (await setup.RoomSeats.FirstAsync(seat => seat.ExamRoomId == s.Request.RoomIds[1])).SeatId;
        }
        await using var db = new LearnAbleDbContext(_factory.DatabaseOptions, new BulkScope(s.Examiner.UniversityId));
        var shift = new ExamShift { ExamRoomId = shiftRoom, Name = "Invalid", StartsAt = s.Request.StartsAt, EndsAt = s.Request.EndsAt };
        var schedule = new ExamSchedule { ExamSubjectId = s.Request.ExamSubjectId, ExamShiftId = shift.ExamShiftId, ExamShift = shift,
            EntryOpensAt = s.Request.EntryOpensAt, EntryClosesAt = s.Request.EntryClosesAt };
        var enrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, ExamSchedule = schedule, StudentId = s.Students[0].UserId };
        db.AddRange(shift, schedule, enrollment, new StudentExamSheet { EnrollmentId = enrollment.EnrollmentId, Enrollment = enrollment, SeatId = seatId });
        await Assert.ThrowsAsync<UniversityAccessException>(() => db.SaveChangesAsync());
        await using var check = new LearnAbleDbContext(_factory.DatabaseOptions);
        Assert.False(await check.ExamSchedules.AnyAsync(item => item.ExamScheduleId == schedule.ExamScheduleId));
    }
}
