# Architecture design

Status: Phase 1 draft; no production changes. Inspected 2026-10-30.

Decision categories: **Existing implementation** means verified repository behavior, not deployed behavior. **Explicit requirement** means stated by the user, not independently verified against missing diagrams/SRS. **Proposed design decision** means an implementation choice requiring specification approval. **Unresolved question** means a policy or evidence gap, not an approved default.

Classification scope: source evidence and existing-behavior tables are Existing implementation; user invariants and FFCB scope are Explicit requirement; all new schemas, protocols, algorithms and implementation recommendations are Proposed design decision; missing materials, policy alternatives and unknown targets are Unresolved question. These labels apply to inherited paragraphs, tables and diagrams unless individually overridden.
## 4. Attempt state machine and invariants

Persist `Active`, `Submitted`, `Cancelled`. Present `Expired` when stored Active has `now >= DeadlineAt` until server finalization commits. All reads/mutations must treat that condition as non-writable irrespective of worker delay. Auto-submission is a submission reason, not another state.

```mermaid
stateDiagram-v2
    [*] --> Active: eligible student start commits
    Active --> Active: save or recover before deadline
    Active --> Submitted: student submit
    Active --> Submitted: deadline / reason Deadline
    Active --> Cancelled: authorized cancellation
    Submitted --> [*]
    Cancelled --> [*]
```

Forbidden: Submitted/Cancelled → Active; answer changes after either terminal state or deadline; resume creating another attempt; start retry recalculating timing or ordering. Disconnect is not a lifecycle transition and never pauses time. Lecturer opening does not mean student submission or check-out.

Enforce one attempt with a unique enrollment key; one answer per attempt/snapshot question; one operation per attempt/operation ID; one receipt per attempt. Never rely on preflight existence queries alone. A failed transaction creates no partial paper/attempt/answer/receipt. Return success only after commit; unknown commit outcomes are resolved by retry lookup.

State transitions belong to the service; repositories provide scoped queries, locking and atomic persistence. Every answer write, submit, expiry and cancellation locks the same attempt row. Reads use a consistent transaction snapshot for status + answers + receipt. Repeated open uses existing schedule transaction and preserves its original timestamps.

Lock ordering: operations needing room/schedule coordination first acquire the existing scheduling lock, then enrollment/paper coordination as needed, then attempt row. Answer-only saves and worker finalization lock only attempt rows and never later acquire scheduling locks. Starts must participate in the existing lock used by undo-check-in. Schedule/enrollment/paper edits that could invalidate active attempts must be forbidden or coordinated in this order, including cancellation. Do not take a schedule-wide/table lock for every autosave. PostgreSQL concurrency tests must verify actual lock interactions.

## 5. FFCB-110: open and start

Preserve existing lecturer route (`LecturerExamSchedulesController`, `POST {scheduleId}/open`) and its Chief authorization. Add a compatible paper-selection mechanism: proposed optional `examPaperId` on first open, required if no paper has previously been pinned. Repeated opens must use the original paper; conflicting paper ID returns 409. Existing clients without a paper selection need a documented contract migration, not an arbitrary “first published paper” fallback.

In the existing opening transaction: authorize assigned active Chief/tenant, validate Published schedule/shift/room/window, validate registered roster and same-subject published paper, verify accommodation feasibility, pin paper and opening metadata, audit, commit. Do not require every assigned student to be checked in unless diagrams/policy confirm that rule; each student must be checked in to start. Opening response remains room metadata and selected paper identity, not all students' papers or answers. Opened schedule/paper association must remain immutable for attempts.

Proposed student `POST /api/v1/me/exam-schedules/{scheduleId}/attempt` (no student ID, deadline, seed or answers in request):

