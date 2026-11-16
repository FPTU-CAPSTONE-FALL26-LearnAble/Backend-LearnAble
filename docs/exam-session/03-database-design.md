# Database design

Status: Phase 1 draft; no production changes. Inspected 2026-10-30.

Decision categories: **Existing implementation** means verified repository behavior, not deployed behavior. **Explicit requirement** means stated by the user, not independently verified against missing diagrams/SRS. **Proposed design decision** means an implementation choice requiring specification approval. **Unresolved question** means a policy or evidence gap, not an approved default.

Classification scope: source evidence and existing-behavior tables are Existing implementation; user invariants and FFCB scope are Explicit requirement; all new schemas, protocols, algorithms and implementation recommendations are Proposed design decision; missing materials, policy alternatives and unknown targets are Unresolved question. These labels apply to inherited paragraphs, tables and diagrams unless individually overridden.
## 8. Minimal proposed PostgreSQL schema

All names are proposals. Follow existing snake_case mappings, Guid/uuid keys, UTC DateTimeOffset/timestamptz and string enums. No table is added in Phase 1. Unless stated nullable, columns are required. Keep identity/tenant ownership derived from enrollment rather than duplicating student identifiers inconsistently.

### Primary keys

| Table | Primary key | Type | Status |
| --- | --- | --- | --- |
| `exam_schedule` | `exam_schedule_id` | uuid | Existing; unchanged. |
| `exam_attempt` | `attempt_id` | uuid | New; server-generated Guid. |
| `attempt_question_snapshot` | `(attempt_id, exam_question_id)` | (uuid, uuid) | New composite key; identifies a question within one attempt. |
| `attempt_answer` | `(attempt_id, exam_question_id)` | (uuid, uuid) | New composite key; permits exactly one current answer per attempt question. |
| `exam_operation` | `(attempt_id, operation_id)` | (uuid, uuid) | New composite key; scopes retry identity to an attempt. |
| `audit_log` | `id` | uuid | Existing; unchanged. |

All primary-key components are NOT NULL and immutable. Composite keys use the column order shown. `exam_attempt.enrollment_id` is an additional unique constraint, not its primary key; `receipt_id` is also a unique identifier, not the attempt primary key. Composite dependent keys avoid unnecessary surrogate IDs. `xmin` is a concurrency token, never a primary key.

### Foreign keys

The following are proposed lifecycle foreign keys, except the existing audit actor relationship. All use `ON DELETE RESTRICT`; identifiers are immutable and updates do not cascade.

| Dependent table / columns | Referenced table / columns | Optionality | Purpose |
| --- | --- | --- | --- |
| `exam_schedule (exam_paper_id, exam_subject_id)` | `exam_paper (exam_paper_id, exam_subject_id)` | Paper ID nullable before assignment | Pin a paper belonging to the scheduled exam subject. Add the referenced composite unique key; use this composite FK instead of a redundant paper-ID-only FK. |
| `exam_attempt (enrollment_id)` | `exam_enrollment (enrollment_id)` | Required | Connect the attempt to its permitted student enrollment; UNIQUE on dependent enrollment ID makes this one-to-zero-or-one. |
| `exam_attempt (exam_paper_id)` | `exam_paper (exam_paper_id)` | Required | Retain the original paper identity. `paper_version` is a snapshot value, not a separate FK. |
| `exam_attempt (cancelled_by)` | `app_user (user_id)` | Nullable | Identify the authorized cancellation actor when applicable. |
| `attempt_question_snapshot (attempt_id)` | `exam_attempt (attempt_id)` | Required | One attempt has many frozen question rows. |
| `attempt_question_snapshot (exam_question_id)` | `exam_question (exam_question_id)` | Required | Retain the authored exam-question association. |
| `attempt_answer (attempt_id, exam_question_id)` | `attempt_question_snapshot (attempt_id, exam_question_id)` | Required | Ensure an answer belongs to a question in that exact attempt. |
| `exam_operation (attempt_id)` | `exam_attempt (attempt_id)` | Required | Scope every retry record to an existing attempt, including Submit operations. |
| `exam_operation (attempt_id, exam_question_id)` | `attempt_question_snapshot (attempt_id, exam_question_id)` | Question ID nullable for Submit | Scope SaveAnswer operations to this attempt's question. |
| `audit_log (actor_id)` | `app_user (user_id)` | Existing required FK; proposed nullable for System actors | Preserve real user attribution without inventing a user for worker actions. |

For nullable composite relationships, use PostgreSQL's default MATCH SIMPLE: an unassigned schedule paper or a Submit operation's NULL question ID does not require a matching referenced row. Add a check requiring `exam_question_id IS NOT NULL` for SaveAnswer and NULL for Submit. The separate operation-to-attempt FK still applies to Submit.

