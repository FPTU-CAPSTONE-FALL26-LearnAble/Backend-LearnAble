using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class PostgresExamScheduleBulkTests
{
    private sealed class FailureAfterFlush : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Armed)
            {
                Armed = false;
                throw new RepositoryException(PersistenceFailure.Storage);
            }
            return ValueTask.FromResult(result);
        }
    }

    private static DbContextOptions<LearnAbleDbContext> Options(SaveChangesInterceptor? interceptor = null)
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new Npgsql.NpgsqlConnectionStringBuilder(connection);
        if (settings.Host is not ("127.0.0.1" or "localhost") || settings.Database?.StartsWith("learnable_exam_check_", StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("Use a disposable local learnable_exam_check_* database.");
        }
        var builder = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection);
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }
        return builder.Options;
    }

    [PostgresExamFact]
    public async Task Failure_Rolls_Back_All_Rooms_And_Concurrent_Retry_Returns_One_Creation()
    {
        var failure = new FailureAfterFlush();
        var options = Options(failure);
        using var factory = new AudioApiFactory(options);
        using var api = new ExamScheduleBulkApiTests(factory);
        var s = await api.Setup();
        var hash = await api.Preview(s);
        failure.Armed = true;
        var failed = await api.Send("", s.Examiner, ExamScheduleBulkApiTests.Creation(s.Request, hash));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.False(await db.ExamShifts.AnyAsync(shift => s.Request.RoomIds.Contains(shift.ExamRoomId)));
            Assert.False(await db.ExamSchedules.AnyAsync(schedule => schedule.ExamSubjectId == s.Request.ExamSubjectId));
            Assert.False(await db.ExamEnrollments.AnyAsync(enrollment => s.Request.Students.Select(student => student.StudentId).Contains(enrollment.StudentId)));
            Assert.False(await db.StudentExamSheets.AnyAsync(sheet => s.Request.RoomIds.Contains(sheet.Seat.ExamRoomId)));
            Assert.False(await db.InvigilatorAssignments.AnyAsync(assignment => s.Request.LecturerIds.Contains(assignment.LecturerId)));
            Assert.False(await db.AuditLogs.AnyAsync(audit => audit.EntityId == s.Request.RequestId));
        }
        var responses = await Task.WhenAll(
            api.Send("", s.Examiner, ExamScheduleBulkApiTests.Creation(s.Request, hash)),
            api.Send("", s.Examiner, ExamScheduleBulkApiTests.Creation(s.Request, hash)));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var first = await ExamScheduleBulkApiTests.Data(responses[0]);
        var second = await ExamScheduleBulkApiTests.Data(responses[1]);
        Assert.Equal(first.GetProperty("schedules").ToString(), second.GetProperty("schedules").ToString());
        await using (var db = new LearnAbleDbContext(options))
        {
            Assert.Equal(2, await db.ExamSchedules.CountAsync(schedule => schedule.ExamSubjectId == s.Request.ExamSubjectId));
            Assert.Equal(5, await db.StudentExamSheets.CountAsync(sheet => s.Request.RoomIds.Contains(sheet.Seat.ExamRoomId)));
            Assert.Equal(1, await db.AuditLogs.CountAsync(audit => audit.EntityId == s.Request.RequestId));
        }
    }

    [PostgresExamFact]
    public async Task Different_Requests_Cannot_Reserve_The_Same_Rooms_Or_Students()
    {
        var options = Options();
        using var factory = new AudioApiFactory(options);
        using var api = new ExamScheduleBulkApiTests(factory);
        var original = await api.Setup();
        var competing = original with { Request = original.Request with { RequestId = Guid.NewGuid() } };
        var firstHash = await api.Preview(original);
        var secondHash = await api.Preview(competing);
        var roomRace = await Task.WhenAll(
            api.Send("", original.Examiner, ExamScheduleBulkApiTests.Creation(original.Request, firstHash)),
            api.Send("", competing.Examiner, ExamScheduleBulkApiTests.Creation(competing.Request, secondHash)));
        Assert.Single(roomRace, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(roomRace, response => response.StatusCode == HttpStatusCode.Conflict);

        var left = await api.Setup();
        var right = await api.Setup();
        // Different rooms and lecturers: the students alone must prevent both batches committing.
        right = right with { Request = right.Request with { Students = left.Request.Students } };
        firstHash = await api.Preview(left);
        secondHash = await api.Preview(right);
        var studentRace = await Task.WhenAll(
            api.Send("", left.Examiner, ExamScheduleBulkApiTests.Creation(left.Request, firstHash)),
            api.Send("", right.Examiner, ExamScheduleBulkApiTests.Creation(right.Request, secondHash)));
        Assert.Single(studentRace, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(studentRace, response => response.StatusCode == HttpStatusCode.Conflict);

        left = await api.Setup();
        right = await api.Setup();
        // Different rooms and students: the shared lecturers alone must prevent both commits.
        right = right with { Request = right.Request with { LecturerIds = left.Request.LecturerIds } };
        firstHash = await api.Preview(left);
        secondHash = await api.Preview(right);
        var lecturerRace = await Task.WhenAll(
            api.Send("", left.Examiner, ExamScheduleBulkApiTests.Creation(left.Request, firstHash)),
            api.Send("", right.Examiner, ExamScheduleBulkApiTests.Creation(right.Request, secondHash)));
        Assert.Single(lecturerRace, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(lecturerRace, response => response.StatusCode == HttpStatusCode.Conflict);
    }
}
