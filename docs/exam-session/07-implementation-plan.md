# Implementation plan and approval checklist

Status: Phase 1 only. All future changes below are **Proposed design decision**. **Explicit requirement:** stop here; Phase 2 requires explicit specification approval. No code, migrations, frontend files, deployment or database changes are authorized by this document alone.

## Architecture summary

Retain API → Services → Repositories. API owns authentication/model validation/envelopes; one lifecycle service owns eligibility/timing/synchronization/finalization; repository methods own EF/PostgreSQL locking and persistence. Frozen per-attempt content and ordered options survive recovery. Reuse attendance/opening and replace the Unknown attempt-status reader. Electron IndexedDB retains typed drafts/outbox; server remains authoritative for accepted revisions, deadline and terminal receipt. Worker and requests share finalization.

## Required database and API changes

Database: pin selected paper on schedule with same-subject composite FK; add attempt, question snapshot, answer and operation tables; add tenant filters/write guards; extend existing audit actor representation for system finalization. Apply required uniqueness, Restrict relationships and due-row index. Existing enrollment and attendance uniqueness remain. See [03](03-database-design.md).

API: extend existing lecturer opening compatibly; add owner student start, schedule-scoped recovery, attempt recovery, answer save, submit and operation-status lookup. Preserve versioning/envelopes. No enrollment-level lecturer-open alias or ambiguous global current endpoint. See [04](04-api-specification.md).