The snapshot's two individual FKs do not by themselves prove that its exam question belongs to the attempt's selected paper. Validate that relationship under the start transaction before copying the frozen content, and forbid later changes to the attempt's paper and authored question association. Likewise, enrollment-to-selected-paper subject consistency requires the coordinated service validation described above; do not claim the listed FKs enforce these cross-table business rules.

`attempt_answer.last_operation_id` is a logical reference, not an additional FK in this minimal design: save the answer and its matching accepted operation in one transaction, validate their question/revision association, and retain both under the same retention policy. `receipt_id` is embedded attempt receipt identity, not a reference to a separate receipt table. `audit_log.entity_id` remains the existing polymorphic audit identifier and cannot have one FK targeting multiple entity tables. Option IDs embedded in JSON payloads/order arrays have no relational FK; validate them against the immutable attempt snapshot, not mutable bank options.

Do not duplicate attempt/student/university FKs on every child row: derive ownership and tenant through attempt → enrollment → schedule. The existing enrollment → student/schedule and schedule → subject/shift relationships remain unchanged. Restrict prevents deletion of referenced records, but does not enforce roles, tenant access, deadlines or immutable snapshot content; those still need authorization, tenant guards and coordinated writes. Cleanup, if later authorized, must delete dependent lifecycle records explicitly in dependency order.

### Unique constraints

| Table | Unique columns | Status / enforcement | Purpose |
| --- | --- | --- | --- |
| `exam_enrollment` | `(exam_schedule_id, student_id)` | Existing unique index; preserve | Prevent duplicate enrollment in the same schedule. |
| `student_exam_sheet` | `enrollment_id` | Existing unique index; preserve | One attendance/seat sheet per enrollment; not an attempt constraint. |
| `exam_paper` | `(exam_subject_id, paper_code, version)` | Existing unique index; preserve | Identify an authored paper version within its exam subject. |
| `exam_paper` | `(exam_paper_id, exam_subject_id)` | Proposed alternate unique key | Provide the exact referenced key for the schedule's composite paper/subject FK. Paper ID is already unique; this additional key supports referential integrity rather than a new business restriction. |
| `exam_question` | `(exam_paper_id, question_id)` | Existing unique index; preserve | Prevent the same bank question appearing twice in a paper. |
| `exam_question` | `(exam_paper_id, display_order)` | Existing unique index; preserve | Prevent duplicate authored question positions within a paper. |
| `exam_attempt` | `enrollment_id` | Proposed unique constraint | Prevent concurrent/retried start, reconnect or repeated opening from producing a second attempt for one enrollment, including after terminal states. |
| `exam_attempt` | `receipt_id` | Proposed nullable unique constraint | Prevent two attempts sharing a non-NULL submission receipt identity. |
| `attempt_question_snapshot` | `(attempt_id, exam_question_id)` | Proposed composite PK already enforces uniqueness | One frozen row per authored question in an attempt; no redundant unique index. |
| `attempt_question_snapshot` | `(attempt_id, position)` | Proposed unique constraint | Prevent duplicate shuffled question positions within an attempt. |
| `attempt_answer` | `(attempt_id, exam_question_id)` | Proposed composite PK already enforces uniqueness | One current answer per attempt question, updated by revision rather than inserted repeatedly. |
| `exam_operation` | `(attempt_id, operation_id)` | Proposed composite PK already enforces uniqueness | One durable operation outcome per attempt-scoped retry identity. |

PostgreSQL's default nullable uniqueness allows multiple NULL `receipt_id` values while rejecting repeated non-NULL IDs. Active/cancelled attempts therefore need no fabricated receipt; do not use NULLS NOT DISTINCT for this constraint. One receipt per attempt follows from storing one receipt on the attempt row plus terminal-field checks and immutable finalization, not from receipt-ID uniqueness alone.

Do not make `exam_schedule.exam_paper_id` globally unique: multiple schedules may intentionally reuse a published paper. Do not make answer revision or operation ID globally unique: answer revisions are scoped to a question, and operation identities are scoped to an attempt. No partial unique constraint limited to Active attempts may replace the unconditional enrollment constraint; doing so would allow a new attempt after submission or cancellation without an approved retake policy.

Option-ID uniqueness within JSON `option_order` or selected-answer arrays is a snapshot/payload validation rule, not a relational unique index on the JSON column. Unique positions prevent duplicates, but do not prove a contiguous sequence or complete question set; validate those when creating the immutable snapshot. Existing polymorphic audit rows do not receive a blanket unique `(entity_id, action)` constraint; exactly-once finalization audit effects rely on the shared locked transaction and terminal-state check.

Treat pre-insert duplicate checks as user-friendly validation only. Database constraints decide concurrent races. Translate only recognized unique violations into their specific domain outcomes: a competing start reloads the committed existing attempt after rollback in a fresh transaction/context; an operation collision compares the original canonical request before returning its acknowledgement or `OPERATION_ID_REUSED`. Unexpected receipt/position collisions are integrity failures, not proof of a successful retry. Verify constraints and collision handling with concurrent PostgreSQL connections.

