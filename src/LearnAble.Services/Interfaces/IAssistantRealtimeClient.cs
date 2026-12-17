namespace LearnAble.BE.Services.Interfaces;

public interface IAssistantRealtimeClient
{
    Task<string> ConnectAsync(string sdp, string language, string safetyIdentifier, bool clientManagedTurns, CancellationToken ct);
}
