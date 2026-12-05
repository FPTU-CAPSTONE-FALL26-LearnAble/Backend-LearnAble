using Amazon;
using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Email;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class AmazonSesEmailSender(IOptions<CredentialEmailSettings> settings, IAmazonSimpleEmailServiceV2? ses = null) : ICredentialEmailSender, IDisposable
{
    private readonly Lazy<IAmazonSimpleEmailServiceV2> client = new(() => ses ?? new AmazonSimpleEmailServiceV2Client(RegionEndpoint.GetBySystemName(settings.Value.Region)));
    public async Task<string> SendAsync(string recipient, CredentialEmailContent content, CancellationToken ct)
    {
        using var logo = CredentialEmailLogo.Open();
        var response = await client.Value.SendEmailAsync(new SendEmailRequest
        {
            FromEmailAddress = settings.Value.FromAddress,
            Destination = new Destination { ToAddresses = new List<string> { recipient } },
            Content = new EmailContent { Simple = new Message
            {
                Subject = new Content { Data = content.Subject, Charset = "UTF-8" },
                Body = new Body { Text = new Content { Data = content.Text, Charset = "UTF-8" }, Html = new Content { Data = content.Html, Charset = "UTF-8" } },
                Attachments = new List<Attachment> { new()
                {
                    FileName = "learnable-logo.png", ContentType = "image/png", RawContent = logo,
                    ContentId = CredentialEmailTemplate.LogoContentId, ContentDisposition = AttachmentContentDisposition.INLINE,
                    ContentTransferEncoding = AttachmentContentTransferEncoding.BASE64
                } }
            } }
        }, ct);
        return response.MessageId;
    }
    public void Dispose() { if (ses is null && client.IsValueCreated) { client.Value.Dispose(); } }
}
