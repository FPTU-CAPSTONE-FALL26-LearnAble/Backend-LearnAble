# Learning assistant API — implementation status 2026-11-16

Base route: `/api/v1/me/learning-assistant/conversations`. All operations require a Student JWT and current university scope. `courseId` currently means `SubjectId`; access requires an active Student account, Studying status, and an active subject in the student's curriculum. This is the current implementation policy, pending product confirmation.

## Routes

| Method | Relative route | Result |
| --- | --- | --- |
| POST | `/` | 201 conversation |
| GET | `/?courseId={subjectId}&pageNumber=1&pageSize=20` | 200 conversation array |
| GET | `/{conversationId}/messages?pageNumber=1&pageSize=20` | 200 message array |
| DELETE | `/{conversationId}` | 204, soft delete |
| POST | `/{conversationId}/messages` | 200 answer or SSE |
| POST | `/{conversationId}/messages/{messageId}/audio` | 200 temporary audio URL |
| POST | `/{conversationId}/realtime/sessions` | 200 WebRTC SDP answer; see [Realtime voice](realtime-api.md) |

JSON responses use `ApiResponse<T>` (`success`, `message`, `data`, optional `errors`). Lists currently return arrays, without total-count metadata. Pages default to 20 items, maximum 100; page number is 1–10000. History selects the newest page and returns that page in chronological order.

Create body:

```json
{
  "courseId": "<subject UUID>",
  "language": "vi",
  "materialId": null,
  "slideNumber": null
}
```

Language accepts `vi` or `en`. Optional material must be published in the authorized subject and have a current completed index. A positive slide number requires a material and a corresponding current published chunk.

Ask body:

```json
{
  "message": "Explain Factory Method",
  "searchMode": "course_only",
  "stream": false
}
```

Messages accept 1–2000 characters. Search modes: `course_only`, `auto` (default), `web_enabled`. Web calls require server-side `WebEnabled`, trusted domains, and an explicit `publicSearchQuery` containing only a public topic. No automatic query is constructed from private course passages or chat history. `auto` uses web when course evidence is insufficient; `web_enabled` requests supplementary web evidence even when course evidence exists. `course_only` never searches web.

Omitting `context` reuses the conversation's material/slide. Sending `"context": {"materialId": null, "slideNumber": null}` clears that context. A context object replaces both fields.

Answers include `messageId`, `answer`, `evidenceStatus`, `sources`, `usedWebSearch`, `usage`, and `limitations`. Source IDs are validated against retrieved evidence. Course sources link to the existing authorized material metadata route; page/slide coordinates are separate fields. `estimatedCostUsd` is null because no pricing table is configured.

With `stream=true`, SSE emits `sources`, paragraph-based `message.delta`, then `message.completed`. Generation and citation validation complete before streaming begins; this is buffered delivery, not live provider-token streaming. Provider failures can return an SSE `error` with 502/503. Other validation/authorization errors retain the JSON error envelope. Clients must inspect both HTTP status and content type. A completed answer remains in history if delivery disconnects.

Errors: 400 invalid request; 401 unauthenticated; 403 unavailable curriculum access; 404 foreign/missing resource; 409 unavailable index, stale source or concurrent turn; 429 rate/daily limits; 502 invalid provider output; 503 provider unavailable. See [speech-api.md](speech-api.md) for audio behavior.

## Configuration and schema

Supply `OPENAI_API_KEY` and `LearningAssistant__Model` via secret/environment configuration. The model must support the requested Responses structured output and, if enabled, web search. No live provider compatibility or connectivity has been verified in this increment.

Other options bind from `LearningAssistant`: `EmbeddingModel` (default `text-embedding-3-small`), `EmbeddingDimensions` (1536), `WebEnabled` (false), `TrustedDomains` (array), `MaxDailyTurns` (40), `TimeoutSeconds` (45), `RetentionDays` (90), and `RetentionCleanupEnabled` (false). Speech is disabled by default. Keep embedding model/dimensions consistent with ingestion.

Migration `20261116063439_AddLearningAssistant` adds conversation, message, citation, tool-invocation and knowledge-chunk tables. It was generated using the repository's existing design-time factory:

```powershell
dotnet ef migrations add AddLearningAssistant --project src/LearnAble.Repositories --startup-project src/LearnAble.Repositories --no-build
```

The migration has not been applied to any database. Retrieval uses bounded in-memory cosine ranking over PostgreSQL `real[]` vectors, not a pgvector index; over-capacity courses return 503.

## Remaining dependencies

- Production ingestion must extract page/slide-aware text, chunk and embed it, persist the material's immutable revision in `DocumentVersion`, and publish the current index. Tests seed chunks directly; an upload does not yet populate this index.
- Verify migration, relational quota locking and concurrent writes on an explicitly disposable PostgreSQL database.
- Verify real OpenAI, TTS and private storage connectivity with intended deployment configuration.
- Confirm curriculum-based learning policy, frontend integration and screen-reader acceptance. Configure private audio lifecycle expiry when speech is enabled.

The original [implementation-readiness.md](implementation-readiness.md) is a historical pre-implementation audit. Its statements that no assistant code exists are superseded by this document.

## Verification in this increment

- `dotnet build LearnAble.BE.sln -v:q -clp:ErrorsOnly`: passed after fixing nine cancellation-token references in tenant write validation (2524 existing warnings, zero errors).
- `dotnet build LearnAble.BE.sln --no-restore -v:q -clp:ErrorsOnly`: passed after adding migration/tests (incremental build, zero errors).
- `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --no-build --no-restore --filter "FullyQualifiedName~LearningAssistant|FullyQualifiedName~AssistantSpeech" -v:q`: 38 passed, zero failed/skipped, including two offline migration tests.
- `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --no-restore -v:q -clp:ErrorsOnly`: 668 passed, 42 skipped, one failure. `MonitoringTests.EndpointsEnforceSystemAdministrationAndReadinessStatus` expects 503 from unauthenticated `/health/ready`, but receives 401 (line 114); reproduced separately. Monitoring was left unchanged.
- `git diff --check`: passed. PostgreSQL integration, real providers, storage and frontend acceptance were not executed.

### Main synchronization later on 2026-11-16

Merged `origin/main` at `7f23b6b` into `feat/api-model-tts` by fast-forward, then restored local work without textual conflicts. The assistant migration target model was synchronized with the merged snapshot to include the new main schema. `dotnet ef migrations has-pending-model-changes --project src/LearnAble.Repositories --startup-project src/LearnAble.Repositories --no-build` reports no pending changes. No migration was applied.

`dotnet build LearnAble.BE.sln -v:q -clp:ErrorsOnly` passed (2663 warnings, zero errors). The full test command above now reports 733 passed, 58 skipped and nine failures: seven proctoring tests, the known monitoring test, and one activity retention test. A focused rerun of all 38 assistant/speech/migration tests plus the media verifier and activity retention tests reports 39 passed and one failure: all assistant tests and activity retention passed; media verification expected `INVALID_VIDEO` but returned `MEDIA_VERIFICATION_UNAVAILABLE`. Full-suite activity retention therefore remains an intermittent failure. These results do not establish a green full suite.
