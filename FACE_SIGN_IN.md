# Face sign-in defaults

The per-student preference now defaults to enabled when no face_sign_in_consents row exists. An explicit Enabled=false opts out. An enabled row permits recognition regardless of PolicyVersion. This does not change the global FaceSignIn.Enabled switch, liveness checks, authentication response, matching thresholds, or deployment configuration.

## Embeddings and tickets

- Without a preference row, ConsentRevision is Guid.Empty. With a row, use its existing Revision. The encryption format and purpose are unchanged; valid existing embeddings remain usable.
- The worker selects active Students with an attached photo in their active university, including existing photos without a preference row. It verifies university, photo and preference revision again under the account lock before storing results.
- New or changed preferences invalidate embeddings and unused tickets transactionally. This includes the first opt-out and the first explicit opt-in after using the default. A stale worker result cannot restore them.
- Replacing/deleting photos and deactivating accounts retain the existing invalidation behavior. Purge keeps valid default-revision embeddings when no preference exists, and removes revoked or obsolete ones.
- Fresh work takes priority over due retries. Recent storage failures still back off for one minute. Full batches of 20 drain immediately; smaller/empty batches and errors use the existing 15-second interval.

## API compatibility and limits

The match, confirm and GET/PUT /me/face-sign-in routes and response shapes are unchanged. GET reports enabled=true without a preference row. PolicyVersion remains in the API/storage contract for compatibility, but does not gate recognition or enabling the preference. PUT records the configured policy version as metadata.

Face authentication permits 200 requests per minute per IP, separate from password failure limits. At most two match requests enter inference at once, with up to 30 waiting in oldest-first order. Requests beyond the IP budget or queue capacity still return FACE_RATE_LIMITED. Queueing applies before multipart parsing, so waiting requests do not each allocate decoded image buffers in the API.

## Verification

Build: `dotnet build LearnAble.BE.sln -c Release`.

Relevant tests: `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj -c Release --filter "FullyQualifiedName~FaceSignIn|FullyQualifiedName~UserPhotoTests|FullyQualifiedName~AuthServiceTests|FullyQualifiedName~GoogleAuthTests|FullyQualifiedName~ArchitectureTests"`.

PostgreSQL tests use only an explicitly configured, migrated disposable local database via LEARNABLE_EXAM_TEST_CONNECTION, with a learnable_exam_check_* database name. They are skipped when unavailable. No new schema or migration is required; this change does not apply migrations or deploy.

Current validation: Release solution build succeeded; the relevant selection passed 82 tests and skipped the two PostgreSQL tests because no disposable database was configured. The model has no pending migration changes. PostgreSQL execution remains to be verified in an appropriate test environment.
