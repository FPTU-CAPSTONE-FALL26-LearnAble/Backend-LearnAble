# Test strategy

All future test plans are **Proposed design decision**. **Existing implementation:** xUnit/Moq/InMemory, WebApplicationFactory/API project reference and optional PostgreSQL suites exist. Some current room tests fake attempt state; their names do not establish implemented saves/submission. **Explicit requirement:** report executed commands/results/limitations and never apply migrations to an unspecified DB.

## Layers and evidence

| Level | Scope / representative tests | Evidence limit |
| --- | --- | --- |
| Service unit | Eligibility, typed payload/clears, revision arithmetic/hash, deadline boundaries, safe DTO projection, receipt canonicalization | Mocks/InMemory cannot prove locks, constraints or SQL. |
| HTTP integration | Real routes/versioning, role/owner/tenant authorization, envelopes, body limits, Location/no-store, error codes, all endpoint examples parsed with client schemas | Use existing host infrastructure; test JWT middleware and expired/revoked access, not just controller methods. |
| PostgreSQL integration | Additive migration, PK/FK/unique/check/delete rules, xmin, row locks, partial indexes, SKIP LOCKED, full transaction rollback and query filters | Explicit disposable database; independent contexts and synchronized barriers, not one shared EF context. |
| Client unit/integration | IDB schema upgrade, account scoping, typed drafts, durable outbox, ack-A/edit-B race, retry/conflict/terminal policies, submit barrier | Use IDB-capable test environment; simple mocked Promise success is insufficient. |
| Process fault / E2E | Electron kill/restart, backend restart, commit-response loss, offline timeout, multiple workers/devices | Assert durable state and accessible feedback, not only request status. |
| Load / accessibility | Agreed connected-save and resume percentiles, worker backlog/DB contention, NVDA keyboard navigation/conflict/submit | Requires representative deployment/data and stated workload; no SLO claim from unit test duration. |

## Critical concurrency oracles

1. Concurrent starts yield one attempt and one full snapshot, identical returned ordering/deadline and no extra audit.
2. Two same-base saves with distinct IDs cannot both advance revision; exact accepted retry never mutates answer again.
3. Save/submit/worker races produce one terminal receipt whose manifest/digest matches stored answers; none change after terminal commit.
4. Invalid mixed final batch produces no partial saves/operations/receipt; crossing cutoff finalizes only previously committed answers.
5. Undo-check-in/start and schedule/paper changes/start coordinate through the established scheduling lock.
6. Multiple worker scopes skip locked rows, recover after rollback/restart and never cross tenant boundaries.
7. Delete attempts with snapshots, snapshots with answers/operations, referenced papers/questions/enrollments and actor accounts are restricted as specified; unreferenced draft paper's existing question cascade remains.
8. Local draft B survives acknowledgement A and restarts; sent operation ID/body remain immutable until resolved.

Exercise all 18 scenarios in [06](06-failure-recovery-and-edge-cases.md) with test names identifying the scenario number. Add property-based or generated payload cases only where they improve actual type/revision validation; do not mirror trivial implementation code.

## Performance and observability checks

Use the provisional SLO definitions in [01](01-requirement-analysis.md), recording workload, percentile, paper/essay sizes, platform, latency and network conditions. Capture end-to-end client edit → server acknowledgement and authenticated recovery-ready times, DB query/lock latency, worker oldest-due age and failure rates. Synthetic tests must not use real student answers. Inspect generated SQL and query plans on disposable data; verify no duplicate FK indexes or autosave table-level locks.

## Verification commands and current results

Future implementation commands from backend root:

```powershell
dotnet build LearnAble.BE.sln
dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --filter FullyQualifiedName~ExamAttempt
dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj
dotnet build LearnAble.BE.sln --configuration Release
dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --configuration Release --no-build
```

Run frontend `npm test`/`npm run typecheck` in the desktop project only after authorized frontend changes; actual package scripts were inspected but not executed. Configure existing disposable Postgres test connection through the established harness without printing secrets. Report skipped tests separately; passing InMemory plus skipped Postgres is not relational verification.

Phase 1 executed source/file searches and documentation checks only: expected eight files, local Markdown link targets, Mermaid block count and scope/status review. No dotnet build/test, npm test, DB query, migration, deployment or benchmark was run. Final documentation verification output is recorded in the delivery response; no runtime tests are claimed.

## Release gates after approval

All acceptance criteria in [07](07-implementation-plan.md) satisfied; all applicable suites green; approved performance/accessibility evidence; generated migration reviewed for populated/open schedules and Restrict effects; privacy/retention and late-answer policy settled; metrics/alerts verified without content leakage. Deployment and migration application remain separate explicitly authorized actions.