1. Authenticate Student; derive user/university from validated claims.
2. Begin repository transaction participating in scheduling coordination. Locate own enrollment. If an attempt exists, return that same attempt/status/receipt without a new-entry cutoff or deadline reset; return 404 for another student's enrollment.
3. For creation only, require Registered enrollment, active studying student, Open schedule with valid original metadata, planned active room/shift, Present sheet with check-in metadata, valid available seat and server time within entry window and shift. Reuse existing checks without trusting `CanStart` from a previous request.
4. Validate pinned published paper belongs to exam subject and frozen content/audio is usable; evaluate existing camera/consent policy using server-owned configuration and established contracts. A client camera claim alone cannot prove compliance; the precise enforcement point must be reconciled with camera feature requirements.
5. Capture server start, duration, extra time, shift limit and policy version. Proposed `candidate = StartedAt + DurationMinutes + ExtraTimeMinutes`, `DeadlineAt = min(candidate, ShiftEndsAt)`. If shift truncation violates approved accommodation/full-duration policy, reject with `TIMING_CONFIGURATION_CONFLICT`; never hide the truncation. If shortened late-start duration is permitted, expose effective duration explicitly. Eligibility windows are start-inclusive/end-exclusive.
6. Generate shuffle once, respecting `ShuffleQuestions` and `ShuffleOptions`; otherwise use authored display order. Persist actual question sequence and each option-ID sequence, plus immutable question content, alongside attempt in one transaction. Return after commit.

Persisted snapshots beat seed-only recovery: seed replay also depends on algorithm version, input order, paper immutability and option inventory. A seed may be stored privately for diagnostics, but persisted order is authoritative. Do not return a predictable seed. Reuse existing frozen authored content/audio; do not copy S3 assets during every start. Pin or retain assets for the attempt lifetime; paper editing/deletion must not remove referenced assets. Return short-lived authorized playback links, not private bucket/key metadata; link refresh does not alter content or order.

Start response `ApiResponse<AttemptSessionResponse>`:

```json
{
  "attemptId": "uuid",
  "enrollmentId": "uuid",
  "examScheduleId": "uuid",
  "examPaperId": "uuid",
  "paperVersion": 1,
  "status": "Active",
  "startedAt": "UTC ISO-8601",
  "deadlineAt": "UTC ISO-8601",
  "serverNow": "UTC ISO-8601",
  "remainingSeconds": 1200,
  "durationMinutes": 60,
  "extraTimeMinutes": 15,
  "snapshotVersion": 1,
  "questions": [],
  "answers": [],
  "receipt": null
}
```

Example timing numbers above illustrate shape only. Question DTO allowlist: attempt question ID, source question ID if needed, question type, display position, text, accessible hint, allowed max words, student-safe option IDs/text/labels and authorized audio URL/expiry. Exclude `IsCorrect`, reference answer, grading criteria, correctness-bearing nested snapshots and private storage paths. Do not reuse authoring/preview models. Responses use no-store caching.

201 + Location for new attempt; 200 for existing attempt. Missing/invalid authentication 401; explicit role/assignment violation 403; owner/tenant-inaccessible resource 404; malformed IDs/payload 400; invalid lifecycle/window/attendance/paper/timing 409. Return stable safe error codes inside the existing error contract. Integration/storage unavailability 503; no internal exception text.

## 6. FFCB-113: answer synchronization and submission

### Save contract

Proposed `PUT /api/v1/exam-attempts/{attemptId}/answers/{attemptQuestionId}`:

```json
{
  "operationId": "uuid",
  "baseRevision": 4,
  "revision": 5,
  "answer": { "kind": "Multiple", "selectedOptionIds": ["uuid", "uuid"] }
}
```

Initial base revision is 0. Require `revision = baseRevision + 1`; use 64-bit integers with safe JSON/client bounds specified before implementation. `QuestionId` in client integration must refer to the question in this attempt snapshot, not a question-bank ID alone. An optional diagnostic client edit time is never authoritative. Canonicalize selected option sets before hashing; essay text is preserved as entered and no executable HTML is rendered.

