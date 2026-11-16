# API specification

Status: Phase 1 proposal, no endpoints implemented. All contracts below are **Proposed design decision** unless labelled **Existing implementation**, **Explicit requirement** or **Unresolved question**. This category applies to every field, response, transaction and example in a proposed contract.

## Conventions and candidate reconciliation

**Existing implementation:** routes use `api/v{version:apiVersion}`, version 1.0, GUID route constraints, camelCase JSON, string enums, FluentValidation and `ApiResponse<T>`. Lecturer opening is `POST /api/v1/lecturer/exam-schedules/{scheduleId}/open`; student entry is `GET /api/v1/me/exam-schedules/{scheduleId}/entry-status`. Current authentication validates active user, role and university claims; role alone does not prove resource ownership.

| User candidate | Reconciled contract | Category / reason |
| --- | --- | --- |
| POST /api/exam-enrollments/{id}/open | Preserve lecturer schedule open; add student start below | Proposed design decision: room opening affects a schedule, not one enrollment; opening and starting require different actors. |
| GET /api/exam-attempts/current | GET /api/v1/me/exam-schedules/{scheduleId}/attempt | Proposed design decision: explicit schedule avoids ambiguity if multiple permitted exams exist. No global current-attempt alias is necessary. |
| GET /api/exam-attempts/{id} | GET /api/v1/exam-attempts/{attemptId} | Proposed design decision: follow versioning. |
| PUT /api/exam-attempts/{id}/answers/{questionId} | PUT /api/v1/exam-attempts/{attemptId}/answers/{attemptQuestionId} | Proposed design decision: question ID is the authored exam-question ID scoped by attempt, not a bank-question ID. |
| POST /api/exam-attempts/{id}/submit | POST /api/v1/exam-attempts/{attemptId}/submit | Proposed design decision: atomic final batch and stable receipt. |

**Unresolved question:** lecturer-open time versus first student-start time remains a business choice. Contracts below use the proposed lazy-start policy; approval must settle this before implementation.

## Shared wire schemas

Every controlled success/failure has `{success:boolean,message:string,data:T|null,errors:string[]|null}`. Preserve existing envelope properties and types. Success uses `errors:null`. Stable error code is the first `errors` item; remaining items are safe validation details. Do not add a new global response abstraction. Framework JWT challenge/forbid bodies are currently not guaranteed to use this envelope; 401/403 status and headers are the baseline, and any normalization must be explicitly implemented/tested.

All IDs are nonempty UUID strings; timestamps are ISO-8601 UTC. Revisions are integers from 0 through 9007199254740991 (JSON safe integer), with accepted writes strictly positive and no overflow. Server rejects unknown writable properties for these contracts so caller-supplied owner/time/status cannot be silently accepted. Responses have `Cache-Control: no-store`; HTTPS is required in deployment.

`AnswerPayload` is a discriminated union:

- `{"kind":"Single","selectedOptionIds":["UUID"]}`: zero or one option; empty clears.
- `{"kind":"Multiple","selectedOptionIds":["UUID","UUID"]}`: distinct snapshot option IDs; empty clears.
- `{"kind":"Essay","text":"Student text"}`: no option field; empty clears.

`AnswerOperation` is `{operationId:uuid,attemptQuestionId:uuid,baseRevision:integer,revision:integer,answer:AnswerPayload}`. Single-answer route omits attemptQuestionId from the body because it is supplied by the URL. Require `revision = baseRevision + 1` and base revision equal to the stored revision. Canonical request hash includes route identity, operation type, revisions and payload; normalize option sets but preserve essay text exactly.

`StudentQuestion` is `{attemptQuestionId,questionType,position,content,audioHintText:string|null,maxWords:integer|null,audio:Playback|null,options:StudentOption[]}`. `StudentOption` is `{optionId,position,label,content,audio:Playback|null}`. `Playback` is `{url,expiresAt}`. Empty options for Essay. Never include correct-answer flags, reference answers, grading criteria, raw frozen JSON, storage buckets/keys or seeds. Playback URLs are authorized and short lived; their expiry does not alter the paper/deadline.

