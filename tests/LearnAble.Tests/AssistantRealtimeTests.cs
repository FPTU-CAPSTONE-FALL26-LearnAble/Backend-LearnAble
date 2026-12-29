using System.Net;
using System.Text;
using System.Text.Json;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AssistantRealtimeTests
{
    private const string Sdp = "v=0\r\nm=audio 9 UDP/TLS/RTP/SAVPF 111\r\n";
    private static LearningAssistantSettings Settings() => new()
    {
        RealtimeEnabled = true, RealtimeModel = "fixture-realtime",
        ApiKey = "fixture-not-a-real-key"
    };
    private static AssistantConversationDto Conversation(Guid id) => new(id, Guid.NewGuid(), null, null, "vi", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(AssistantError.NotFound)]
    [InlineData(AssistantError.Forbidden)]
    [InlineData(AssistantError.RateLimited)]
    public async Task Unauthorized_or_over_budget_conversation_never_reaches_provider(AssistantError error)
    {
        var assistant = new Mock<ILearningAssistantService>(MockBehavior.Strict);
        assistant.Setup(a => a.GetRealtimeContextAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LearningAssistantException(error, "Unavailable conversation."));
        var provider = new Mock<IAssistantRealtimeClient>(MockBehavior.Strict);
        var service = new AssistantRealtimeService(assistant.Object, provider.Object, Mock.Of<IUniversityAccessContext>(), Options.Create(Settings()));
        Assert.Equal(error, (await Assert.ThrowsAsync<LearningAssistantException>(() => service.CreateAsync(Guid.NewGuid(), Sdp, false, default))).Error);
        provider.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Access_is_rechecked_after_handshake_and_identity_is_hashed()
    {
        var id = Guid.NewGuid();
        var user = Guid.NewGuid();
        var assistant = new Mock<ILearningAssistantService>(MockBehavior.Strict);
        assistant.SetupSequence(a => a.GetRealtimeContextAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Conversation(id)).ThrowsAsync(new LearningAssistantException(AssistantError.Forbidden, "Access revoked."));
        var provider = new Mock<IAssistantRealtimeClient>(MockBehavior.Strict);
        provider.Setup(p => p.ConnectAsync(Sdp, "vi", It.Is<string>(s => s.Length == 64 && !s.Contains(user.ToString())), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Sdp);
        var actor = new Mock<IUniversityAccessContext>();
        actor.SetupGet(a => a.UserId).Returns(user);
        actor.SetupGet(a => a.UniversityId).Returns(Guid.NewGuid());
        var service = new AssistantRealtimeService(assistant.Object, provider.Object, actor.Object, Options.Create(Settings()));
        Assert.Equal(AssistantError.Forbidden, (await Assert.ThrowsAsync<LearningAssistantException>(() => service.CreateAsync(id, Sdp, false, default))).Error);
        provider.VerifyAll();
    }

    [Fact]
    public async Task Disabled_feature_and_invalid_offer_do_not_create_paid_calls()
    {
        var assistant = new Mock<ILearningAssistantService>();
        assistant.Setup(a => a.GetRealtimeContextAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(Conversation(Guid.NewGuid()));
        var provider = new Mock<IAssistantRealtimeClient>(MockBehavior.Strict);
        var settings = Settings();
        settings.RealtimeEnabled = false;
        var service = new AssistantRealtimeService(assistant.Object, provider.Object, Mock.Of<IUniversityAccessContext>(), Options.Create(settings));
        Assert.Equal(AssistantError.Invalid, (await Assert.ThrowsAsync<LearningAssistantException>(() => service.CreateAsync(Guid.NewGuid(), "invalid", false, default))).Error);
        Assert.Equal(AssistantError.Unavailable, (await Assert.ThrowsAsync<LearningAssistantException>(() => service.CreateAsync(Guid.NewGuid(), Sdp, false, default))).Error);
        provider.VerifyNoOtherCalls();
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    [Theory]
    [InlineData("application/sdp", true)]
    [InlineData("text/plain", false)]
    public async Task Provider_uses_fixed_origin_and_server_configuration_without_private_course_content(string mediaType, bool clientManagedTurns)
    {
        using var http = new HttpClient(new Handler(async (request, ct) =>
        {
            Assert.Equal("https://api.openai.com/v1/realtime/calls", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("hashed-user", Assert.Single(request.Headers.GetValues("OpenAI-Safety-Identifier")));
            var parts = Assert.IsType<MultipartFormDataContent>(request.Content).ToList();
            Assert.Equal(Sdp, await parts.Single(p => p.Headers.ContentDisposition!.Name!.Trim('"') == "sdp").ReadAsStringAsync(ct));
            using var config = JsonDocument.Parse(await parts.Single(p => p.Headers.ContentDisposition!.Name!.Trim('"') == "session").ReadAsStringAsync(ct));
            var root = config.RootElement;
            Assert.Equal("fixture-realtime", root.GetProperty("model").GetString());
            var input = root.GetProperty("audio").GetProperty("input");
            Assert.False(input.TryGetProperty("transcription", out _));
            var detection = input.GetProperty("turn_detection");
            Assert.Equal(250, detection.GetProperty("silence_duration_ms").GetInt32());
            Assert.Equal(500, detection.GetProperty("prefix_padding_ms").GetInt32());
            Assert.Equal(0.4, detection.GetProperty("threshold").GetDouble());
            Assert.Equal(!clientManagedTurns, input.GetProperty("turn_detection").GetProperty("create_response").GetBoolean());
            Assert.Equal(!clientManagedTurns, input.GetProperty("turn_detection").GetProperty("interrupt_response").GetBoolean());
            Assert.Equal("ask_course_assistant", Assert.Single(root.GetProperty("tools").EnumerateArray()).GetProperty("name").GetString());
            Assert.Equal("required", root.GetProperty("tool_choice").GetString());
            var parameters = root.GetProperty("tools")[0].GetProperty("parameters").GetProperty("properties");
            Assert.Single(parameters.EnumerateObject());
            Assert.True(parameters.TryGetProperty("message", out _));
            Assert.Contains("backend-approved", root.GetProperty("instructions").GetString());
            Assert.DoesNotContain("fixture-not-a-real-key", config.RootElement.GetRawText());
            return new(HttpStatusCode.Created) { Content = new StringContent(Sdp, Encoding.UTF8, mediaType) };
        }));
        var client = new OpenAiAssistantRealtimeClient(http, Options.Create(Settings()), new AssistantProviderCircuit());
        Assert.Equal(Sdp, await client.ConnectAsync(Sdp, "vi", "hashed-user", clientManagedTurns, default));
    }

    [Theory]
    [InlineData(401, "application/json", "secret provider diagnostic", AssistantError.Unavailable)]
    [InlineData(201, "application/json", "{}", AssistantError.InvalidGeneration)]
    [InlineData(201, "application/sdp", "invalid", AssistantError.InvalidGeneration)]
    public async Task Provider_failures_are_sanitized(int status, string type, string body, AssistantError expected)
    {
        using var http = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
        { Content = new StringContent(body, Encoding.UTF8, type) })));
        var client = new OpenAiAssistantRealtimeClient(http, Options.Create(Settings()), new AssistantProviderCircuit());
        var error = await Assert.ThrowsAsync<LearningAssistantException>(() => client.ConnectAsync(Sdp, "vi", "hash", false, default));
        Assert.Equal(expected, error.Error);
        Assert.DoesNotContain("secret", error.Message);
    }

    [Fact]
    public async Task Caller_cancellation_propagates_and_oversized_provider_output_is_rejected()
    {
        using var cancelledHttp = new HttpClient(new Handler((_, ct) => Task.FromCanceled<HttpResponseMessage>(ct)));
        var client = new OpenAiAssistantRealtimeClient(cancelledHttp, Options.Create(Settings()), new AssistantProviderCircuit());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ConnectAsync(Sdp, "vi", "hash", false, cancellation.Token));
        using var largeHttp = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
        { Content = new StringContent(Sdp + new string('x', 65536), Encoding.UTF8, "application/sdp") })));
        client = new OpenAiAssistantRealtimeClient(largeHttp, Options.Create(Settings()), new AssistantProviderCircuit());
        Assert.Equal(AssistantError.InvalidGeneration, (await Assert.ThrowsAsync<LearningAssistantException>(() => client.ConnectAsync(Sdp, "vi", "hash", false, default))).Error);
    }
}