| Type | Payload | Validation |
| --- | --- | --- |
| Single | `kind: Single`, `selectedOptionIds` empty or one snapshot option ID | At most one; no duplicates or IDs from another question. Empty clears. |
| Multiple | `kind: Multiple`, `selectedOptionIds` array | Distinct subset of this snapshot's options. Empty clears. |
| Essay | `kind: Essay`, `text` string | No option fields; explicit empty string clears. Enforce agreed body/text limits and snapshot MaxWords with a shared specified word-count rule. |

Reject unknown/mixed payload fields, wrong type, malformed IDs and over-limit bodies (400/413); invalid option membership 400; ownership/tenant mismatch 404. Do not validate against a mutable question bank. Unanswered questions are allowed at submission unless a requirement explicitly says otherwise.

Single-save transaction algorithm:

1. Authenticate and locate owner-scoped attempt; lock its row.
2. Lookup `(AttemptId, OperationId)` before lifecycle/deadline checks so a successful retry can still be acknowledged after submission/expiry. Compare canonical request hash including route identity, type, payload and revisions. Same ID/different request → 409 `OPERATION_ID_REUSED`.
3. Capture current authoritative time after lock acquisition. If Active but deadline reached, finalize already stored answers with Deadline reason and commit; reject this new answer with 409 `DEADLINE_REACHED` and terminal status/receipt. Do not throw in a way that rolls back the finalization. Submitted/Cancelled otherwise returns 409 `ATTEMPT_FINALIZED`.
4. Compare stored question revision to base revision; mismatches return 409 `ANSWER_REVISION_CONFLICT` with authoritative answer/revision (only to owner). Greater revision never blindly wins. This detects out-of-order messages and concurrent devices. A stale request with a different operation ID is not an idempotent retry.
5. Insert/update answer to next revision and server save time; insert successful operation acknowledgement in the same transaction; commit. Return 200 with operation ID, attempt/question IDs, accepted revision, serverSavedAt, current serverNow/deadline/status.

The stored acknowledgement is immutable; fresh serverNow/status may accompany it without changing accepted revision/time. Serialize operations per question in the client. A dependent revision arriving first is a conflict, retried after its prerequisite; do not invent missing revisions. Retry deadlocks/serialization failures with bounded backoff and fresh DbContext/transaction; retain operation ID. Database/network failure must not be misreported as invalid answer or duplicate.

### Submit contract and atomicity

Proposed `POST /api/v1/exam-attempts/{attemptId}/submit`, body `{operationId, finalAnswers: [...]}`. Each optional final answer uses the save contract; at most one new final operation per question in a batch. Client first waits for local writes and drains preceding operations; then sends remaining final edits as this bounded atomic batch. A client timestamp or “all saved” flag is not sufficient.

Under the same attempt lock: verify ownership and submit operation identity; if already Submitted, return original receipt (200), regardless of a new submit ID, without applying new final answers. Reused known operation ID with changed body remains 409. Cancelled conflicts. If deadline reached, finalize existing accepted answers only; return Deadline receipt and explicit per-final-operation `notApplied: DeadlineReached` information. Preserve original receipt on retries; rejected late operations do not become accepted answers.

Before deadline, validate every final answer and base revision, deduplicate already accepted operations, and check all remaining changes before applying any. A conflict rolls back the entire submit batch and leaves Active, unless time has since reached deadline. Apply eligible final answers, persist their operation acknowledgements, transition to Submitted/Student, generate immutable receipt, audit and commit together. Concurrent saves either commit before submit or see finalized state after it; no answer update may race past finalization. A “flush then submit” pair without a shared final transaction is insufficient.

Receipt fields: receipt ID, attempt ID, terminal status, reason (`Student` or `Deadline`), effective `submittedAt`, `finalizedAt`, original deadline, accepted answer revision manifest and canonical answer digest/algorithm version. It confirms persistence/finality, not a grade. Deadline submittedAt equals deadline; finalizedAt records actual worker/request finalization time. Store the receipt itself so retries return identical receipt data. Repeated submit is not another audit event or grading trigger.

