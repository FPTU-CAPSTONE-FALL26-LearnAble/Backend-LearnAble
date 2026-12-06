using LearnAble.BE.Services.Email;
using LearnAble.BE.Services.Extensions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MimeKit;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class SmtpCredentialEmailTests
{
    [Theory]
    [InlineData("StartTls", 587, SecureSocketOptions.StartTls)]
    [InlineData("SslOnConnect", 465, SecureSocketOptions.SslOnConnect)]
    public async Task SendsEnglishTemplateWithInlineLogoOverRequiredTls(string security, int port, SecureSocketOptions expectedSecurity)
    {
        var options = Settings();
        options.Smtp.Security = security;
        options.Smtp.Port = port;
        using var cancellation = new CancellationTokenSource();
        var ct = cancellation.Token;
        var client = new Mock<ISmtpClient>();
        client.Setup(x => x.ConnectAsync("smtp.gmail.com", port, expectedSecurity, ct)).Returns(Task.CompletedTask);
        client.Setup(x => x.AuthenticateAsync("sender@example.invalid", "test-only-password", ct)).Returns(Task.CompletedTask);
        string? messageId = null;
        client.Setup(x => x.SendAsync(It.IsAny<MimeMessage>(), ct, It.IsAny<ITransferProgress>()))
            .Callback<MimeMessage, CancellationToken, ITransferProgress>((message, _, _) =>
            {
                // Serialize and parse MIME to verify the bytes that SMTP will send.
                using var stream = new MemoryStream();
                message.WriteTo(stream);
                stream.Position = 0;
                using var parsed = MimeMessage.Load(stream);
                Assert.Equal("sender@example.invalid", Assert.Single(parsed.From.Mailboxes).Address);
                Assert.Equal("student@example.invalid", Assert.Single(parsed.To.Mailboxes).Address);
                Assert.Contains("AbCd1234", parsed.TextBody);
                Assert.Contains("cid:learnable-logo", parsed.HtmlBody);
                var logo = Assert.Single(parsed.BodyParts.OfType<MimePart>().Where(x => x.ContentId == "learnable-logo"));
                Assert.Equal("image/png", logo.ContentType.MimeType);
                Assert.Equal(ContentDisposition.Inline, logo.ContentDisposition.Disposition);
                using var actual = new MemoryStream();
                logo.Content.DecodeTo(actual);
                using var expected = CredentialEmailLogo.Open();
                Assert.Equal(expected.ToArray(), actual.ToArray());
                messageId = parsed.MessageId;
            }).ReturnsAsync("250 Accepted");
        var sender = new SmtpEmailSender(Options.Create(options), () => client.Object);
        var content = CredentialEmailTemplate.Render(new("Student", "ST001", "AbCd1234"), "student@example.invalid", "AccountCreated", "https://www.learnable.site/");
        var returnedId = await sender.SendAsync("student@example.invalid", content, ct);
        Assert.Equal(messageId, returnedId);
        Assert.False(string.IsNullOrWhiteSpace(messageId));
        client.VerifyAll();
        client.Verify(x => x.Dispose(), Times.Once);
    }

    [Fact]
    public async Task AuthenticationFailurePropagatesWithoutSendingAndDisposesClient()
    {
        var client = new Mock<ISmtpClient>();
        client.Setup(x => x.ConnectAsync(It.IsAny<string>(), It.IsAny<int>(), SecureSocketOptions.StartTls, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        client.Setup(x => x.AuthenticateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AuthenticationException("Test authentication failure"));
        var sender = new SmtpEmailSender(Options.Create(Settings()), () => client.Object);
        await Assert.ThrowsAsync<AuthenticationException>(() => sender.SendAsync("student@example.invalid", new("Subject", "Text", "<p>Text</p>"), default));
        client.Verify(x => x.SendAsync(It.IsAny<MimeMessage>(), It.IsAny<CancellationToken>(), It.IsAny<ITransferProgress>()), Times.Never);
        client.Verify(x => x.Dispose(), Times.Once);
    }

    [Theory]
    [InlineData("Ses", typeof(AmazonSesEmailSender))]
    [InlineData("smtp", typeof(SmtpEmailSender))]
    public void ConfigurationSelectsProvider(string provider, Type expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email:Provider"] = provider,
            // Registration needs connection settings; this test never opens a database.
            ["DB_HOST"] = "localhost", ["DB_PORT"] = "5432", ["DB_NAME"] = "smtp_registration_test",
            ["DB_USER"] = "test", ["DB_PASSWORD"] = "test-only"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLearnAbleBusinessServices(config);
        using var container = services.BuildServiceProvider();
        Assert.IsType(expected, container.GetRequiredService<ICredentialEmailSender>());
    }

    [Theory]
    [InlineData("None", "password", "smtp.gmail.com", 587)]
    [InlineData("Auto", "password", "smtp.gmail.com", 587)]
    [InlineData("StartTls", "", "smtp.gmail.com", 587)]
    [InlineData("StartTls", "password", "", 587)]
    [InlineData("StartTls", "password", "smtp.gmail.com", 0)]
    public void EnabledSmtpRejectsMissingCredentialsAndInsecureTransport(string security, string password, string host, int port)
    {
        var options = Settings();
        options.Smtp.Security = security;
        options.Smtp.Password = password;
        options.Smtp.Host = host;
        options.Smtp.Port = port;
        Assert.False(options.IsValid());
    }

    [Fact]
    public void SesRemainsDefaultAndDoesNotRequireSmtpCredentials()
    {
        Assert.True(new CredentialEmailSettings { Enabled = true, FromAddress = "sender@example.invalid" }.IsValid());
        var options = Settings();
        options.Provider = "unknown";
        Assert.False(options.IsValid());
    }

    private static CredentialEmailSettings Settings() => new()
    {
        Enabled = true, Provider = "Smtp", FromAddress = "sender@example.invalid",
        Smtp = new() { Username = "sender@example.invalid", Password = "test-only-password" }
    };
}
