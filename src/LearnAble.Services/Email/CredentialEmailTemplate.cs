using System.Net;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Implementations;

namespace LearnAble.BE.Services.Email;

public static class CredentialEmailTemplate
{
    public const string LogoContentId = "learnable-logo";

    public static CredentialEmailContent Render(CredentialEmailPayload payload, string recipient, string kind, string loginUrl)
    {
        var created = kind == "AccountCreated";
        var title = created ? "Welcome to LearnAble" : "Your LearnAble password has been reset";
        var introduction = created ? "Your LearnAble account is ready. Use the details below to sign in."
            : "Your password has been reset. Use the new password below to sign in.";
        var note = created ? "If you were not expecting this account, please contact your university staff."
            : "If you did not request this change, please contact your university staff.";
        const string passwordNote = "This is your sign-in password. You can keep using it or change it in your account settings whenever you wish.";
        var text = $"Hello {payload.FullName},\n\n{introduction}\n\nAccount code: {payload.UserCode}\nEmail: {recipient}\nPassword: {payload.Secret}\n\n{passwordNote}" +
            (string.IsNullOrWhiteSpace(loginUrl) ? "" : $"\n\nSign in: {loginUrl}") + $"\n\nKeep your password private.\n{note}\n\nLearnAble\nAccessible learning for everyone.";
        static string H(string value) => WebUtility.HtmlEncode(value);
        var button = string.IsNullOrWhiteSpace(loginUrl) ? "" :
            $"<p style=\"margin:28px 0\"><a href=\"{H(loginUrl)}\" style=\"background:#102d51;color:#ffffff;display:inline-block;padding:14px 28px;border-radius:8px;text-decoration:none;font-weight:bold\">Sign in to LearnAble</a></p>";
        var html = $$"""
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{{H(title)}}</title></head>
            <body style="margin:0;padding:24px 12px;background:#f2f5f9;color:#172b45;font-family:Arial,Helvetica,sans-serif">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0"><tr><td align="center">
            <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="width:100%;max-width:600px;background:#ffffff;border:1px solid #e1e7ef;border-radius:12px">
            <tr><td style="padding:28px 32px 20px;border-bottom:3px solid #ff8500">
              <img src="cid:{{LogoContentId}}" alt="LearnAble - Accessible learning" width="280" style="display:block;width:280px;max-width:100%;height:auto;border:0">
            </td></tr>
            <tr><td style="padding:28px 32px;font-size:16px;line-height:1.6">
              <h1 style="font-size:24px;line-height:1.3;margin:0 0 20px;color:#102d51">{{H(title)}}</h1>
              <p>Hello {{H(payload.FullName)}},</p>
              <p>{{H(introduction)}}</p>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f5f8fc;border:1px solid #dce4ee;border-radius:8px">
                <tr><td style="padding:18px 20px">
                  <p style="margin:0 0 8px"><strong>Account code:</strong> {{H(payload.UserCode)}}</p>
                  <p style="margin:0 0 12px"><strong>Email:</strong> {{H(recipient)}}</p>
                  <p style="margin:0"><strong>Password:</strong><br><span style="font-family:Consolas,monospace;font-size:26px;font-weight:bold;letter-spacing:2px;color:#102d51">{{H(payload.Secret)}}</span></p>
                </td></tr>
              </table>
              <p>{{H(passwordNote)}}</p>
              {{button}}
              <p style="font-size:14px;color:#485b73">Keep your password private.<br>{{H(note)}}</p>
            </td></tr>
            <tr><td style="padding:20px 32px;background:#f8fafc;font-size:13px;color:#485b73;border-top:1px solid #e1e7ef">LearnAble<br>Accessible learning for everyone.</td></tr>
            </table>
            </td></tr></table>
            </body></html>
            """;
        return new(title, text, html);
    }
}
