using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.Services.Implementations;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace LearnAble.BE.Tests;

public sealed class AssistantLiveFactAttribute : FactAttribute
{
    public AssistantLiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("LEARNABLE_ASSISTANT_LIVE_TEST") != "true")
        {
            Skip = "Opt-in paid provider smoke test. Set LEARNABLE_ASSISTANT_LIVE_TEST=true explicitly.";
        }
    }
}

/// <summary>Uses synthetic content and SDP only. Never connects to the application database or captures microphone audio.</summary>
public sealed class AssistantRealtimeLiveTests(ITestOutputHelper output)
{
    [AssistantLiveFact]
    public async Task Real_provider_accepts_embeddings_grounded_response_and_WebRTC_signaling()
    {
        var settings = new LearningAssistantSettings
        {
            ApiKey = ReadKey(), Model = "gpt-4.1-mini", RealtimeModel = "gpt-realtime-2.1",
            RealtimeEnabled = true, MaxOutputTokens = 256
        };
        Assert.False(string.IsNullOrWhiteSpace(settings.ApiKey), "OPENAI_API_KEY was not found. No provider request was sent.");
        using var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        var circuit = new AssistantProviderCircuit();
        var text = new OpenAiAssistantClient(http, Options.Create(settings), circuit);
        try
        {
            var embedding = await text.EmbedAsync("LearnAble connection smoke test.", default);
            Assert.Equal(settings.EmbeddingDimensions, embedding.Vector.Length);
            output.WriteLine("LIVE_EMBEDDINGS=PASS; dimensions={0}; tokens={1}", embedding.Vector.Length, embedding.Tokens);

            var evidence = new AssistantEvidence(new AssistantSourceDto("course_smoke", "course_material", "Synthetic smoke fixture", "/smoke"),
                "Two plus two equals four.", 1);
            var generation = await text.GenerateAsync(new AssistantModelInput("According to the supplied evidence, what is two plus two? Answer briefly.",
                "en", Array.Empty<AssistantHistoryDto>(), new[] { evidence }, null, null), default);
            var sources = LearningAssistantService.ValidateGeneration(generation, new[] { evidence });
            Assert.Contains(sources, source => source.Source.Id == "course_smoke");
            output.WriteLine("LIVE_RESPONSES=PASS; verified_sources={0}; input_tokens={1}; output_tokens={2}", sources.Count, generation.InputTokens, generation.OutputTokens);

            var voice = new OpenAiAssistantRealtimeClient(http, Options.Create(settings), circuit);
            var answer = await voice.ConnectAsync(SyntheticOffer(), "vi", "learnable-synthetic-smoke-test", false, default);
            Assert.StartsWith("v=0", answer);
            Assert.Contains("m=audio ", answer);
            Assert.NotNull(handler.CallId);
            output.WriteLine("LIVE_WEBRTC_SIGNALING=PASS; HTTP={0}; audio_answer=true; microphone_tested=false", handler.LastStatus);
        }
        catch (LearningAssistantException error)
        {
            throw new XunitException($"Live provider check failed: {error.Error}; HTTP={handler.LastStatus}; code={handler.LastErrorCode}; media={handler.LastMediaType}; valid_sdp={handler.LastSdpValid}; audio={handler.LastAudioPresent}. No provider body or credentials are logged.");
        }
        finally
        {
            if (handler.CallId is { } callId)
            {
                // The synthetic offer cannot establish media; close the allocated provider call immediately.
                using var cleanup = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
                cleanup.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
                using var response = await cleanup.PostAsync($"https://api.openai.com/v1/realtime/calls/{callId}/hangup", null);
                output.WriteLine("LIVE_CALL_CLEANUP_HTTP={0}", (int)response.StatusCode);
                Assert.True(response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound, "Provider call cleanup did not succeed.");
            }
        }
    }