### Server expiry

Add one hosted worker within the existing projects; use fresh DI scope/DbContext per bounded batch. Query indexed Active attempts due at authoritative time. Acquire row locks using `FOR UPDATE SKIP LOCKED`, then recheck state/deadline and call the same service finalization logic. Each attempt's state/receipt/audit commits atomically. Multiple instances can scan safely; a crashed transaction releases locks and the next scan recovers from durable Active state. No in-memory timers are the source of truth.

Deadline enforcement also runs on saves, submit and resume, so worker outage cannot extend editing. Poll interval is an operational setting, not extra exam time. Use one authoritative clock policy across instances; proposed production deadline comparisons use DB `clock_timestamp()` after lock acquisition (not transaction-start `now()`), with TimeProvider for service tests. Server response times must use the same policy; monitor clock skew if application time is retained elsewhere.

Use a narrowly scoped internal worker tenant context or explicit privileged repository operation; background processing cannot depend on absent HTTP claims. Enumerate/process universities safely and retain tenant checks in every query. Do not grant public requests query-filter bypass. Existing `AuditLog.ActorId` requires a real AppUser FK: automated audits need an explicit nullable actor/system-origin extension or an approved durable system account, not Guid.Empty or a fabricated student actor. Proposed nullable actor change is in section 8.

No grading or external event is necessary to finalize this scope. If later integration requires notifications/grading side effects, add a transactional outbox then; do not invoke external services inside the database transaction.

## 7. FFCB-116: local-first persistence and recovery

Continue IndexedDB in the Electron renderer with upgraded schema. SQLite would require a main-process persistence service, IPC/security design, native packaging and migration without a demonstrated requirement. localStorage is already used for tokens/preferences but is not the proposed answer outbox. IndexedDB is not encrypted secure storage; define shared-machine retention and OS access requirements explicitly. If encryption at rest is required, evaluate Electron main-process encrypted storage/key handling before release. This document does not assert that current persistence is encrypted or immune to disk failure.

Client responsibilities:

1. Scope records by university/user/attempt and snapshot version. Transactionally store current typed answer, local edit sequence, acknowledged server revision and immutable pending operation. Await transaction completion before announcing “saved on this device.” Quota/abort/unavailable DB is an explicit accessible persistence error, not success.
2. Keep local edit sequence separate from server answer revision. Serialize requests per question; once an operation is sent, keep its ID/body immutable until resolved. Later edits remain queued behind it. Assign the next server revision from last acknowledged revision, not the local wall clock. Unsent edits may be coalesced without losing the latest durable draft.
3. Acknowledgement updates only the matching outbox operation. Conditionally mark the current draft synchronized only if its local edit sequence still matches that acknowledged edit. Never overwrite a newer draft with the payload of an older response.
4. Retry transient failures with bounded exponential backoff/jitter, preserving IDs. Refresh authentication through existing auth flows. Pause on 401 until reauthentication; resolve 409 by authoritative recovery; 400/403/404/413 are actionable errors, not infinite retries. Keep failed local data until explicitly resolved.
5. Distinguish locally saved, syncing, server saved, offline, conflict and finalized in visible and screen-reader messages. Preserve keyboard focus/navigation on recovery, and avoid repeated announcements on each poll.
6. Calibrate timer against serverNow with request latency uncertainty and monotonic elapsed time. Recalibrate on resume; zero display blocks editing but only server finalization establishes submission. Offline time continues.
7. Submit UI must wait for local transactions and queued acknowledgements or use finalAnswers. Preserve the submit operation and receipt across process crash. On uncertain submit outcome, recover/retry rather than reopen editing.