### Indexes

Use B-tree indexes unless explicitly stated otherwise. Primary keys, unique constraints and existing EF unique indexes already supply their corresponding indexes; do not duplicate them with ordinary indexes on the same leading columns. Proposed names below are illustrative migration names, not existing database objects.

| Table / index | Columns and predicate | Status | Query or integrity purpose |
| --- | --- | --- | --- |
| `exam_attempt` PK | `(attempt_id)` | Proposed, implicit with PK | Owner-scoped attempt lookup and row locking for save/submit/finalize. Authorization must still verify enrollment/tenant. |
| `exam_attempt` enrollment unique | `(enrollment_id)` | Proposed, supplied by unique constraint | Start/recover by permitted enrollment; batch attempt-status reads for invigilator lists; duplicate-start enforcement. |
| `exam_attempt` receipt unique | `(receipt_id)` | Proposed, supplied by nullable unique constraint | Receipt identity integrity; no additional receipt lookup index. |
| `ix_exam_attempt_active_deadline` | `(deadline_at, attempt_id) WHERE status = 'Active'` | Proposed additional partial index | Bounded expiry scan: `status = 'Active' AND deadline_at <= cutoff ORDER BY deadline_at, attempt_id`, then lock/recheck with SKIP LOCKED. |
| `ix_exam_attempt_exam_paper_id` | `(exam_paper_id)` | Proposed additional FK index | Locate attempts referencing a paper; support restricted paper deletion/retention checks. |
| `ix_exam_attempt_cancelled_by` | `(cancelled_by) WHERE cancelled_by IS NOT NULL` | Proposed additional FK index if cancellation metadata is implemented | Support cancellation-actor relationship checks without indexing NULL-only rows. |
| `attempt_question_snapshot` PK | `(attempt_id, exam_question_id)` | Proposed, implicit with PK | Fetch all snapshot questions for an attempt; exact question membership lookup. |
| `attempt_question_snapshot` position unique | `(attempt_id, position)` | Proposed, supplied by unique constraint | Return the original shuffled paper in position order. |
| `ix_attempt_question_snapshot_exam_question_id` | `(exam_question_id)` | Proposed additional FK index | Support checks when retaining/deleting referenced authored exam questions; the attempt-leading PK does not cover this lookup efficiently. |
| `attempt_answer` PK | `(attempt_id, exam_question_id)` | Proposed, implicit with PK | Exact answer upsert/revision lookup and recovery of all answers for an attempt. |
| `exam_operation` PK | `(attempt_id, operation_id)` | Proposed, implicit with PK | Retry lookup and bounded operation-status checks within an attempt. |
| `ix_exam_operation_attempt_question` | `(attempt_id, exam_question_id) WHERE exam_question_id IS NOT NULL` | Proposed additional FK index | Support dependent-operation checks for a snapshot question; excludes Submit operations without a question. |
| `exam_schedule` paper/subject FK index | `(exam_paper_id, exam_subject_id)` | Proposed additional FK index | Locate schedules referencing a paper/subject pair; preserve the existing schedule indexes. |
| `exam_paper` paper/subject alternate key | `(exam_paper_id, exam_subject_id)` | Proposed, supplied by alternate unique key | Referenced composite key for the new schedule FK. |
| `exam_enrollment` schedule/student unique | `(exam_schedule_id, student_id)` | Existing; preserve | Locate the student's enrollment for a known schedule and enforce uniqueness. |
| `student_exam_sheet` enrollment unique | `(enrollment_id)` | Existing; preserve | Read attendance during start and recovery eligibility checks. |
| `audit_log` entity/time | `(entity_type, entity_id, occurred_at)` | Existing; preserve | Retrieve attempt lifecycle events chronologically. |

PostgreSQL does not automatically create an index on the referencing side of every FK. EF Core conventions may generate those indexes; review the generated migration and model snapshot before adding explicit ones. Configure the intended filtered indexes so conventions do not leave redundant unfiltered indexes. A composite index can serve lookups on its leading column, but an attempt-leading key does not replace an index on a question or paper ID alone.

The expiry predicate contains only stable row state, not `now()` or a moving time boundary. Supply the authoritative cutoff as a query parameter and verify the actual EF/Npgsql query plan uses the partial index with the persisted string status. Do not index status alone for the expiry worker, or claim the partial index guarantees a particular plan. SKIP LOCKED provides work coordination; the index only helps find candidate rows.

No JSONB GIN index is proposed for question content, option order, answers, receipts or operation responses: this lifecycle reads them through attempt/question/operation keys, not arbitrary JSON search. Do not add indexes on essay text, `xmin`, every timestamp, or answer revision without an actual query. Avoid covering indexes containing large payloads; frequent autosaves should not maintain unnecessary indexes.

The initial expiry scan above is for the narrowly privileged cross-university worker described earlier. If implementation instead scans each university through tenant joins, validate the generated plan against realistic tenant cardinality before proposing any denormalized tenant key or tenant-leading index. Existing enrollment/schedule/subject FK paths remain authoritative for ownership.

