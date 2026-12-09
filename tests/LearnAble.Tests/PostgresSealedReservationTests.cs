using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Moq;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;
public sealed class PostgresSealedReservationTests
{
    private sealed record Access(Guid? UniversityId, Guid? UserId) : IUniversityAccessContext
    {
        public string? Role => "Examiner";
        public bool IsSystemAdministrator => false;
    }

    private static DbContextOptions<LearnAbleDbContext> Options()
    {
        var source = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!);
        if (source.Host is not ("127.0.0.1" or "localhost") || !source.Database!.StartsWith("learnable_exam_check_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Use a disposable migrated local learnable_exam_check_* database.");
        }

        return new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(source.ConnectionString).Options;
    }

    [PostgresExamFact]
    public async Task TwoShiftsCannotReserveTheSameVersionAndOperationRetryKeepsTheSelection()
    {
        var options = Options();
        Guid versionId, firstId, secondId, actorId, university;
        await using (var db = new LearnAbleDbContext(options))
        {
            var lecturer = await db.AppUsers.FirstAsync(u => u.Role == UserRole.Lecturer);
            university = lecturer.UniversityId!.Value;
            var examiner = new AppUser
            {
                UniversityId = university,
                Role = UserRole.Examiner,
                UserCode = Guid.NewGuid().ToString("N")[..15],
                Email = $"{Guid.NewGuid():N}@example.com"};
            db.Add(examiner);
            actorId = examiner.UserId;
            var subject = await db.Subjects.FirstAsync(s => s.UniversityId == university);
            var semester = await db.Semesters.FirstAsync(s => s.UniversityId == university);
            var type = await db.ExamTypes.FirstAsync(t => t.IsActive);
            var exam = new ExamSubject
            {
                SubjectId = subject.SubjectId,
                SemesterId = semester.SemesterId,
                ExamTypeId = type.ExamTypeId,
                CreatedBy = lecturer.UserId,
                RequiresSealing = true,
                Status = ExamSubjectStatus.Ready
            };
            var paper = new ExamPaper
            {
                ExamSubject = exam,
                Name = "Reservation race",
                PaperCode = Guid.NewGuid().ToString("N"),
                Status = ExamPaperStatus.Published
            };
            var version = new ExamPaperVersion
            {
                ExamPaper = paper,
                UniversityId = university,
                SealedBy = lecturer.UserId,
                VersionNumber = 1,
                QuestionCount = 1,
                TotalScore = 1,
                Status = PaperVersionStatus.Available,
                SealedAt = DateTimeOffset.UtcNow,
                PublishedToPoolAt = DateTimeOffset.UtcNow,
                WrappedDataKey = [1]
            };
            var room = await db.ExamRooms.FirstAsync(r => r.UniversityId == university);
            var start = DateTimeOffset.UtcNow.AddDays(300);
            var first = new ExamShift
            {
                ExamRoomId = room.ExamRoomId,
                SharedExamSubject = exam,
                StartsAt = start,
                EndsAt = start.AddHours(2)
            };
            var second = new ExamShift
            {
                ExamRoomId = room.ExamRoomId,
                SharedExamSubject = exam,
                StartsAt = start.AddDays(1),
                EndsAt = start.AddDays(1).AddHours(2)
            };
            db.AddRange(paper, version, first, second);
            await db.SaveChangesAsync();
            versionId = version.PaperVersionId;
            firstId = first.ExamShiftId;
            secondId = second.ExamShiftId;
        }

        var firstOperation = Guid.NewGuid();
        var secondOperation = Guid.NewGuid();
        async Task<bool> Reserve(Guid shiftId, Guid operation)
        {
            await using var db = new LearnAbleDbContext(options);
            var service = new ExamShiftLifecycleService(new ExamShiftLifecycleRepository(db), new ExamSchedulingRepository(db), new ExamAuthoringRepository(db), Mock.Of<IExamSchedulingService>(), Mock.Of<IExamSnapshotReader>(), Mock.Of<IExamScheduleNotificationService>(), new Access(university, actorId), TimeProvider.System);
            var shift = await service.GetAsync(shiftId, default);
            try
            {
                await service.ReserveAsync(shiftId, operation, shift.Revision, default);
                return true;
            }
            catch (ExamAuthoringException ex)when (ex.Error == ExamError.Conflict)
            {
                return false;
            }
        }

        var outcomes = await Task.WhenAll(Reserve(firstId, firstOperation), Reserve(secondId, secondOperation));
        Assert.Single(outcomes.Where(won => won));
        await using var verify = new LearnAbleDbContext(options);
        var selected = Assert.Single(await verify.Set<ExamShiftPaperSelection>().Where(s => s.PaperVersionId == versionId).ToListAsync());
        var retryService = new ExamShiftLifecycleService(new ExamShiftLifecycleRepository(verify), new ExamSchedulingRepository(verify), new ExamAuthoringRepository(verify), Mock.Of<IExamSchedulingService>(), Mock.Of<IExamSnapshotReader>(), Mock.Of<IExamScheduleNotificationService>(), new Access(university, actorId), TimeProvider.System);
        var retry = await retryService.ReserveAsync(selected.ExamShiftId, selected.OperationId, 0, default);
        Assert.Equal(selected.SelectionId, retry.SelectionId);
        Assert.Equal(PaperVersionStatus.Reserved, (await verify.Set<ExamPaperVersion>().SingleAsync(v => v.PaperVersionId == versionId)).Status);
        // The second room of one shift must pass the real database seat trigger.
        var shared = await verify.ExamShifts.SingleAsync(s => s.ExamShiftId == selected.ExamShiftId);
        var otherRoom = new ExamRoom
        {
            UniversityId = university,
            RoomCode = Guid.NewGuid().ToString("N")[..12],
            Name = "Second shared room"
        };
        var primary = new ExamSchedule
        {
            ExamShiftId = shared.ExamShiftId,
            ExamSubjectId = shared.SharedExamSubjectId!.Value,
            RoomId = shared.ExamRoomId,
            EntryOpensAt = shared.StartsAt,
            EntryClosesAt = shared.StartsAt.AddMinutes(10)
        };
        var secondary = new ExamSchedule
        {
            ExamShiftId = shared.ExamShiftId,
            ExamSubjectId = shared.SharedExamSubjectId.Value,
            Room = otherRoom,
            EntryOpensAt = shared.StartsAt,
            EntryClosesAt = shared.StartsAt.AddMinutes(10)
        };
        var student = await verify.StudentProfiles.FirstAsync(s => s.AppUser.UniversityId == university);
        var enrollment = new ExamEnrollment
        {
            ExamSchedule = secondary,
            StudentId = student.UserId
        };
        var seat = new RoomSeat
        {
            ExamRoom = otherRoom,
            SeatCode = "A1",
            RowNumber = 1,
            ColumnNumber = 1,
            HasComputer = true
        };
        var sheet = new StudentExamSheet
        {
            Enrollment = enrollment,
            Seat = seat
        };
        verify.AddRange(primary, secondary, enrollment, seat, sheet);
        await verify.SaveChangesAsync();
        Assert.Equal(2, await verify.ExamSchedules.CountAsync(s => s.ExamShiftId == shared.ExamShiftId));
        var tamper = await Assert.ThrowsAsync<PostgresException>(() => verify.Database.ExecuteSqlInterpolatedAsync($"UPDATE exam_paper_version SET encrypted_object_key={"tampered"} WHERE paper_version_id={versionId}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, tamper.SqlState);
        await verify.Database.ExecuteSqlInterpolatedAsync($"UPDATE exam_paper_version SET status={"Consumed"} WHERE paper_version_id={versionId}");
        var reuse = await Assert.ThrowsAsync<PostgresException>(() => verify.Database.ExecuteSqlInterpolatedAsync($"UPDATE exam_paper_version SET status={"Available"} WHERE paper_version_id={versionId}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, reuse.SqlState);
    }
}
