using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using System.Text.Json;
using Amazon;
using Amazon.Runtime;
using System.Net;
using System.Text;
using LearnAble.BE.Services.Email;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class CredentialEmailTemplateTests
{
    [Theory]
    [InlineData("AccountCreated", "Welcome to LearnAble")]
    [InlineData("PasswordReset", "Your LearnAble password has been reset")]
    [InlineData("PasswordRecovery", "Your LearnAble password has been reset")]
    public void EnglishEmailIncludesPermanentPasswordAndEscapesPersonalData(string kind, string subject)
    {
        var payload = new CredentialEmailPayload("A <script>alert(1)</script>", "SE<001>", "AbCd1234");
        var content = CredentialEmailTemplate.Render(payload, "a@example.invalid", kind, "https://example.invalid/login?a=1&b=2");
        Assert.Equal(subject, content.Subject);
        Assert.Contains("Password: AbCd1234", content.Text);
        Assert.Contains("keep using it or change it", content.Text);
        Assert.DoesNotContain("verification code", content.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("10 minutes", content.Text);
        Assert.Contains("&lt;script&gt;", content.Html); Assert.DoesNotContain("<script>", content.Html);
        Assert.Contains("a=1&amp;b=2", content.Html);
        Assert.Contains("cid:learnable-logo", content.Html); Assert.Contains("alt=\"LearnAble", content.Html);
        Assert.Contains("lang=\"en\"", content.Html);
    }

    [Fact]
    public async Task SesRequestIncludesHtmlPlainTextAndTheAttachedLogoAsInlineImage()
    {
        var content = CredentialEmailTemplate.Render(new("Student", "SE001", "AbCd1234"), "a@example.invalid", "PasswordRecovery", "https://example.invalid/login");
        var ses = new Mock<IAmazonSimpleEmailServiceV2>();
        ses.Setup(x => x.SendEmailAsync(It.IsAny<SendEmailRequest>(), It.IsAny<CancellationToken>()))
            .Callback<SendEmailRequest, CancellationToken>((request, _) =>
            {
                Assert.Equal("no-reply@example.invalid", request.FromEmailAddress);
                Assert.Equal(content.Html, request.Content.Simple.Body.Html.Data);
                Assert.Equal(content.Text, request.Content.Simple.Body.Text.Data);
                var logo = Assert.Single(request.Content.Simple.Attachments);
                Assert.Equal(AttachmentContentDisposition.INLINE, logo.ContentDisposition);
                Assert.Equal("image/png", logo.ContentType); Assert.Equal("learnable-logo", logo.ContentId);
                Assert.Equal("BC4A76C4B2BA2179CCFBCFA7382B0E0AE606C45C42AA09C38C782BFD02ED4187",
                    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(logo.RawContent.ToArray())));
            }).ReturnsAsync(new SendEmailResponse { MessageId = "ses-id" });
        using var sender = new AmazonSesEmailSender(Options.Create(new CredentialEmailSettings { FromAddress = "no-reply@example.invalid" }), ses.Object);
        Assert.Equal("ses-id", await sender.SendAsync("a@example.invalid", content, default));
        ses.Verify(x => x.SendEmailAsync(It.IsAny<SendEmailRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SignedSesHttpRequestRetainsTheLogoBytes()
    {
        var handler = new LogoHandler();
        using var client = new AmazonSimpleEmailServiceV2Client(new BasicAWSCredentials("test-key", "test-secret"),
            new AmazonSimpleEmailServiceV2Config { RegionEndpoint = RegionEndpoint.APSoutheast2, HttpClientFactory = new TestHttpClientFactory(handler) });
        using var sender = new AmazonSesEmailSender(Options.Create(new CredentialEmailSettings { FromAddress = "sender@example.invalid" }), client);
        var content = CredentialEmailTemplate.Render(new("Test", "TEST", "AbCd1234"), "recipient@example.invalid", "AccountCreated", "");
        Assert.Equal("ses-id", await sender.SendAsync("recipient@example.invalid", content, default));
        Assert.True(handler.Verified);
    }

    private sealed class TestHttpClientFactory(HttpMessageHandler handler) : Amazon.Runtime.HttpClientFactory
    {
        public override HttpClient CreateHttpClient(IClientConfig clientConfig) => new(handler, disposeHandler: false);
    }

    private sealed class LogoHandler : HttpMessageHandler
    {
        public bool Verified { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var json = JsonDocument.Parse(await request.Content!.ReadAsByteArrayAsync(cancellationToken));
            var bytes = json.RootElement.GetProperty("Content").GetProperty("Simple").GetProperty("Attachments")[0]
                .GetProperty("RawContent").GetBytesFromBase64();
            using var expected = CredentialEmailLogo.Open();
            Assert.Equal(expected.ToArray(), bytes);
            Verified = true;
            return new(HttpStatusCode.OK) { Content = new StringContent("{\"MessageId\":\"ses-id\"}", Encoding.UTF8, "application/json") };
        }
    }
}
