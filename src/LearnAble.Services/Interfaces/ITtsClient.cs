using LearnAble.BE.Services.DTOs;

namespace LearnAble.BE.Services.Interfaces;

public interface ITtsClient
{
    /// <summary>Synthesizes WAV audio. Throws <see cref="Exceptions.TtsException"/> on any service failure.</summary>
    Task<TtsSynthesisResult> SynthesizeAsync(string text, string? voice, CancellationToken ct);

    /// <summary>True only when GET /health returns 200. Never throws for service failures.</summary>
    Task<bool> IsHealthyAsync(CancellationToken ct);

    Task<TtsVoicesDto> GetVoicesAsync(CancellationToken ct);
}
