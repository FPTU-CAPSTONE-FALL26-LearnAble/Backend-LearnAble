using LearnAble.BE.Repositories.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class AssistantSpeechTests
{
    private readonly Mock<ILearningAssistantService> _assistant = new(MockBehavior.Strict);
    private readonly Mock<ITtsClient> _tts = new(MockBehavior.Strict);
    private readonly Mock<IAudioObjectStorage> _storage = new(MockBehavior.Strict);
    private readonly Guid _conversation = Guid.NewGuid();
    private readonly Guid _message = Guid.NewGuid();
    private readonly LearningAssistantSettings _settings = new() { SpeechEnabled = true };

    private AssistantSpeechService Service => new(_assistant.Object, _tts.Object, _storage.Object,
        Options.Create(new TtsSettings { Enabled = true, Voice = "fixture" }),
        Options.Create(new S3AudioSettings { BucketName = "private", KeyPrefix = "audio" }), Options.Create(_settings));

    private void Text(string text = "An explanation.") => _assistant.Setup(a =>
        a.GetSpeechTextAsync(_conversation, _message, It.IsAny<CancellationToken>())).ReturnsAsync(text);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stores_audio_and_reuses_cache_with_short_lived_url(bool cached)
    {
        Text();
        string? objectKey = null;
        _storage.Setup(s => s.ExistsAsync("private", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, CancellationToken>((_, key, _) => objectKey = key).ReturnsAsync(cached);
        if (!cached)
        {
            _tts.Setup(t => t.SynthesizeAsync("An explanation.", "fixture", It.IsAny<CancellationToken>()))
                .ReturnsAsync(new TtsSynthesisResult(new byte[] { 1, 2 }, "audio/wav", "unused", null, null, null));
            _storage.Setup(s => s.UploadAsync("private", It.IsAny<string>(), It.IsAny<Stream>(), "audio/wav", It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
        }
        _storage.Setup(s => s.GetReadUrlAsync("private", It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://storage.example/signed");
        var before = DateTimeOffset.UtcNow;
        var result = await Service.GenerateAsync(_conversation, _message, default);
        Assert.Equal("https://storage.example/signed", result.AudioUrl);
        Assert.InRange(result.ExpiresAt, before.AddMinutes(5), DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.StartsWith($"audio/assistant/{_conversation:N}/{_message:N}/", objectKey);
        _assistant.Verify(a => a.GetSpeechTextAsync(_conversation, _message, It.IsAny<CancellationToken>()), Times.Exactly(2));
        _tts.Verify(t => t.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), cached ? Times.Never() : Times.Once());
    }

    [Fact]
    public async Task Unauthorized_request_never_reaches_tts_or_storage()
    {
        _assistant.Setup(a => a.GetSpeechTextAsync(_conversation, _message, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new LearningAssistantException(AssistantError.NotFound, "Conversation not found."));
        await Assert.ThrowsAsync<LearningAssistantException>(() => Service.GenerateAsync(_conversation, _message, default));
        _tts.VerifyNoOtherCalls(); _storage.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Disabled_speech_preserves_text_and_avoids_provider_calls()
    {
        Text(); _settings.SpeechEnabled = false;
        var error = await Assert.ThrowsAsync<LearningAssistantException>(() => Service.GenerateAsync(_conversation, _message, default));
        Assert.Equal(AssistantError.Unavailable, error.Error);
        _tts.VerifyNoOtherCalls(); _storage.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Answer_changed_during_synthesis_does_not_issue_url()
    {
        _assistant.SetupSequence(a => a.GetSpeechTextAsync(_conversation, _message, It.IsAny<CancellationToken>()))
            .ReturnsAsync("Original").ReturnsAsync("Changed");
        _storage.Setup(s => s.ExistsAsync("private", It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var error = await Assert.ThrowsAsync<LearningAssistantException>(() => Service.GenerateAsync(_conversation, _message, default));
        Assert.Equal(AssistantError.Conflict, error.Error);
        _storage.Verify(s => s.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task Oversized_answer_never_reaches_provider()
    {
        Text(new string('x', 12001));
        var error = await Assert.ThrowsAsync<LearningAssistantException>(() => Service.GenerateAsync(_conversation, _message, default));
        Assert.Equal(AssistantError.Invalid, error.Error);
        _tts.VerifyNoOtherCalls(); _storage.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Provider_failure_does_not_upload_or_issue_url()
    {
        Text();
        _storage.Setup(s => s.ExistsAsync("private", It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _tts.Setup(t => t.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TtsException(TtsFailure.Timeout, "internal detail"));
        var error = await Assert.ThrowsAsync<LearningAssistantException>(() => Service.GenerateAsync(_conversation, _message, default));
        Assert.Equal(AssistantError.Unavailable, error.Error);
        Assert.DoesNotContain("internal detail", error.Message);
        _storage.Verify(s => s.UploadAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never());
        _storage.Verify(s => s.GetReadUrlAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never());
    }
}
