using LearnAble.BE.Repositories;
using LearnAble.BE.Repositories.Entities;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Repositories.Implementations;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CredentialEmailValidationTests
{
    [Fact]
    public Task AdminCredentialsRemainValidWithoutAUniversity() =>
        VerifyValidationAsync(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options,
            CredentialEmailValidationResult.Valid, UserRole.Admin);

    [Theory]
    [InlineData(CredentialEmailValidationResult.Valid)]
    [InlineData(CredentialEmailValidationResult.LeaseLost)]
    [InlineData(CredentialEmailValidationResult.AccountUnavailable)]
    [InlineData(CredentialEmailValidationResult.UniversityInactive)]
    [InlineData(CredentialEmailValidationResult.SecurityVersionChanged)]
    [InlineData(CredentialEmailValidationResult.RecipientChanged)]
    [InlineData(CredentialEmailValidationResult.Expired)]
    public Task ValidationIdentifiesReason(CredentialEmailValidationResult expected) =>
        VerifyValidationAsync(new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, expected);

    internal static async Task VerifyValidationAsync(DbContextOptions<LearnAbleDbContext> options, CredentialEmailValidationResult expected, UserRole role = UserRole.Staff)
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = new LearnAbleDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var university = new University
        {
            Code = Guid.NewGuid().ToString("N")[..16], Name = "Mail validation", ShortName = "Mail",
            NameEn = "Mail validation", Subdomain = Guid.NewGuid().ToString("N"),
            EmailDomain = Guid.NewGuid().ToString("N") + ".invalid"
        };
        var user = new AppUser
        {
            UniversityId = role == UserRole.Admin ? null : university.UniversityId, Role = role, FullName = "Mail validation",
            UserCode = Guid.NewGuid().ToString("N")[..16], Email = Guid.NewGuid().ToString("N") + "@example.invalid"
        };
        var mail = new CredentialEmail
        {
            UserId = user.UserId, Recipient = user.Email, ExpiresAt = now.AddHours(1),
            NextAttemptAt = now, EncryptedPayload = "test-payload"
        };
        db.AddRange(university, user, mail);
        await db.SaveChangesAsync();
        await using var repository = new CredentialMailRepository(options);
        var claimed = await repository.ClaimAsync(now, default);
        Assert.NotNull(claimed);
        Assert.Equal(mail.Id, claimed.Id);
        switch (expected)
        {
            case CredentialEmailValidationResult.LeaseLost:
                await db.Entry(mail).ReloadAsync();
                mail.LeaseId = Guid.NewGuid();
                break;
            case CredentialEmailValidationResult.AccountUnavailable:
                user.Status = UserStatus.Inactive;
                break;
            case CredentialEmailValidationResult.UniversityInactive:
                university.Status = UniversityStatus.Inactive;
                break;
            case CredentialEmailValidationResult.SecurityVersionChanged:
                user.SecurityVersion++;
                break;
            case CredentialEmailValidationResult.RecipientChanged:
                user.Email = Guid.NewGuid().ToString("N") + "@example.invalid";
                break;
            case CredentialEmailValidationResult.Expired:
                claimed.ExpiresAt = now;
                break;
        }
        await db.SaveChangesAsync();

        Assert.Equal(expected, await repository.ValidateAsync(claimed, now, default));
        Assert.Equal(expected == CredentialEmailValidationResult.Valid, await repository.IsCurrentAsync(claimed, now, default));
        await db.Entry(mail).ReloadAsync();
        mail.Status = "Cancelled";
        mail.EncryptedPayload = null;
        mail.LeaseUntil = null;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task ExpiryCleanupLogsReasonWithoutPayloadOrRecipient()
    {
        var options = new DbContextOptionsBuilder<LearnAbleDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var now = DateTimeOffset.UtcNow;
        var email = new CredentialEmail
        {
            Recipient = "private@example.invalid", EncryptedPayload = "private-payload", ExpiresAt = now
        };
        await using var db = new LearnAbleDbContext(options);
        db.Add(email);
        await db.SaveChangesAsync();
        var logger = new RecordingLogger<CredentialMailRepository>();
        await using var repository = new CredentialMailRepository(options, logger);

        await repository.PurgeAsync(now, default);

        await db.Entry(email).ReloadAsync();
        Assert.Equal("Cancelled", email.Status);
        Assert.Null(email.EncryptedPayload);
        var message = Assert.Single(logger.Messages);
        Assert.Contains(email.Id.ToString(), message);
        Assert.Contains(nameof(CredentialEmailValidationResult.Expired), message);
        Assert.DoesNotContain("private@example.invalid", message);
        Assert.DoesNotContain("private-payload", message);
    }

    [Fact]
    public async Task LostLeaseDoesNotCancelOrOverwriteAnotherWorkersEmail()
    {
        var repository = new Mock<ICredentialMailRepository>();
        var email = new CredentialEmail();
        repository.Setup(r => r.ClaimAsync(It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(email);
        repository.Setup(r => r.ValidateAsync(email, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(CredentialEmailValidationResult.LeaseLost);
        var sender = new Mock<ICredentialEmailSender>(MockBehavior.Strict);
        var processor = new CredentialEmailProcessor(repository.Object, Mock.Of<IEmailPayloadProtector>(), sender.Object,
            Options.Create(new CredentialEmailSettings { Enabled = true }), TimeProvider.System, new RecordingLogger<CredentialEmailProcessor>());

        Assert.True(await processor.ProcessAsync(default));

        repository.Verify(r => r.CompleteAsync(It.IsAny<CredentialEmail>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<string?>(), default), Times.Never);
        sender.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(CredentialEmailValidationResult.AccountUnavailable)]
    [InlineData(CredentialEmailValidationResult.UniversityInactive)]
    [InlineData(CredentialEmailValidationResult.SecurityVersionChanged)]
    [InlineData(CredentialEmailValidationResult.RecipientChanged)]
    [InlineData(CredentialEmailValidationResult.Expired)]
    public async Task CancellationLogsOnlyEmailIdAndReason(CredentialEmailValidationResult reason)
    {
        var repository = new Mock<ICredentialMailRepository>();
        var email = new CredentialEmail { Recipient = "private@example.invalid", EncryptedPayload = "private-payload" };
        repository.Setup(r => r.ClaimAsync(It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(email);
        repository.Setup(r => r.ValidateAsync(email, It.IsAny<DateTimeOffset>(), default)).ReturnsAsync(reason);
        var logger = new RecordingLogger<CredentialEmailProcessor>();
        var sender = new Mock<ICredentialEmailSender>(MockBehavior.Strict);
        var processor = new CredentialEmailProcessor(repository.Object, Mock.Of<IEmailPayloadProtector>(), sender.Object,
            Options.Create(new CredentialEmailSettings { Enabled = true }), TimeProvider.System, logger);

        Assert.True(await processor.ProcessAsync(default));

        repository.Verify(r => r.CompleteAsync(email, "Cancelled", It.IsAny<DateTimeOffset>(), null, default), Times.Once);
        var message = Assert.Single(logger.Messages);
        Assert.Contains(email.Id.ToString(), message);
        Assert.Contains(reason.ToString(), message);
        Assert.DoesNotContain(email.Recipient, message);
        Assert.DoesNotContain("private-payload", message);
        sender.VerifyNoOtherCalls();
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
