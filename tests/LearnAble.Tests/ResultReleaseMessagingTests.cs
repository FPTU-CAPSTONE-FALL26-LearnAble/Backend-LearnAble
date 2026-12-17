using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Email;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class ResultReleaseMessagingTests
{
    [Fact]
    public async Task PracticeStagesTwoChannelsPerSubmittedStudentAndDoesNotDuplicateRelease()
    {
        await using var db = new LearnAbleDbContext(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var student = Guid.NewGuid();
        var session = new PracticeSession
        {
            Name = "Practice", ReleasedAt = DateTimeOffset.UtcNow,
            ExamPaper = new ExamPaper { ExamSubject = new ExamSubject { Subject = new Subject { UniversityId = Guid.NewGuid() } } },
            Participants = [new() { StudentId = student, Attempts = [new() { SubmittedAt = DateTimeOffset.UtcNow }] }, new() { StudentId = Guid.NewGuid() }]
        };
        var repo = new ResultReleaseRepository(db);
        await repo.StagePracticeAsync(session, Guid.NewGuid(), default); await db.SaveChangesAsync();
        await repo.StagePracticeAsync(session, Guid.NewGuid(), default); await db.SaveChangesAsync();
        Assert.Single(await db.Set<ResultReleaseEvent>().ToListAsync());
        var deliveries = await db.Set<ResultReleaseDelivery>().ToListAsync();
        Assert.Equal(2, deliveries.Count); Assert.All(deliveries, d => Assert.Equal(student, d.StudentId));
    }

    [Fact]
    public async Task NotificationAndCompletionAreAtomicAndRedeliveryCannotClaimCompletedTask()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var delivery = new ResultReleaseDelivery
        {
            Channel = "Notification", StudentId = Guid.NewGuid(), AvailableAt = DateTimeOffset.UtcNow.AddMinutes(-1),
            Event = new ResultReleaseEvent { Name = "Exam", SourceType = "Official", ReleasedAt = DateTimeOffset.UtcNow }
        };
        await using (var db = new LearnAbleDbContext(options)) { db.Add(delivery); await db.SaveChangesAsync(); }
        await using (var repo = new ResultReleaseWorkerRepository(options))
        {
            var claimed = await repo.ClaimAsync(delivery.DeliveryId, 0, DateTimeOffset.UtcNow, default);
            Assert.NotNull(claimed);
            await repo.SaveNotificationAsync(claimed, "Results", "Available", "/results", DateTimeOffset.UtcNow, default);
        }
        await using var duplicateRepo = new ResultReleaseWorkerRepository(options);
        Assert.Null(await duplicateRepo.ClaimAsync(delivery.DeliveryId, 0, DateTimeOffset.UtcNow, default));
        await using var check = new LearnAbleDbContext(options);
        Assert.Single(await check.Notifications.ToListAsync()); Assert.Single(await check.UserNotifications.ToListAsync());
        Assert.Equal("Sent", (await check.Set<ResultReleaseDelivery>().SingleAsync()).Status);
    }

    [Fact]
    public async Task EmailFailuresScheduleRetryAndNeverInvokeNotificationWriter()
    {
        var delivery = new ResultReleaseDelivery { Channel = "Email", Attempts = 1, Event = new ResultReleaseEvent { ReleasedAt = DateTimeOffset.UtcNow, Name = "Exam" } };
        var repo = new Mock<IResultReleaseWorkerRepository>();
        repo.Setup(r => r.ClaimAsync(delivery.DeliveryId, 0, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(delivery);
        repo.Setup(r => r.RecipientAsync(delivery, default)).ReturnsAsync(new AppUser { Email = "student@example.com", FullName = "Student" });
        var sender = new Mock<ICredentialEmailSender>();
        sender.Setup(s => s.SendAsync(It.IsAny<string>(), It.IsAny<CredentialEmailContent>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException());
        var processor = new ResultReleaseProcessor(repo.Object, sender.Object, Options.Create(new CredentialEmailSettings { Enabled = true, LoginUrl = "https://www.learnable.site/" }), Options.Create(new ResultReleaseMessagingOptions()), TimeProvider.System);
        await processor.ProcessAsync(delivery.DeliveryId, 0, default);
        repo.Verify(r => r.CompleteAsync(delivery, "Pending", "EMAIL_DELIVERY_FAILED", null, It.IsAny<DateTimeOffset>(), default), Times.Once);
        repo.Verify(r => r.SaveNotificationAsync(It.IsAny<ResultReleaseDelivery>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void EmailTemplateEncodesContentAndUsesStableMessageId()
    {
        var id = Guid.NewGuid(); var message = ResultReleaseEmailTemplate.Render("<script>", "Exam & test", "https://www.learnable.site/results", id);
        Assert.DoesNotContain("<script>", message.Html); Assert.Contains("Exam &amp; test", message.Html);
        Assert.Contains("cid:learnable-logo", message.Html); Assert.Equal($"results-{id:N}@learnable.site", message.MessageId);
    }

    [Theory]
    [InlineData(false, "RECIPIENT_UNAVAILABLE")]
    [InlineData(true, "EXPIRED")]
    public async Task UnavailableOrExpiredRecipientIsSkippedWithoutSending(bool expired, string reason)
    {
        var delivery = new ResultReleaseDelivery { Channel = "Email", Event = new ResultReleaseEvent { ReleasedAt = DateTimeOffset.UtcNow.AddHours(expired ? -25 : 0) } };
        var repo = new Mock<IResultReleaseWorkerRepository>();
        repo.Setup(r => r.ClaimAsync(delivery.DeliveryId, 0, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(delivery);
        var sender = new Mock<ICredentialEmailSender>();
        var processor = new ResultReleaseProcessor(repo.Object, sender.Object, Options.Create(new CredentialEmailSettings()), Options.Create(new ResultReleaseMessagingOptions()), TimeProvider.System);
        await processor.ProcessAsync(delivery.DeliveryId, 0, default);
        repo.Verify(r => r.CompleteAsync(delivery, "Skipped", reason, null, It.IsAny<DateTimeOffset>(), default), Times.Once);
        sender.Verify(s => s.SendAsync(It.IsAny<string>(), It.IsAny<CredentialEmailContent>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
