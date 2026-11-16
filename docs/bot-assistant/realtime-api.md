# WebRTC voice assistant

The backend now supports WebRTC signaling for continuous microphone/voice conversations. The reusable [browser module](examples/assistant-realtime.mjs) and [demo page](examples/voice-demo.html) implement the client bridge. Swagger can test signaling, but cannot generate a microphone SDP offer or play a WebRTC call by itself.

## Transport and scope

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as LearnAble API
    participant R as OpenAI Realtime
    B->>A: Student JWT + conversation ID + SDP offer (HTTPS JSON)
    A->>A: Check owner, tenant, curriculum, material and quota
    A->>R: SDP + server-owned configuration (HTTPS multipart)
    R-->>A: SDP answer
    A-->>B: ApiResponse with SDP answer (no provider key)
    B->>R: Microphone audio (WebRTC media)
    R-->>B: ask_course_assistant(message) (data channel)
    B->>A: POST conversation/messages (Student JWT)
    A->>A: Reauthorize, reserve quota, retrieve, generate, validate citations
    A-->>B: Approved text answer + sources
    B->>R: Function output + audio response.create (data channel)
    R-->>B: Spoken answer (WebRTC media)
```

Signaling and existing course Q&A use REST/HTTPS. Audio uses WebRTC media tracks; JSON Realtime events use the `oai-events` data channel. There is no application WebSocket requirement. The unified `/v1/realtime/calls` provider exchange keeps the long-lived provider key entirely on the server; it also avoids giving the browser an ephemeral OpenAI credential.

Realtime understands the microphone directly and requests the single `ask_course_assistant` function. Its only argument is the user's current `message`. It cannot select student, university, conversation, subject or material. The browser forwards the question to the fixed conversation's existing messages API with `searchMode: course_only`. The authoritative authorization, quota, current context, citation checks and persistence remain in `LearningAssistantService`.

Native Realtime interprets the spoken question for the tool argument; the demo's “Câu hỏi bot hiểu” is **not a verbatim transcription**. Separate ASR is not required. The normal text model still creates and validates the grounded answer before Realtime voices it. This adds the existing retrieval/generation latency and both text-model and Realtime usage; it is not a guarantee of immediate speech or verbatim synthesized output. Retain the exact approved text and citations in the UI.

## New endpoint

`POST /api/v1/me/learning-assistant/conversations/{conversationId}/realtime/sessions`

Student JWT required. Start from an existing owned conversation created through the [normal API](api.md).

```json
{
  "sdp": "<complete RTCPeerConnection SDP offer with audio>"
}
```

The SDP must begin with `v=0`, contain an audio media section, and be at most 60,000 characters. The HTTP JSON body limit is 128 KiB. Model, voice, instructions, identity and course are never accepted from the request. A session only reuses the conversation's language and server-owned configuration; course passages/history are not included in the SDP exchange.

Successful response: HTTP 200, `Cache-Control: no-store`:

```json
{
  "success": true,
  "data": {
    "conversationId": "<UUID>",
    "sdp": "<provider SDP answer>",
    "model": "<configured Realtime model>",
    "voice": "marin"
  }
}
```

The frontend applies `data.sdp` using `setRemoteDescription({type: "answer", sdp: data.sdp})`. No provider client secret, API key or raw error body is returned. SDP contains network/session details: do not log it or store it in analytics.

Errors follow assistant conventions: 400 invalid offer; 401 unauthenticated; 403 revoked subject access/wrong role; 404 foreign/deleted/expired conversation; 409 context not ready; 429 daily quota or signaling rate limit; 502 malformed provider SDP; 503 disabled/missing configuration/provider failure. Ownership/access/context/quota are checked before the paid exchange and again before returning the answer. Successful signaling does not reserve a text turn; each subsequent question does. The endpoint allows three attempts per minute per user per API process, in addition to the existing global assistant limiter.

## Configuration

Set these on the backend, not in frontend code:

```dotenv
LearningAssistant__RealtimeEnabled=true
LearningAssistant__RealtimeModel=<Realtime model available to your OpenAI project>
LearningAssistant__RealtimeVoice=marin
LearningAssistant__Model=<existing Responses model supporting structured output>
OPENAI_API_KEY=<secret supplied by deployment>
```

Realtime is disabled by default. `RealtimeModel` has no assumed model default; select a currently supported speech/function-calling model with access in the intended project. Voices are validated against the Realtime voice names. Realtime and text calls use the existing provider timeout, circuit breaker and output-token limit. The existing TTS/VieNeu endpoint and `SpeechEnabled` are independent and are **not** required for WebRTC voice. No migration or raw-audio storage was added for this feature.

## Try the demo

1. Configure the backend, run it, and sign in as a Student. The subject must be in the student's curriculum. Create a conversation with the normal API and retain its ID.
2. Serve **only the examples directory** on localhost, for example from repository root:

   ```powershell
   python -m http.server 5500 --bind 127.0.0.1 --directory docs/bot-assistant/examples
   ```

3. Open `http://localhost:5500/voice-demo.html`. Enter the trusted backend URL, Student JWT and conversation ID. The backend must allow this frontend origin through its CORS policy.
4. Click “Bắt đầu và bật microphone”, grant browser microphone permission, and ask a question. Browser microphone APIs require HTTPS or localhost. Voice output is disclosed as AI-generated. Headphones help prevent speaker feedback.
5. Speak again to interrupt the current response; mute or stop using the explicit controls. If autoplay is blocked, use the audio player's Play control. The demo keeps the approved answer and source metadata visible if voice fails.

