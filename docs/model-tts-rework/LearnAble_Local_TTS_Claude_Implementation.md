# LearnAble — Local GPU TTS Agent: Claude Code Implementation Brief

> **Role:** You are a senior software architect and full-stack engineer working inside the LearnAble repositories. Inspect the actual code before editing. Implement incrementally, test each layer, and report exactly what is implemented versus pending.
>
> **Goal:** Move VieNeu-TTS inference off the cloud backend onto the lecturer's own GPU, while retaining a web-based lecturer workflow for per-slide audio generation, review, text correction, regeneration, and publishing to students.

## 0. Context and evidence boundaries

- LearnAble supports visually impaired students and uses a .NET 8 backend, web frontend, AWS S3 learning materials, and OCR/document processing.
- FR-39 requires TTS for learning content, exam questions, and AI answers, voice/speed settings, Vietnamese/English support, and audio caching.
- Previous plan: server-side FastAPI inference. **Replace only the lecturer learning-material generation path with local GPU inference for this implementation.** Do not silently remove other FR-39 use cases; document their runtime strategy separately.
- VieNeu-TTS LoRA project: `https://github.com/june4m/VieNeue-LoRA.git`. Prior handoff says a Vietnamese Hugging Face dataset was loaded and sample audio played; **fine-tuning completion, merged weights, ONNX compatibility, production model artifact, and English quality are NOT verified**. Inspect artifacts and code before claiming readiness.
- Read `LearnAble_VieNeu_TTS_Agent_Context.md` if available; treat it as project handoff, not proof that training or deployment completed.
- Existing API routes, DB schema, auth conventions, file-storage abstraction, frontend components, and slide extraction support must be discovered from the repository. Do not assume they exist.

## 1. Desired product experience

1. Lecturer uploads PDF/PPT/PPTX (only formats supported by actual parsing infrastructure should be enabled).
2. Backend stores source document in S3, extracts text **per slide/page**, preserves slide order and original content, and records extraction/OCR quality where available.
3. Lecturer sees slides/pages individually with `originalText`, editable `ttsText`, generation status, and preview player.
4. Lecturer installs a **local LearnAble TTS Agent** and downloads a versioned model package once; inference runs on lecturer's local GPU.
5. Lecturer clicks **Generate** on one slide or **Generate all**; backend queues jobs; local agent securely pulls/claims jobs, synthesizes audio, and uploads it directly to S3 via short-lived presigned URL.
6. Lecturer listens to audio and can edit `ttsText`, voice/speed and click **Regenerate**. A new version is generated; the old approved version remains available until a new version is explicitly approved.
7. Lecturer clicks **Approve/Publish** for the chosen audio version. Student playback uses only the approved/published version. A failed regeneration must never remove the currently published audio.
8. Agent can be offline; jobs wait and UI reports waiting/processing/failed states. Agent reconnects and resumes safely.

**Key constraint:** Browser/backend MUST NOT directly call a public TTS endpoint on the lecturer's computer. No port forwarding, inbound internet listener, or public GPU API is required. Agent initiates outbound HTTPS connections to backend and S3.

## 2. Architecture

```mermaid
flowchart TD
  L[Lecturer Web UI] --> B[LearnAble .NET 8 API]
  B --> DB[(Application DB)]
  B --> S3[(Private S3 Bucket)]
  B --> X[PDF/PPT extraction + OCR]
  X --> DB
  L -->|Generate / Regenerate| B
  B -->|Persist pending jobs| DB
  A[Lecturer Local TTS Agent] -->|Authenticated outbound poll / claim| B
  B -->|Job text + model/voice settings| A
  A -->|Local GPU inference: VieNeu-TTS| G[Local audio file]
  A -->|Request presigned PUT| B
  G -->|Upload via HTTPS| S3
  A -->|Complete job with object key| B
  B -->|Verify object and update status| DB
  L -->|Preview / Approve| B
  B -->|Signed playback URL| L
  ST[Student UI] -->|Published audio only| B
```

Do not assume ONNX export is supported. Start with the model's verified PyTorch inference path and optimize later if benchmarks justify it.

## 3. Repository discovery — mandatory first phase

Before coding:

- Identify backend solution/projects, controllers/endpoints, services, domain entities, migrations, storage adapter, auth/role policies, job/background processing, tests, and API versioning.
- Identify frontend framework, upload/material pages, slide preview components, and existing API client.
- Determine if PDF page text extraction, PPTX slide parsing, OCR, S3 presigned upload, and per-slide persistence already exist.
- Inspect VieNeu-TTS repo for exact dependency versions, inference commands, checkpoint format, voice/reference-audio requirements, GPU memory use, and model licensing.
- Verify available model artifacts; if trained weights are absent, build an agent inference adapter and provide an explicitly labeled mock/smoke-test path, **not a fake production model**.
- Produce a short implementation plan mapping existing code to changes. Prefer existing architecture, dependency injection, validation, authorization, and migrations.

