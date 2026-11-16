using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ExamSignalPolicyTests
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Theory]
    [InlineData(89, false, false, false, false)]
    [InlineData(90, false, false, true, true)]
    [InlineData(90, true, false, true, false)]
    [InlineData(90, false, true, false, false)]
    public async Task DetectionRechecksThresholdGradingAndAttemptState(int age, bool grading, bool submitted, bool incidentExpected, bool reportExpected)
    {
        var now = DateTimeOffset.UtcNow;
        var attempt = new ExamAttempt { StartedAt = now.AddMinutes(-10), DeadlineAt = now.AddMinutes(10),
            Status = submitted ? ExamAttemptStatus.Submitted : ExamAttemptStatus.Active,
            Enrollment = new ExamEnrollment { ExamSchedule = new ExamSchedule { Status = ExamScheduleStatus.Open,
                OpenedAt = now.AddMinutes(-10), ExamSubject = new ExamSubject { Subject = new Subject { UniversityId = Guid.NewGuid() } } } } };
        var repository = new Mock<IExamSignalRepository>();
        repository.Setup(repo => repo.CandidatesAsync(It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), now, default)).ReturnsAsync(new List<Guid> { attempt.AttemptId });
        repository.Setup(repo => repo.AttemptAsync(attempt.AttemptId, default)).ReturnsAsync(attempt);
        repository.Setup(repo => repo.StateAsync(attempt.AttemptId, default)).ReturnsAsync(new ExamAttemptMonitoringState {
            AttemptId = attempt.AttemptId, LastSeenAt = now.AddSeconds(-age) });
        repository.Setup(repo => repo.GradingStartedAsync(attempt.AttemptId, default)).ReturnsAsync(grading);
        var service = new ExamSignalService(repository.Object, new Clock(now), Options.Create(new ExamSignalSettings()), NullLogger<ExamSignalService>.Instance);
        await service.ProcessAsync(now.AddHours(-1), default);
        repository.Verify(repo => repo.AddIncident(It.IsAny<ExamAttemptSignalIncident>()), incidentExpected ? Times.Once() : Times.Never());
        repository.Verify(repo => repo.AddEvent(It.Is<ExamAttemptIntegrityEvent>(entry => entry.Source == "System" && entry.ActorId == null)), reportExpected ? Times.Once() : Times.Never());
        Assert.Equal(submitted ? ExamAttemptStatus.Submitted : ExamAttemptStatus.Active, attempt.Status);
    }
}
