using System.Text.Json;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Tenancy;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamRoomOperationTests
{
    private sealed record Scope(Guid? UniversityId, bool IsSystemAdministrator = false) : IUniversityContext;
    private sealed record Scenario(Guid UniversityId, Guid ScheduleId, Guid EnrollmentId,
        Guid ChiefId, Guid AssistantId, Guid StudentId, Guid PaperId);

    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") ||
            settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
    }

    private static async Task<Scenario> SetupAsync()
    {
        await using var db = new LearnAbleDbContext(Options());
        var student = await db.StudentProfiles.Include(x => x.AppUser).FirstAsync(x =>
            x.AppUser.Status == UserStatus.Active && x.EnrollmentStatus == EnrollmentStatus.Studying);
        var university = student.AppUser.UniversityId!.Value;
        AppUser Lecturer()
        {
            return new AppUser { UniversityId = university, Role = UserRole.Lecturer,
                UserCode = Guid.NewGuid().ToString("N")[..12], Email = $"{Guid.NewGuid():N}@example.com" };
        }
        var chief = Lecturer();
        var assistant = Lecturer();
        var subject = await db.Subjects.FirstAsync(x => x.UniversityId == university);
        var semester = await db.Semesters.FirstAsync(x => x.UniversityId == university);
        var type = new ExamType { UniversityId = university, Code = Guid.NewGuid().ToString("N"), Name = "Operation test" };
        var exam = new ExamSubject { SubjectId = subject.SubjectId, ExamTypeId = type.ExamTypeId, SemesterId = semester.SemesterId,
            CreatedBy = chief.UserId, Name = "Operations", Status = ExamSubjectStatus.Ready };
        var room = new ExamRoom { UniversityId = university, RoomCode = Guid.NewGuid().ToString("N"), Name = "Race room" };
        var clock = new RoomOperationClock();
        var shift = new ExamShift { ExamRoomId = room.ExamRoomId, StartsAt = clock.Now.AddMinutes(-5), EndsAt = clock.Now.AddHours(2), Name = "Race shift" };
        var schedule = new ExamSchedule { ExamSubjectId = exam.ExamSubjectId, ExamShiftId = shift.ExamShiftId,
            EntryOpensAt = shift.StartsAt, EntryClosesAt = clock.Now.AddMinutes(30), Status = ExamScheduleStatus.Published };
        var enrollment = new ExamEnrollment { ExamScheduleId = schedule.ExamScheduleId, StudentId = student.UserId };
        var seat = new RoomSeat { ExamRoomId = room.ExamRoomId, SeatCode = "A1", RowNumber = 1, ColumnNumber = 1, HasComputer = true };
        db.AddRange(chief, assistant, new LecturerProfile { UserId = chief.UserId }, new LecturerProfile { UserId = assistant.UserId },
            type, exam, room, shift, schedule, enrollment, seat,
            new StudentExamSheet { EnrollmentId = enrollment.EnrollmentId, SeatId = seat.SeatId },
            new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId, LecturerId = chief.UserId, AssignmentRole = InvigilatorRole.Chief },
            new InvigilatorAssignment { ExamScheduleId = schedule.ExamScheduleId, LecturerId = assistant.UserId, AssignmentRole = InvigilatorRole.Assistant });
        var paper = ExamAttemptTestData.AddPublishedPaper(db, exam, type, chief);
        await db.SaveChangesAsync();
        return new Scenario(university, schedule.ExamScheduleId, enrollment.EnrollmentId, chief.UserId, assistant.UserId, student.UserId, paper.PaperId);
    }

    // Test-only attempt adapter. An audit marker simulates a durable attempt write
    // without introducing the teammate's entity/table into this feature.
    private sealed class TestAttemptReader : IExamAttemptStatusReader
    {
        private readonly LearnAbleDbContext _db;
        public TestAttemptReader(LearnAbleDbContext db) { _db = db; }

        public async Task<IReadOnlyDictionary<Guid, ExamAttemptStatusDto>> GetStatusesAsync(
            IReadOnlyCollection<Guid> enrollmentIds, CancellationToken cancellationToken)
        {
            var started = await _db.AuditLogs.AsNoTracking().Where(x => x.Action == "TestAttemptStarted" &&
                enrollmentIds.Contains(x.EntityId)).Select(x => x.EntityId).ToListAsync(cancellationToken);
            return enrollmentIds.Distinct().ToDictionary(id => id, id => new ExamAttemptStatusDto(id,
                started.Contains(id) ? ExamAttemptProgress.InProgress : ExamAttemptProgress.NotStarted));
        }
    }

    [PostgresExamFact]
    public async Task ConcurrentCheckInsPreserveFirstLecturerAndCreateOnlyOneAudit()
    {
        var scenario = await SetupAsync();
        async Task<ExamAttendanceDto> CheckInAsync(Guid actor)
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamRoomOperationService(new ExamRoomOperationRepository(db), new TestAttemptReader(db), new RoomOperationClock());
            return await service.CheckInAsync(scenario.ScheduleId, scenario.EnrollmentId, actor, CancellationToken.None);
        }
        var results = await Task.WhenAll(CheckInAsync(scenario.ChiefId), CheckInAsync(scenario.AssistantId));
        Assert.Equal(results[0].CheckedInAt, results[1].CheckedInAt);
        Assert.Equal(results[0].CheckedInBy, results[1].CheckedInBy);
        await using var verify = new LearnAbleDbContext(Options());
        var sheet = await verify.StudentExamSheets.SingleAsync(x => x.EnrollmentId == scenario.EnrollmentId);
        Assert.Single(await verify.AuditLogs.Where(x => x.EntityId == sheet.StudentExamSheetId && x.Action == "CheckIn").ToListAsync());
    }

    [PostgresExamFact]
    public async Task UndoAndSimulatedAttemptStartUsingSharedTransactionCannotBothSucceed()
    {
        var scenario = await SetupAsync();
        await using (var setup = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId)))
        {
            var service = new ExamRoomOperationService(new ExamRoomOperationRepository(setup), new TestAttemptReader(setup), new RoomOperationClock());
            await service.CheckInAsync(scenario.ScheduleId, scenario.EnrollmentId, scenario.ChiefId, CancellationToken.None);
            await service.OpenAsync(scenario.ScheduleId, scenario.ChiefId, scenario.PaperId, CancellationToken.None);
        }
        async Task<bool> UndoAsync()
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamRoomOperationService(new ExamRoomOperationRepository(db), new TestAttemptReader(db), new RoomOperationClock());
            try
            {
                await service.UndoCheckInAsync(scenario.ScheduleId, scenario.EnrollmentId, scenario.AssistantId, CancellationToken.None);
                return true;
            }
            catch (ExamRoomOperationException exception) when (exception.Error == ExamRoomOperationError.Conflict)
            {
                return false;
            }
        }
        async Task<bool> StartAsync()
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            IExamRoomOperationRepository repository = new ExamRoomOperationRepository(db);
            await using var transaction = await repository.BeginOperationAsync(CancellationToken.None);
            var sheet = await repository.GetSheetAsync(scenario.EnrollmentId, CancellationToken.None);
            if (sheet?.AttendanceStatus != ExamAttendanceStatus.Present) return false;
            repository.AddAudit(new AuditLog
            {
                ActorId = scenario.StudentId, EntityId = scenario.EnrollmentId, EntityType = "TestAttempt", Action = "TestAttemptStarted",
                Changes = JsonSerializer.Serialize(new { universityId = scenario.UniversityId })
            });
            await repository.SaveChangesAsync(CancellationToken.None);
            await transaction!.CommitAsync();
            return true;
        }
        var results = await Task.WhenAll(UndoAsync(), StartAsync());
        Assert.Single(results, result => result);
        await using var verify = new LearnAbleDbContext(Options());
        var persisted = await verify.StudentExamSheets.SingleAsync(x => x.EnrollmentId == scenario.EnrollmentId);
        var started = await verify.AuditLogs.AnyAsync(x => x.EntityId == scenario.EnrollmentId && x.Action == "TestAttemptStarted");
        Assert.Equal(started ? ExamAttendanceStatus.Present : ExamAttendanceStatus.NotCheckedIn, persisted.AttendanceStatus);
    }

    [PostgresExamFact]
    public async Task ConcurrentOpeningIsIdempotentAndOnlyChangesTheTargetRoom()
    {
        var scenario = await SetupAsync();
        var other = await SetupAsync();
        async Task<ExamRoomOpenDto> OpenAsync()
        {
            await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamRoomOperationService(new ExamRoomOperationRepository(db), new TestAttemptReader(db), new RoomOperationClock());
            return await service.OpenAsync(scenario.ScheduleId, scenario.ChiefId, scenario.PaperId, CancellationToken.None);
        }
        var results = await Task.WhenAll(OpenAsync(), OpenAsync());
        Assert.Equal(results[0], results[1]);
        await using var verify = new LearnAbleDbContext(Options());
        Assert.Single(await verify.AuditLogs.Where(x => x.EntityId == scenario.ScheduleId && x.Action == "OpenExamRoom").ToListAsync());
        Assert.Equal(ExamScheduleStatus.Published, (await verify.ExamSchedules.FindAsync(other.ScheduleId))!.Status);
    }
    [PostgresExamFact]
    public async Task StudentFilterSeatMapAndAuditUseRealTenantScopedQueries()
    {
        var scenario = await SetupAsync();
        await using var db = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
        var service = new ExamRoomOperationService(new ExamRoomOperationRepository(db), new TestAttemptReader(db), new RoomOperationClock());
        var enrollment = await db.ExamEnrollments.Include(x => x.Student).ThenInclude(x => x.AppUser)
            .SingleAsync(x => x.EnrollmentId == scenario.EnrollmentId);
        await service.CheckInAsync(scenario.ScheduleId, scenario.EnrollmentId, scenario.ChiefId, CancellationToken.None);
        var list = await service.GetStudentsAsync(scenario.ScheduleId, scenario.AssistantId,
            new ExamRoomStudentQueryParameters(Search: enrollment.Student.AppUser.UserCode, AttendanceStatus: LearnAble.BE.Services.Enums.ExamAttendanceStatus.Present), CancellationToken.None);
        Assert.Equal(scenario.EnrollmentId, Assert.Single(list.Items).EnrollmentId);
        var map = await service.GetSeatMapAsync(scenario.ScheduleId, scenario.AssistantId, CancellationToken.None);
        Assert.Equal(scenario.StudentId, Assert.Single(map.Seats).Student!.StudentId);
        Assert.True(await db.AuditLogs.AnyAsync(x => x.Action == "CheckIn" && x.ActorId == scenario.ChiefId));
    }


    [PostgresExamFact]
    public async Task ConcurrentAbsenceAndCheckInCannotBothSucceed()
    {
        var scenario = await SetupAsync();
        uint revision;
        await using (var initial = new LearnAbleDbContext(Options()))
        {
            revision = await initial.StudentExamSheets.Where(sheet => sheet.EnrollmentId == scenario.EnrollmentId)
                .Select(sheet => sheet.AttendanceRevision).SingleAsync();
        }

        async Task<bool> ExecuteAsync(bool absence)
        {
            await using var database = new LearnAbleDbContext(Options(), new Scope(scenario.UniversityId));
            var service = new ExamRoomOperationService(new ExamRoomOperationRepository(database),
                new TestAttemptReader(database), new RoomOperationClock());
            try
            {
                if (absence)
                {
                    await service.MarkAbsentAsync(scenario.ScheduleId, scenario.EnrollmentId, scenario.AssistantId,
                        revision, new ExamAbsenceRequest(Guid.NewGuid(), null), default);
                }
                else
                {
                    await service.CheckInAsync(scenario.ScheduleId, scenario.EnrollmentId, scenario.ChiefId, default);
                }
                return true;
            }
            catch (ExamRoomOperationException exception) when (exception.Error == ExamRoomOperationError.Conflict)
            {
                return false;
            }
            catch (ExamAuthoringException exception) when (exception.Error == ExamError.PreconditionFailed)
            {
                return false;
            }
        }

        var outcomes = await Task.WhenAll(ExecuteAsync(true), ExecuteAsync(false));
        Assert.Single(outcomes, outcome => outcome);
        await using var verification = new LearnAbleDbContext(Options());
        var sheet = await verification.StudentExamSheets.SingleAsync(item => item.EnrollmentId == scenario.EnrollmentId);
        if (sheet.AttendanceStatus == ExamAttendanceStatus.Absent)
        {
            Assert.Null(sheet.CheckedInAt);
            Assert.Single(await verification.Set<ExamAttendanceEvent>().Where(item => item.EnrollmentId == scenario.EnrollmentId).ToListAsync());
        }
        else
        {
            Assert.Equal(ExamAttendanceStatus.Present, sheet.AttendanceStatus);
            Assert.NotNull(sheet.CheckedInAt);
            Assert.Empty(await verification.Set<ExamAttendanceEvent>().Where(item => item.EnrollmentId == scenario.EnrollmentId).ToListAsync());
        }
    }

    [PostgresExamFact]
    public async Task ConcurrentFinalizersProduceOneSystemEventAndPersistRevision()
    {
        var scenario = await SetupAsync();
        var clock = new RoomOperationClock();
        await using (var database = new LearnAbleDbContext(Options()))
        {
            var schedule = await database.ExamSchedules.Include(item => item.ExamShift)
                .SingleAsync(item => item.ExamScheduleId == scenario.ScheduleId);
            schedule.AttendancePolicyVersion = 1;
            schedule.ExamShift.EndsAt = clock.Now;
            await database.SaveChangesAsync();
        }

        async Task FinalizeAsync()
        {
            await using var repository = new ExamAttendanceFinalizationRepository(Options());
            var service = new ExamAttendanceFinalizationService(repository, clock,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<ExamAttendanceFinalizationService>.Instance);
            await service.FinalizeAsync(scenario.ScheduleId, default);
        }

        await Task.WhenAll(FinalizeAsync(), FinalizeAsync());
        await using var verification = new LearnAbleDbContext(Options());
        var sheet = await verification.StudentExamSheets.SingleAsync(item => item.EnrollmentId == scenario.EnrollmentId);
        Assert.Equal(ExamAttendanceStatus.Absent, sheet.AttendanceStatus);
        Assert.True(sheet.AbsenceRecordedAutomatically);
        Assert.True(sheet.AttendanceRevision > 0);
        Assert.Null(sheet.AbsentBy);
        Assert.Single(await verification.Set<ExamAttendanceEvent>().Where(item => item.EnrollmentId == scenario.EnrollmentId).ToListAsync());
        Assert.NotNull((await verification.ExamSchedules.FindAsync(scenario.ScheduleId))!.AttendanceFinalizedAt);
    }
}