Validate indexes in the implementation phase using representative disposable PostgreSQL data and actual generated SQL: start/resume by schedule and student, batched enrollment status, full paper/answer recovery, operation retry and due-attempt batches. Inspect EXPLAIN (ANALYZE, BUFFERS) only on the intended test database, and measure save throughput as well as read latency. Review index creation and lock costs for populated tables as part of migration rollout; no production index creation or query-plan measurement has been performed in Phase 1.

### Relationships

Cardinalities below describe database-valid records, including drafts and terminal records. Business preconditions may require related rows before a transition: for example, an enrollment can exist without an attendance sheet, but cannot start without a valid checked-in sheet.

| Relationship | Cardinality / optionality | Status and lifecycle meaning |
| --- | --- | --- |
| Exam subject → paper | One subject to zero or many papers; each paper has one subject | Existing authoring structure. |
| Paper → authored exam question | One paper to zero or many exam questions; each exam question has one paper | Existing; published-paper completeness is validated separately. An exam question links one bank question into one paper. |
| Exam subject → schedule | One subject to zero or many schedules; each schedule has one subject | Existing; schedules determine enrollment and room opening. |
| Shift → schedule | One shift to zero or many historical schedules; each schedule has one shift | Existing filtered unique shift index permits at most one non-Cancelled schedule per shift. Do not model this as an unconditional one-to-one relationship. |
| Schedule → enrollment | One schedule to zero or many enrollments; each enrollment has one schedule | Existing; schedule/student uniqueness prevents duplicate enrollment. |
| Student profile → enrollment | One student to zero or many enrollments; each enrollment has one student | Existing; an enrollment identifies the student permitted to attempt this schedule. |
| Enrollment → attendance sheet | One enrollment to zero or one sheet; each sheet has one enrollment | Existing FK plus unique enrollment key. Attendance is separate from attempt state. |
| Schedule → selected paper | Each schedule has zero or one selected paper before opening, exactly one under the proposed opening policy; a paper can serve zero or many schedules | Proposed nullable composite FK; must match exam subject. Selection becomes immutable once opened. |
| Enrollment → attempt | One enrollment to zero or one attempt; each attempt has exactly one enrollment | Proposed FK plus unique enrollment key. Retried start/recovery cannot add a second attempt. |
| Paper → attempt | One paper to zero or many attempts; each attempt references exactly one paper | Proposed; attempt retains paper version and frozen question content. |
| Attempt → question snapshot | One attempt to zero or many snapshot rows relationally; each snapshot row has one attempt | Proposed. Successful start requires the full nonempty paper snapshot to commit atomically; zero rows is not a valid started attempt under this design. |
| Authored exam question → question snapshot | One authored exam question to zero or many attempt snapshots; each snapshot refers to one authored exam question | Proposed; snapshots preserve per-attempt ordering and immutable content. |
| Question snapshot → answer | One snapshot question to zero or one current answer; each answer belongs to exactly one snapshot question in that attempt | Proposed shared composite PK/FK; absent answer means unanswered/revision zero. |
| Attempt → operation | One attempt to zero or many operations; each operation belongs to one attempt | Proposed; persists successful save/submit retry outcomes. |
| Question snapshot → operation | One snapshot question to zero or many SaveAnswer operations; a SaveAnswer has exactly one snapshot question, a Submit has none | Proposed optional composite FK plus operation-type check. A submit final-answer batch also records its accepted per-question save operations. |
| Attempt → receipt | One attempt embeds zero or one receipt; Submitted requires exactly one | Proposed fields on attempt, not a separate entity/table or FK. |
| App user → cancelled attempt | One user to zero or many cancellations; an attempt has zero or one cancellation actor | Proposed optional actor FK; role/permission is checked by the cancellation workflow. |
| App user → audit event | One user to zero or many user-origin events; a user-origin event has one user, a system-origin event has none | Existing actor relationship with proposed system-origin extension. |
| Attempt → audit event | One attempt can have many lifecycle audit events logically | Reuses polymorphic `entity_type`/`entity_id`; there is no attempt-specific relational FK on audit_log. |

```mermaid
erDiagram
    exam_subject ||--o{ exam_paper : "existing: authors"
    exam_paper ||--o{ exam_question : "existing: contains"
    exam_subject ||--o{ exam_schedule : "existing: schedules"
    exam_shift ||--o{ exam_schedule : "existing: historical schedules"
    exam_schedule ||--o{ exam_enrollment : "existing: enrolls"
    student_profile ||--o{ exam_enrollment : "existing: owns"
    exam_enrollment ||--o| student_exam_sheet : "existing: attendance"
    exam_paper |o--o{ exam_schedule : "proposed: selected paper"
    exam_enrollment ||--o| exam_attempt : "proposed: permitted attempt"
    exam_paper ||--o{ exam_attempt : "proposed: original paper"
    exam_attempt ||--o{ attempt_question_snapshot : "proposed: freezes"
    exam_question ||--o{ attempt_question_snapshot : "proposed: source"
    attempt_question_snapshot ||--o| attempt_answer : "proposed: current answer"
    exam_attempt ||--o{ exam_operation : "proposed: retry outcomes"
    attempt_question_snapshot |o--o{ exam_operation : "proposed: save question"
```

