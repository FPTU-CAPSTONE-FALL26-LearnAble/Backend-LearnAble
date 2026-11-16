# State machine and sequences

All models and diagrams here are **Proposed design decision**, not transcriptions of the unavailable drawio diagrams. **Explicit requirement:** a single lifecycle must prevent duplicate attempts, preserve deadline/order on recovery, prohibit terminal answer changes and make retries safe. **Existing implementation:** room opening/check-in/out are separate operations; attempt-status integration currently returns Unknown. **Unresolved question:** choose lazy versus lecturer-triggered eager start before implementation. These sequences use lazy student start.

## Lifecycle and transitions

```mermaid
stateDiagram-v2
    [*] --> Active: eligible start commits
    Active --> Active: save / recover before deadline
    Active --> Submitted: student submit before deadline
    Active --> Expired: deadline reached (derived view)
    Expired --> Submitted: server finalizes / reason Deadline
    Active --> Cancelled: authorized cancellation
    Submitted --> [*]
    Cancelled --> [*]
```

Only Active, Submitted, Cancelled are stored. Expired is Active with `now >= deadlineAt`; it is immediately non-writable even if worker has not yet run. Submitted reason is Student or Deadline. No terminal → Active transition. Reconnect is not a transition. Cancellation permissions and checkout behavior remain **Unresolved question**; no new cancellation endpoint is specified.

| Operation | Preconditions / owner | Atomic boundary / postcondition |
| --- | --- | --- |
| Open | Assigned active Chief, eligible schedule/paper | Existing schedule lock; opening metadata/paper/audit commit together. |
| Create | Eligible enrolled checked-in student after opening | Scheduling coordination + attempt insert/snapshots; unique enrollment. |
| Save | Owner, Active, deadline valid, matching revision | Attempt lock; answer + operation acknowledgement. |
| Submit | Owner, Active, valid final batch, before deadline | Attempt lock; all final answers + outcome + Submitted/receipt/audit. |
| Deadline | Due Active; internal server authority | Attempt lock; Submitted/Deadline/receipt/audit; no new offline work. |
| Cancel | Authorized actor/policy to be settled | Same attempt lock; terminal reason/actor/audit; deadline-due handling must not bypass finalization. |
| Recover | Owner, including terminal or after entry cutoff | No creation; finalize due attempt if needed, then coherent session read. |

Time policy: sample authoritative DB time after lock acquisition and again immediately before a mutating persistence decision. Validate a manual final batch before staging; if the final check crosses deadline, apply none of it and finalize only previously committed answers under the held lock. If tentative writes were already flushed, rollback/discard the context, then reacquire the attempt lock in a fresh transaction and reload/recheck; rollback releases locks and another finalizer may win in between. Save's accepted linearization point is its final locked time/revision check; a commit completing after cutoff does not retroactively reject a write authorized at that point. Manual submit similarly uses its final pre-transition check. Worker uses Deadline as effective submittedAt and actual finalization time separately. See the detailed [concurrency strategy](02-architecture-design.md#concurrency-strategy).

## Start exam sequence

```mermaid
sequenceDiagram
    actor Chief
    actor Student
    participant API
    participant Service
    participant DB
    Chief->>API: Open schedule with published paper
    API->>Service: Validated lecturer identity
    Service->>DB: Begin existing scheduling transaction / lock
    Service->>DB: Validate Chief, schedule, paper and timing
    alt Already Open with same paper
        DB-->>Service: Original opening metadata
    else First opening
        Service->>DB: Pin paper + Open + audit; commit
    end
    Service-->>Chief: Original open metadata
    Student->>API: POST own schedule attempt
    API->>Service: Validated student identity
    Service->>DB: Begin scheduling-coordinated start
    alt Existing attempt
        DB-->>Service: Original attempt / deadline / paper
    else Eligible new attempt
        Service->>DB: Check enrollment, attendance and paper
        Service->>Service: Shuffle once; calculate timing
        Service->>DB: Insert attempt + snapshots; commit
    end
    Service-->>Student: Session + server time (201 new / 200 existing)
```

Concurrent uniqueness failure rolls back and reloads committed winner; never return a generated losing snapshot. First opening does not require every roster member to be checked in under this proposal; each individual start does. No transaction waits for client input.

## Answer auto-save sequence

```mermaid
sequenceDiagram
    actor Student
    participant Client
    participant IDB as IndexedDB
    participant API
    participant DB
    Student->>Client: Edit typed answer
    Client->>IDB: Atomic draft + pending edit transaction
    IDB-->>Client: Durable transaction complete
    Client-->>Student: Saved on this device
    Client->>API: Immutable operation ID + base/next revision
    API->>DB: Owner check + attempt row lock
    alt Known identical operation
        DB-->>API: Original acknowledgement
    else Active, timely and revision matches
        API->>DB: Answer + operation acknowledgement; commit
    else Conflict or terminal
        DB-->>API: Explicit conflict / terminal status
    end
    API-->>Client: Accepted revision or explicit failure
    Client->>IDB: Ack matching operation only
    Note over Client,IDB: Never overwrite a newer local draft with old acknowledgement
```