`StoredAnswer` is `{attemptQuestionId,answer,revision,lastOperationId,serverSavedAt}`. No row means unanswered revision 0. `Receipt` is `{receiptId,attemptId,status:"Submitted",reason:"Student"|"Deadline",submittedAt,finalizedAt,deadlineAt,answerRevisions:[{attemptQuestionId,revision}],answerDigest,digestVersion:1}`. SHA-256 digest uses a versioned canonical representation of accepted question IDs/revisions/payloads, sorted by question ID; receipt manifest includes unanswered snapshot questions at revision 0. It is persistence evidence, not a grade or digital signature.

`AttemptSession` is `{attemptId,enrollmentId,examScheduleId,examPaperId,paperVersion,status,startedAt,deadlineAt,serverNow,remainingSeconds,durationMinutes,extraTimeMinutes,snapshotVersion,questions:StudentQuestion[],answers:StoredAnswer[],receipt:Receipt|null}`. Status is Active, Submitted or Cancelled; Expired is a derived due-but-unfinalized status internally, finalized before returning a normal recovery response. `remainingSeconds = max(0, ceil((deadlineAt-serverNow)/1s))`; it never authorizes a write. Cancelled has no submission receipt. Timing inputs do not promise an extension beyond the approved original deadline.

**Proposed design decision — protocol limits:** at most 100 operation IDs in status lookup, at most 100 finalAnswers per submit, request bodies at most 1 MiB, essay at most 100,000 UTF-16 code units in addition to configured MaxWords. The client drains larger final sets first; submission can omit finalAnswers once all changes are acknowledged. Published papers containing an essay configuration incompatible with these limits must be rejected or limits adjusted before release. These are reviewable proposed limits, not SRS targets. A shared word-count definition is an **Unresolved question**; do not implement conflicting frontend/backend counts.

## Common errors

| Status | Stable errors[0] | Behavior |
| --- | --- | --- |
| 400 | VALIDATION_FAILED / INVALID_ANSWER | Invalid shape, GUID, revision relation, type, option membership or configured length. No mutation. |
| 401 | Framework challenge or AUTHENTICATION_REQUIRED | Invalid/expired authentication; reauthenticate without dropping pending work. |
| 403 | Framework forbid or FORBIDDEN | Wrong role or an unassigned/non-Chief lecturer. |
| 404 | RESOURCE_NOT_FOUND / ATTEMPT_NOT_STARTED | Missing or owner/tenant-inaccessible resource; do not reveal another student's attempt. |
| 409 | EXAM_NOT_OPEN / CHECK_IN_REQUIRED / ENTRY_WINDOW_CLOSED / TIMING_CONFIGURATION_CONFLICT / PAPER_SELECTION_CONFLICT | Creation/open precondition failed. |
| 409 | ANSWER_REVISION_CONFLICT / OPERATION_ID_REUSED / ATTEMPT_FINALIZED / DEADLINE_REACHED | Explicit synchronization/lifecycle conflict. |
| 413 | REQUEST_TOO_LARGE | HTTP body limit exceeded; preserve local pending work. |
| 503 | TEMPORARILY_UNAVAILABLE | DB/storage/transient lock retries exhausted; no claimed success. Outcome may be uncertain after commit failure; retry same identity. |

Known domain failures use safe messages, not SQL/exception details. New errors require explicit mapping in existing middleware/controllers. A typed 409 response may carry owner-only reconciliation `data` with `{attemptId,status,serverNow,deadlineAt,currentAnswer:StoredAnswer|null,receipt:Receipt|null}`; construct the existing ApiResponse type explicitly since its current Fail factory sets data to default. Malformed requests and foreign-owner errors have `data:null`. Unexpected server faults remain safe 500 outcomes, never mapped broadly to duplicates.

Example conflict:

```json
{"success":false,"message":"Answer changed. Recover before retrying.","data":null,"errors":["ANSWER_REVISION_CONFLICT"]}
```

The client may fetch the recovery endpoint if conflict data is absent. Detailed current-answer conflict data is optional to reduce duplicated response size; the error code and authoritative recovery behavior are mandatory.

## 1. Lecturer opens a schedule

`POST /api/v1/lecturer/exam-schedules/{scheduleId}/open`