The diagram shows structural cardinalities, not every validation rule. The table explains the shift's filtered uniqueness, opening-time paper requirement and SaveAnswer versus Submit optionality. Receipt and polymorphic audit links are omitted from the ER diagram because neither is a separate attempt FK relationship.

The attempt is the lifecycle consistency boundary: snapshot creation, answer changes, finalization and their operation records are coordinated through it. Enrollment supplies ownership; attendance supplies check-in eligibility; the paper supplies frozen authored content. Neither an attendance sheet nor a client session ID replaces attempt identity. The proposed lazy-start policy leaves opened-but-not-started enrollments without attempts; switching to eager creation requires revisiting this lifecycle policy, not changing the one-attempt cardinality.

Composite answer/operation relationships must preserve both attempt ID and exam question ID. A bank question can occur in different papers and attempts; its ID alone cannot identify an attempt answer. Validate each source exam question against the selected paper when creating snapshots. Ordered option IDs and selected answers embedded in JSON are logical associations validated against snapshot content, not new relational option tables.

No direct student/university FK is added to snapshots, answers or operations: ownership follows attempt → enrollment → student, and tenant follows enrollment → schedule → exam subject → subject → university. The service and tenant filters must validate these paths consistently, including worker operations. No new cascade-delete relationship is introduced; existing authoring relationships retain their configured behavior, while proposed Restrict references prevent deleting lifecycle evidence through those paths.

### Cascade/restrict and update rules

**Existing implementation:** inspected configurations preserve these rules:

| Principal → dependent | Existing ON DELETE | Result |
| --- | --- | --- |
| Subject / semester / exam type / creator or results-release user → exam subject | RESTRICT | Referenced parents cannot be deleted. |
| Exam subject → paper | RESTRICT | Preserve referenced exam subject. |
| Paper → exam question | CASCADE | An otherwise deletable paper deletes its authored questions; new lifecycle references can block the whole delete. |
| Bank question → exam question | RESTRICT | Preserve referenced bank question. |
| Exam subject / shift / opener user → schedule | RESTRICT | Preserve schedule dependencies/attribution. |
| Schedule / student profile → enrollment | RESTRICT | Preserve enrollment dependencies. |
| Enrollment / seat / check-in or check-out user → attendance sheet | RESTRICT | Preserve attendance dependencies/attribution. |
| Room → shift or seat | RESTRICT | Preserve room dependencies. |
| User → audit log | RESTRICT | Preserve actor attribution. |

**Proposed design decision:** every new lifecycle FK uses explicit `DeleteBehavior.Restrict` / ON DELETE RESTRICT:

| Principal → dependent | Consequence |
| --- | --- |
| Selected paper/subject pair → schedule | Cannot delete pinned paper or alter referenced key. |
| Enrollment → attempt | Cannot erase enrollment to recreate an attempt. |
| Paper → attempt | Preserve original paper identity. |
| Attempt → snapshot / operation | Preserve paper and retry evidence. |
| Authored exam question → snapshot | Preserve source association; blocks existing paper cascade if referenced. |
| Snapshot → answer / question-specific operation | Preserve accepted answer and operation evidence. |
| Cancellation user → attempt | Preserve actor; no automatic NULLing. |

No new Cascade, SetNull or ClientSetNull is proposed. Nullable paper/cancellation/system actor fields represent valid business states, not deletion fallbacks. A restricted nested delete blocks the entire PostgreSQL parent deletion atomically; no partial cascade is accepted.

**Proposed design decision:** no ON UPDATE CASCADE; referenced-key updates use database default NO ACTION. PK identities and lifecycle-bound associations are immutable. FK restrictions do not prohibit editing non-key content or reassigning an FK to another valid parent; service guards and snapshots enforce those business rules under coordinated transactions. Verify actual generated FK actions rather than inferring them from nullable navigations.

**Proposed design decision:** completion, cancellation and check-out change state, never delete evidence. Only a separately authorized retention workflow may remove dependent answers/operations before snapshots, then attempts; enrollment/schedule/paper removal remains subject to all surviving FKs. Audit events and audio assets need independent retention/reference checks; polymorphic audit IDs do not grant permission to purge evidence.

**Unresolved question:** retention periods, anonymization/erasure, audio cleanup and dispute preservation. No bulk purge is specified or authorized. Test allowed and blocked deletes on disposable PostgreSQL, including failure of an existing paper cascade when attempt snapshots reference its questions.

### Modify `exam_schedule`