## 4. Domain model (adapt names to actual project)

### `MaterialSlide`

- `Id`, `MaterialId`, `SlideNumber` (1-based), `OriginalText`, `TtsText`, `ExtractionStatus`, optional `OcrConfidence`, timestamps.
- Unique `(MaterialId, SlideNumber)`.
- Store slide/page distinction where needed; do not pretend PDF pages are always semantic presentation slides.

### `SlideAudio`

- `Id`, `SlideId`, `Version`, `TextSnapshot`, `VoiceId`, `Speed`, `ModelId`, `ModelVersion`, `AudioS3Key`, `DurationSeconds`, `Status`, `CreatedBy`, timestamps.
- States: `PENDING`, `GENERATING`, `READY_FOR_REVIEW`, `APPROVED`, `REJECTED`, `FAILED` (adapt to domain conventions).
- Only one published version per slide; enforce transactionally. Preserve old versions and audit trail.

### `TtsGenerationJob`

- `Id`, `SlideId`, `SlideAudioId`, `RequestedByLecturerId`, `AssignedAgentId`, `Status`, `AttemptCount`, `LeaseExpiresAt`, `IdempotencyKey`, `ErrorCode`, `ErrorMessage`, `CreatedAt`, `StartedAt`, `CompletedAt`.
- States: `PENDING`, `LEASED`, `PROCESSING`, `UPLOADING`, `COMPLETED`, `FAILED`, `CANCELLED`.
- Job claim must be atomic and scoped to the requesting lecturer; expired leases are reclaimable with bounded retries. Stale agents must not complete superseded/cancelled jobs.

### `TtsAgentRegistration`

- `Id`, `LecturerId`, `DeviceName`, `AgentVersion`, `ModelVersion`, `Capabilities`, `LastSeenAt`, `RevokedAt`.
- Use existing authentication architecture; short-lived scoped credentials, no long-lived hardcoded secrets.

## 5. Proposed HTTP API contract

> These are target contracts, **not confirmed existing routes**. Adapt to repository conventions and preserve backward compatibility. Document actual implemented routes in OpenAPI/Swagger.

### Lecturer endpoints (lecturer ownership authorization on every resource)

| Method | Route | Behavior |
|---|---|---|
| GET | `/api/v1/lecturer/materials/{materialId}/slides` | Ordered slides with original/edited text, audio versions, status, current approved version |
| PATCH | `/api/v1/lecturer/slides/{slideId}/tts-text` | Edit narration text independently of original slide content |
| POST | `/api/v1/lecturer/slides/{slideId}/audio/generate` | Queue one slide, return `202 Accepted` + job ID |
| POST | `/api/v1/lecturer/slides/{slideId}/audio/regenerate` | Queue new immutable version using supplied text/voice/speed; return `202` |
| POST | `/api/v1/lecturer/materials/{materialId}/audio/generate` | Queue selected or all eligible slides, return batch ID/status |
| GET | `/api/v1/lecturer/tts-jobs/{jobId}` | Poll job progress/error |
| GET | `/api/v1/lecturer/slides/{slideId}/audio/versions` | Review prior versions |
| POST | `/api/v1/lecturer/slides/{slideId}/audio/{audioId}/approve` | Atomically publish selected READY version |
| GET | `/api/v1/lecturer/slides/{slideId}/audio/{audioId}/playback-url` | Short-lived signed GET URL, with authorization |

Example generation body:

```json
{
  "text": "LoRA, hay Low Rank Adaptation, là một phương pháp tinh chỉnh mô hình...",
  "voiceId": "learnable_vi",
  "speed": 0.95,
  "idempotencyKey": "client-generated-uuid"
}
```

Example response:

```json
{
  "jobId": "job-uuid",
  "slideId": "slide-uuid",
  "audioVersion": 2,
  "status": "PENDING"
}
```

### Local agent endpoints

| Method | Route | Behavior |
|---|---|---|
| POST | `/api/v1/tts-agents/register` | Pair device with authenticated lecturer |
| POST | `/api/v1/tts-agents/heartbeat` | Update online/model/GPU capabilities |
| POST | `/api/v1/tts-agents/jobs/claim` | Atomically claim one authorized pending job with lease |
| POST | `/api/v1/tts-jobs/{jobId}/heartbeat` | Renew lease during long inference |
| POST | `/api/v1/tts-jobs/{jobId}/upload-url` | Issue short-lived S3 presigned PUT for designated object key/content type |
| POST | `/api/v1/tts-jobs/{jobId}/complete` | Verify S3 object and lease, finalize READY_FOR_REVIEW |
| POST | `/api/v1/tts-jobs/{jobId}/fail` | Record sanitized error and retryability |

