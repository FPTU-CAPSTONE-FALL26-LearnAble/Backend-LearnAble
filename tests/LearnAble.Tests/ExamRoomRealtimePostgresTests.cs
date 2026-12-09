using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class ExamRoomRealtimePostgresTests
{
    [PostgresExamFact]
    public async Task RealtimeAccessEnforcesUniversityAssignmentAndCurrentSecurityVersion()
    {
        var connection = Environment.GetEnvironmentVariable("LEARNABLE_EXAM_TEST_CONNECTION")!;
        var settings = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("127.0.0.1", settings.Host);
        Assert.StartsWith("learnable_exam_check_", settings.Database);
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseNpgsql(connection).Options;
        using var factory = new AudioApiFactory(options);
        using var helper = new ExamIntegrityApiTests(factory);
        var scenario = await helper.Setup();
        var access = new ExamRoomRealtimeAccess(new ExamRoomRealtimeAccessRepository(options));
        var lecturer = new ExamRoomRealtimeActor(scenario.Lecturer.UserId, scenario.Lecturer.UniversityId!.Value,
            "Lecturer", scenario.Lecturer.SecurityVersion, DateTimeOffset.UtcNow.AddHours(1));
        Assert.True(await access.CanSubscribeAsync(scenario.ScheduleId, lecturer, default));
        Assert.False(await access.CanSubscribeAsync(scenario.ScheduleId, lecturer with { UniversityId = Guid.NewGuid() }, default));
        await using var database = new LearnAbleDbContext(options);
        var assignment = await database.InvigilatorAssignments.SingleAsync(item => item.ExamScheduleId == scenario.ScheduleId && item.LecturerId == lecturer.UserId);
        assignment.Status = InvigilatorAssignmentStatus.Cancelled;
        await database.SaveChangesAsync();
        Assert.False(await access.CanSubscribeAsync(scenario.ScheduleId, lecturer, default));
        var examiner = new ExamRoomRealtimeActor(scenario.Examiner.UserId, scenario.Examiner.UniversityId!.Value,
            "Examiner", scenario.Examiner.SecurityVersion, DateTimeOffset.UtcNow.AddHours(1));
        Assert.True(await access.CanSubscribeAsync(scenario.ScheduleId, examiner, default));
        var user = await database.AppUsers.FindAsync(examiner.UserId);
        user!.SecurityVersion++;
        await database.SaveChangesAsync();
        Assert.False(await access.CanSubscribeAsync(scenario.ScheduleId, examiner, default));
        examiner = examiner with { SecurityVersion = user.SecurityVersion };
        Assert.True(await access.CanSubscribeAsync(scenario.ScheduleId, examiner, default));
        user.MustChangePassword = true;
        await database.SaveChangesAsync();
        Assert.False(await access.CanSubscribeAsync(scenario.ScheduleId, examiner, default));
    }
}
