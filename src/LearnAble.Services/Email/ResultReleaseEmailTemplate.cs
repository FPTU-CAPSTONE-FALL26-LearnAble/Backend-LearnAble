using System.Net;
using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Email;

public static class ResultReleaseEmailTemplate
{
    public static CredentialEmailContent Render(string name, string exam, string url, Guid deliveryId)
    {
        const string subject = "Your results are available — LearnAble";
        var text = $"Hello {name},\n\nYour results for {exam} have been released. Sign in to LearnAble to view your score and feedback.\n\nView results: {url}\n\nLearnAble";
        var html = $"<html lang=\"en\"><body><img src=\"cid:{CredentialEmailTemplate.LogoContentId}\" alt=\"LearnAble\" width=\"240\"><h1>Your results are available</h1><p>Hello {WebUtility.HtmlEncode(name)},</p><p>Your results for {WebUtility.HtmlEncode(exam)} have been released.</p><p>Sign in to LearnAble to view your score and feedback.</p><p><a href=\"{WebUtility.HtmlEncode(url)}\">View results</a></p></body></html>";
        return new(subject, text, html, $"results-{deliveryId:N}@learnable.site");
    }
}
