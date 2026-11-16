# Requirement analysis

Status: Phase 1 draft; no production changes. Inspected 2026-10-30.

Decision categories: **Existing implementation** means verified repository behavior, not deployed behavior. **Explicit requirement** means stated by the user, not independently verified against missing diagrams/SRS. **Proposed design decision** means an implementation choice requiring specification approval. **Unresolved question** means a policy or evidence gap, not an approved default.

Classification scope: source evidence and existing-behavior tables are Existing implementation; user invariants and FFCB scope are Explicit requirement; all new schemas, protocols, algorithms and implementation recommendations are Proposed design decision; missing materials, policy alternatives and unknown targets are Unresolved question. These labels apply to inherited paragraphs, tables and diagrams unless individually overridden.
## Deliverable map

The eight files in this directory are the current specification. [Architecture](02-architecture-design.md), [database](03-database-design.md), [API](04-api-specification.md), [state/sequences](05-state-machine-and-sequences.md), [failure recovery](06-failure-recovery-and-edge-cases.md), [implementation plan](07-implementation-plan.md), and [test strategy](08-test-strategy.md) refine the earlier consolidated draft.

## Non-functional requirements and target verification

**Explicit requirement:** address the following NFRs and verify the reported “save within 2 seconds while connected” and “recover within 60 seconds” targets. **Unresolved question:** neither the drawio source nor authoritative SRS/FRS is available in the searched directories; these timings are user-reported reference targets, not verified SRS clauses. Frontend queue comments mention FR-06/RULE-03/NFR-08/NFR-09, but comments do not establish an authoritative performance requirement. No measurements have been made.

**Proposed design decision:** use the provisional acceptance measurements below for specification review. Every numeric percentile, workload and latency threshold here is proposed, not existing behavior or an approved SRS value.

| Area | Proposed measurable acceptance / design | Evidence or unresolved decision |
| --- | --- | --- |
| Security/authorization | Every attempt route enforces active JWT, role, owner and university; automated negative cases cover all endpoints; zero unauthorized modifications/disclosures in acceptance suite. | Existing JWT/tenant infrastructure; new route guarantees must be tested. TLS deployment/configuration is unverified. |
| Answer confidentiality | Zero grading keys/reference answers/raw snapshots/tokens/essay text in student responses or logs; allowlist response and log-capture tests. Private audio uses authorized expiring URLs. | Local IndexedDB is not encrypted; approved encryption/OS threat model and retention remain unresolved. |
| Auditability | Exactly one start and terminal transition audit per attempt; every receipt reproducible from stored accepted state; actor/system attribution and reason/time retained. | Retention duration and privileged audit access unresolved. No essay text in audit. |
| Accessibility | All start/save/offline/conflict/recovery/submit flows operable by keyboard/NVDA; focus preserved on reconciliation; distinguish local versus server save; test every state transition with no repetitive announcement loop. | Applicable formal accessibility conformance level not supplied; do not claim certification. |
| Data consistency | Zero duplicate enrollment attempts, lost accepted updates or terminal answer mutations in relational concurrency/fault suite. All acknowledged answer/receipt writes durable after process restart. | Database storage/backup durability must be validated operationally; catastrophic loss excluded from process-restart claim. |
| Connected save | Provisional p95 <= 2 s, p99 <= 5 s from answer edit event through durable local transaction and server commit acknowledgement, with no offline/retry pause; include debounce. | User-reported 2 s target unverified. Percentile versus absolute maximum needs authoritative decision. |
| Recovery | Provisional p95 <= 60 s from authenticated client restart/reconnect with healthy network to original paper/timing/status visible and eligible pending operations resolved; conflicts displayed explicitly count as resolved detection, not auto-merged acceptance. | User-reported 60 s target unverified. Authentication delay, large backlog and offline exclusions must be agreed. |
| API latency | Provisional save server p95 <= 500 ms; start/recovery/submit p95 <= 1 s, excluding client transit but including DB wait/commit; include audio-link generation. | Server budgets allocate room within end-to-end targets; not measured. |
| Database performance | Indexed due scans/retry lookup; no table-level schedule lock on autosave; bounded worker batches; examine plans/lock waits at stated workload. | Existing scheduling table lock is retained for low-frequency coordinated operations, a potential start bottleneck to measure. |
| Observability | Counters/histograms for save/submit/resume success/failure/conflict, latency, duplicate operations, worker backlog and oldest due age. Alert provisionally when oldest due age > 30 s for 2 min, or 5xx > 1% for 5 min. | Existing unrelated monitoring edits preserved; new lifecycle instrumentation is proposed. No content or high-cardinality student/attempt IDs in metric labels. |
| Reliability | Provisional worker polling <= 5 s, finalization lag p95 <= 10 s under healthy DB and agreed load; API deadline rejection effective even with worker stopped. No loss of acknowledged effects on single-process restart. | Availability SLO/RPO/RTO for infrastructure or DB disaster not provided. Do not invent a contractual 99.9% or backup guarantee. |
| Scalability | Provisional load profile: 500 concurrent attempts, one save per active student every 2 s (250 saves/s), 500 recovery requests over 60 s, two API/worker instances; zero invariant violations and latency goals above. | Enrollment peaks, hardware, paper/essay distributions and bandwidth need confirmation. No claim current deployment meets this. |