Migration rollout, existing-data handling and rollback limits are specified in the [migration approach](03-database-design.md#migration-approach). Additive schema deployment does not authorize enabling new writes while incompatible old instances still serve traffic.

## Dependencies and implementation order after approval

1. Settle blocking business rules and reconcile supplied diagrams/SRS; approve contract and database design.
2. Add schema/repository ownership, locks, snapshots and operation persistence; generate and review migration, do not apply to unspecified DB.
3. Implement FFCB-110 start/open/paper pinning and concrete status reader with uniqueness/concurrency tests.
4. Implement FFCB-113 saves, revision validation, submit/receipt and shared deadline finalization, then worker.
5. Implement FFCB-116 authoritative recovery plus operation status; align desktop typed answers/IndexedDB outbox and client timer/submit barrier.
6. Execute integration, concurrency, crash, load and accessibility checks; resolve measured failures; prepare rollout separately.

FFCB-113 depends on FFCB-110's immutable attempt/paper/deadline. FFCB-116 depends on both stable identity and FFCB-113's idempotent persistence/revisions/terminal receipt. Server expiry is shared by all three and cannot be delegated to the desktop timer. Backend endpoints alone do not complete FFCB-116.

## File-by-file implementation plan

Paths below are relative to repository root unless marked Desktop. Names for new files are proposals, not assertions they exist. Keep changes small; split service files only along these coherent workflows.

| File(s) | Planned change / reason |
| --- | --- |
| `src/LearnAble.Repositories/Entities/ExamSchedule.cs` | Add selected paper identity/navigation. |
| `src/LearnAble.Repositories/Configurations/ExamScheduleConfiguration.cs` | Composite paper/subject FK and relevant index. |
| `src/LearnAble.Repositories/Configurations/ExamPaperConfiguration.cs` | Referenced alternate key; preserve existing paper constraints. |
| `src/LearnAble.Repositories/Entities/ExamAttempt.cs` | Attempt/timing/receipt/terminal metadata. |
| `src/LearnAble.Repositories/Entities/AttemptQuestionSnapshot.cs` | Frozen content and persisted order. |
| `src/LearnAble.Repositories/Entities/AttemptAnswer.cs` | Typed payload/revision/last operation/time. |
| `src/LearnAble.Repositories/Entities/ExamOperation.cs` | Retry hash and persisted outcome. |
| `src/LearnAble.Repositories/Enums/ExamAttemptStatus.cs`, `ExamSubmissionReason.cs`, `ExamOperationType.cs` | Explicit persisted enums matching approved state machine. |
| `src/LearnAble.Repositories/Configurations/ExamAttemptConfiguration.cs`, `AttemptQuestionSnapshotConfiguration.cs`, `AttemptAnswerConfiguration.cs`, `ExamOperationConfiguration.cs` | Keys/FKs/checks/indexes/JSONB/string mappings. |
| `src/LearnAble.Repositories/Entities/AuditLog.cs`, `Configurations/AuditLogConfiguration.cs` | Nullable system actor + actor kind/check while preserving user FK. |
| `src/LearnAble.Repositories/Data/LearnAbleDbContext.cs` | New DbSets. |
| `src/LearnAble.Repositories/Data/LearnAbleDbContext.Tenancy.cs`, `LearnAbleDbContext.Scheduling.cs` | New tenant filters and write guards; inspect existing SaveChanges guard boundaries. |
| `src/LearnAble.Repositories/Interfaces/IExamAttemptRepository.cs` | Focused owner lookup, locking, transaction, operation and due-scan contract. |
| `src/LearnAble.Repositories/Implementations/ExamAttemptRepository.cs` | PostgreSQL atomic operations/clock/row locks; separate fresh contexts for retries. |
| `src/LearnAble.Repositories/Interfaces/IExamRoomOperationRepository.cs`, `Implementations/ExamRoomOperationRepository.cs` | Load/validate selected paper in existing opening transaction. |
| `src/LearnAble.Repositories/Implementations/ExamSchedulingRepository.cs`, `ExamAuthoringRepository.cs` | Minimal guards preventing changes/deletions invalidating pinned/active attempts; reuse scheduling lock. |
| `src/LearnAble.Repositories/Extensions/RepositoryServiceCollectionExtensions.cs` | Scoped repository/clock registration, preserve existing user edits. |
| `src/LearnAble.Repositories/Migrations/<timestamp>_AddExamAttemptLifecycle.cs`, designer and model snapshot | Generate additive reviewed migration; verify existing open schedule transition and rollback risks. |
| `src/LearnAble.Services/Interfaces/IExamAttemptService.cs` | Start, recover, save, submit, operation-status and shared finalization contract. |
| `src/LearnAble.Services/DTOs/ExamAttempts/ExamAttemptDtos.cs`, `ExamAnswerDtos.cs` | Typed safe application DTOs, operation acknowledgements, receipt; no HTTP types. |
| `src/LearnAble.Services/Implementations/ExamAttemptService.cs` | Eligibility, start and immutable safe snapshot projection. |
| `src/LearnAble.Services/Implementations/ExamAttemptService.Answers.cs` | Type/revision/hash validation and atomic save. |
| `src/LearnAble.Services/Implementations/ExamAttemptService.Submission.cs` | Final batch, stable receipt, deadline/cancellation coordination. |
| `src/LearnAble.Services/Implementations/ExamAttemptService.Recovery.cs` | Coherent session reads and exact operation evidence. |
| `src/LearnAble.Services/Implementations/ExamAttemptStatusReader.cs` | Persisted status, NotStarted only for known absent attempt. |
| `src/LearnAble.Services/Implementations/UnavailableExamAttemptStatusReader.cs` | Remove production registration once concrete reader is ready; preserve fail-closed behavior in unsupported integration. |
| `src/LearnAble.Services/DTOs/ExamRoomOperations/ExamAttemptProgress.cs`, `Implementations/ExamEntryService.cs` | Deliberate Cancelled mapping and existing-attempt recovery; preserve public statuses compatibly. |
| `src/LearnAble.Services/Implementations/ExamRoomOperationService.Opening.cs`, `Interfaces/IExamRoomOperationService.cs`, opening DTO | Accept/pin paper with compatible retry behavior; original metadata immutable. |
| `src/LearnAble.Services/Workers/ExamAttemptExpiryWorker.cs`, `Settings/ExamAttemptSettings.cs` | Fresh scoped bounded scans, internal tenant authority, operational limits. No extra project. |
| `src/LearnAble.Services/Exceptions/ExamAttemptException.cs` | Safe categorized domain errors, explicit outcomes that commit deadline finalization. |
| `src/LearnAble.Services/Extensions/BusinessServiceCollectionExtensions.cs` | Register concrete reader/service/worker once; preserve monitoring edits. |
| `src/LearnAble.API/Controllers/ExamAttemptsController.cs`, `MyExamAttemptsController.cs` | Owner Student routes, thin model/identity/service mapping. |
| `src/LearnAble.API/Controllers/LecturerExamSchedulesController.cs` | Extend open request/mapper without duplicate opening route. |
| `src/LearnAble.API/Models/Requests/ExamAttemptRequestModels.cs`, `Responses/ExamAttemptResponseModels.cs`, `Mappings/ExamAttemptModelMapper.cs` | Explicit allowlisted wire schemas; never return author preview/frozen answer keys. |
| `src/LearnAble.API/Validators/ExamAttemptRequestValidators.cs` | Synchronous shape/limit validation; DB rules in service. |
| `src/LearnAble.API/Middleware/ExceptionHandlingMiddleware.cs` | Explicit lifecycle error mapping; no broad duplicate catch. |
| `src/LearnAble.API/Program.cs` | Only required worker/config/composition/request-limit wiring if extension points insufficient; preserve current changes. |
| `tests/LearnAble.Tests/ExamAttemptTests.cs`, `ExamAttemptApiTests.cs`, `PostgresExamAttemptTests.cs`, `ExamAttemptExpiryTests.cs` | Approved behavior, real relational races, auth/wire and restart/expiry tests. |
| `tests/LearnAble.Tests/ExamRoomOperationTests.cs`, `PostgresExamRoomOperationTests.cs`, `UniversityIsolationTests.cs` | Replace simulated completion in added integration paths; retain existing useful coverage. |
| Desktop `src/renderer/api/exam.ts` | Align versioned routes, IDs, discriminated answers, revisions/receipts and response parsing. |
| Desktop `src/renderer/lib/autosave/queue.ts` | Versioned account-scoped IDB schema, durable typed outbox and conditional acknowledgements; stop auto-drain before recovery. |
| Desktop `src/renderer/features/exam/api/useExamSession.ts`, `routes/ExamRoute.tsx`, `hooks/useExamTimer.ts` | Authoritative resume, submit barrier, server-calibrated timer and accessible conflict/terminal UI. |
| Desktop colocated Vitest tests / Electron QA scripts | IDB race/crash/recovery and all three question types; inspect actual control files before editing. |

**Unresolved question:** desktop lies outside writable backend root; Phase 2 approval must specify frontend scope/access before those writes. This is an environment boundary, not completed frontend work. No native SQLite layer or additional architectural project is proposed.

## Risks and unresolved rules

Missing drawio/SRS; MySQL description versus PostgreSQL source; timer origin and eager/lazy creation; paper distribution; shift boundary/accommodation truncation; late-start full duration; offline grace/dispute handling; MaxAttempts versus one enrollment; cancellation/checkout/retake semantics; word count; client persistence encryption/retention; worker actor identity; existing open schedule backfill; audio retention and signed-link access. Protocol limits and performance/load targets need approval. No production migrations, destructive cleanup or deadline reset is a validation shortcut.

## Acceptance criteria checklist

**Explicit requirement** scope with **Proposed design decision** verification:

- [ ] Missing references supplied/reconciled; every business-policy choice approved or explicitly deferred from delivery.
- [ ] Exactly one attempt per permitted enrollment, including concurrent start and repeated opening.
- [ ] Correct eligible owner receives frozen question/options order and original authoritative timing; no grading secrets.
- [ ] Single, Multiple and Essay save/clear validate against snapshot.
- [ ] Revision conflicts cannot overwrite accepted newer answers; retries preserve accepted revision/time.
- [ ] Local acknowledgement cannot overwrite a newer durable draft.
- [ ] Submit and final batch commit atomically; duplicate/restarted submit returns original receipt.
- [ ] Deadline blocks new edits even with worker down; workers finalize exactly once across instances/restarts.
- [ ] Recovery after refresh/network/process crash preserves identity/deadline/order and reconciles uncertain operations.
- [ ] Late offline work explicitly retained/not included unless an approved exception policy says otherwise.
- [ ] Owner/tenant/role checks cover every route, including operation-status and terminal recovery.
- [ ] Relational constraints and concurrency pass on disposable PostgreSQL; skips reported separately.
- [ ] Agreed save/recovery SLOs pass measured load and fault scenarios; NVDA/keyboard recovery verified.
- [ ] Build/tests pass with executed commands/results recorded; migration deployment approved separately.

Phase 1 completion means a reviewed specification, not functioning endpoints. **Explicit requirement:** STOP before Phase 2 until the user approves.