- Purpose: make the schedule available and pin a published same-subject paper. Does not return student answers or start each student's timer under the proposed policy.
- Authorization: authenticated Lecturer; active assigned Chief in the same university. Existing assignment checks are reused.
- Request: `{examPaperId:uuid}` on first open; no student, deadline, opening timestamp or seed. Optional/empty body accepted only on retry when paper already pinned, to preserve old retry behavior. First open without selected paper returns 409 PAPER_SELECTION_REQUIRED rather than choosing an arbitrary paper.
- Validation: Published schedule, valid original entry/shift window, planned active room; same-subject published nonempty paper, roster integrity and accommodation feasibility. Existing Open returns original data; explicit differing paper conflicts.
- Response 200: `{examScheduleId,status:"Open",openedAt,openedBy,examPaperId}` in envelope. Newly added paper identity requires updating existing response mapper.
- Errors: common 400/401/403/404/413/503; 409 PAPER_SELECTION_REQUIRED, PAPER_SELECTION_CONFLICT, ENTRY_WINDOW_CLOSED, TIMING_CONFIGURATION_CONFLICT or EXAM_UNAVAILABLE.
- Idempotency: schedule identity and persisted Open state; never replace original metadata or duplicate audit. Same actor need not be the original opener but must still be authorized.
- Transaction: existing scheduling transaction/lock; validate and persist paper + state + metadata + audit atomically; no attempt creation. A rollback leaves Published unchanged.

```json
{"examPaperId":"10000000-0000-4000-8000-000000000001"}
```

```json
{"success":true,"message":"Exam room opened successfully","data":{"examScheduleId":"20000000-0000-4000-8000-000000000001","status":"Open","openedAt":"2026-10-30T02:00:00Z","openedBy":"30000000-0000-4000-8000-000000000001","examPaperId":"10000000-0000-4000-8000-000000000001"},"errors":null}
```

## 2. Student starts or retrieves the permitted attempt

`POST /api/v1/me/exam-schedules/{scheduleId}/attempt`

- Purpose: create exactly one eligible attempt; retries retrieve it.
- Authorization: Student, own Registered enrollment, same tenant; never accept student ID from request.
- Request: no body. Schedule identity disambiguates the exam.
- Validation: existing attempt is returned before new-entry cutoff checks. New creation requires Open metadata/paper, active studying student, checked-in Present sheet, valid seat, timing and applicable camera/consent policy. Reject inconsistent accommodations; do not silently shorten approved extra time.
- Response: 201 with Location `/api/v1/exam-attempts/{attemptId}` for creation; 200 for existing; both AttemptSession. Terminal retry returns terminal session, never reopens.
- Errors: common 401/403/404/503 and creation-specific 409 codes, including CHECK_IN_REQUIRED, EXAM_NOT_OPEN, ENTRY_WINDOW_CLOSED, PAPER_UNAVAILABLE and TIMING_CONFIGURATION_CONFLICT.
- Idempotency: unique enrollment, original paper/order/start/deadline; no operation ID needed for this natural-key create.
- Transaction: participate in scheduling/attendance coordination, validate existing state, persist attempt + full snapshot together. Unique collision rolls back and reloads winner in fresh transaction/context. No S3 copy in start transaction.

Example POST has no request JSON. Response example uses one simplified question; actual paper includes all frozen questions:

```json
{"success":true,"message":"Attempt started","data":{"attemptId":"40000000-0000-4000-8000-000000000001","enrollmentId":"50000000-0000-4000-8000-000000000001","examScheduleId":"20000000-0000-4000-8000-000000000001","examPaperId":"10000000-0000-4000-8000-000000000001","paperVersion":1,"status":"Active","startedAt":"2026-10-30T02:00:00Z","deadlineAt":"2026-10-30T03:00:00Z","serverNow":"2026-10-30T02:00:00Z","remainingSeconds":3600,"durationMinutes":60,"extraTimeMinutes":0,"snapshotVersion":1,"questions":[{"attemptQuestionId":"60000000-0000-4000-8000-000000000001","questionType":"Single","position":1,"content":"Choose one option.","audioHintText":null,"maxWords":null,"audio":null,"options":[{"optionId":"70000000-0000-4000-8000-000000000001","position":1,"label":"A","content":"Example option","audio":null}]}],"answers":[],"receipt":null},"errors":null}
```

## 3. Locate the existing attempt for a schedule

`GET /api/v1/me/exam-schedules/{scheduleId}/attempt`