Backend responsibilities: authenticated ownership, immutable paper/order, persisted answers/revisions, deadline enforcement, explicit operation outcomes and stable receipt. Connectivity indicators, local storage and unsent work cannot be implemented by a backend endpoint alone.

Proposed recovery routes:

- `GET /api/v1/me/exam-schedules/{scheduleId}/attempt`: locate existing owner attempt, never create. No attempt → 404 `ATTEMPT_NOT_STARTED`.
- `GET /api/v1/exam-attempts/{attemptId}`: owner resume/status/paper/answers/receipt in one consistent view; same session response as start, original deadline and current server time. Finalize due attempts as needed before returning. Do not gate historical terminal reads by current entry window, room availability or check-out attendance.

Recovery sequence: authenticate → fetch server session → validate local account/attempt/snapshot association → merge server acknowledged answers with local pending drafts → resolve uncertain operation acknowledgements → replay eligible operations → update accessible synchronization state. Add a bounded owner-only operation-status lookup if exact pending-ID acknowledgement cannot be inferred from resume; proposed `POST /api/v1/exam-attempts/{attemptId}/operations/status` accepts operation IDs and returns stored acknowledgements, never executes edits.

| Recovery condition | Required result |
| --- | --- |
| Same server revision and pending unsent edit | Submit next operation while Active and before deadline. |
| Sent operation committed but response lost | Query/retry original ID/body; return original acknowledgement even after finalization. |
| Server advanced by another client | Preserve local draft, show conflict; never automatically relabel stale work with a new revision. After explicit resolution, create new operation based on current revision if still writable. |
| Terminal/expired | Show original paper/status/receipt as permitted, stop replay of new edits; distinguish already accepted operation retries from rejected new work. |
| Local paper/account mismatch | Quarantine unrelated records; never merge into another student's attempt. |
| Crash/restart | Rehydrate persisted outbox and query server before draining; current queue's automatic init drain must change. |
| Local storage missing | Recover acknowledged server work; clearly state that unsynchronized local work cannot be reconstructed by server. |

Late offline policy is explicitly unresolved. Proposed baseline rejects new writes at/after deadline with `DEADLINE_REACHED`, preserves pending drafts locally as “not included in submitted answers,” and offers an invigilator escalation path only once that policy exists. Do not label these answers synchronized, silently discard them, or let forged client times extend the exam. A grace period changes the finalization model and cannot be bolted on after immutable receipts without defining effective cutoff, dispute storage, authorization and audit. No grace period is implemented or assumed here.



## Concurrency strategy

**Explicit requirement:** concurrent start, save, submit, reconnect and expiry must not create duplicate attempts, lose accepted updates, reset timing or produce inconsistent terminal state. **Existing implementation:** room/scheduling writes use a transaction-scoped `SHARE ROW EXCLUSIVE` lock on `exam_schedule`; existing authoring entities use PostgreSQL xmin, and repository commit handling recognizes serialization/deadlock failures. No persisted attempt concurrency mechanism exists yet.

All strategies and guarantees below are **Proposed design decision**, subject to Phase 1 approval. They apply across backend instances; no process-local mutex, browser coordination lock or cache is the source of truth.

### Isolation, lock scope and ordering

| Operation | Isolation / lock | Coordination rule |
| --- | --- | --- |
| First/repeated lecturer open | Existing ReadCommitted scheduling transaction/table lock | Authorize and pin paper/open metadata once. Repeated open reads original values under the same coordination. |
| First/repeated student start | ReadCommitted plus existing scheduling coordination; unique enrollment key | Read attendance/eligibility and create full snapshot atomically; serialize against undo-check-in and protected schedule/paper mutations. |
| Answer save / submit / cancellation | ReadCommitted, owner-scoped attempt row `FOR UPDATE` | Every writer locks the same attempt before reading mutable state/revisions or staging effects; lock held until commit/rollback. |
| Expiry worker | ReadCommitted, due attempt row locks with `FOR UPDATE SKIP LOCKED` | Bound each batch/transaction; recheck state and deadline after locking. Never skip locked rows in an interactive answer/submit request and pretend they do not exist. |
| Recovery session read | Finalize due attempt in a write transaction if needed; then a fresh read-only RepeatableRead transaction for all session queries | Paper, answers, status and receipt share one MVCC view. Do not assemble a session using unrelated ReadCommitted queries that can straddle submission. |
| Operation-status lookup | One owner-scoped statement or read-only RepeatableRead for multiple statements | A not-found result is a point-in-time observation, not cancellation of an in-flight request. |

