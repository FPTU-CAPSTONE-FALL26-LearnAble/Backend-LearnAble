using System.Text.Json;
using LearnAble.BE.Services.Email;
using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Repositories.Enums;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class CredentialEmailProcessor(ICredentialMailRepository repository, IEmailPayloadProtector protector,
    ICredentialEmailSender sender, IOptions<CredentialEmailSettings> options, TimeProvider time, ILogger<CredentialEmailProcessor> logger)
{
    public async Task<bool> ProcessAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await repository.PurgeAsync(now, ct);
        if (!options.Value.Enabled) { return false; }
        var email = await repository.ClaimAsync(now, ct);
        if (email is null) { return false; }
        // Keep the account stable while submitting its credential. Reset and login
        // serialize on the same row. A bounded send cannot outlive the job lease.
        await using var transaction = await repository.BeginUserAsync(email.UserId, ct);
        var validation = await repository.ValidateAsync(email, time.GetUtcNow(), ct);
        if (validation == CredentialEmailValidationResult.LeaseLost)
        {
            if (transaction is not null) { await transaction.CommitAsync(ct); }
            logger.LogInformation("Credential email {Id} skipped ({Reason}).", email.Id, validation);
            return true;
        }
        if (validation != CredentialEmailValidationResult.Valid)
        {
            await repository.CompleteAsync(email, "Cancelled", time.GetUtcNow(), null, ct);
            if (transaction is not null) { await transaction.CommitAsync(ct); }
            logger.LogInformation("Credential email {Id} cancelled ({Reason}).", email.Id, validation);
            return true;
        }
        try
        {
            var payload = JsonSerializer.Deserialize<CredentialEmailPayload>(protector.Unprotect(email.Id, email.EncryptedPayload!))!;
            var content = CredentialEmailTemplate.Render(payload, email.Recipient, email.Kind, options.Value.LoginUrl);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var messageId = await sender.SendAsync(email.Recipient, content, timeout.Token);
            await repository.CompleteAsync(email, "Sent", time.GetUtcNow(), messageId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            // SDK exceptions may contain message payloads or destinations. Never log them.
            logger.LogWarning("Credential email {Id} will require delivery retry ({ErrorType}).", email.Id, error.GetType().Name);
            await repository.CompleteAsync(email, email.Attempts >= options.Value.MaxAttempts ? "Failed" : "Pending", time.GetUtcNow(), null, ct);
        }
        if (transaction is not null) { await transaction.CommitAsync(ct); }
        return true;
    }
}
