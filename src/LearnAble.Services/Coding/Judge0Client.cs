using System.Buffers;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.Settings;
using Microsoft.Extensions.Options;

namespace LearnAble.BE.Services.Coding;

public sealed class Judge0Client(HttpClient http, IOptions<Judge0Settings> options) : IJudge0Client
{
    private const int MaxRequestBytes = 256 * 1024;
    private const int MaxResponseBytes = 512 * 1024;
    private const int MaxOutputBytes = 1024 * 1024;
    private const int MaxOutputResponseBytes = 5 * 1024 * 1024;
    private readonly Judge0Settings _settings = options.Value;

    public Task<IReadOnlyList<Judge0Language>> GetLanguagesAsync(CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Get, "languages", null, ReadLanguages, cancellationToken);

    public Task<string> DispatchAsync(Judge0Execution execution, CancellationToken cancellationToken)
    {
        if (execution.LanguageId <= 0 || string.IsNullOrWhiteSpace(execution.SourceCode) || execution.Input is null ||
            execution.SourceCode.Length > MaxRequestBytes || execution.Input.Length > MaxRequestBytes ||
            execution.CpuSeconds is <= 0 or > 2 || execution.WallSeconds is <= 0 or > 5 ||
            execution.WallSeconds < execution.CpuSeconds || execution.MemoryKb is <= 0 or > 128000)
        {
            throw new Judge0Exception(Judge0Failure.InvalidPayload);
        }

        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            source_code = execution.SourceCode,
            language_id = execution.LanguageId,
            stdin = execution.Input,
            cpu_time_limit = execution.CpuSeconds,
            wall_time_limit = execution.WallSeconds,
            memory_limit = execution.MemoryKb,
            max_file_size = 1024
        });

        if (body.Length > MaxRequestBytes)
        {
            throw new Judge0Exception(Judge0Failure.InvalidPayload);
        }

        return SendAsync(HttpMethod.Post, "submissions?base64_encoded=false", body,
            json => RequireSubmissionToken(json.GetProperty("token").GetString()), cancellationToken);
    }

    public Task<Judge0Status> GetStatusAsync(string submissionToken, CancellationToken cancellationToken)
    {
        var token = RequireSubmissionToken(submissionToken);
        return SendAsync(HttpMethod.Get, $"submissions/{token}?fields=status", null, ReadStatus, cancellationToken);
    }

    public Task<Judge0Output> GetOutputAsync(string submissionToken, CancellationToken cancellationToken)
    {
        var token = RequireSubmissionToken(submissionToken);
        const string query = "base64_encoded=true&fields=stdout,stderr,compile_output";
        return SendAsync(HttpMethod.Get, $"submissions/{token}?{query}", null,
            json => new Judge0Output(ReadOutput(json, "stdout"), ReadOutput(json, "stderr"), ReadOutput(json, "compile_output")),
            cancellationToken, MaxOutputResponseBytes);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, byte[]? body,
        Func<JsonElement, T> read, CancellationToken cancellationToken, int maxResponseBytes = MaxResponseBytes)
    {
        if (!_settings.Enabled)
        {
            throw new Judge0Exception(Judge0Failure.Disabled);
        }

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Auth-Token", _settings.AuthToken);
        if (body is not null)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(_settings.TimeoutSeconds));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw await FailureAsync(response, method, deadline.Token);
            }

            using var json = await ReadResponseAsync(response.Content, maxResponseBytes, deadline.Token);
            return read(json.RootElement);
        }
        catch (Judge0Exception exception) when (method == HttpMethod.Post && exception.Failure == Judge0Failure.InvalidResponse)
        {
            throw new Judge0Exception(Judge0Failure.DispatchUncertain);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new Judge0Exception(method == HttpMethod.Post ? Judge0Failure.DispatchUncertain : Judge0Failure.InvalidResponse);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException ||
            exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new Judge0Exception(method == HttpMethod.Post ? Judge0Failure.DispatchUncertain : Judge0Failure.Unavailable);
        }
    }

    private static async Task<Judge0Exception> FailureAsync(HttpResponseMessage response, HttpMethod method, CancellationToken cancellationToken)
    {
        var status = response.StatusCode;
        // Only the explicit Judge0 queue response proves a 503 was a rejection.
        if (status == HttpStatusCode.TooManyRequests ||
            (method == HttpMethod.Post && status == HttpStatusCode.ServiceUnavailable &&
                await IsQueueFullAsync(response.Content, cancellationToken)))
        {
            var retry = response.Headers.RetryAfter?.Delta;
            if (retry is null && response.Headers.RetryAfter?.Date is { } date)
            {
                retry = date - DateTimeOffset.UtcNow;
            }

            return new Judge0Exception(Judge0Failure.QueueFull,
                TimeSpan.FromSeconds(Math.Clamp(retry?.TotalSeconds ?? 5, 1, 60)));
        }

        return status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new Judge0Exception(Judge0Failure.Authentication),
            HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnprocessableEntity =>
                new Judge0Exception(Judge0Failure.InvalidPayload),
            _ when method == HttpMethod.Post => new Judge0Exception(Judge0Failure.DispatchUncertain),
            _ => new Judge0Exception(Judge0Failure.Unavailable)
        };
    }

    private static async Task<bool> IsQueueFullAsync(HttpContent content, CancellationToken cancellationToken)
    {
        try
        {
            using var json = await ReadResponseAsync(content, 4096, cancellationToken);
            return json.RootElement.ValueKind == JsonValueKind.Object &&
                json.RootElement.TryGetProperty("error", out var error) &&
                error.ValueKind == JsonValueKind.String &&
                error.GetString() == "queue is full";
        }
        catch (Exception exception) when (exception is JsonException or Judge0Exception)
        {
            return false;
        }
    }

    private static async Task<JsonDocument> ReadResponseAsync(HttpContent content, int maxBytes,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maxBytes)
        {
            throw new Judge0Exception(Judge0Failure.InvalidResponse);
        }

        await using var input = await content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(8192);
        try
        {
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
            {
                if (output.Length + read > maxBytes)
                {
                    throw new Judge0Exception(Judge0Failure.InvalidResponse);
                }

                output.Write(buffer, 0, read);
            }

            return JsonDocument.Parse(output.GetBuffer().AsMemory(0, (int)output.Length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static IReadOnlyList<Judge0Language> ReadLanguages(JsonElement json) =>
        json.EnumerateArray()
            .Select(item => new Judge0Language(item.GetProperty("id").GetInt32(), item.GetProperty("name").GetString()!))
            .Where(item => item.Id > 0 && !string.IsNullOrWhiteSpace(item.Name))
            .ToList();

    private static Judge0Status ReadStatus(JsonElement json)
    {
        var id = json.GetProperty("status").GetProperty("id").GetInt32();
        if (id is >= 7 and <= 12)
        {
            return Judge0Status.RuntimeError;
        }

        var status = (Judge0Status)id;
        return Enum.IsDefined(status) ? status : throw new Judge0Exception(Judge0Failure.InvalidResponse);
    }

    private static string RequireSubmissionToken(string? token)
    {
        if (token is null || !Guid.TryParseExact(token, "D", out var value) || value == Guid.Empty)
        {
            throw new Judge0Exception(Judge0Failure.InvalidResponse);
        }

        return token;
    }

    private static byte[]? ReadOutput(JsonElement json, string property)
    {
        var field = json.GetProperty(property);
        if (field.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var encoded = field.GetString()!;
        // Judge0's Base64 encoder inserts line breaks.
        if (encoded.Count(character => !char.IsWhiteSpace(character)) > (MaxOutputBytes + 2) / 3 * 4)
        {
            throw new Judge0Exception(Judge0Failure.InvalidResponse);
        }

        var output = Convert.FromBase64String(encoded);
        return output.Length <= MaxOutputBytes ? output : throw new Judge0Exception(Judge0Failure.InvalidResponse);
    }
}
