# Phase A: repository inspection and implementation plan

Inspected 2026-11-11. This is a source audit, not confirmation of deployed schema or services.

## Confirmed repository facts

- `src/LearnAble.API/Program.cs` validates JWT identity, university, access version and current account/session through `IUserSessionValidator`. Default and fallback authorization policies require an authenticated university-scoped identity. Reuse this pipeline and require Student explicitly on assistant routes.
- `src/LearnAble.Services/Implementations/UserSessionValidator.cs` verifies active account, current university, role and security version. Never accept student identity from assistant request bodies or model tools.
- `src/LearnAble.Repositories/Data/LearnAbleDbContext.Tenancy.cs` applies university query filters. New assistant entities require filters and appropriate write validation; the existing filters do not automatically protect newly added types.
- There is no current Course or CourseEnrollment entity. `Migrations/20261021055955_RemoveCourseSection.cs` drops `course_section`. `ExamEnrollment` links a student to an exam schedule and is not evidence of course enrollment. `StudentProfile.EnrollmentStatus` is overall academic status, not subject membership.
- `StudentProfile.CurriculumId` and `CurriculumSubject(CurriculumId, SubjectId)` describe curriculum membership. Treating this as learning access would be a new business policy requiring confirmation.
- `LearningMaterial` belongs to `Topic`, which belongs to `Subject`. Material metadata contains `UniversityId`, `Revision` (GUID), `OcrText`, `PageCount`, publication/OCR/indexing statuses and private S3 object metadata.
- `LearningMaterialRepository.GetVisibleAsync` and `GetPageAsync` restrict readers to Published materials within university query scope. They do not check subject enrollment. Assistant retrieval cannot reuse visibility alone as its enrollment check.
- `LearningMaterialsController` has an authorized `/{id}/file` endpoint and metadata endpoint under `/api/v1/learningmaterials`. The spec's `/me/learning-materials/{id}/pages/{page}` route does not exist. Do not generate citations to nonexistent page routes or expose object keys.
- No KnowledgeChunk, embedding implementation, vector provider or OpenAI adapter was found in current application source. Whole-document OCR text does not establish page/slide provenance, semantic retrieval or indexing readiness. Material file replacement resets processing state; retrieval must also reject stale document revisions.
- `tests/LearnAble.Tests/MaterialApiTests.cs` provides real HTTP test infrastructure through `AudioApiFactory`. Reuse it; older skill references saying no API test host exists are stale. Existing material tests cover reader permissions, publication and foreign-university isolation.
- DI is split across API `Extensions/ServiceRegistrationExtensions.cs`, Services `Extensions/BusinessServiceCollectionExtensions.cs` and Repositories `Extensions/RepositoryServiceCollectionExtensions.cs`; preserve this organization.

## Blocking domain decision

Confirm what `courseId` means and the authoritative student-to-course permission relation before adding database foreign keys or assistant routes. Options: Subject with curriculum-based authorization; explicit Student–Subject enrollment; another existing external roster. Do not infer learning access from exam registration or allow every student in a university by default.

## File-level implementation plan after that decision

1. Repositories: add `Entities/AssistantConversation.cs`, `AssistantMessage.cs`, `AssistantCitation.cs`, `AssistantToolInvocation.cs`, `KnowledgeChunk.cs`; corresponding configurations; focused `Interfaces/IAssistantRepository.cs` and implementation. Bind course relation to the confirmed domain. Carry UniversityId, immutable document revision and page/slide metadata. Add conversation ownership/course indexes, message ordering index and filtered published retrieval. Include tenant query filters and write validation in DbContext partials.
2. Repositories: choose an actual semantic-search provider. PostgreSQL is already the persistence provider; pgvector requires an explicit extension/provider setup. Do not label keyword OCR search as semantic search. Generate an additive EF migration and snapshot only after the domain/provider mapping is resolved; review generated operations without applying to a database.
3. Services: add `DTOs/LearningAssistant/AssistantDtos.cs`, `Interfaces/ILearningAssistantService.cs`, `IKnowledgeRetriever.cs`, `IExternalSearchService.cs`, `IAssistantModelClient.cs`, and implementations. Reauthorize every turn/history/delete, enforce owner and fixed course scope, validate optional material and slide context, retrieve only current published revisions. Preserve bounded follow-up history; persist a completed answer and its validated citations atomically. Reject fabricated source IDs and unverified URLs before responding.
4. Services: add `Settings/LearningAssistantSettings.cs` for model, request/token/context limits, evidence policy, timeout, web policy, trusted domains and budgets. Provider keys come from secret configuration. Log source IDs/tool outcomes/latency/usage without questions, private chunks or credentials. Select Responses and controlled search adapters after checking current official API contracts. External queries must never be assembled from retrieved private text or history.
5. API: add `Controllers/Me/LearningAssistantController.cs`, separate request/response models, mapper and FluentValidation validators. Reuse JWT and ApiResponse. Add create/list/history/delete/message routes, bounded paging, per-user/course rate limits and SSE events (`message.delta`, `sources`, `message.completed`, `error`). Validate/authorize before starting SSE; handle cancellation and generation failure without persisting a false completed answer.
6. Composition: register repositories/services/typed HTTP clients/options and assistant rate limiting through the existing extension files and Program pipeline as appropriate. Feature configuration must fail safely when providers are unavailable.
7. Tests: add `LearningAssistantServiceTests.cs`, `LearningAssistantApiTests.cs`, retrieval and adapter tests. Cover tenant/course/owner isolation, revoked access, unpublished/stale chunks, current-slide validation, course_only never calling web, auto fallback, provider failure, prompt injection as untrusted content, invalid citations, history bounds, deletion, rate limiting and SSE cancellation. InMemory does not verify PostgreSQL migration/vector behavior.
8. Documentation: record actual contracts, safe environment-variable names, ingestion chunk/revision contract, configuration, fixture evaluation scenarios and known deployment prerequisites. Phase A backend does not claim FE accessibility or NVDA/VoiceOver acceptance without a client and manual testing.

## Remaining configuration/product decisions

- Course identity and learning authorization are required before schema/API work.
- Vector provider and ingestion readiness: no page-aware semantic index exists yet. A test fixture can validate orchestration but cannot establish production retrieval readiness.
- External-search provider, allowed domains, per-course web policy and outbound-query privacy rules.
- Supported model, token prices, turn/day spend ceilings and language defaults. Do not hardcode a speculative model or invented usage cost.
- Conversation retention and provider data-handling policy. No raw audio storage or realtime/VieNeu dependency in Phase A.

No application code or migration has been added during this inspection. Existing untracked monitoring/documentation work is preserved.