| Column | Type | Constraint/purpose |
| --- | --- | --- |
| `exam_paper_id` | uuid NULL | FK to exam_paper RESTRICT; required before first open and immutable thereafter. Validate same exam subject; use composite FK `(exam_paper_id, exam_subject_id)` to a matching unique paper key if enforcing at DB level. |

Existing rows remain null until explicit paper assignment. Do not backfill with an arbitrary paper. Existing already-open schedules need explicit reconciliation before enabling start.

### New `exam_attempt`

| Columns | PostgreSQL type | Meaning |
| --- | --- | --- |
| `attempt_id` | uuid PK | Stable server-generated attempt identity. |
| `enrollment_id` | uuid UNIQUE FK RESTRICT | One attempt per permitted enrollment. |
| `exam_paper_id`, `paper_version` | uuid FK RESTRICT, integer | Original selected published paper/version. |
| `status` | varchar(30) | Active, Submitted, Cancelled only. |
| `started_at`, `deadline_at`, `shift_ends_at` | timestamptz | Original timing snapshots. |
| `duration_minutes`, `extra_time_minutes` | integer | Timing inputs; positive duration, nonnegative extra. |
| `policy_version`, `snapshot_version` | integer | Frozen timing/content interpretation. |
| `instructions_snapshot` | text NULL | Original student instructions. |
| `submission_reason` | varchar(30) NULL | Student or Deadline only when Submitted. |
| `submitted_at`, `finalized_at` | timestamptz NULL | Effective versus actual finalization time. |
| `receipt_id`, `receipt_json` | uuid NULL UNIQUE, jsonb NULL | Immutable final receipt; same transaction as transition. |
| `cancelled_at`, `cancelled_by`, `cancellation_reason` | timestamptz NULL, uuid NULL FK AppUser RESTRICT, varchar(2000) NULL | Reserved audited cancellation metadata. |
| `created_at` | timestamptz | Server creation time. |
| `xmin` | PostgreSQL system column / CLR uint | Follow existing IsRowVersion mapping; not a manually created timestamp or durable client revision. |

Checks: deadline > started_at and <= snapshotted shift bound under chosen policy; valid enum values; Submitted iff reason/time/receipt fields populated; Active has no terminal fields; Cancelled has cancellation metadata and no submission receipt. Index `(deadline_at, attempt_id) WHERE status = 'Active'` supports due scans. Resolve future accommodation extension policy before loosening shift checks. Enrollment/paper subject relationship validated under start transaction and prevented from mutation afterwards.

### New `attempt_question_snapshot`

| Columns | Type | Meaning |
| --- | --- | --- |
| `attempt_id`, `exam_question_id` | uuid, uuid | Composite PK; FKs to attempt and exam_question RESTRICT. |
| `position` | integer | UNIQUE `(attempt_id, position)`, > 0. |
| `question_type` | varchar(30) | Single, Multiple, Essay. |
| `content_snapshot` | jsonb | Copy existing frozen content privately, including schema version; never serialize directly to student. |
| `option_order` | jsonb | Persisted ordered unique option-ID array; validate exact snapshot membership. |
| `max_score` | numeric(6,2) | Original authoring score for future grading; > 0. |

This avoids inventing a second question bank and prevents later paper edits changing an attempt. Copy frozen JSON content, not S3 binaries. Referenced audio retention must survive paper lifecycle cleanup. Student projection uses a strict allowlist.

### New `attempt_answer`

| Columns | Type | Meaning |
| --- | --- | --- |
| `attempt_id`, `exam_question_id` | uuid, uuid | Composite PK/FK to attempt_question_snapshot RESTRICT; prevents cross-attempt answer association. |
| `answer_payload` | jsonb | Typed payload; empty answer explicit. |
| `revision` | bigint | > 0; missing row means revision 0. |
| `last_operation_id` | uuid | Last accepted operation identity. |
| `server_saved_at` | timestamptz | Authoritative save time. |

No separate answer history is needed for required recovery; operation acknowledgements provide retry evidence. If regulatory answer history is required later, specify it explicitly. Service validation enforces type/option membership and deadline under attempt lock; ordinary JSON constraints alone cannot enforce all aggregate invariants.

### New `exam_operation`

| Columns | Type | Meaning |
| --- | --- | --- |
| `attempt_id`, `operation_id` | uuid, uuid | Composite PK; attempt FK RESTRICT. |
| `operation_type` | varchar(30) | SaveAnswer or Submit. |
| `exam_question_id` | uuid NULL | Required for save; NULL for submit. Composite FK to snapshot where populated. |
| `request_hash` | bytea | Canonical SHA-256 bytes; validate expected length. Includes route/type and complete semantic request. |
| `hash_version` | integer | Canonicalization format version. |
| `accepted_revision` | bigint NULL | Save acknowledgement revision. |
| `response_payload` | jsonb | Immutable accepted outcome/receipt reference. No JWT or grading secret. |
| `processed_at` | timestamptz | Server operation completion time. |

