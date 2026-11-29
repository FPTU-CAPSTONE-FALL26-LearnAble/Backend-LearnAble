using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamShiftEarlyEndTests
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static (ExamShiftLifecycleService Service, ExamShift Shift, List<ExamSchedule> Schedules,
        ExamAttempt Attempt, Mock<IExamAttemptFinalizationService> Finalizer,
        Mock<IExamAttendanceFinalizationService> Attendance) CreateScenario(
        bool opened = true, string role = "Examiner", bool foreignUniversity = false)
    {
        var now = new DateTimeOffset(2035, 1, 1, 11, 0, 0, TimeSpan.Zero);
        var universityId = Guid.NewGuid();
        var shift = new ExamShift
        {
            SharedExamSubjectId = Guid.NewGuid(),
            SharedExamSubject = new ExamSubject { Subject = new Subject { UniversityId = universityId } },
            StartsAt = now.AddHours(-1),
            EndsAt = now.AddHours(1),
            OpenedAt = opened ? now.AddHours(-1) : null,
            Status = ExamShiftStatus.Planned,
            Revision = 3
        };
        var schedules = Enumerable.Range(0, 2).Select(_ => new ExamSchedule
        {
            ExamShiftId = shift.ExamShiftId,
            Status = opened ? ExamScheduleStatus.Open : ExamScheduleStatus.Published
        }).ToList();
        var attempt = new ExamAttempt
        {
            StartedAt = now.AddMinutes(-20),
            DeadlineAt = now.AddMinutes(40),
            ShiftEndsAt = shift.EndsAt,
            Status = ExamAttemptStatus.Active
        };
        var shiftRepository = new Mock<IExamShiftLifecycleRepository>();
        shiftRepository.Setup(x => x.GetShiftAsync(shift.ExamShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(shift);
        shiftRepository.Setup(x => x.GetSchedulesAsync(shift.ExamShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(schedules);
        shiftRepository.Setup(x => x.GetActiveAttemptsAsync(shift.ExamShiftId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => attempt.Status == ExamAttemptStatus.Active ? [attempt] : []);
        shiftRepository.Setup(x => x.TouchShift(shift)).Callback(() => shift.Revision++);
        var scheduling = new Mock<IExamSchedulingRepository>();
        scheduling.Setup(x => x.BeginSchedulingAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IRepositoryTransaction?)null);
        var authoring = new Mock<IExamAuthoringRepository>();
        authoring.Setup(x => x.SaveAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var access = new Mock<IUniversityAccessContext>();
        access.SetupGet(x => x.Role).Returns(role);
        access.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        access.SetupGet(x => x.UniversityId).Returns(foreignUniversity ? Guid.NewGuid() : universityId);
        var finalizer = new Mock<IExamAttemptFinalizationService>();
        finalizer.Setup(x => x.FinalizeExpiredAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                attempt.Status = ExamAttemptStatus.Submitted;
                return 1;
            });
        var attendance = new Mock<IExamAttendanceFinalizationService>();
        attendance.Setup(x => x.FinalizeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = new ExamShiftLifecycleService(shiftRepository.Object, scheduling.Object, authoring.Object,
            Mock.Of<IExamSchedulingService>(), Mock.Of<IExamSnapshotReader>(),
            Mock.Of<IExamScheduleNotificationService>(), access.Object, new Clock(now), null,
            finalizer.Object, attendance.Object);
        return (service, shift, schedules, attempt, finalizer, attendance);
    }

    [Fact]
    public async Task EndEarlyAsync_CutsOffAttemptsAndClosesEveryRoom()
    {
        var (service, shift, schedules, attempt, finalizer, attendance) = CreateScenario();

        var result = await service.EndEarlyAsync(shift.ExamShiftId, 3, CancellationToken.None);

        Assert.Equal("Closed", result.Status);
        Assert.Equal(shift.EndsAt, attempt.DeadlineAt);
        Assert.Equal(shift.EndsAt, attempt.ShiftEndsAt);
        Assert.Equal(ExamShiftStatus.Completed, shift.Status);
        Assert.All(schedules, schedule => Assert.Equal(ExamScheduleStatus.Closed, schedule.Status));
        Assert.All(schedules, schedule => finalizer.Verify(x => x.FinalizeExpiredAsync(schedule.ExamScheduleId,
            It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once));
        Assert.All(schedules, schedule => attendance.Verify(x => x.FinalizeAsync(schedule.ExamScheduleId,
            It.IsAny<CancellationToken>()), Times.Once));

        var retry = await service.EndEarlyAsync(shift.ExamShiftId, 3, CancellationToken.None);
        Assert.Equal(result.Revision, retry.Revision);
    }

    [Theory]
    [InlineData(false, "Examiner")]
    [InlineData(true, "Lecturer")]
    public async Task EndEarlyAsync_RejectsUnopenedShiftOrNonExaminer(bool opened, string role)
    {
        var (service, shift, _, attempt, finalizer, _) = CreateScenario(opened, role);

        if (role == "Examiner")
        {
            await Assert.ThrowsAsync<ExamAuthoringException>(() => service.EndEarlyAsync(shift.ExamShiftId,
                3, CancellationToken.None));
        }
        else
        {
            await Assert.ThrowsAsync<AccessDeniedException>(() => service.EndEarlyAsync(shift.ExamShiftId,
                3, CancellationToken.None));
        }

        Assert.Equal(ExamAttemptStatus.Active, attempt.Status);
        finalizer.Verify(x => x.FinalizeExpiredAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EndEarlyAsync_RejectsAnotherUniversity()
    {
        var (service, shift, _, attempt, finalizer, _) = CreateScenario(foreignUniversity: true);

        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.EndEarlyAsync(shift.ExamShiftId,
            shift.Revision, CancellationToken.None));

        Assert.Equal(ExamAttemptStatus.Active, attempt.Status);
        finalizer.Verify(x => x.FinalizeExpiredAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EndEarlyAsync_RejectsStaleRevisionWithoutChangingAttempt()
    {
        var (service, shift, _, attempt, finalizer, _) = CreateScenario();

        await Assert.ThrowsAsync<ExamAuthoringException>(() => service.EndEarlyAsync(shift.ExamShiftId,
            2, CancellationToken.None));

        Assert.Equal(ExamAttemptStatus.Active, attempt.Status);
        Assert.Equal(ExamShiftStatus.Planned, shift.Status);
        finalizer.Verify(x => x.FinalizeExpiredAsync(It.IsAny<Guid>(), It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EndEarlyAsync_RetryClosesRoomsAfterAttendanceFailure()
    {
        var (service, shift, schedules, attempt, _, attendance) = CreateScenario();
        attendance.Setup(x => x.FinalizeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Attendance unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.EndEarlyAsync(shift.ExamShiftId,
            shift.Revision, CancellationToken.None));

        Assert.Equal(ExamShiftStatus.Completed, shift.Status);
        Assert.Equal(ExamAttemptStatus.Submitted, attempt.Status);
        Assert.All(schedules, schedule => Assert.Equal(ExamScheduleStatus.Open, schedule.Status));

        attendance.Setup(x => x.FinalizeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var result = await service.EndEarlyAsync(shift.ExamShiftId, 3, CancellationToken.None);
        Assert.Equal("Closed", result.Status);
        Assert.All(schedules, schedule => Assert.Equal(ExamScheduleStatus.Closed, schedule.Status));
    }
}