- Purpose: recover without accidentally creating an attempt.
- Authorization: Student, own enrollment and tenant. Do not reapply start-only room/entry/attendance preconditions to historical recovery.
- Request: no body/query; nonempty schedule GUID.
- Response 200: AttemptSession, including original paper/order, accepted answers/revisions and any receipt. Same schema/example as endpoint 2; returning data does not start a new timer.
- Errors: 401/403/404 ATTEMPT_NOT_STARTED or RESOURCE_NOT_FOUND; 503 if a consistent authoritative session cannot be returned. No 409 merely because attempt is terminal.
- Idempotency: reads never create attempts or duplicate finalization effects.
- Transaction: resolve owner enrollment, finalize due attempt if needed under attempt lock, then read paper/answers/status from one consistent transaction snapshot. Time passing after response does not extend validity.

Example request: `GET /api/v1/me/exam-schedules/20000000-0000-4000-8000-000000000001/attempt`. JSON request body: none. Missing attempt:

```json
{"success":false,"message":"No attempt has been started for this schedule.","data":null,"errors":["ATTEMPT_NOT_STARTED"]}
```

## 4. Recover attempt by ID

`GET /api/v1/exam-attempts/{attemptId}`

- Purpose: authoritative recovery/status/paper/answers; also refresh expiring authorized audio links through the same safe projection.
- Authorization: Student owner and tenant, including after check-out or entry cutoff. Access revocation/account inactivity still applies.
- Request: no body/query; attempt GUID.
- Response 200: AttemptSession as endpoint 2, with current stored answers. For terminal attempts, receipt is original and no answers are writable. No grade/answer key release implied.
- Validation/errors: 401/403/404/503 as endpoint 3; no foreign-resource disclosure.
- Idempotency/transaction: same consistent read and lazy deadline finalization as endpoint 3; finalization mutation on a GET is explicit and idempotent, not triggered by client time. GET must not be cached.

Example stored-answer fragment within `data.answers` of the shared full response:

```json
[{"attemptQuestionId":"60000000-0000-4000-8000-000000000001","answer":{"kind":"Single","selectedOptionIds":["70000000-0000-4000-8000-000000000001"]},"revision":1,"lastOperationId":"80000000-0000-4000-8000-000000000001","serverSavedAt":"2026-10-30T02:01:00Z"}]
```

## 5. Save one answer

`PUT /api/v1/exam-attempts/{attemptId}/answers/{attemptQuestionId}`

- Purpose: persist a typed answer/clear asynchronously with concurrency and retry protection.
- Authorization: Student owner/tenant; route question must belong to frozen attempt.
- Request: single AnswerOperation without body question ID. Require integer revision relation, supported matching kind and valid snapshot options/text. Enforce all shared body limits.
- Response 200: `{attemptId,attemptQuestionId,operationId,acceptedRevision,serverSavedAt,serverNow,deadlineAt,status}`.
- Errors: 400 INVALID_ANSWER/VALIDATION_FAILED; 401/403/404/413/503; 409 ANSWER_REVISION_CONFLICT, OPERATION_ID_REUSED, ATTEMPT_FINALIZED or DEADLINE_REACHED.
- Idempotency: original successful operation ID/body returns original accepted revision/save time even after terminal state. Changed body under known ID conflicts. Fresh serverNow/status may differ; accepted acknowledgement does not.
- Transaction: lock attempt, check operation first, then time/state/revision; answer update + operation insert commit together. Deadline-triggered finalization commits before reporting rejected new write; do not throw and roll it back. No writes after terminal state.

```json
{"operationId":"80000000-0000-4000-8000-000000000001","baseRevision":0,"revision":1,"answer":{"kind":"Single","selectedOptionIds":["70000000-0000-4000-8000-000000000001"]}}
```

```json
{"success":true,"message":"Answer saved","data":{"attemptId":"40000000-0000-4000-8000-000000000001","attemptQuestionId":"60000000-0000-4000-8000-000000000001","operationId":"80000000-0000-4000-8000-000000000001","acceptedRevision":1,"serverSavedAt":"2026-10-30T02:01:00Z","serverNow":"2026-10-30T02:01:00Z","deadlineAt":"2026-10-30T03:00:00Z","status":"Active"},"errors":null}
```

## 6. Submit atomically

`POST /api/v1/exam-attempts/{attemptId}/submit`

