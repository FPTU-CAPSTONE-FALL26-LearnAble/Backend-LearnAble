using System.Diagnostics;
using System.Text.Json;
using Asp.Versioning;
using LearnAble.BE.API.Models.Common;
using LearnAble.BE.API.Models.Mappings;
using LearnAble.BE.API.Models.RequestModel;
using LearnAble.BE.Services.Interfaces;
using LearnAble.BE.Services.DTOs;
using LearnAble.BE.Services.Exceptions;
using LearnAble.BE.API.Models.ResponseModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnAble.BE.API.Controllers.Me;

[ApiController]
[ApiVersion("1.0")]
[Authorize(Roles = "Student")]
[EnableRateLimiting("learning-assistant")]
[Route("api/v{version:apiVersion}/me/learning-assistant/conversations")]
public sealed class LearningAssistantController(ILearningAssistantService service, ILogger<LearningAssistantController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Exchange a browser audio SDP offer for a WebRTC answer. Use the voice client bridge to authorize each question.</summary>
    [HttpPost("{conversationId:guid}/realtime/sessions")]
    [EnableRateLimiting("learning-assistant-realtime")]
    [RequestSizeLimit(131072)]
    [ProducesResponseType(typeof(ApiResponse<AssistantRealtimeSessionResponseModel>), 200)]
    public async Task<IActionResult> Realtime(Guid conversationId, StartAssistantRealtimeRequestModel request,
        [FromServices] IAssistantRealtimeService realtime, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        if (CorrelationId("X-Assistant-Voice-Session-Id") is { } voiceSessionId)
        {
            TrackVoiceRequest("session", voiceSessionId, null);
        }
        var session = await realtime.CreateAsync(conversationId, request.Sdp, request.ClientManagedTurns, ct);
        return Ok(ApiResponse<AssistantRealtimeSessionResponseModel>.Ok(
            new(session.ConversationId, session.Sdp, session.Model, session.Voice)));
    }

    [HttpPost("{conversationId:guid}/messages/{messageId:guid}/audio")]
    public async Task<IActionResult> Audio(Guid conversationId, Guid messageId,
        [FromServices] IAssistantSpeechService speech, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await speech.GenerateAsync(conversationId, messageId, ct);
        return Ok(ApiResponse<object>.Ok(new AssistantSpeechResponseModel(result.AudioUrl, result.ExpiresAt)));
    }

    [HttpPost]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Create(StartAssistantConversationRequestModel request, CancellationToken ct)
    {
        var conversation = (await service.CreateAsync(request.ToServiceDto(), ct)).ToResponseModel();
        return CreatedAtAction(nameof(History), new { conversationId = conversation.ConversationId, version = "1" },
            ApiResponse<object>.Ok(conversation));
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid courseId, [FromQuery] AssistantPageRequestModel page, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok((await service.ListAsync(courseId, page.PageNumber, page.PageSize, ct)).Select(x => x.ToResponseModel())));

    [HttpGet("{conversationId:guid}/messages")]
    public async Task<IActionResult> History(Guid conversationId, [FromQuery] AssistantPageRequestModel page, CancellationToken ct) =>
        Ok(ApiResponse<object>.Ok((await service.HistoryAsync(conversationId, page.PageNumber, page.PageSize, ct)).Select(x => x.ToResponseModel())));

    [HttpDelete("{conversationId:guid}")]
    public async Task<IActionResult> Delete(Guid conversationId, CancellationToken ct)
    {
        await service.DeleteAsync(conversationId, ct);
        return NoContent();
    }

    /// <summary>Delete all conversations owned by the authenticated student across all courses.</summary>
    [HttpDelete]
    public async Task<IActionResult> DeleteAll(CancellationToken ct)
    {
        await service.DeleteAllAsync(ct);
        return NoContent();
    }

    /// <summary>Ask within a fixed curriculum subject scope. SSE is buffered until citations have been validated.</summary>
    [HttpPost("{conversationId:guid}/messages")]
    [RequestSizeLimit(16384)]
    [ProducesResponseType(typeof(ApiResponse<Models.ResponseModel.AssistantAnswerResponseModel>), 200)]
    public async Task<IActionResult> Ask(Guid conversationId, AskAssistantRequestModel request, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        var dto = request.ToServiceDto();
        if (CorrelationId("X-Assistant-Voice-Session-Id") is { } sessionId &&
            CorrelationId("X-Assistant-Voice-Turn-Id") is { } turnId)
        {
            dto = dto with { VoiceCorrelation = new AssistantVoiceCorrelation(sessionId, turnId) };
            TrackVoiceRequest("message", sessionId, turnId);
        }

        AssistantAnswerResponseModel answer;
        try
        {
            answer = (await service.AskAsync(conversationId, dto, ct)).ToResponseModel();
        }
        catch (LearningAssistantException error) when (request.Stream && error.Error is AssistantError.Unavailable or AssistantError.InvalidGeneration)
        {
            Response.StatusCode = error.Error == AssistantError.Unavailable ? 503 : 502;
            Response.ContentType = "text/event-stream";
            await Event("error", new { code = error.Error.ToString(), message = error.Message }, ct);
            return new EmptyResult();
        }
        if (!request.Stream) return Ok(ApiResponse<object>.Ok(answer));
        Response.ContentType = "text/event-stream";
        Response.Headers["X-Accel-Buffering"] = "no";
        try
        {
            await Event("sources", answer.Sources, ct);
            foreach (var paragraph in answer.Answer.Split("\n\n"))
                await Event("message.delta", new { text = paragraph + "\n\n" }, ct);
            await Event("message.completed", answer, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (IOException)
        {
            // Generation is complete and stored; a disconnected client can fetch history.
        }
        return new EmptyResult();
    }

    private Guid? CorrelationId(string header)
    {
        var values = Request.Headers[header];
        return values.Count == 1 && Guid.TryParseExact(values[0], "D", out var id) && id != Guid.Empty ? id : null;
    }

    private void TrackVoiceRequest(string operation, Guid sessionId, Guid? turnId)
    {
        var started = Stopwatch.GetTimestamp();
        Response.OnCompleted(() =>
        {
            logger.LogInformation(
                "Assistant voice API {Operation} session {VoiceSessionId} turn {VoiceTurnId} status {StatusCode} elapsed {ElapsedMs} ms",
                operation, sessionId, turnId, Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return Task.CompletedTask;
        });
    }

    private async Task Event(string name, object data, CancellationToken ct)
    {
        await Response.WriteAsync($"event: {name}\ndata: {JsonSerializer.Serialize(data, Json)}\n\n", ct);
        await Response.Body.FlushAsync(ct);
    }
}