Persist successful effects and acknowledgements atomically; validation rejections need not reserve IDs. Preserve operation records for the entire defined recovery/retry retention period. Do not prune them while promising exact retry acknowledgements. Retention duration and student data deletion policy remain to be specified.

### Reuse `audit_log`, with system-origin support

Existing audit fields: Id uuid, ActorId uuid, Action/EntityType strings, EntityId uuid, Changes JSON and OccurredAt timestamp. Reuse for start, submit, deadline and cancellation; do not add an `ExamAttemptAudit` table by default. Proposed minimum extension: make `actor_id` nullable while retaining existing AppUser FK, add `actor_kind varchar(20) NOT NULL DEFAULT 'User'`, and check User requires actor ID / System requires NULL. Review actual audit configuration and readers when implementing. Never include essay text, JWTs or correct answers in audit changes; store IDs, reasons and revisions.

Tenant filters for attempts, snapshots, answers and operations must traverse enrollment's schedule/subject university consistently with `LearnAbleDbContext.Tenancy.cs`; include new entities in write guards. All relationships use Restrict for lifecycle retention; explicit coordinated retention cleanup is separate. No cascade deletion of submitted evidence via paper/enrollment removal.

## Migration approach

**Existing implementation:** migrations and the model snapshot live in `src/LearnAble.Repositories/Migrations`; the design-time context factory uses Npgsql and resolves `DB_*` configuration from the shell or a discovered `.env`. Existing tooling packages target EF Core 8.0.10. Inspected startup and CI/CD do not establish automatic migration application. Source inspection does not prove the migration history or PostgreSQL version of any deployed database.

**Explicit requirement:** Phase 1 stops at specification. Do not generate/apply migrations, modify production schemas or deploy now. All steps below are **Proposed design decision** for implementation after approval; environment-specific deployment remains separately authorized.

### 1. Preflight and compatibility

Identify the explicitly intended environment/provider and applied migration baseline without printing credentials. Compare its migration history with the repository before building an upgrade script. If the real deployment is MySQL, stop and resolve the provider conflict: PostgreSQL JSONB, xmin, locks and migrations cannot be applied there.

Inventory existing schedule statuses, selected-paper candidates, paper versions, enrollment/attendance relationships and audit actor integrity through approved read-only checks. Detect orphaned data or schema drift rather than silently deleting or repairing it. Do not expose student answers or personal data in migration reports.

Select a rollout window outside active examinations. Before new lifecycle writes are enabled, all serving instances must understand pinned papers, attempt locks, concrete attempt-status reading, terminal state and system-origin audits. Old binaries can bypass new service guards even when the additive schema loads successfully; schema compatibility alone is insufficient.

### 2. Generate and review an additive migration

Generate new migrations from the approved EF model, using the repository project and API startup project. Do not edit previously applied migrations or rebuild the schema using EnsureCreated. Proposed command, **not executed**:

```powershell
dotnet ef migrations add AddExamAttemptLifecycle --project src/LearnAble.Repositories --startup-project src/LearnAble.API
```

Use an EF CLI compatible with the inspected EF version. Design-time configuration must point to an explicitly intended nonproduction environment even when only scaffolding; never print `.env` or full connection strings. Review the migration, designer and `LearnAbleDbContextModelSnapshot` together. Reject unrelated seed changes, table rebuilds, provider switches or changes originating from unrelated local edits.

Add in dependency order: paper alternate key; nullable schedule paper column/composite FK; audit actor extension; attempt table; snapshot table; answer/operation tables; checks and nonredundant indexes. The answer last-operation identity remains a logical reference, avoiding a cyclic FK between answer and operation. PostgreSQL xmin remains a system concurrency mapping; do not create a user column named xmin. Full schema details above govern the generated output.

Keep `exam_schedule.exam_paper_id` nullable for draft/historical rows. A blanket NOT NULL conversion would break legitimate rows; enforce selected paper before opening/starting through the approved service transition. If a database CHECK requiring paper for Open is later approved, add it only after affected data is explicitly reconciled and old writers retired.

Audit migration: retain current actor IDs/FK, add actor kind default User for existing records, then make actor ID nullable for System events and add the matching kind/nullability CHECK. Existing user-origin records must remain valid. Do not insert a fake system user or replace prior attribution. Defaults support old-shaped inserts during the expand stage; they do not prove old audit readers support NULL system actors.

### 3. Handle existing data explicitly

| Existing data | Migration / enablement treatment |
| --- | --- |
| Registered enrollments and attendance sheets | Preserve IDs, rows, check-in/out and seat assignments. Never manufacture attempts from attendance alone. |
| Draft/Published schedules | Leave paper unset until an authorized explicit same-subject published-paper selection. No “first published paper” backfill. |
| Already Open schedules without selected paper | Resolve explicitly before enabling start. Prefer finishing existing examination operations before rollout; do not synthesize past attempt start/deadline/answers. Reconciliation must preserve original opening metadata and have authorized audit context. |
| Closed/Cancelled schedules | Preserve historical rows; no retrospective attempts or receipts inferred from status. |
| Existing author snapshots/audio | Reuse approved frozen content and keep referenced audio. Do not recopy or delete S3 objects in a schema migration. |
| Existing audit rows | User origin, original actor/time/change data preserved. System-origin format used only by compatible new code. |