- Purpose: apply optional final answers and finalize once.
- Authorization: Student owner and tenant.
- Request: `{operationId:uuid,finalAnswers:AnswerOperation[]}`; empty array allowed. Distinct save-operation IDs and at most one new final operation per question. Submit ID cannot collide with child IDs or an existing SaveAnswer ID. Client first persists drafts and resolves prior per-question operations. Validate entire bounded batch before changing answers.
- Response 200: `{receipt:Receipt,finalAnswerResults:[{operationId,outcome:"Accepted"|"AlreadyAccepted"|"NotApplied",acceptedRevision:integer|null,reason:string|null}],serverNow}`. Receipt is immutable. Envelope-level results describe this request, not a second receipt. Client uses results to retain rather than silently drop unaccepted final edits.
- Errors: common 400/401/403/404/413/503; 409 OPERATION_ID_REUSED, ANSWER_REVISION_CONFLICT or ATTEMPT_FINALIZED for Cancelled. At/after deadline, return 200 Deadline receipt and mark every new final operation NotApplied/DEADLINE_REACHED; this is an explicit finalization outcome, not acceptance of late answers.
- Idempotency: known submit ID/body returns stored receipt/results. Reusing a known ID with changed semantic body conflicts. A new submit ID on Submitted returns original receipt; new final edits are NotApplied/ATTEMPT_FINALIZED, while previously accepted IDs are AlreadyAccepted. Store this successful Submit outcome for consistent retries without adding another lifecycle audit. Never modify the receipt.
- Transaction: same attempt row lock as saves/worker; operation identity check, lifecycle/deadline check, all final validations, answer operations, state/receipt/audit/submit outcome persist atomically. Unanswered questions are allowed. Batch conflict rolls back without partial answers or receipt. If time reaches cutoff before final transition, finalize Deadline with only previously committed work; do not include the uncommitted batch.

```json
{"operationId":"90000000-0000-4000-8000-000000000001","finalAnswers":[]}
```

```json
{"success":true,"message":"Attempt submitted","data":{"receipt":{"receiptId":"a0000000-0000-4000-8000-000000000001","attemptId":"40000000-0000-4000-8000-000000000001","status":"Submitted","reason":"Student","submittedAt":"2026-10-30T02:50:00Z","finalizedAt":"2026-10-30T02:50:00Z","deadlineAt":"2026-10-30T03:00:00Z","answerRevisions":[{"attemptQuestionId":"60000000-0000-4000-8000-000000000001","revision":1}],"answerDigest":"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef","digestVersion":1},"finalAnswerResults":[],"serverNow":"2026-10-30T02:50:00Z"},"errors":null}
```

Digest is illustrative, not calculated from example answers.

## 7. Resolve uncertain pending operations

`POST /api/v1/exam-attempts/{attemptId}/operations/status`

- Purpose: distinguish accepted-but-unacknowledged operations from unsent/conflicting drafts during recovery. Executes no answers.
- Authorization: Student owner/tenant, including terminal attempts.
- Request: `{operationIds:uuid[]}`; 1–100 distinct nonempty IDs, within shared body limit.
- Response 200: `{attemptId,operations:[{operationId,found:boolean,operationType:string|null,acceptedRevision:integer|null,processedAt:timestamp|null}],serverNow}`. Known Submit returns operationType Submit and null acceptedRevision; get authoritative receipt through recovery/submit retry. Unknown IDs have null outcome fields.
- Errors: 400/401/403/404/413/503. Unknown operation is not an HTTP failure.
- Idempotency: read-only; later request may find an operation previously in flight. `found:false` is not proof a network request cannot still commit; pause draining, resolve the original ID through retry under the answer lock.
- Transaction: one owner-scoped consistent read; no new lifecycle transition or retry record needed for this status query.

```json
{"operationIds":["80000000-0000-4000-8000-000000000001"]}
```

```json
{"success":true,"message":"Operation status retrieved","data":{"attemptId":"40000000-0000-4000-8000-000000000001","operations":[{"operationId":"80000000-0000-4000-8000-000000000001","found":true,"operationType":"SaveAnswer","acceptedRevision":1,"processedAt":"2026-10-30T02:01:00Z"}],"serverNow":"2026-10-30T02:02:00Z"},"errors":null}
```

## Contract precedence

This file refines the architecture draft with exact versioned routes, shared schemas, submit outcome persistence and limits. Final state/deadline rules in [05](05-state-machine-and-sequences.md) apply to every endpoint. Database constraints in [03](03-database-design.md) and test cases in [08](08-test-strategy.md) are required together; endpoint preflight validation alone does not enforce concurrency.
