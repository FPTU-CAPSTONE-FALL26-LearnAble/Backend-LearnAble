using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Email;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace LearnAble.BE.Services.Implementations;

public sealed class SmtpEmailSender(IOptions<CredentialEmailSettings> settings, Func<ISmtpClient>? createClient = null) : ICredentialEmailSender
{
    public async Task<string> SendAsync(string recipient, CredentialEmailContent content, CancellationToken ct)
    {
        var options = settings.Value;
        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress("LearnAble", options.FromAddress));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = content.Subject;
        message.MessageId = content.MessageId ?? MimeKit.Utils.MimeUtils.GenerateMessageId();
        var body = new BodyBuilder { TextBody = content.Text, HtmlBody = content.Html };
        using var logo = CredentialEmailLogo.Open();
        var resource = body.LinkedResources.Add("learnable-logo.png", logo, new ContentType("image", "png"), ct);
        resource.ContentId = CredentialEmailTemplate.LogoContentId;
        resource.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
        message.Body = body.ToMessageBody();

        // A fresh connection per delivery avoids sharing a non-thread-safe SMTP client.
        using var client = createClient?.Invoke() ?? new SmtpClient();
        client.Timeout = 20000;
        var security = options.Smtp.Security.Equals("SslOnConnect", StringComparison.OrdinalIgnoreCase)
            ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(options.Smtp.Host, options.Smtp.Port, security, ct);
        await client.AuthenticateAsync(options.Smtp.Username, options.Smtp.Password, ct);
        await client.SendAsync(message, ct);
        // Once accepted, a disconnect failure must not cause the outbox to resend the email.
        return message.MessageId;
    }
}