Separate any approved paper-assignment backfill from structural DDL. A backfill must be bounded, idempotent (update only explicitly matched still-unassigned rows), validate subject/status and record before/after counts. Never overwrite a competing explicit selection or apply an anonymous bulk attribution. Migration code must not invent accommodation, timer-origin or late-answer policy.

### 4. Script and rehearse on disposable PostgreSQL

Produce a reviewed SQL artifact for the verified baseline and intended target. An idempotent script may be used if validated with the actual migration history and every generated statement; it does not make arbitrary manual schema drift safe. Record release/migration identifiers and artifact digest without secret configuration.

Rehearse on an explicitly disposable database: latest baseline → new migration with representative draft/published/open/closed/cancelled schedules and audits; fresh empty schema → full migration chain; expected already-applied behavior; invalid preexisting data fails without partial repairs. Confirm constraints, FK delete/update actions, nullable receipt uniqueness, indexes, defaults and tenant query behavior. Test the actual upgrade script, not only EF InMemory or EnsureCreated.

Run the build/test commands in [08-test-strategy.md](08-test-strategy.md). Inspect schema diff and row counts after upgrade. Rehearse Down only before lifecycle records exist and only on the disposable database; a successful empty downgrade does not establish safe production rollback.

### 5. Operational rollout and locking

Proposed expand/enable sequence:

1. Verify backup/restore readiness and target migration baseline in the explicitly authorized environment; identify the migration operator and exclusive deployment coordination.
2. Keep lifecycle start/save/submit and worker activation disabled or unrouted while applying additive schema and deploying compatible code. These rollout switches are proposed operational controls, not features already present in this repository.
3. Reconcile selected papers for eligible schedules and confirm no unsupported active examination is being migrated mid-attempt.
4. Drain old application instances; verify all API/worker instances use the same compatible schema/contracts before accepting new attempts. Test-only synthetic smoke data requires an explicitly intended nonstudent schedule/account.
5. Enable lifecycle APIs and worker, verify owner/tenant behavior and backlog, then coordinate compatible desktop rollout. Monitor save conflicts, lock waits, worker lag, errors and migration completion.

Exactly one authorized migration runner applies DDL; do not let every API replica call Database.Migrate at startup. New empty lifecycle tables can normally receive ordinary indexes within the reviewed migration transaction. Existing `exam_paper`, `exam_schedule` and `audit_log` alterations may lock populated tables: measure DDL duration and acquire bounded deployment lock/statement budgets with a safe maintenance window. Abort/retry rollout rather than block live exams indefinitely.

If measured table size requires concurrent index creation or deferred FK validation, produce a separately reviewed PostgreSQL-specific operational script with its nontransactional boundaries and recovery steps. Do not casually insert CREATE INDEX CONCURRENTLY into a transactional migration. Do not assume all deployment SQL can roll back as a single transaction; inspect the actual artifact.

### 6. Rollback and forward recovery

Before enabling lifecycle writes, an additive application rollback may leave new unused schema in place, provided old software remains compatible and no System audit rows have been created. Do not run Down merely to match an old binary.

After attempts/answers/receipts exist, do not use generated Down that drops lifecycle tables or clears pinned papers. Stop new starts if necessary, preserve durable evidence, and prefer a compatible forward fix. Existing attempts still need save/recovery/finalization service; a rollback plan cannot simply remove that service or reset deadlines. System-origin NULL actor rows also prevent blindly restoring actor_id NOT NULL.

Database restoration is an incident/disaster action requiring explicit authorization: restoring an older backup can lose acknowledged answers and receipts or affect unrelated features. Assess and reconcile that loss rather than calling it a normal reversible rollback. Backup type, restoration test, acceptable RPO/RTO and data retention are **Unresolved question**, not guaranteed by this design.

### Migration acceptance gate

- [ ] Provider, PostgreSQL version, environment and applied baseline confirmed.
- [ ] New migration/designer/snapshot and exact SQL artifact reviewed; no unrelated seed/schema changes.
- [ ] Existing attendance/enrollments/audits unchanged; open-schedule paper assignment explicitly resolved.
- [ ] Disposable upgrade, fresh install, constraints, indexes and concurrent lifecycle tests pass; skips reported.
- [ ] DDL lock duration, deployment coordination and backup/restore readiness reviewed.
- [ ] Old API/worker/client compatibility addressed before lifecycle activation.
- [ ] Post-enable monitoring and non-destructive forward recovery plan ready.
- [ ] Production application/DB actions separately authorized; no migration executed during Phase 1.


