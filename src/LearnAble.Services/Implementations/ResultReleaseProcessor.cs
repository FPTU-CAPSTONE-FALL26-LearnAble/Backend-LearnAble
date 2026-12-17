using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.Email;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class ResultReleaseProcessor(IResultReleaseWorkerRepository repository, ICredentialEmailSender sender,
    IOptions<CredentialEmailSettings> email, IOptions<ResultReleaseMessagingOptions> settings, TimeProvider time)
{
    public async Task ProcessAsync(Guid id, int attempt, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var delivery = await repository.ClaimAsync(id, attempt, now, ct);
        if (delivery is null) return;
        if (delivery.Event.ReleasedAt.AddHours(24) <= now)
        {
            await repository.CompleteAsync(delivery, "Skipped", "EXPIRED", null, now, ct);
            return;
        }
        var user = await repository.RecipientAsync(delivery, ct);
        if (user is null)
        {
            await repository.CompleteAsync(delivery, "Skipped", "RECIPIENT_UNAVAILABLE", null, now, ct);
            return;
        }
        var path = delivery.Event.SourceType == "Official" ? $"/results/{delivery.Event.SourceId:D}" : $"/practice/{delivery.Event.SourceId:D}/result";
        if (delivery.Channel == "Notification")
        {
            await repository.SaveNotificationAsync(delivery, "Your results are available", $"Your results for {delivery.Event.Name} have been released. Open your results to view your score and feedback.", path, now, ct);
            return;
        }
        string messageId;
        try
        {
            if (!email.Value.Enabled) throw new InvalidOperationException("Email delivery disabled.");
            var baseUrl = string.IsNullOrWhiteSpace(settings.Value.FrontendUrl) ? email.Value.LoginUrl : settings.Value.FrontendUrl;
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var origin) || origin.Scheme != "https") throw new InvalidOperationException("Frontend URL is required.");
            var url = new Uri(origin, path).AbsoluteUri;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            messageId = await sender.SendAsync(user.Email, ResultReleaseEmailTemplate.Render(user.FullName, delivery.Event.Name, url, delivery.DeliveryId), timeout.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is not Microsoft.Extensions.Options.OptionsValidationException)
        {
            await repository.CompleteAsync(delivery, delivery.Attempts >= 5 ? "Failed" : "Pending", "EMAIL_DELIVERY_FAILED", null, time.GetUtcNow(), ct);
            return;
        }
        await repository.CompleteAsync(delivery, "Sent", null, messageId, time.GetUtcNow(), ct);
    }
}
