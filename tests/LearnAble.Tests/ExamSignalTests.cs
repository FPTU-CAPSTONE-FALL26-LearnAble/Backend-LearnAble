using System.Net;
using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamSignalTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public Task SignalLifecycleAndFiltersWorkInMemory() => RunAsync(null);

    [PostgresExamFact]
    public async Task SignalLifecycleConcurrencyAndFiltersWorkOnPostgres()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("127.0.0.1", settings.Host);
        Assert.StartsWith("learnable_exam_check_", settings.Database);
        await RunAsync(new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options);
    }

    private static async Task RunAsync(DbContextOptions<LearnAbleDbContext>? options)
    {
        using var factory = options is null ? new AudioApiFactory() : new AudioApiFactory(options);
        using var helper = new ExamIntegrityApiTests(factory, disableBackgroundWorkers: true);
        var scenario = await helper.Setup();
        var clock = new Clock();
        Guid attemptId;
        Guid universityId;
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var original = await db.ExamAttempts.Include(attempt => attempt.Enrollment).ThenInclude(enrollment => enrollment.Student).ThenInclude(student => student.AppUser)
                .SingleAsync(attempt => attempt.AttemptId == scenario.AttemptId);
            universityId = original.Enrollment.Student.AppUser.UniversityId!.Value;
            var student = await db.StudentProfiles.FirstAsync(student => student.AppUser.UniversityId == universityId && student.UserId != scenario.Student.UserId);
            var enrollment = new ExamEnrollment { ExamScheduleId = scenario.ScheduleId, StudentId = student.UserId };
            var attempt = new ExamAttempt { EnrollmentId = enrollment.EnrollmentId, ExamPaperId = original.ExamPaperId,
                StartedAt = original.StartedAt, DeadlineAt = original.DeadlineAt, ShiftEndsAt = original.ShiftEndsAt, DurationMinutes = 60, PaperVersion = 1 };
            clock.Now = original.StartedAt.AddMinutes(10);
            attemptId = attempt.AttemptId;
            db.AddRange(enrollment, attempt);
            await db.SaveChangesAsync();
            db.Add(new ExamAttemptMonitoringState { AttemptId = attemptId, ClientSessionId = Guid.NewGuid(), SequenceNumber = 1,
                LastSeenAt = clock.Now.AddSeconds(-90), CameraStatus = "Recording" });
            await db.SaveChangesAsync();
        }
        async Task Pass(DateTimeOffset baseline)
        {
            await using var repository = new ExamSignalRepository(factory.DatabaseOptions);
            var service = new ExamSignalService(repository, clock, Options.Create(new ExamSignalSettings()), NullLogger<ExamSignalService>.Instance);
            await service.ProcessAsync(baseline, default);
        }
        // Startup baseline suppresses heartbeats from before this process was healthy.
        await Pass(clock.Now);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.False(await db.ExamAttemptIntegrityReviews.AnyAsync(review => review.AttemptId == attemptId));
        }
        var baseline = clock.Now.AddMinutes(-5);
        if (options is null)
        {
            await Pass(baseline);
            await Pass(baseline);
        }
        else
        {
            await Task.WhenAll(Pass(baseline), Pass(baseline));
        }
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var entry = Assert.Single(await db.ExamAttemptIntegrityEvents.Where(entry => entry.AttemptId == attemptId).ToListAsync());
            Assert.Null(entry.ActorId);
            Assert.Equal("System", entry.Source);
            Assert.Equal("APP_SIGNAL_LOST", entry.ReasonCode);
            Assert.Equal(ExamAttemptStatus.Active, (await db.ExamAttempts.FindAsync(attemptId))!.Status);
            Assert.Equal(ExamIntegrityStatus.PendingReview, (await db.ExamAttemptIntegrityReviews.FindAsync(attemptId))!.Status);
        }
        await ExamGradingApiTests.Data(await helper.Report(scenario));
        var query = $"/integrity-reviews?scheduleId={scenario.ScheduleId}&source=System&status=PendingReview&incidentStatus=Ongoing";
        var listed = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, query, scenario.Examiner));
        Assert.Single(listed.GetProperty("items").EnumerateArray());
        Assert.Equal(attemptId, listed.GetProperty("items")[0].GetProperty("attemptId").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await helper.Api.Send(HttpMethod.Get, query, scenario.Lecturer)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await helper.Api.Send(HttpMethod.Get, "/integrity-reviews?status=wrong", scenario.Examiner)).StatusCode);
        await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Post, $"/exam-attempts/{attemptId}/integrity/reports", scenario.Lecturer,
            new { operationId = Guid.NewGuid(), reportKind = "Suspected", reason = "Manual observation", attemptOffsetMs = 0 }));
        var sameReportFilter = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get,
            $"/integrity-reviews?scheduleId={scenario.ScheduleId}&source=Manual&reasonCode=APP_SIGNAL_LOST", scenario.Examiner));
        Assert.Empty(sameReportFilter.GetProperty("items").EnumerateArray());
        await using (var scoped = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var otherSchool = await new IntegrityReviewQueryRepository(scoped).ListAsync(Guid.NewGuid(),
                new LearnAble.BE.Repositories.Queries.IntegrityReviewFilter(ScheduleId: scenario.ScheduleId), default);
            Assert.Empty(otherSchool.Items);
        }
        var detail = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get, $"/exam-attempts/{attemptId}/integrity", scenario.Examiner));
        Assert.Equal("Ongoing", detail.GetProperty("signalIncidents")[0].GetProperty("status").GetString());
        // Recovery updates separate evidence, never the immutable integrity event.
        clock.Now = clock.Now.AddSeconds(15);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            var state = await db.Set<ExamAttemptMonitoringState>().SingleAsync(state => state.AttemptId == attemptId);
            state.LastSeenAt = clock.Now;
            state.SequenceNumber++;
            await db.SaveChangesAsync();
        }
        await Pass(baseline);
        var recovered = await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Get,
            $"/integrity-reviews?scheduleId={scenario.ScheduleId}&source=System&incidentStatus=Recovered", scenario.Examiner));
        Assert.Single(recovered.GetProperty("items").EnumerateArray());
        var current = await helper.Api.Send(HttpMethod.Get, $"/exam-attempts/{attemptId}/integrity", scenario.Examiner);
        await ExamGradingApiTests.Data(await helper.Api.Send(HttpMethod.Post, $"/exam-attempts/{attemptId}/integrity/resolve", scenario.Examiner,
            new { operationId = Guid.NewGuid(), decision = "Dismissed", reason = "Reviewed evidence" }, ExamGradingApiTests.Tag(current)));
        clock.Now = clock.Now.AddSeconds(90);
        await Pass(baseline);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.Equal(2, await db.Set<ExamAttemptSignalIncident>().CountAsync(item => item.AttemptId == attemptId));
            var attempt = await db.ExamAttempts.FindAsync(attemptId);
            // Deadline, rather than a client request, closes this episode without a new flag.
            clock.Now = attempt!.DeadlineAt;
        }
        await Pass(baseline);
        await using (var db = new LearnAbleDbContext(factory.DatabaseOptions))
        {
            Assert.Equal(2, await db.ExamAttemptIntegrityEvents.CountAsync(entry => entry.AttemptId == attemptId && entry.Source == "System"));
            Assert.Equal(ExamIntegrityStatus.PendingReview, (await db.ExamAttemptIntegrityReviews.FindAsync(attemptId))!.Status);
            Assert.False(await db.Set<ExamAttemptSignalIncident>().AnyAsync(item => item.AttemptId == attemptId && item.EndedAt == null && item.RecoveredAt == null));
        }
    }
}