Global order when locks are combined: existing scheduling lock → required enrollment/paper coordination → attempt rows ordered by attempt ID. An answer/submit/worker path taking only an attempt lock must never subsequently request the scheduling lock. A workflow changing schedule/enrollment eligibility must first take scheduling coordination and then lock affected attempts in stable order before cancelling or otherwise changing their lifecycle. No external HTTP, S3 copying, client interaction or unbounded processing occurs while holding these locks.

Do not use the schedule-wide/table lock on autosave. It would serialize unrelated students and rooms. Keep the existing lock for compatible low-frequency start/open/attendance coordination initially; measure start bursts before considering a separate, explicitly reviewed lock-granularity change. Multiple questions within one attempt intentionally serialize to make finalization straightforward; unrelated attempts remain concurrent on autosave.

### Persistence and public revisions

The unconditional unique `exam_attempt.enrollment_id` is the final defense against duplicate creation. Snapshot, answer and operation composite keys enforce one row per scoped identity. Preflight queries improve messages but cannot replace these constraints. After an insert collision, rollback the failed transaction before loading the winner in a fresh transaction/context; never continue a PostgreSQL transaction left aborted by a constraint error.

Use explicit 64-bit per-question revision as the client concurrency token. Under the attempt lock, require `storedRevision == baseRevision` and `revision == baseRevision + 1`; missing answer means revision 0. Different devices using the same base cannot both advance the answer. A newer-looking client revision is not permission to overwrite; timestamps never resolve conflicts. Update the answer with an expected-revision predicate or EF concurrency token as defense against accidental unlocked write paths; an unexpected zero-row update rolls back all effects and becomes an explicit conflict.

Keep xmin for existing authoring and proposed attempt EF concurrency checks, not as a durable answer revision. Read/lock a fresh entity before mutation so stale tracked state does not bypass the locked read. State changes, accepted answer revisions and operation outcomes must use the same scoped transaction/DbContext; never execute parallel EF operations on that context. Direct bulk updates or maintenance scripts that bypass the lifecycle checks are outside the supported application write path.

### Idempotency and atomic boundaries

1. After owner verification and locking, lookup `(attemptId, operationId)` before rejecting based on current deadline/state. Identical canonical request returns the original accepted result; a changed request under that ID returns OPERATION_ID_REUSED. The request hash includes operation type, route/question, revision and payload.
2. A new save commits answer + acknowledgement together. A failed transaction leaves neither; a lost HTTP acknowledgement leaves both recoverable through exact retry. A stale request with a different ID is a revision conflict, not a successful retry.
3. Submit validates all final operations before applying any. Final answers, their operation records, terminal state, immutable receipt, terminal audit and submit outcome commit together. An already-Submitted retry can record a new Submit outcome, but cannot change answers/receipt or emit another transition audit.
4. Expiry uses the same finalization routine and attempt lock. Effective Submitted/Deadline state prevents later writes even if another instance's queue still contains the attempt. A delayed worker never extends the writable period.
5. Client IndexedDB acknowledges only the matching operation/edit sequence in a local transaction. Response A cannot overwrite durable draft B created while A was in flight. One outstanding operation per question is sent at a time; later drafts remain queued.

### Deadline ordering and race outcomes

