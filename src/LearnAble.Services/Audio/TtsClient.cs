using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Audio;

/// <summary>
/// Typed HttpClient for the VieNeu-TTS FastAPI service (POST /v1/tts, GET /health, GET /v1/voices).
/// HttpClient.Timeout is infinite; each call applies its own timeout so health probes stay short
/// while synthesis can take minutes on a CPU host.
/// </summary>
public sealed class TtsClient : ITtsClient
{
    public const long MaxAudioBytes = 64L * 1024 * 1024;
    private const string ApiKeyHeader = "X-API-Key";
    private readonly HttpClient _http;
    private readonly TtsSettings _settings;

    public TtsClient(HttpClient http, IOptions<TtsSettings> settings)
    {
        _http = http;
        _settings = settings.Value;
    }

    public async Task<TtsSynthesisResult> SynthesizeAsync(string text, string? voice, CancellationToken ct)
    {
        using var request = CreateRequest(HttpMethod.Post, "v1/tts");
        request.Content = JsonContent.Create(new SynthesisRequest(text, string.IsNullOrWhiteSpace(voice) ? null : voice));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.TimeoutSeconds));
        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw await FailureAsync(response, timeout.Token);
            }

            var audio = await ReadLimitedAsync(response.Content, timeout.Token);
            if (audio.Length == 0)
            {
                throw new TtsException(TtsFailure.ServerError, "TTS returned empty audio.");
            }

            var cacheKey = Header(response, "X-Cache-Key")?.ToLowerInvariant();
            if (cacheKey is null || cacheKey.Length != 64 || !cacheKey.All(Uri.IsHexDigit))
            {
                // The key becomes a storage path, so never trust a malformed header.
                cacheKey = Convert.ToHexString(SHA256.HashData(audio)).ToLowerInvariant();
            }

            decimal? duration = decimal.TryParse(Header(response, "X-Audio-Duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
                seconds is >= 0 and < 1_000_000 ? decimal.Round(seconds, 3) : null;
            var contentType = response.Content.Headers.ContentType?.MediaType;
            return new TtsSynthesisResult(
                audio,
                string.IsNullOrWhiteSpace(contentType) || contentType == "application/octet-stream" ? "audio/wav" : contentType,
                cacheKey,
                duration,
                Truncate(Header(response, "X-Voice"), 100),
                Truncate(Header(response, "X-Model-Version"), 200)
            );
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new TtsException(TtsFailure.Timeout, $"TTS did not respond within {_settings.TimeoutSeconds} seconds.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new TtsException(TtsFailure.Unavailable, "TTS service is unreachable.", exception);
        }
        catch (IOException exception)
        {
            throw new TtsException(TtsFailure.ServerError, "TTS connection was interrupted while reading audio.", exception);
        }
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct)
    {
        using var request = CreateRequest(HttpMethod.Get, "health");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.HealthTimeoutSeconds));
        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return response.StatusCode == HttpStatusCode.OK;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    public async Task<TtsVoicesDto> GetVoicesAsync(CancellationToken ct)
    {
        using var request = CreateRequest(HttpMethod.Get, "v1/voices");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.HealthTimeoutSeconds));
        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw await FailureAsync(response, timeout.Token);
            }

            var body = await response.Content.ReadFromJsonAsync<VoicesResponse>(timeout.Token)
                ?? throw new TtsException(TtsFailure.ServerError, "TTS returned an empty voice list.");
            return new TtsVoicesDto(body.Default, (body.Voices ?? new()).Where(v => !string.IsNullOrWhiteSpace(v.Id))
                .Select(v => new TtsVoiceDto(v.Id!, v.Description)).ToList());
        }
        catch (OperationCanceledException exception) when (!ct.IsCancellationRequested)
        {
            throw new TtsException(TtsFailure.Timeout, "TTS did not return its voices in time.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new TtsException(TtsFailure.Unavailable, "TTS service is unreachable.", exception);
        }
        catch (JsonException exception)
        {
            throw new TtsException(TtsFailure.ServerError, "TTS returned an invalid voice list.", exception);
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        if (_http.BaseAddress is null)
        {
            throw new TtsException(TtsFailure.Unavailable, "Tts:BaseUrl is not configured.");
        }

        var request = new HttpRequestMessage(method, path);
        if (!string.IsNullOrEmpty(_settings.ApiKey))
        {
            request.Headers.TryAddWithoutValidation(ApiKeyHeader, _settings.ApiKey);
        }

        return request;
    }

    private static async Task<TtsException> FailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var status = (int)response.StatusCode;
        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new TtsException(TtsFailure.Unauthorized, "TTS rejected the API key."),
            HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity =>
                new TtsException(TtsFailure.InvalidInput, $"TTS rejected the request (HTTP {status}){await DetailAsync(response, ct)}"),
            HttpStatusCode.ServiceUnavailable => new TtsException(TtsFailure.Unavailable, "TTS model is not ready (HTTP 503)."),
            // Reverse proxies and tunnels (for example Cloudflare 52x/530) answer for an offline or slow origin.
            // A slow synthesis that hit a proxy timeout finishes in the service cache, so the retry is a fast HIT.
            HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout or HttpStatusCode.TooManyRequests =>
                new TtsException(TtsFailure.Unavailable, $"TTS service is unreachable through its gateway (HTTP {status})."),
            _ when status is >= 520 and <= 599 =>
                new TtsException(TtsFailure.Unavailable, $"TTS service is unreachable through its gateway (HTTP {status})."),
            _ => new TtsException(TtsFailure.ServerError, $"TTS failed (HTTP {status}){await DetailAsync(response, ct)}")
        };
    }

    private static async Task<string> DetailAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (body.Length > 2000)
            {
                return ".";
            }

            using var json = JsonDocument.Parse(body);
            if (json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("detail", out var detail))
            {
                var text = detail.ValueKind == JsonValueKind.String ? detail.GetString() : detail.GetRawText();
                return string.IsNullOrWhiteSpace(text) ? "." : ": " + Truncate(text, 200);
            }
        }
        catch (Exception exception) when (exception is JsonException or HttpRequestException or InvalidOperationException)
        {
            // The status code alone is enough to classify the failure.
        }

        return ".";
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > MaxAudioBytes)
        {
            throw new TtsException(TtsFailure.ServerError, "TTS audio exceeds the supported size.");
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxAudioBytes)
            {
                throw new TtsException(TtsFailure.ServerError, "TTS audio exceeds the supported size.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string? Header(HttpResponseMessage response, string name)
    {
        return response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault()?.Trim() : null;
    }

    private static string? Truncate(string? value, int length)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Length <= length ? value : value[..length];
    }

    private sealed record SynthesisRequest(
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("voice")] string? Voice
    );

    private sealed class VoicesResponse
    {
        [JsonPropertyName("default")]
        public string? Default { get; set; }

        [JsonPropertyName("voices")]
        public List<VoiceItem>? Voices { get; set; }
    }

    private sealed class VoiceItem
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }
}