For a real frontend, import `connectAssistantVoice` from the module, pass an existing audio element plus `getAccessToken`, and wire `onState`, `onTranscript`, `onAnswer`, `onError` to accessible controls. Call `stop()` when leaving the page or logging out; call `setMuted(true/false)` for mic control. Use an AbortSignal to stop while the initial permission/signaling request is still pending. The demo never saves JWT/audio/transcripts in localStorage and clears its in-memory JWT on stop.

## Interruptions and security boundaries

- Server VAD detects turn boundaries. Automatic model turns require the backend function. The supplied browser bridge mutes automatic response audio and only unmutes the out-of-band voice response tagged with the current approved turn.
- Barge-in cancels active output, clears queued playback, mutes old output, and ignores late answers. Requests to the same conversation are serialized. A superseded backend question may finish and remain in history; its answer is not spoken. Duplicate function results are not billed as duplicate backend turns.
- Auth/ownership/curriculum/material/source/quota checks run on every backend question. A failed question stops the demo session instead of continuing without the authorized answer. Old Realtime conversation context is excluded from each spoken response by `conversation: none`.
- Only the backend Q&A text turn is persisted. Exact user audio, all native Realtime conversation events, and the final rendered speech transcript are not persisted in LearnAble. Provider processing/retention follows the OpenAI project policy.
- Browser audio gating and its 15-minute session timer are client controls, **not a tamper-proof provider spending cap or server-side speech filter**. A modified client can change Realtime events/configuration, but cannot bypass the backend's resource ACLs. For enforceable session lifetime/spend limits, centralized revocation or server-verified native speech, add server-owned call state, sideband control/hangup and deployment/project budgets. Existing speech/context already disclosed to a valid caller cannot be recalled after access revocation.
- A native Realtime session can keep listening without a backend request; curriculum revocation or JWT expiry is discovered on the next backend question. The client closes on failure. Cross-replica rate/spend enforcement needs shared deployment controls.

## Verification

Unit/HTTP tests use fake provider responses and InMemory EF; browser-module tests use simulated media/event objects. They cover owner/tenant policy reuse, revoked course access, quota, disabled feature, SDP bounds, provider privacy/failures, cancellation, native tool restrictions, duplicate/stale turns, barge-in and microphone cleanup. These do not establish real microphone/network/provider connectivity, browser autoplay behavior or screen-reader acceptance.

Commands:

```powershell
dotnet build LearnAble.BE.sln
dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --filter "FullyQualifiedName~AssistantRealtime|FullyQualifiedName~LearningAssistant|FullyQualifiedName~AssistantSpeech|FullyQualifiedName~MonitoringTests"
node --test tests/webrtc/assistant-realtime.test.mjs
```

Executed in this increment: Release solution build passed (zero errors, 2671 warnings); the filtered Release test command passed all 54 tests; the Node command passed all six browser-module tests. `git diff --check` passed. The full backend suite was not rerun for this increment; earlier monitoring/proctoring/activity results in [api.md](api.md) are historical, not a verification result for the new voice feature.

Official contracts inspected: [WebRTC unified signaling](https://developers.openai.com/api/docs/guides/voice-webrtc?api=realtime), [Realtime function calling](https://developers.openai.com/api/docs/guides/realtime-conversations#function-calling), [VAD](https://developers.openai.com/api/docs/guides/realtime-vad), and [response.create](https://developers.openai.com/api/reference/resources/realtime/client-events#response.create). Real provider/model availability must be checked in the intended deployment before enabling the feature.

### Live provider smoke check with the configured key

After explicit user authorization, `/v1/models` returned 200 and the production adapters were exercised with synthetic content using `text-embedding-3-small`, `gpt-4.1-mini` and `gpt-realtime-2.1`. Embeddings returned 1536 dimensions, the structured Responses result passed server citation validation, and Realtime accepted the synthetic audio/data-channel SDP offer with 201. Allocated calls were closed through the provider hangup endpoint. No application database, real course content or microphone recording was used; `.env` was not modified. This confirms live provider signaling, **not** an established WebRTC media connection or audible microphone-to-speaker conversation.

This check found a compatibility issue: the live calls endpoint labels its valid SDP answer as `text/plain`. The client now accepts `application/sdp` and `text/plain` (case-insensitive), while retaining response-size and SDP/audio-section validation. Regression tests cover both accepted media types; JSON and malformed SDP remain rejected.

`AssistantRealtimeLiveTests` is skipped by default to prevent unexpected paid calls in CI. To run it deliberately with a key in process environment or the nearest `.env`:

```powershell
$env:LEARNABLE_ASSISTANT_LIVE_TEST = "true"
try {
    dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --filter "FullyQualifiedName~AssistantRealtimeLiveTests" --logger "console;verbosity=normal"
} finally {
    Remove-Item Env:LEARNABLE_ASSISTANT_LIVE_TEST -ErrorAction SilentlyContinue
}
```

The smoke check uses its own temporary model settings. The actual app still needs the `RealtimeEnabled`, text model and Realtime model configuration described above before serving voice requests.

After the compatibility fix, Release build passed with zero errors; the filtered Release suite passed 55 tests with the opt-in live test skipped; all six Node browser-module tests passed. The explicitly enabled live smoke test separately passed. The full backend suite and real browser microphone/media path were not run in this check.