**Proposed design decision:** log structured correlation IDs, safe operation type/result, duration and terminal reason; allow access-controlled trace identifiers for investigation but never content/tokens. Record server clock drift, lock waits, deadlock retries, IDB failures and replay lag. Metrics must distinguish locally saved from server accepted and count permanent rejections separately from transient failures. Monitor per-instance worker health without relying on instance-local timers for correctness.

**Unresolved question:** confirm whether the 2 s target includes local persistence/debounce and requires maximum or percentile; whether 60 s includes reauthentication and full outbox drain; maximum pending backlog, exam size, SRS accessibility/security standards, deployment capacity, backup retention/RPO/RTO and availability windows. A graceful conflict screen does not imply all unsent work was accepted. Load results must state included/excluded network conditions and actual workload.

## 1. Evidence, conflicts and missing inputs

The solution `LearnAble.BE.sln` contains API, Services, Repositories and Tests projects targeting .NET 8. Preserve API → Services → Repositories, `LearnAble.BE.*` namespaces, scoped injection, mapping extensions, FluentValidation and `ApiResponse<T>`.

The actual ORM/provider is EF Core 8.0.10 with Npgsql/PostgreSQL, not MySQL. Evidence: `src/LearnAble.Repositories/LearnAble.Repositories.csproj`, `Extensions/RepositoryServiceCollectionExtensions.cs`, PostgreSQL migrations, JSONB snapshot columns and PostgreSQL `xmin` mappings. README SQL Server instructions are also stale. This design targets the repository's PostgreSQL implementation; migrating to MySQL is a separate project. Source inspection cannot establish which provider a deployed RDS instance actually runs.

Searched the backend (including hidden non-Git paths) and sibling capstone directories for drawio, SRS and FRS filenames. `sequence-diagram-duy.drawio.xml` and named SRS/FRS documents were not found. Consequently, no diagram actors, messages, branches or policies can honestly be reported as extracted or cross-referenced. The section 2 flow matrix is derived from the request and code, and must be reconciled with all three diagrams when supplied. The continued request covers Tasks 1–9 and eight Phase 1 deliverables; implementation requires explicit subsequent approval.

Frontend source was found outside the backend root:

| Client | Observed implementation | Implication |
| --- | --- | --- |
| `../../frontend/DesktopApplication-Frontend-Learnable` | Electron 36, electron-vite, React 19, TypeScript, React Query, Zustand | This is the student examination client; native main/preload boundaries already exist. |
| Desktop `src/renderer/lib/autosave/queue.ts` | IndexedDB `learnable-exam`, `answers` store indexed by session; async puts, retry/backoff and online/offline listeners | Reuse IndexedDB through a versioned schema upgrade, rather than adding SQLite by default. |
| Desktop `src/renderer/api/exam.ts` | Assumed `/exam-sessions/start`, questions, answers and submit APIs; single `optionId`, client timestamp, `{saved:true}` response | These client contracts are not evidence that backend endpoints exist. They conflict with the necessary typed/revisioned contract below. |
| Desktop `src/renderer/features/exam/hooks/useExamTimer.ts` | Uses `endsAt - Date.now()`, calls expiry callback and makes accessible announcements | Deadline display exists, but needs server time calibration; client expiry cannot finalize server state. |
| Desktop `src/preload/index.ts` | Named IPC for exam and camera events; no answer database IPC | SQLite would add a new native persistence boundary and packaging work. |
| Web `package.json`, `src/lib/storage.ts` | Vite/React and localStorage helpers | Do not infer web exam recovery support from desktop code. |

