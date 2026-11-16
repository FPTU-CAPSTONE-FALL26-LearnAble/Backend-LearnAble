# Failure recovery and edge cases

All expected behavior and tests below are **Proposed design decision** implementing the user's **Explicit requirement** to analyze these scenarios. Existing behavior is labelled where relevant. None of these tests has been executed for this specification.

| # | Failure / edge case | Expected behavior | Required coverage |
| --- | --- | --- | --- |
| 1 | Lecturer opens twice | Return original metadata/paper; no new attempt, timer reset or audit. Different requested paper conflicts. Existing opening already preserves metadata. | API repeated/concurrent opening; PostgreSQL assert one audit. |
| 2 | Two starts concurrently | Unique enrollment and coordinated transaction produce one attempt; loser reloads exact winner snapshot/deadline. | Two independent DB contexts; assert one complete paper/attempt, no orphan rows. |
| 3 | Student refreshes | Authenticate and recover existing attempt before draining queue; maintain original deadline/order and accepted revisions. | Browser reload/client test plus API recovery after entry cutoff. |
| 4 | Internet disconnected | Durable local drafts/outbox continue; accessible offline state; timer continues. No claim of server save. | Simulated transport failures/backoff, reconnect and IDB state assertions. |
| 5 | BSOD / app crash | Recover transactions that completed locally; drafts not yet committed may be lost and cannot be guaranteed. Fetch server before replay. | Kill Electron after IDB completion and during in-flight save/submit; restart with same profile. |
| 6 | Backend restarts | Persisted attempt/timing survive; unfinished transactions roll back; unknown committed requests retried with same IDs. Worker catches up. | Restart process before/after commit with real PostgreSQL; response-loss injection. |
| 7 | Retry saved answer | Same ID/body returns original accepted revision/time, including after submission. No extra answer revision/audit. | API + relational retry before/after deadline and terminal state. |
| 8 | Older revisions arrive late | Distinct stale ID conflicts; original accepted ID acknowledges original result, never replaces newer answer. Future dependent revision also conflicts until prerequisite resolved. | Ordered barriers deliver operations in reverse order; verify final answer and revision. |
| 9 | Submit while save in flight | Same attempt lock serializes; save before finalization is included, otherwise rejected unless already accepted. Optional final batch atomic. | Concurrent save/submit on separate contexts; inspect receipt manifest matches committed answers. |
| 10 | Submit twice | One receipt/state transition; known identical ID returns stored outcome; known ID with changed body conflicts; new submit ID returns original receipt. | Duplicate same/new submit IDs, parallel requests, one terminal audit. |
| 11 | Submit response lost | Recover terminal receipt or retry original submit ID/body. Do not reopen or invent another receipt. | Inject commit-success/socket-loss; recover original receipt/digest/time. |
| 12 | Deadline passes offline | Server finalizes accepted answers; pending local work remains explicitly not included. No client-clock grace. | Advance authoritative clock with disconnected client; inspect pending data and Deadline receipt. |
| 13 | Reconnect after auto-submit | Read-only original paper/status/receipt; acknowledge previously accepted IDs; do not replay new writes. | Worker finalization + rehydrate outbox; explicit NotApplied results on submit. |
| 14 | Two devices | Same attempt identity; competing baseRevision cannot both win. Preserve conflicting local draft; explicit resolution while timely. | Parallel same-question writes; independent questions; two submit clients. |
| 15 | Question bank modified | Attempt uses copied frozen authored content and persisted ordering. Bank text/options/key edits do not change paper; referenced assets retained. | Mutate source question/authoring content after start; recover identical student content and ordering. |
| 16 | Multiple expiry workers | Row locks/SKIP LOCKED and terminal check yield one receipt/audit per attempt. Crashed worker's uncommitted locks release. | Multiple processes/contexts, crash/retry, bounded batches and starvation checks. |
| 17 | Client/server clocks differ | Server deadline controls; display calibrated from server time/monotonic elapsed. Forged local timestamp never authorizes writes. | Clock skew/sleep/wake/network latency; exact deadline and lock wait past cutoff. |
| 18 | Modify another student's attempt | Owner/tenant lookup returns 404; wrong role 403; no answer mutation or sensitive detail. | All attempt/read/save/submit/status routes with same-tenant and cross-tenant attackers. |

Additional required cases: IDB quota/abort/corruption; same local key across accounts; acknowledgement A after draft B; token expiry while offline; mixed invalid final batch; oversized essay; unknown operation-status ID while original request still in flight; malformed frozen snapshot; S3 playback link expiry; DB deadlock/serialization failure; missing worker tenant context; cancellation vs submit; final validation crossing deadline; paper deletion blocked by lifecycle references.

Recovery does not mean accepting all local data. Client persists both pending draft and operation outcome; known accepted operations are synchronized, conflicts retained, terminal-new operations marked not included. Unknown request outcome is resolved by exact retry/status lookup, not by changing operation identity. Network online events are hints; actual API success establishes reachability.

## Deadline and late work policy

**Explicit requirement:** do not silently accept or discard late offline answers. **Proposed design decision:** reject new late writes with explicit code, retain unsynchronized drafts locally, display accepted server receipt, and do not call retained late work submitted. No dispute-upload endpoint is introduced without policy. **Unresolved question:** grace duration, evidence/authority for exceptions, secure retention/export and whether later accepted disputes require a new auditable receipt version. This must be decided before any exception workflow exists.

## Operational recovery runbook

**Proposed design decision:** on worker outage, alert on oldest due Active age/count, restore worker and process durable batches. Request paths still prevent late writes. On DB outage, stop claiming server acknowledgement; client retains pending operations; reconcile exact IDs after restoration. Never bulk-reset deadlines or create new attempts as an incident workaround. Schedule correction or exceptional accommodation must be an explicit auditable policy change, not a clock reset on reconnect.

**Proposed design decision:** alert on partial snapshot/integrity failures; fail safe and preserve evidence. Retry deadlock/serialization failures with fresh transaction/context and bounded backoff; do not retry permanent validation failures forever. Protect answer content in diagnostics. Run incident database queries only against an explicitly authorized environment; the Phase 1 verification used no live database.