Claim response must include `jobId`, `leaseToken`, `slideId`, `textSnapshot`, `voiceId`, `speed`, `modelId`, `modelVersion`, and lease expiry. Never trust lecturer ID, arbitrary object key, or file ownership solely from request body. Agent credentials must be revocable and scoped to one lecturer/device.

### Student playback

Expose approved audio through existing student material access controls. Never return unapproved audio by default. If no approved audio exists, return an explicit availability state rather than silently selecting a draft.

## 6. Local agent requirements

Build a separately runnable Python agent, e.g. `tts-agent/`:

```text
tts-agent/
  README.md
  pyproject.toml (or repository-standard dependency manifest)
  src/learnable_tts_agent/
    cli.py
    config.py
    auth.py
    api_client.py
    job_worker.py
    model_manager.py
    inference/vieneu_adapter.py
    audio_validation.py
    upload.py
  tests/
```

- First-run pairing/authentication with lecturer account; securely persist tokens using OS credential storage if available.
- Detect CUDA GPU, VRAM, runtime and driver compatibility; report actionable errors. **No claim that every lecturer GPU is compatible.**
- Download a versioned, licensed model package from authorized storage with manifest, file sizes, SHA-256 checksums, resumable downloads where practical, and local cache.
- Package base weights + LoRA adapter or merged checkpoint **only as actually supported by inspected inference code**. Include any required voice preset/reference audio and its legal usage constraints.
- Keep model loaded between jobs where practical; one GPU inference at a time by default; configurable concurrency only after VRAM testing.
- Normalize text without silently changing lecturer's approved narration; segment long text safely and concatenate in order with correct pauses.
- Validate output: decodable audio, nonzero duration, valid sample rate/channels, sane file size. Convert WAV/MP3 only if required codecs are installed and supported.
- Support graceful shutdown, retry with backoff, network disconnects, lease renewals, duplicate delivery, and safe temporary-file cleanup.
- Log job IDs and timings; do not log entire private course content or tokens by default.
- Optional desktop GUI is phase 2. **MVP can be CLI agent** with status, model download, and processing progress.
- Agent communicates outbound only. No inbound public TTS server.

## 7. Storage and caching

Proposed private S3 layout (adapt to existing conventions):

```text
materials/{materialId}/source/{fileId}
materials/{materialId}/slides/{slideId}/audio/{audioId}.wav
models/vieneu-learnable/{modelVersion}/manifest.json
models/vieneu-learnable/{modelVersion}/...
```

- Use immutable audio object keys; never overwrite the approved version in place.
- Presigned PUT URL must be short-lived, scoped to one key and expected content type; verify object existence, size, and metadata on completion.
- Use short-lived presigned GET for authorized preview/playback. Do not expose a public S3 bucket.
- Cache fingerprint can include normalized narration text, voice, speed, model version, relevant synthesis settings and access scope. Cache reuse must not cross privacy/authorization boundaries.
- Define retention and cleanup for failed/orphaned uploads and superseded versions; preserve approved content until explicitly replaced.

## 8. Frontend UX

On lecturer material detail page:

- Slide/page navigation with slide number, extraction/OCR status, original text (read-only), editable narration text, voice and speed.
- Audio player with duration, play/pause and current version badge.
- `Generate audio`, `Regenerate`, `Approve/Publish`, `View versions`, and `Generate all` controls.
- Status labels: `Not generated`, `Waiting for lecturer agent`, `Queued`, `Generating`, `Uploading`, `Ready for review`, `Published`, `Failed`.
- Progress for batch jobs, per-slide retry, meaningful error messages, confirmation for publishing.
- Warn if local agent offline; don't block viewing/editing slide content.
- Ensure accessible keyboard navigation, semantic labels, screen reader announcements, and focus behavior suitable for LearnAble's accessibility mission.
- Do not assume browser can use GPU inference merely because it is running on the lecturer's machine; inference is handled by installed local agent.

## 9. Processing details and edge cases

- PDF pages and PPTX slides must retain ordering and separate text. Support embedded images via OCR only where infrastructure exists; flag low-confidence or empty extraction for manual correction.
- Do not auto-generate narration from inaccessible charts/formulas without review. Lecturer can manually enter narration for visual elements.
- Empty narration cannot be queued; enforce text length and request-size limits. Segment long narration according to actual model limits.
- Duplicate generate clicks should be idempotent. Distinct regenerate requests should create new versions.
- Agent disconnect during inference: lease expiry, retry or recovery without publishing partial audio.
- Agent returns a completed file after job cancelled: reject stale completion.
- Lecturer modifies text while job runs: job uses immutable text snapshot; new text requires a new generation request.
- Different lecturer agents must not claim each other's jobs.
- One slide may have multiple versions; only one is published at a time.
- If model version differs from job requirement, agent must refuse gracefully or download the correct verified package.
- Voice and speed support must be confirmed against VieNeu-TTS behavior; playback speed adjustment and synthesis speed are different and should be documented.
- Vietnamese pronunciation should be evaluated on abbreviations, academic terms, numbers, symbols; English support is a requirement but must be tested, not assumed.

