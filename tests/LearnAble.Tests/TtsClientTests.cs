using System.Net;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Services.Audio;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class TtsClientTests
{
    private const string CacheKey = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static (TtsClient Client, Mock<HttpMessageHandler> Handler) Create(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond, TtsSettings? settings = null)
    {
        var handler = new Mock<HttpMessageHandler>(MockBehavior.Strict);
        handler.Protected().Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .Returns(respond);
        var http = new HttpClient(handler.Object) { BaseAddress = new Uri("http://tts.test/"), Timeout = Timeout.InfiniteTimeSpan };
        return (new TtsClient(http, Options.Create(settings ?? new TtsSettings { ApiKey = "test-key", TimeoutSeconds = 5 })), handler);
    }

    private static HttpResponseMessage Wav(byte[] bytes, string? cacheKey = CacheKey)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/wav");
        if (cacheKey is not null)
        {
            response.Headers.Add("X-Cache-Key", cacheKey);
        }

        response.Headers.Add("X-Audio-Duration", "3.84");
        response.Headers.Add("X-Voice", "ngoc_huyen");
        response.Headers.Add("X-Model-Version", "VieNeu-TTS-0.3B@abc123");
        return response;
    }

    [Fact]
    public async Task SynthesizeReturnsAudioAndHeadersAndSendsJsonWithApiKey()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var (client, _) = Create(async (request, ct) =>
        {
            sent = request;
            body = await request.Content!.ReadAsStringAsync(ct);
            return Wav(new byte[] { 1, 2, 3 });
        });

        var result = await client.SynthesizeAsync("Thủ đô của Việt Nam là gì?", null, CancellationToken.None);

        Assert.Equal(HttpMethod.Post, sent!.Method);
        Assert.Equal("http://tts.test/v1/tts", sent.RequestUri!.ToString());
        Assert.Equal("test-key", Assert.Single(sent.Headers.GetValues("X-API-Key")));
        using var json = JsonDocument.Parse(body!);
        Assert.Equal("Thủ đô của Việt Nam là gì?", json.RootElement.GetProperty("text").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("voice").ValueKind);
        Assert.Equal(new byte[] { 1, 2, 3 }, result.Audio);
        Assert.Equal("audio/wav", result.ContentType);
        Assert.Equal(CacheKey, result.CacheKey);
        Assert.Equal(3.84m, result.DurationSeconds);
        Assert.Equal("ngoc_huyen", result.Voice);
        Assert.Equal("VieNeu-TTS-0.3B@abc123", result.ModelVersion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("../../etc/passwd")]
    [InlineData("ABC")]
    public async Task MissingOrUnsafeCacheKeyFallsBackToAudioHash(string? header)
    {
        var bytes = Encoding.ASCII.GetBytes("RIFF-test");
        var (client, _) = Create((_, _) => Task.FromResult(Wav(bytes, header)));

        var result = await client.SynthesizeAsync("text", null, CancellationToken.None);

        var expected = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        Assert.Equal(expected, result.CacheKey);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, TtsFailure.Unavailable)]
    [InlineData(HttpStatusCode.BadGateway, TtsFailure.Unavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout, TtsFailure.Unavailable)]
    [InlineData((HttpStatusCode)524, TtsFailure.Unavailable)]
    [InlineData((HttpStatusCode)530, TtsFailure.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, TtsFailure.Unauthorized)]
    [InlineData(HttpStatusCode.UnprocessableEntity, TtsFailure.InvalidInput)]
    [InlineData(HttpStatusCode.BadRequest, TtsFailure.InvalidInput)]
    [InlineData(HttpStatusCode.InternalServerError, TtsFailure.ServerError)]
    public async Task ErrorStatusCodesAreClassified(HttpStatusCode status, TtsFailure expected)
    {
        var (client, _) = Create((_, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent("{\"detail\":\"Text must not be empty\"}", Encoding.UTF8, "application/json")
        }));

        var exception = await Assert.ThrowsAsync<TtsException>(() => client.SynthesizeAsync("text", null, CancellationToken.None));

        Assert.Equal(expected, exception.Failure);
        Assert.DoesNotContain("test-key", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnreachableServiceIsUnavailable()
    {
        var (client, _) = Create((_, _) => throw new HttpRequestException("Connection refused"));

        var exception = await Assert.ThrowsAsync<TtsException>(() => client.SynthesizeAsync("text", null, CancellationToken.None));

        Assert.Equal(TtsFailure.Unavailable, exception.Failure);
    }

    [Fact]
    public async Task SlowServiceTimesOutWithConfiguredTimeout()
    {
        var (client, _) = Create(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }, new TtsSettings { TimeoutSeconds = 1 });

        var exception = await Assert.ThrowsAsync<TtsException>(() => client.SynthesizeAsync("text", null, CancellationToken.None));

        Assert.Equal(TtsFailure.Timeout, exception.Failure);
    }

    [Fact]
    public async Task CallerCancellationIsNotReportedAsTimeout()
    {
        using var cancel = new CancellationTokenSource();
        var (client, _) = Create(async (_, ct) =>
        {
            cancel.Cancel();
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.SynthesizeAsync("text", null, cancel.Token));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public async Task HealthReflectsStatusCode(HttpStatusCode status, bool healthy)
    {
        HttpRequestMessage? sent = null;
        var (client, _) = Create((request, _) =>
        {
            sent = request;
            return Task.FromResult(new HttpResponseMessage(status));
        });

        Assert.Equal(healthy, await client.IsHealthyAsync(CancellationToken.None));
        Assert.Equal("http://tts.test/health", sent!.RequestUri!.ToString());
    }

    [Fact]
    public async Task HealthIsFalseWhenServiceIsDown()
    {
        var (client, _) = Create((_, _) => throw new HttpRequestException("down"));

        Assert.False(await client.IsHealthyAsync(CancellationToken.None));
    }

    [Fact]
    public async Task VoicesAreParsed()
    {
        var (client, _) = Create((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"default\":\"ngoc_huyen\",\"voices\":[{\"id\":\"ngoc_huyen\",\"description\":\"Nữ miền Bắc\"}]}",
                Encoding.UTF8, "application/json")
        }));

        var voices = await client.GetVoicesAsync(CancellationToken.None);

        Assert.Equal("ngoc_huyen", voices.Default);
        Assert.Equal("ngoc_huyen", Assert.Single(voices.Voices).Id);
    }
}
