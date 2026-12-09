using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class PostgresSchedulingTests
{
    private sealed class NoPublicationExpected : LearnAble.BE.Services.Interfaces.IExamScheduleNotificationService
    {
        public Task StagePublishedAsync(Guid scheduleId, bool newlyPublished, CancellationToken ct) => throw new InvalidOperationException("This repository-only reservation test must not publish a schedule.");
    }

    private sealed class NoAvailabilityExpected : LearnAble.BE.Services.Interfaces.IInvigilationSchedulingPolicy
    {
        public Task<InvigilationSelectionCheckDto> CheckAsync(
        Guid slotId,
        Guid examSubjectId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        List<Guid> lecturerIds,
        Guid? exceptScheduleId,
        CancellationToken ct
    ) => throw new InvalidOperationException("Unlinked reservation tests must not invoke availability policy.");
    }

    private sealed record Scope(Guid? UniversityId, bool IsSystemAdministrator = false) : IUniversityContext;
    private sealed record Scenario(
    Guid UniversityId,
    Guid StudentId,
    Guid LecturerId,
    Guid FirstSchedule,
    Guid SecondSchedule
);
    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }

        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
    }

    private static async Task<Scenario> SetupAsync()
    {
        await using var db = new LearnAbleDbContext(Options());
        var source = await db.StudentProfiles.Include(profile => profile.AppUser).FirstAsync(profile => profile.EnrollmentStatus == EnrollmentStatus.Studying && profile.AppUser.Status == UserStatus.Active);
        var university = source.AppUser.UniversityId!.Value;
        AppUser User(UserRole role) => new()
        {
            UniversityId = university,
            Role = role,
            Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..15],
            Email = $"{Guid.NewGuid():N}@example.com"};
        // Each test owns its people as well as its rooms. Reusing seeded people
        // with random dates can collide with data from previous test runs.
        var lecturerUser = User(UserRole.Lecturer);
        var studentUser = User(UserRole.Student);
        var lecturer = new LecturerProfile
        {
            UserId = lecturerUser.UserId
        };
        var student = new StudentProfile
        {
            UserId = studentUser.UserId,
            MajorId = source.MajorId,
            CurriculumId = source.CurriculumId,
            IntakeYear = source.IntakeYear
        };
        db.AddRange(lecturerUser, studentUser, lecturer, student);
        var subject = await db.Subjects.FirstAsync(x => x.UniversityId == university);
        var examiner = new AppUser
        {
            UniversityId = university,
            Role = UserRole.Examiner,
            Status = UserStatus.Active,
            UserCode = Guid.NewGuid().ToString("N")[..15],
            Email = $"{Guid.NewGuid():N}@example.com"};
        db.Add(examiner);
        var start = DateTimeOffset.UtcNow.AddDays(30).ToUniversalTime();
        var semester = new Semester
        {
            UniversityId = university,
            SemesterCode = Guid.NewGuid().ToString("N")[..8],
            StartDate = DateOnly.FromDateTime(start.AddDays(-1).DateTime),
            EndDate = DateOnly.FromDateTime(start.AddDays(2).DateTime)
        };
        var type = new ExamType { UniversityId = university,
            Code = Guid.NewGuid().ToString("N"),
            Name = "Scheduling integration"
        };
        var exam = new ExamSubject
        {
            SubjectId = subject.SubjectId,
            SemesterId = semester.SemesterId,
            ExamTypeId = type.ExamTypeId,
            CreatedBy = examiner.UserId,
            DurationMinutes = 60,
            Status = ExamSubjectStatus.Ready
        };
        db.AddRange(semester, type, exam);
        var schedules = new List<ExamSchedule>();
        for (var index = 0; index < 2; index++)
        {
            var room = new ExamRoom
            {
                UniversityId = university,
                RoomCode = Guid.NewGuid().ToString("N"),
                Name = "Race room"
            };
            var seat = new RoomSeat
            {
                ExamRoomId = room.ExamRoomId,
                SeatCode = "A1",
                RowNumber = 1,
                ColumnNumber = 1,
                HasComputer = true
            };
            var shift = new ExamShift
            {
                ExamRoomId = room.ExamRoomId,
                Name = "Race shift",
                StartsAt = start,
                EndsAt = start.AddHours(2)
            };
            var schedule = new ExamSchedule
            {
                ExamSubjectId = exam.ExamSubjectId,
                ExamShiftId = shift.ExamShiftId,
                EntryOpensAt = start,
                EntryClosesAt = start.AddMinutes(10)
            };
            db.AddRange(room, seat, shift, schedule);
            schedules.Add(schedule);
        }

        await db.SaveChangesAsync();
        return new Scenario(university, student.UserId, lecturer.UserId, schedules[0].ExamScheduleId, schedules[1].ExamScheduleId);
    }

    [PostgresExamFact]
    public async Task ConcurrentStudentAndLecturerReservations_OnlyOneScheduleWins()
    {
        var scenario = await SetupAsync();
        async Task<bool> EnrollAsync(Guid scheduleId)
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamSchedulingService(new ExamSchedulingRepository(db), new NoPublicationExpected(), new NoAvailabilityExpected());
            try
            {
                await service.AddEnrollmentsAsync(scheduleId, new AddExamEnrollmentsRequest(new List<ExamEnrollmentSelection> { new(scenario.StudentId) }), CancellationToken.None);
                return true;
            }
            catch (ExamSchedulingException exception)when (exception.Error == ExamSchedulingError.Conflict)
            {
                return false;
            }
        }

        var enrollments = await Task.WhenAll(EnrollAsync(scenario.FirstSchedule), EnrollAsync(scenario.SecondSchedule));
        Assert.Single(enrollments, x => x);
        async Task<bool> AssignAsync(Guid scheduleId)
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamSchedulingService(new ExamSchedulingRepository(db), new NoPublicationExpected(), new NoAvailabilityExpected());
            try
            {
                await service.SetInvigilatorsAsync(scheduleId, new SetInvigilatorsRequest(new List<InvigilatorSelection> { new(scenario.LecturerId, LearnAble.BE.Services.Enums.InvigilatorRole.Chief) }), CancellationToken.None);
                return true;
            }
            catch (ExamSchedulingException exception)when (exception.Error == ExamSchedulingError.Conflict)
            {
                return false;
            }
        }

        var assignments = await Task.WhenAll(AssignAsync(scenario.FirstSchedule), AssignAsync(scenario.SecondSchedule));
        Assert.Single(assignments, x => x);
    }

    [PostgresExamFact]
    public async Task ConcurrentSeatAllocation_IsIdempotent_AndCannotAssignForeignRoomSeat()
    {
        var scenario = await SetupAsync();
        await using (var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId)))
        {
            var service = new ExamSchedulingService(new ExamSchedulingRepository(db), new NoPublicationExpected(), new NoAvailabilityExpected());
            await service.AddEnrollmentsAsync(scenario.FirstSchedule, new AddExamEnrollmentsRequest(new List<ExamEnrollmentSelection> { new(scenario.StudentId) }), CancellationToken.None);
        }

        async Task<Guid> AllocateAsync()
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamSchedulingService(new ExamSchedulingRepository(db), new NoPublicationExpected(), new NoAvailabilityExpected());
            var sheets = await service.AllocateSeatsAsync(scenario.FirstSchedule, CancellationToken.None);
            return Assert.Single(sheets).StudentExamSheetId;
        }

        var ids = await Task.WhenAll(AllocateAsync(), AllocateAsync());
        Assert.Equal(ids[0], ids[1]);
        await using var verification = new LearnAbleDbContext(Options());
        var sheet = await verification.StudentExamSheets.SingleAsync(x => x.Enrollment.ExamScheduleId == scenario.FirstSchedule);
        var otherRoom = await verification.ExamSchedules.Where(x => x.ExamScheduleId == scenario.SecondSchedule).Select(x => x.ExamShift.ExamRoomId).SingleAsync();
        sheet.SeatId = await verification.RoomSeats.Where(x => x.ExamRoomId == otherRoom).Select(x => x.SeatId).SingleAsync();
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => verification.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }

    [PostgresExamFact]
    public async Task SchedulingTablesContainExpectedFields()
    {
        var expected = new Dictionary<string, int>
        {
            ["exam_room"] = 7,
            ["room_seat"] = 9,
            ["exam_shift"] = 10,
            ["exam_schedule"] = 17,
            ["exam_enrollment"] = 9,
            ["invigilator_assignment"] = 6,
            ["student_exam_sheet"] = 12
        };
        await using var db = new LearnAbleDbContext(Options());
        await db.Database.OpenConnectionAsync();
        foreach (var table in expected)
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'public' AND table_name = @table";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "table";
            parameter.Value = table.Key;
            command.Parameters.Add(parameter);
            Assert.Equal(table.Value, Convert.ToInt32(await command.ExecuteScalarAsync()));
        }
    }
}