The desktop queue contains a concrete data-loss race: `drain()` reads answer A, awaits its request, then puts A back with `synced:1`; an intervening edit B to the same key can be overwritten. It lacks revisions, operation IDs, account scoping, typed essay/multiple-choice payloads and permanent-error handling. Its comment calls IndexedDB writes synchronous, but the implementation is asynchronous. Local persistence completion must be awaited before claiming durability. No frontend changes are included here.

## 2. Existing behavior and gap analysis

| Area | Actual evidence and behavior |
| --- | --- |
| Authoring | `ExamSubject` defines duration, shuffle flags, camera rules, scoring/feedback policies and `MaxAttempts`. `ExamPaper` has version, status and `xmin` concurrency token. `ExamQuestion` has score, display order and JSONB `QuestionSnapshot`. |
| Frozen content | `ExamSnapshotService` copies question/option audio into exam storage and builds `FrozenQuestion` including correct options, reference answers and grading criteria. Existing author preview is explicitly not a student attempt. Never return that DTO directly to students. |
| Question bank | `QuestionType` is exactly `Single`, `Multiple`, `Essay`. Options have stable IDs; frozen essay metadata includes `MaxWords`. No other answer types are established. |
| Scheduling | `ExamSchedule` links exam subject and shift; has entry window, status and original opening metadata. `ExamShift` links room with UTC start/end. No schedule-to-paper selection is established. |
| Enrollment | `ExamEnrollment` links schedule/student, has registered/cancelled state and `ExtraTimeMinutes`. Unique `(ExamScheduleId, StudentId)` already exists. |
| Check-in | `StudentExamSheet` is attendance/seat data, not an attempt. Unique `EnrollmentId`; check-in/out times and actors. `ExamRoomOperationService.Attendance.cs` checks attendance, room/seat, student activity and time windows. |
| Lecturer opening | `ExamRoomOperationService.Opening.cs`: only active assigned Chief can open Published schedule within shift/entry window. Reopening Open returns original opening metadata. It creates no attempts. |
| Student entry | `ExamEntryService` checks own enrollment, active student, present attendance and seat. Existing-attempt lookup precedes new-entry cutoff. Unknown integration fails closed. Some general unavailability checks still precede attempt lookup; terminal recovery needs a dedicated owner-authorized read path. |
| Attempt integration | `IExamAttemptStatusReader` exists, but DI uses `UnavailableExamAttemptStatusReader` returning `Unknown`. There is no persisted attempt/answer/submission aggregate. Check-out requires `Submitted`; undo check-in requires `NotStarted`. |
| Authentication | `JwtService` emits user ID, role, university and superadmin claims. `Program.cs` validates issuer/audience/signature/lifetime with zero clock skew; `OnTokenValidated` calls `UserSessionValidator` to verify active account and current claims. Tenant contexts/query filters exist. New student routes still need role and resource ownership checks. |
| Transactions | `IRepositoryTransaction` and repository-managed transactions exist. Room/scheduling writes use ReadCommitted plus `LOCK TABLE exam_schedule IN SHARE ROW EXCLUSIVE MODE`; authoring uses RepeatableRead and shared scheduling coordination. `RepositoryTransaction` translates serialization/deadlock failures. A nullable transaction on InMemory is not evidence of production atomicity. |
| Background processing | No hosted expiry/background worker registration found in inspected source. |
| Tests | xUnit, Moq, EF InMemory, actual API project reference and `WebApplicationFactory` already exist. `ExamRoomOperationTests` simulates attempts using a fake reader; its full-flow name does not prove actual start/save/submit. `PostgresExamRoomOperationTests` covers room opening/check-in concurrency and simulated start coordination; other Postgres suites cover authoring, scheduling and camera rules. |
| Infrastructure | Docker and GitHub Actions exist; CI builds/tests Release. Inspection is not confirmation of deployed schema, migrations or database availability. |