## Resume and reconciliation sequence

```mermaid
sequenceDiagram
    actor Student
    participant Client
    participant IDB as IndexedDB
    participant API
    participant DB
    Student->>Client: Restart / reconnect / refresh
    Client->>IDB: Load account-scoped draft and pending IDs
    Client->>API: Authenticate and GET existing attempt
    API->>DB: Owner lookup; finalize if due; coherent session read
    API-->>Client: Original paper/order/deadline + revisions/status/receipt
    Client->>API: Query uncertain operation IDs
    API-->>Client: Accepted operation evidence
    alt Active before deadline and compatible revision
        Client->>API: Retry original sent IDs, then replay eligible pending edits
        API-->>Client: Revision acknowledgements
        Client->>IDB: Conditional acknowledgements
    else Conflicting server revision
        Client-->>Student: Preserve draft; accessible conflict resolution
    else Submitted / deadline / Cancelled
        Client->>IDB: Preserve unaccepted work as not included
        Client-->>Student: Read-only authoritative status / receipt
    end
```

Do not drain automatically before authoritative recovery, as the current queue does. Recovered local wall-clock times cannot prove timely work. New revision rebasing after another device's change requires deliberate conflict resolution.

## Manual submit sequence

```mermaid
sequenceDiagram
    actor Student
    participant Client
    participant IDB as IndexedDB
    participant API
    participant DB
    Student->>Client: Confirm submission accessibly
    Client->>IDB: Await local writes; preserve submit ID
    Client->>API: Drain prior saves with original operation IDs
    API-->>Client: Accepted revisions
    Client->>API: Submit ID + optional final operations
    API->>DB: Lock same attempt row as saves
    alt Known submit operation
        DB-->>API: Stored outcome / receipt
    else Already Submitted
        API->>DB: Store new retry outcome; no state or answer change
    else Active before deadline
        API->>DB: Validate all final operations and final time
        API->>DB: Commit answers + operations + Submitted + receipt + audit
    else Deadline reached
        API->>DB: Commit Deadline receipt for previously accepted work
    end
    API-->>Client: Stable receipt + explicit per-final-operation results
    Client->>IDB: Persist receipt; retain not-applied drafts
    Client-->>Student: Authoritative submitted status
```

An in-flight save either wins the attempt lock and is included, or loses to finalization and is rejected (unless its original effect was already committed, in which case retry acknowledges it). A client cannot claim unsent work is part of the receipt.

## Server auto-submit sequence

```mermaid
sequenceDiagram
    participant W1 as Worker instance 1
    participant W2 as Worker instance 2
    participant DB
    participant Service
    W1->>DB: Due Active candidates FOR UPDATE SKIP LOCKED
    W2->>DB: Same scan; skip rows locked by instance 1
    DB-->>W1: Locked due attempt
    W1->>Service: Finalize under scoped internal authority
    Service->>DB: Recheck state and authoritative time
    alt Still Active and due
        Service->>DB: Submitted/Deadline + receipt + system audit; commit
    else Already terminal / not due
        Service->>DB: No duplicate effect; release transaction
    end
    Note over W1,DB: Crash before commit rolls back; later scan retries durable Active row
    Note over W2,DB: Crash after commit finds Submitted; no second receipt
```

## Why the invariants hold

**Proposed design decision:** duplicate attempts are prevented by unconditional UNIQUE enrollment, start coordination with attendance, and winner reload after collisions. Repeated opening changes neither enrollment nor attempt identity. Terminal attempt retention means cancellation/expiry cannot implicitly permit a retake.

**Proposed design decision:** lost server updates are prevented by locking the attempt, comparing the stored per-question revision, and committing answer/operation together. A client with old baseRevision receives conflict rather than overwriting newer work. The client separately prevents local lost updates by acknowledging the operation/edit sequence conditionally in IndexedDB; backend locks cannot fix a client overwriting its own draft.

**Proposed design decision:** inconsistent submission is prevented by one shared lock and one transaction for final answers, state, receipt and audit. Every mutation checks state/deadline inside that boundary. Receipt is generated once and persisted. Worker/request finalization share the same routine. No process-local mutex or in-memory timer is relied upon across instances/restarts.

**Unresolved question:** late offline grace, cancellation/checkout rules and retake enrollment semantics require decisions before implementation. These invariants do not authorize silently accepting late work or silently creating replacement attempts.
