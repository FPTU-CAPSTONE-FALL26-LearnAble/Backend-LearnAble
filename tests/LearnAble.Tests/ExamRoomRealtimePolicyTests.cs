using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Queries;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Moq;
using Xunit;
namespace LearnAble.BE.Tests;

public sealed class ExamRoomRealtimePolicyTests
{
    [Theory]
    [InlineData("Lecturer", true, true)]
    [InlineData("Lecturer", false, false)]
    [InlineData("Examiner", false, true)]
    [InlineData("Student", true, false)]
    public async Task SubscriptionRequiresCurrentRoleSessionAndAssignment(string role, bool assigned, bool expected)
    {
        var actor = new ExamRoomRealtimeActor(Guid.NewGuid(), Guid.NewGuid(), role, 0, DateTimeOffset.UtcNow.AddHours(1));
        var scheduleId = Guid.NewGuid();
        var repository = new Mock<IExamRoomRealtimeAccessRepository>();
        repository.Setup(repo => repo.GetAsync(scheduleId, actor.UniversityId, actor.UserId, default))
            .ReturnsAsync(new ExamRoomRealtimeAccessData(role, true, false, 0, assigned));
        var access = new ExamRoomRealtimeAccess(repository.Object);
        Assert.Equal(expected, await access.CanSubscribeAsync(scheduleId, actor, default));
        Assert.False(await access.CanSubscribeAsync(scheduleId, actor with { SecurityVersion = 1 }, default));
        Assert.False(await access.CanSubscribeAsync(scheduleId, actor with { ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1) }, default));
    }

    [Fact]
    public async Task FailedCommitDoesNotPublishRoomChange()
    {
        var universityId = Guid.NewGuid();
        var lecturerId = Guid.NewGuid();
        var schedule = new ExamSchedule { Status = ExamScheduleStatus.Open, OpenedAt = DateTimeOffset.UtcNow,
            OpenedBy = lecturerId, Room = new ExamRoom { UniversityId = universityId }, ExamSubject = new ExamSubject(), ExamShift = new ExamShift() };
        var assignment = new InvigilatorAssignment { AssignmentRole = InvigilatorRole.Chief,
            Lecturer = new LecturerProfile { AppUser = new AppUser { Role = UserRole.Lecturer, UniversityId = universityId } } };
        var repository = new Mock<IExamRoomOperationRepository>();
        repository.Setup(repo => repo.GetScheduleAsync(schedule.ExamScheduleId, default)).ReturnsAsync(schedule);
        repository.Setup(repo => repo.GetAssignmentAsync(schedule.ExamScheduleId, lecturerId, default)).ReturnsAsync(assignment);
        var transaction = new Mock<IRepositoryTransaction>();
        transaction.Setup(item => item.CommitAsync(default)).ThrowsAsync(new InvalidOperationException("Test commit failure"));
        repository.Setup(repo => repo.BeginOperationAsync(default)).ReturnsAsync(transaction.Object);
        var changes = new Mock<IExamRoomChangePublisher>();
        var service = new ExamRoomOperationService(repository.Object, Mock.Of<IExamAttemptStatusReader>(), TimeProvider.System, changes: changes.Object);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.OpenAsync(schedule.ExamScheduleId, lecturerId, null, default));
        changes.Verify(item => item.Publish(It.IsAny<Guid>(), It.IsAny<ExamRoomChangeKind>()), Times.Never);
        transaction.Setup(item => item.CommitAsync(default)).Returns(Task.CompletedTask);
        await service.OpenAsync(schedule.ExamScheduleId, lecturerId, null, default);
        changes.Verify(item => item.Publish(schedule.ExamScheduleId, ExamRoomChangeKind.RoomOpened), Times.Once);
    }
}