| Requirement | Existing implementation | Missing functionality | Proposed changes |
| --- | --- | --- | --- |
| FFCB-110 | Chief room opening, entry checks, attendance, frozen authored papers/audio, shuffle settings and accommodations | Paper selection, attempt identity, stable per-attempt order, deadline and student-safe paper response | Pin a published paper at opening; create one attempt atomically at eligible student's start; persist ordered snapshot and timing. Replace placeholder status reader. |
| FFCB-113 | Check-out integration expects Submitted; authoring scoring policy exists | Typed answer writes, revisions, retry identity, atomic submit, receipt and server expiry | Add lifecycle service/repository, answer and operation persistence, stable receipt and restart-safe expiry worker. No grading expansion implied. |
| FFCB-116 | Desktop IndexedDB queue and deadline display; entry reader anticipates resume | Safe local revision/outbox model, authoritative recovery, reconciliation, all question types and late-answer policy | Upgrade client IndexedDB schema/protocol and backend resume API. Preserve local conflicts and late pending answers explicitly. |

Existing relationships: university → subject → exam subject → paper → exam question; exam subject → schedule → enrollment → attendance sheet; shift → room → seats; schedule → invigilator assignments. New attempt attaches to enrollment and frozen selected paper. Do not repurpose the attendance sheet or create duplicate enrollment structures.

## 3. Unified behavior and policy register

The following are proposals, not inferred approvals from unavailable diagrams:

| Decision | Proposed behavior | Unresolved alternative/impact |
| --- | --- | --- |
| Timer origin | First successful authenticated student start after Chief opens the schedule | Request wording may require all checked-in students to start at `OpenedAt`. Decide before implementation; eager creation also prevents existing undo-check-in behavior. |
| Room opening | Opens eligibility and pins one published paper, without eagerly creating attempts | If lecturer opening must create every attempt, define absent/late-check-in students and an atomic roster boundary. |
| Paper assignment | Chief selects one published paper for this schedule, from the same exam subject, before first opening | Random assignment from multiple papers is not established; needs an explicit distribution policy. |
| Time limit | Snapshot base duration and approved extra time; enforce shift end as hard boundary | Whether extra time may extend shift needs approval. Do not silently truncate an approved accommodation: reject inconsistent scheduling/start configuration and require resolution. |
| Retakes | Exactly one attempt per enrollment | `MaxAttempts` exists but permitted retake/enrollment semantics do not. No automatic second attempt after cancellation/expiry. |
| Auto-submission | `Submitted` with reason `Deadline`; no separate auto-submitted state | `Expired` is a derived “deadline reached, finalization pending” view, not a competing persisted terminal state. |
| Late offline answers | Never trust client timestamps as proof of timely work; preserve pending local work and return explicit rejection/dispute status | Grace period, trusted capture or invigilator exception requires a separately approved auditable policy. No silent acceptance or deletion. |
| Cancellation | Only explicit authorized administrative workflow, with reason; terminal | Which role may cancel and whether cancellation permits check-out/retake require approval. Do not expose a public cancellation API until specified. |
| Client concurrency | Conflicting devices/tabs receive revision conflict, not timestamp last-write-wins | Single-device enforcement is not currently a confirmed requirement. |
| Limits | Bounded batch/body/text lengths, polling and retention configured before release | No arbitrary interval, retention duration or essay word-count algorithm is asserted as an approved business rule. |

### Flow matrix pending diagram verification

| Reference | Actors/responsibilities | Preconditions → success/postconditions | Alternatives, database and timing |
| --- | --- | --- | --- |
| 3.1.2 Check in & Open Exam | Assigned invigilator checks in; Chief opens; student starts; API authenticates; service validates; repository persists | Registered active student, eligible room/seat and checked-in sheet; published paper and valid windows → open metadata/paper pinned, then immutable attempt/deadline returned to owner | Wrong assignment/tenant/role denied; missing attendance or invalid paper rejected; repeated open/start returns original data. Room opening and start each have their own transaction. |
| 3.1.3 Answer, Auto-save & Resume | Student edits; client durably queues/retries; service owns deadlines/revisions; DB atomically stores answers and retry records | Active owner attempt, known snapshot question and valid payload before deadline → accepted revision/time; recovery returns same paper/order/deadline and stored revisions | Disconnect leaves local pending; crash rehydrates outbox; stale/conflicting requests rejected explicitly; terminal attempt read-only; no new attempt on recovery. |
| 3.1.4 Submit & Check out | Student requests submit; server atomically freezes; worker enforces deadline; invigilator checks out separately | Owner active attempt; pending operations reconciled → one immutable receipt; submitted status permits existing check-out | Duplicate submit returns original receipt; save/submit serialize; deadline finalizes only already accepted work; checkout never submits or grades. |