## 10. Security requirements

- Lecturer ownership and course access checks for every material, slide, job, and audio object.
- Agent pairing, device revocation, token expiry/rotation, TLS, request validation, rate limiting and bounded job concurrency.
- Atomic job claiming; use leases/lease tokens to prevent cross-device completion and stale writes.
- Never accept an arbitrary S3 key or publicly accessible URL from the agent as proof of a valid audio result.
- Keep AWS credentials off lecturer devices; use backend-issued presigned URLs only.
- Do not store private model download credentials in repository; use environment/configuration and secure distribution.
- Validate model package provenance and licensing before distribution to lecturers.

## 11. Delivery phases

### Phase 1 — Inspect and design

1. Map existing backend/frontend/storage/model structure.
2. Confirm which source formats and slide extraction paths are supported.
3. Confirm checkpoint availability and actual VieNeu inference interface.
4. Produce an implementation checklist and identify blockers; do not fabricate missing assets.

### Phase 2 — Backend and DB

1. Add/extend slide, audio version, job and agent registration entities and migrations.
2. Implement lecturer endpoints with validation and ownership checks.
3. Implement atomic agent claim, heartbeat, upload URL, completion/failure and job lease/retry behavior.
4. Implement private S3 integration and approval/version state transitions.
5. Add Swagger documentation and tests.

### Phase 3 — Local GPU agent

1. Create Python CLI agent and pairing/auth flow.
2. Implement model manager and verified VieNeu inference adapter.
3. Implement job loop, GPU capability check, audio validation, S3 upload and completion callbacks.
4. Add mock-inference integration tests and real GPU smoke-test instructions.

### Phase 4 — Lecturer UI

1. Per-slide list and editable TTS text.
2. Generate/regenerate/approve/version history.
3. Audio player, batch progress and agent connectivity status.
4. Accessibility and failure-state UX.

### Phase 5 — Integration and verification

1. Upload sample document and verify ordered slide extraction.
2. Generate one slide on lecturer GPU and preview result.
3. Edit narration and regenerate; verify old published audio remains until approval.
4. Generate batch with agent temporarily offline and reconnect.
5. Verify unauthorized agent/job access is rejected.
6. Verify S3 access remains private, jobs idempotent, and failure recovery works.

## 12. Acceptance criteria

- [ ] Lecturer can install/run local agent and download a verified compatible model package.
- [ ] Backend never performs lecturer-slide GPU inference and never needs to call lecturer's public IP.
- [ ] Uploaded supported documents are represented as ordered slides/pages with editable narration text.
- [ ] Lecturer can generate audio for one slide and all selected slides.
- [ ] Local agent uses GPU and uploads valid audio to private S3.
- [ ] Lecturer can preview, edit text, regenerate, compare versions and explicitly approve one.
- [ ] Students can access only authorized published audio.
- [ ] Offline/reconnected agents, duplicate jobs, stale leases and failed uploads are handled safely.
- [ ] Tests cover authorization, state transitions, idempotency, S3 verification and API contracts.
- [ ] Real GPU inference and Vietnamese pronunciation are validated separately from mocked tests.
- [ ] Existing exam TTS/AI response paths are not broken or silently removed.

## 13. Claude Code execution instructions

1. **Start by reading this brief, the context handoff, and the actual repositories.** Do not implement based solely on the conceptual route names above.
2. Report a concise architecture/code inventory and any missing model artifacts or credentials. Ask only for truly blocking inputs; otherwise proceed with safe defaults.
3. Create a task checklist and implement in small, coherent commits/patches. Reuse existing repository conventions.
4. Never claim fine-tuning, ONNX export, model packaging, real GPU testing or production deployment succeeded unless verified.
5. Add migrations, API tests, agent tests, docs, sample `.env.example`, and run available build/test/lint commands.
6. Keep existing endpoints backward-compatible where possible. Avoid unnecessary unrelated refactors.
7. At the end provide: changed files, actual routes, migrations, setup commands, test results, security assumptions, unresolved blockers, and exact manual end-to-end test steps.
8. If frontend/backend/model live in separate repositories and not all are accessible, implement only the accessible portions and provide precise integration contracts for the others.

**Begin now with Phase 1 repository inspection, then proceed through the implementation phases where code and dependencies permit.**