Use authoritative DB `clock_timestamp()` after the lock and again at the final mutation decision, not transaction-start `now()` or client time. Acceptance linearizes at the final locked time/revision check before persistence; return success only after commit. A request that waited past cutoff is late even if it arrived earlier. A write accepted before cutoff may complete its commit afterwards; the receipt includes it if it precedes finalization in lock order.

If submit validation crosses the deadline, apply none of its new final operations. Prefer validation before staging any writes, then finalize Deadline inside the still-held attempt transaction using only previously committed answers. If implementation has already flushed tentative writes, rollback that transaction and discard its tracked context; acquire the attempt lock again in a fresh transaction, reload all state and recheck terminal outcome before finalizing. Locks do not survive rollback. Another request may finalize in that interval; return its original receipt rather than assuming uninterrupted ownership. No externally visible Submitted state precedes its answer/receipt commit.

| Race | Required observable result |
| --- | --- |
| Two starts | One attempt; both receive winner's identity/order/deadline. |
| Undo check-in versus start | Shared scheduling coordination permits only a valid serialized outcome; undo cannot erase check-in after start. |
| Same-question saves from two devices | One matching-base update; loser gets conflict with authoritative recovery path. |
| Save versus manual submit | Save winning lock can be included; save after terminal commit cannot change answer. Exact accepted retry still acknowledges. |
| Manual submit versus expiry | First eligible finalization under lock creates receipt; all later finalizations return it without replacement. |
| Two expiry workers | Locked rows skipped by other worker; after commit rows are no longer Active, after rollback they remain retryable. |
| Recover versus concurrent save/submit | Response is one coherent snapshot, possibly older than a concurrent later commit; subsequent write revision/state checks still protect correctness. |

### Retry, timeout and unknown outcome handling

Retry only understood transient serialization (`40001`) or deadlock (`40P01`) failures with a new transaction/context and bounded exponential backoff/jitter. Apply handling to failures during query/SaveChanges as well as Commit; the existing commit wrapper alone is insufficient. Proposed initial retry budget: at most 3 total attempts within the request budget; tune using load evidence. On budget exhaustion return safe 503, preserving operation ID and local pending work. Do not translate every unique/database error to successful duplicate.

A lock timeout/DB disconnection produces no claimed success. A network or Commit exception can leave outcome unknown: resolve by reloading the natural attempt key or exact operation ID in a fresh context, or let the client retry that same identity. Request cancellation must dispose/rollback an uncommitted transaction; cancellation after commit cannot undo it. Never generate a new operation ID merely because a response was lost. Retain operation records for the approved retry window; cleanup must not invalidate promised acknowledgements.

**Unresolved question:** production request/lock timeout budgets, peak load, operation retention and cancellation policy require approval/tuning. The proposed timeout/retry behavior must meet the provisional 2-second save and 60-second recovery budgets without claiming either target is verified SRS behavior.

Verification: independent PostgreSQL contexts with deterministic barriers for every race above; restart and commit-response-loss fault injection; exact-deadline/lock-wait tests; multi-instance worker test; and client acknowledgement-A/edit-B regression. InMemory tests cannot establish these lock/transaction guarantees. See [08-test-strategy.md](08-test-strategy.md).

## Specification refinements and precedence

**Proposed design decision:** this architecture establishes the workflow; the exact API schema, proposed limits, persistent per-request submit outcomes and retry semantics are refined in [04-api-specification.md](04-api-specification.md). The final locked time-check/linearization policy and cutoff-crossing batch handling are refined in [05-state-machine-and-sequences.md](05-state-machine-and-sequences.md). Database foreign keys, index strategy and delete/update behavior are detailed in [03-database-design.md](03-database-design.md). Use these refinements together rather than implementing the earlier illustrative architecture JSON in isolation.

**Explicit requirement:** Phase 2 must not begin before specification approval. **Unresolved question:** timing origin, accommodation shift boundaries, late offline policy, retakes and cancellation remain approval decisions; a technical proposal is not business authorization.
