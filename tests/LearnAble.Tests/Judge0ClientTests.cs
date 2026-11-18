using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using LearnAble.BE.Services.Coding;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;
using Xunit;

namespace LearnAble.BE.Tests;

public sealed class Judge0ClientTests
{
    private const string SubmissionToken = "6b60738b-9976-482c-a536-af454b4ccb78";
    private static readonly Judge0Execution Execution = new(71, "print(input())", "mẫu\n", 2, 5, 128000);

    [Fact]
    public async Task DispatchSendsAuthenticatedPlainJsonWithinDeploymentLimits()
    {
        using var http = Http(async (request, token) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/submissions?base64_encoded=false", request.RequestUri!.PathAndQuery);
            Assert.Equal("test-credential", Assert.Single(request.Headers.GetValues("X-Auth-Token")));
            Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
            using var json = JsonDocument.Parse(await request.Content.ReadAsByteArrayAsync(token));
            var payload = json.RootElement;
            Assert.Equal(Execution.SourceCode, payload.GetProperty("source_code").GetString());
            Assert.Equal(Execution.Input, payload.GetProperty("stdin").GetString());
            Assert.Equal(Execution.LanguageId, payload.GetProperty("language_id").GetInt32());
            Assert.Equal(2, payload.GetProperty("cpu_time_limit").GetInt32());
            Assert.Equal(5, payload.GetProperty("wall_time_limit").GetInt32());
            Assert.Equal(128000, payload.GetProperty("memory_limit").GetInt32());
            Assert.Equal(1024, payload.GetProperty("max_file_size").GetInt32());
            Assert.Equal(7, payload.EnumerateObject().Count());
            return Reply(HttpStatusCode.Created, JsonSerializer.Serialize(new { token = SubmissionToken }));
        });

        Assert.Equal(SubmissionToken, await Client(http).DispatchAsync(Execution, CancellationToken.None));
    }

    [Fact]
    public async Task DispatchRejectsOversizeSerializedBodyBeforeSending()
    {
        using var http = Http((_, _) => throw new InvalidOperationException("Unexpected HTTP request."));
        var execution = Execution with { Input = new string('ế', 50_000) };

        var error = await Assert.ThrowsAsync<Judge0Exception>(async () =>
            await Client(http).DispatchAsync(execution, CancellationToken.None));

        Assert.Equal(Judge0Failure.InvalidPayload, error.Failure);
    }

    [Theory]
    [InlineData(1, Judge0Status.InQueue)]
    [InlineData(2, Judge0Status.Processing)]
    [InlineData(3, Judge0Status.Executed)]
    [InlineData(4, Judge0Status.WrongAnswer)]
    [InlineData(5, Judge0Status.TimeLimitExceeded)]
    [InlineData(6, Judge0Status.CompilationError)]
    [InlineData(11, Judge0Status.RuntimeError)]
    [InlineData(13, Judge0Status.InternalError)]
    public async Task StatusPollingRequestsOnlyStatus(int status, Judge0Status expected)
    {
        using var http = Http((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"/submissions/{SubmissionToken}?fields=status", request.RequestUri!.PathAndQuery);
            return Task.FromResult(Reply(HttpStatusCode.OK, JsonSerializer.Serialize(new { status = new { id = status } })));
        });

        Assert.Equal(expected, await Client(http).GetStatusAsync(SubmissionToken, CancellationToken.None));
    }

    [Fact]
    public async Task OutputCanContainBinaryCompilerDataAndLineWrappedBase64()
    {
        using var http = Http((request, _) =>
        {
            Assert.Equal($"/submissions/{SubmissionToken}?base64_encoded=true&fields=stdout,stderr,compile_output",
                request.RequestUri!.PathAndQuery);
            return Task.FromResult(Reply(HttpStatusCode.OK,
                """{"stdout":"YQ==\n","stderr":null,"compile_output":"/w==\n"}"""));
        });

        var output = await Client(http).GetOutputAsync(SubmissionToken, CancellationToken.None);

        Assert.Equal(new byte[] { 97 }, output.Stdout);
        Assert.Null(output.Stderr);
        Assert.Equal(new byte[] { 255 }, output.CompilationOutput);
    }

    [Theory]
    [InlineData(401, "integration detail", Judge0Failure.Authentication)]
    [InlineData(403, "integration detail", Judge0Failure.Authentication)]
    [InlineData(422, "invalid request detail", Judge0Failure.InvalidPayload)]
    [InlineData(429, "", Judge0Failure.QueueFull)]
    [InlineData(503, "{\"error\":\"queue is full\"}", Judge0Failure.QueueFull)]
    [InlineData(503, "proxy unavailable", Judge0Failure.DispatchUncertain)]
    [InlineData(201, "{\"token\":null}", Judge0Failure.DispatchUncertain)]
    public async Task DispatchClassifiesFailuresWithoutRetryingOrExposingResponse(
        int status, string body, Judge0Failure expected)
    {
        var calls = 0;
        using var http = Http((_, _) =>
        {
            calls++;
            var response = Reply((HttpStatusCode)status, body);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(5));
            return Task.FromResult(response);
        });

        var error = await Assert.ThrowsAsync<Judge0Exception>(() => Client(http).DispatchAsync(Execution, CancellationToken.None));

        Assert.Equal(expected, error.Failure);
        Assert.Equal(1, calls);
        Assert.Equal(expected == Judge0Failure.QueueFull ? TimeSpan.FromSeconds(60) : (TimeSpan?)null, error.RetryAfter);
        Assert.DoesNotContain("detail", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TransportFailureAfterDispatchIsUncertainAndCanBeRecordedByWorker()
    {
        using var http = Http((_, _) => throw new HttpRequestException("private address or response detail"));

        var error = await Assert.ThrowsAsync<Judge0Exception>(() => Client(http).DispatchAsync(Execution, CancellationToken.None));

        Assert.Equal(Judge0Failure.DispatchUncertain, error.Failure);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public async Task OversizeDecodedOutputIsRejected()
    {
        var oversized = Convert.ToBase64String(new byte[1024 * 1024 + 1]);
        using var http = Http((_, _) => Task.FromResult(Reply(HttpStatusCode.OK,
            JsonSerializer.Serialize(new { stdout = oversized, stderr = (string?)null, compile_output = (string?)null }))));

        var error = await Assert.ThrowsAsync<Judge0Exception>(() => Client(http).GetOutputAsync(SubmissionToken, CancellationToken.None));

        Assert.Equal(Judge0Failure.InvalidResponse, error.Failure);
    }


    [Fact]
    public async Task LanguagesAreReadFromConfiguredJudgeWithoutHardcodedIds()
    {
        using var http = Http((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/languages", request.RequestUri!.PathAndQuery);
            Assert.Equal("test-credential", Assert.Single(request.Headers.GetValues("X-Auth-Token")));
            return Task.FromResult(Reply(HttpStatusCode.OK, """[{"id":987,"name":"Python (3)"}]"""));
        });

        Assert.Equal(new Judge0Language(987, "Python (3)"),
            Assert.Single(await Client(http).GetLanguagesAsync(CancellationToken.None)));
    }

    private static Judge0Client Client(HttpClient http) => new(http, Options.Create(new Judge0Settings
    {
        Enabled = true,
        BaseUrl = "https://judge0.test",
        AuthToken = "test-credential"
    }));

    private static HttpClient Http(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
    {
        return new HttpClient(new StubHandler(respond)) { BaseAddress = new Uri("https://judge0.test/") };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }

    private static HttpResponseMessage Reply(HttpStatusCode status, string body) => new(status)
    {
        Content = new StringContent(body)
    };
}
