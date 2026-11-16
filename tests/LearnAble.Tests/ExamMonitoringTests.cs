using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamMonitoringTests
{
    [Theory]
    [InlineData(44, "Online")]
    [InlineData(45, "Stale")]
    [InlineData(89, "Stale")]
    [InlineData(90, "Offline")]
    public void ConnectionUsesServerAge(int age, string expected)
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(expected, ExamMonitoringService.Connection(now.AddSeconds(-age), now));
        Assert.Equal("Unknown", ExamMonitoringService.Connection(null, now));
    }

    [Theory]
    [InlineData("{}", false)]
    [InlineData("{\"text\":\"  \"}", false)]
    [InlineData("{\"text\":\"answer\"}", true)]
    [InlineData("{\"selectedOptionIds\":[]}", false)]
    [InlineData("{\"selectedOptionIds\":[\"id\"]}", true)]
    public void ProgressExcludesClearedAnswers(string payload, bool expected)
    {
        Assert.Equal(expected, ExamMonitoringService.HasAnswer(payload));
    }

    [Fact]
    public async Task DelayedHeartbeatDoesNotRefreshPresenceOrCamera()
    {
        var fixture = Setup();
        var state = new ExamAttemptMonitoringState { AttemptId = fixture.Attempt.AttemptId,
            ClientSessionId = Guid.NewGuid(), SequenceNumber = 10, LastSeenAt = DateTimeOffset.UtcNow.AddMinutes(-5), CameraStatus = "Stopped" };
        fixture.Repository.Setup(repository => repository.GetStateAsync(state.AttemptId, default)).ReturnsAsync(state);
        var result = await fixture.Service.HeartbeatAsync(state.AttemptId, new(state.ClientSessionId, 9, "Recording"), default);
        Assert.Equal(10, result.SequenceNumber);
        Assert.Equal(state.LastSeenAt, result.LastSeenAt);
        Assert.Equal("Stopped", state.CameraStatus);
        fixture.Repository.Verify(repository => repository.SaveAsync(default), Times.Never);
        await Assert.ThrowsAsync<ExamRoomOperationException>(() => fixture.Service.HeartbeatAsync(state.AttemptId,
            new(Guid.NewGuid(), 11, "Recording"), default));
    }

    [Fact]
    public async Task NewHeartbeatUpdatesPresenceButNonOwnerCannotWrite()
    {
        var fixture = Setup();
        var result = await fixture.Service.HeartbeatAsync(fixture.Attempt.AttemptId, new(Guid.NewGuid(), 1, "Recording"), default);
        Assert.Equal(1, result.SequenceNumber);
        fixture.Repository.Verify(repository => repository.Add(It.Is<ExamAttemptMonitoringState>(state => state.CameraStatus == "Recording")), Times.Once);
        fixture.Repository.Verify(repository => repository.SaveAsync(default), Times.Once);
        fixture.Actor.SetupGet(actor => actor.UserId).Returns(Guid.NewGuid());
        await Assert.ThrowsAsync<ExamRoomOperationException>(() => fixture.Service.HeartbeatAsync(fixture.Attempt.AttemptId,
            new(Guid.NewGuid(), 2, "Recording"), default));
    }

    [Fact]
    public async Task FinishedAttemptRejectsHeartbeat()
    {
        var fixture = Setup();
        fixture.Attempt.Status = ExamAttemptStatus.Submitted;
        await Assert.ThrowsAsync<ExamRoomOperationException>(() => fixture.Service.HeartbeatAsync(fixture.Attempt.AttemptId,
            new(Guid.NewGuid(), 1, "Recording"), default));
        fixture.Repository.Verify(repository => repository.SaveAsync(default), Times.Never);
    }

    [Fact]
    public async Task RoomViewRequiresUniversityAndAssignmentAndHidesStaleCamera()
    {
        var schedule = new ExamSchedule { ExamSubject = new ExamSubject { Subject = new Subject { UniversityId = Guid.NewGuid() } } };
        var actor = new Mock<IUniversityAccessContext>();
        actor.SetupGet(context => context.UserId).Returns(Guid.NewGuid());
        actor.SetupGet(context => context.UniversityId).Returns(schedule.ExamSubject.Subject.UniversityId);
        actor.SetupGet(context => context.Role).Returns("Lecturer");
        var access = new Mock<IExamIntegrityRepository>();
        access.Setup(repository => repository.GetScheduleAsync(schedule.ExamScheduleId, default)).ReturnsAsync(schedule);
        var repository = new Mock<IExamMonitoringRepository>();
        var service = new ExamMonitoringService(repository.Object, access.Object, actor.Object, TimeProvider.System);
        await Assert.ThrowsAsync<ExamRoomOperationException>(() => service.GetAsync(schedule.ExamScheduleId, default));
        access.Setup(repository => repository.IsAssignedAsync(schedule.ExamScheduleId, actor.Object.UserId!.Value, default)).ReturnsAsync(true);
        var attemptId = Guid.NewGuid();
        repository.Setup(repo => repo.ListAsync(schedule.ExamScheduleId, default)).ReturnsAsync(new List<LearnAble.BE.Repositories.Queries.ExamMonitoringRow>
        {
            new(Guid.NewGuid(), Guid.NewGuid(), "student", "Student", "A1", "Present", attemptId, "Active",
                DateTimeOffset.UtcNow.AddHours(1), 10, DateTimeOffset.UtcNow.AddMinutes(-2), "Recording", null)
        });
        repository.Setup(repo => repo.AnswersAsync(schedule.ExamScheduleId, default)).ReturnsAsync(new List<(Guid, string)>
        {
            (attemptId, "{\"text\":\"answer\"}"), (attemptId, "{\"text\":\" \"}")
        });
        var row = Assert.Single((await service.GetAsync(schedule.ExamScheduleId, default)).Students);
        Assert.Equal("Offline", row.ConnectionStatus);
        Assert.Equal("Unknown", row.CameraStatus);
        Assert.Equal(1, row.AnsweredQuestionCount);
        actor.SetupGet(context => context.UniversityId).Returns(Guid.NewGuid());
        await Assert.ThrowsAsync<ExamRoomOperationException>(() => service.GetAsync(schedule.ExamScheduleId, default));
    }

    private static (ExamMonitoringService Service, Mock<IExamMonitoringRepository> Repository,
        Mock<IUniversityAccessContext> Actor, ExamAttempt Attempt) Setup()
    {
        var universityId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var attempt = new ExamAttempt { DeadlineAt = DateTimeOffset.UtcNow.AddHours(1),
            Enrollment = new ExamEnrollment { StudentId = studentId, ExamSchedule = new ExamSchedule {
                Status = ExamScheduleStatus.Open, ExamSubject = new ExamSubject { Subject = new Subject { UniversityId = universityId } } } } };
        var access = new Mock<IExamIntegrityRepository>();
        access.Setup(repository => repository.GetAttemptAsync(attempt.AttemptId, false, default)).ReturnsAsync(attempt);
        var actor = new Mock<IUniversityAccessContext>();
        actor.SetupGet(context => context.Role).Returns("Student");
        actor.SetupGet(context => context.UserId).Returns(studentId);
        actor.SetupGet(context => context.UniversityId).Returns(universityId);
        var repository = new Mock<IExamMonitoringRepository>();
        return (new ExamMonitoringService(repository.Object, access.Object, actor.Object, TimeProvider.System), repository, actor, attempt);
    }
}