    [AssistantLiveFact]
    public async Task Measure_course_answer_provider_stages()
    {
        var key = ReadKey();
        Assert.False(string.IsNullOrWhiteSpace(key));
        var settings = new LearningAssistantSettings { ApiKey = key,
            Model = Environment.GetEnvironmentVariable("LearningAssistant__Model") ?? "gpt-4.1-mini" };
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        var client = new OpenAiAssistantClient(http, Options.Create(settings), new AssistantProviderCircuit());
        const string question = "Explain how a binary search finds an item.";
        var evidence = new AssistantEvidence(new AssistantSourceDto("course_1300f2eac5f64093838c63bcd024a50b", "course_material", "Synthetic fixture", "/fixture"),
            "Binary search compares the target to the middle item in a sorted array. It keeps the half containing the target and repeats until it finds a match or the interval is empty.", 1);
        var input = new AssistantModelInput(question, "vi", Array.Empty<AssistantHistoryDto>(), new[] { evidence }, null, null) { IsVoiceTurn = true };
        for (var sample = 1; sample <= 3; sample++)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            await client.EmbedAsync(question, default);
            var embeddingMs = timer.ElapsedMilliseconds;
            timer.Restart();
            var answer = await client.GenerateAsync(input, default);
            var generationMs = timer.ElapsedMilliseconds;
            Assert.Single(LearningAssistantService.ValidateGeneration(answer, input.Evidence));
            output.WriteLine("sample={0} embedding_ms={1} generation_ms={2} output_tokens={3}",
                sample, embeddingMs, generationMs, answer.OutputTokens);
        }
    }

    private static string ReadKey()
    {
        var key = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (!string.IsNullOrWhiteSpace(key))
        {
            return key;
        }
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            var path = Path.Combine(directory.FullName, ".env");
            if (File.Exists(path))
            {
                return DotNetEnv.Env.NoEnvVars().Load(path)
                    .FirstOrDefault(entry => entry.Key.Equals("OPENAI_API_KEY", StringComparison.OrdinalIgnoreCase)).Value ?? string.Empty;
            }
            directory = directory.Parent;
        }
        return string.Empty;
    }

    private sealed class CaptureHandler : DelegatingHandler
    {
        public CaptureHandler() : base(new HttpClientHandler { AllowAutoRedirect = false }) { }
        public int LastStatus { get; private set; }
        public string LastErrorCode { get; private set; } = "none";
        public string? CallId { get; private set; }
        public string? LastMediaType { get; private set; }
        public bool LastSdpValid { get; private set; }
        public bool LastAudioPresent { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct);
            LastStatus = (int)response.StatusCode;
            LastMediaType = response.Content.Headers.ContentType?.MediaType;
            LastErrorCode = "none";
            if (!response.IsSuccessStatusCode)
            {
                try
                {
                    using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                    var code = error.RootElement.GetProperty("error").GetProperty("code").GetString();
                    if (code is not null && Regex.IsMatch(code, "^[a-z_]{1,64}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                    {
                        LastErrorCode = code;
                    }
                }
                catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
                {
                    LastErrorCode = "unparseable_error";
                }
            }
            if (request.RequestUri!.AbsolutePath == "/v1/realtime/calls" && response.Headers.Location is { } location)
            {
                var content = await response.Content.ReadAsStringAsync(ct);
                LastSdpValid = content.StartsWith("v=0", StringComparison.Ordinal);
                LastAudioPresent = content.Contains("m=audio ", StringComparison.Ordinal);
                var absolute = location.IsAbsoluteUri ? location : new Uri(new Uri("https://api.openai.com"), location);
                var candidate = absolute.Segments.Last();
                if (absolute.Host == "api.openai.com" && Regex.IsMatch(candidate, "^rtc_[a-zA-Z0-9_]{1,100}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                {
                    CallId = candidate;
                }
            }
            return response;
        }

    }

    private static string SyntheticOffer()
    {
        var fingerprint = string.Join(":", SHA256.HashData(RandomNumberGenerator.GetBytes(32)).Select(value => value.ToString("X2")));
        var ice = $"a=ice-ufrag:smoketest\r\na=ice-pwd:{Guid.NewGuid():N}\r\na=ice-options:trickle\r\na=fingerprint:sha-256 {fingerprint}\r\na=setup:actpass\r\n";
        return "v=0\r\no=- 123456789 2 IN IP4 127.0.0.1\r\ns=-\r\nt=0 0\r\na=group:BUNDLE 0 1\r\na=msid-semantic: WMS smoke\r\n" +
            "m=audio 9 UDP/TLS/RTP/SAVPF 111\r\nc=IN IP4 0.0.0.0\r\na=rtcp:9 IN IP4 0.0.0.0\r\n" + ice +
            "a=mid:0\r\na=sendrecv\r\na=rtcp-mux\r\na=rtpmap:111 opus/48000/2\r\na=fmtp:111 minptime=10;useinbandfec=1\r\na=msid:smoke audio\r\n" +
            "m=application 9 UDP/DTLS/SCTP webrtc-datachannel\r\nc=IN IP4 0.0.0.0\r\n" + ice +
            "a=mid:1\r\na=sctp-port:5000\r\na=max-message-size:262144\r\n";
    }
}
