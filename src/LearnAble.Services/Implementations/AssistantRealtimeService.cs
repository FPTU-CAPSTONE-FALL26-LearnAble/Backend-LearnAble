using System.Security.Cryptography;
using System.Text;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Implementations;

public sealed class AssistantRealtimeService(ILearningAssistantService assistant, IAssistantRealtimeClient client,
    IUniversityAccessContext access, IOptions<LearningAssistantSettings> options) : IAssistantRealtimeService
{
    public async Task<AssistantRealtimeSessionDto> CreateAsync(Guid conversationId, string sdp, bool clientManagedTurns, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sdp) || sdp.Length > 60000 || !sdp.StartsWith("v=0", StringComparison.Ordinal) ||
            !sdp.Contains("m=audio ", StringComparison.Ordinal))
        {
            throw new LearningAssistantException(AssistantError.Invalid, "A valid audio SDP offer is required.");
        }
        // Reuse the text assistant's trusted identity, tenant, owner, current course and material policy.
        var conversation = await assistant.GetRealtimeContextAsync(conversationId, ct);
        var settings = options.Value;
        if (!settings.RealtimeEnabled)
        {
            throw new LearningAssistantException(AssistantError.Unavailable, "Realtime voice is disabled.");
        }
        var safetyIdentifier = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{access.UniversityId}:{access.UserId}")));
        var answer = await client.ConnectAsync(sdp, conversation.Language, safetyIdentifier, clientManagedTurns, ct);
        // Do not deliver a usable connection after access/context was revoked during the handshake.
        await assistant.GetRealtimeContextAsync(conversationId, ct);
        return new(conversationId, answer, settings.RealtimeModel, settings.RealtimeVoice);
    }
}
