# Context bàn giao conversation — 2026-11-16

## Mục đích và yêu cầu gần nhất

Người dùng yêu cầu merge main vào branch hiện tại, xử lý conflict và push. Việc đó đã hoàn thành. Sau đó người dùng yêu cầu kiểm tra API bot assistant đã xong chưa; đã review và báo chưa sẵn sàng chạy thực tế. Yêu cầu mới nhất chỉ là lưu context vào Markdown để conversation sau tiếp tục, chưa yêu cầu triển khai các phần còn thiếu.

## Repository và quy tắc

- Workspace: `D:\FPTseason\Ky9\capstone\backend\Backend-LearnAble`.
- Backend .NET 8, PostgreSQL/Npgsql; giữ kiến trúc API → Services → Repositories.
- Đọc `AGENTS.md` và `.agents/skills/learnable-dotnet-backend/SKILL.md` trước khi làm backend; đọc references liên quan và feature tương tự trước khi sửa.
- Giữ namespaces `LearnAble.BE.*`, DI, mapping, JWT/ownership/tenant checks và `ApiResponse<T>`.
- Review chỉ báo findings, không tự sửa. Không apply migration/deploy chỉ để kiểm tra. Không in `.env`, secrets hoặc connection strings.
- Build chuẩn: `dotnet build LearnAble.BE.sln`. Test: `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj`. CI dùng Release.
- Có nhiều thay đổi local của người dùng; không xoá, ghi đè hoặc tự commit chúng. Không spawn sub-agent trừ khi có chỉ dẫn cho phép.

## Git — đã kiểm tra lại ngày 2026-11-16

- Branch: `feat/api-model-tts`.
- HEAD: `6a3518ef0818b5bdbe0152a1529d601787a41df2` (`feat: add personal keyboard shortcut CRUD`).
- Remote origin: `https://github.com/FPTU-CAPSTONE-FALL26-LearnAble/Backend-LearnAble.git`.
- Đã fetch origin, tạm stash toàn bộ tracked/untracked local work, merge `origin/main`: fast-forward từ `c764aac` lên `6a3518e`, không có conflict giữa committed branches.
- Khi restore stash, có một conflict tại `src/LearnAble.API/Middleware/ExceptionHandlingMiddleware.cs`. Đã giải quyết bằng cách giữ cả catch `UserShortcutException` từ main và catch `LearningAssistantException` từ local.
- Đã đưa index về unstaged và push thành công `HEAD -> origin/feat/api-model-tts` tại `6a3518e`. Không commit/push local assistant/monitoring work.
- Stash backup vẫn giữ: `stash@{0}: On feat/api-model-tts: codex-pre-main-merge-20261115`. Local work đã được apply; **không apply stash lần nữa một cách mù quáng**.
- Không còn unmerged paths tại lần kiểm tra sau push.

### Working tree hiện tại

Năm tracked files đang modified:

1. `src/LearnAble.API/Middleware/ExceptionHandlingMiddleware.cs`
2. `src/LearnAble.API/Program.cs`
3. `src/LearnAble.Repositories/Data/LearnAbleDbContext.Tenancy.cs`
4. `src/LearnAble.Repositories/Extensions/RepositoryServiceCollectionExtensions.cs`
5. `src/LearnAble.Services/Extensions/BusinessServiceCollectionExtensions.cs`

Nhiều untracked files thuộc assistant, monitoring và docs vẫn còn nguyên. Chạy `git status --short` để xem danh sách đầy đủ. Bao gồm `docs/bot-assistant/`, `docs/exam-session/`, assistant controller/models/validators, entities/configuration/repository/services/settings và tests. File bàn giao này cũng mới tạo, chưa commit.

## Assistant — phần đã có trong source local

Controller: `src/LearnAble.API/Controllers/Me/LearningAssistantController.cs`.

Base route: `/api/v1/me/learning-assistant/conversations`; yêu cầu Student JWT và rate-limit policy `learning-assistant`.

| Method | Route tương đối | Chức năng |
| --- | --- | --- |
| POST | `/` | Tạo hội thoại theo courseId |
| GET | `/?courseId=...` | Liệt kê hội thoại, có paging |
| GET | `/{conversationId}/messages` | Lịch sử, có paging |
| DELETE | `/{conversationId}` | Soft delete |
| POST | `/{conversationId}/messages` | Hỏi đáp JSON hoặc SSE khi `stream=true` |
| POST | `/{conversationId}/messages/{messageId}/audio` | TTS câu trả lời đã hoàn thành |

- SSE hiện **buffer toàn bộ đáp án sau khi generate/validate**, sau đó phát `sources`, `message.delta`, `message.completed`; không phải token streaming trực tiếp từ provider.
- `LearningAssistantService`: owner/tenant/current access checks, history bounds, quota, pending turn, citation validation, failure/interrupted states.
- Hiện `courseId` được map sang `SubjectId`; quyền học dựa vào StudentProfile + CurriculumSubject, tài khoản active và enrollment Studying. Đây là chính sách đã được code; tài liệu readiness cũ vẫn ghi cần xác nhận domain policy.
- `CourseKnowledgeRetriever`: lấy published/current-revision chunks, cosine similarity trong memory, giới hạn candidate mặc định 1000; vượt giới hạn trả unavailable. Chưa phải pgvector index.
- `OpenAiAssistantClient`: embeddings, Responses structured output, controlled web search/trusted domains, timeout và circuit breaker. Review vừa rồi không kiểm chứng live provider hoặc đối chiếu contract provider hiện hành.
- `auto`/`web_enabled` chỉ gọi web khi cấu hình cho phép và request có `publicSearchQuery`; `course_only` không gọi web.
- TTS có cache/private signed URL, kiểm tra lại quyền và source; `SpeechEnabled` mặc định false. Retention worker chưa purge audio objects; cần lifecycle storage theo tài liệu.
- Có entities/configuration cho AssistantConversation, AssistantMessage, AssistantCitation, AssistantToolInvocation, KnowledgeChunk; tenant filters/write checks và DI đã được thêm local.

## Các blocker đã phát hiện

### 1. Build local hiện tại thất bại — ưu tiên cao nhất

File `src/LearnAble.Repositories/Data/LearnAbleDbContext.Tenancy.cs`, hàm `UniversitiesOfAsync(object entity, CancellationToken cancellationToken)` khoảng dòng 116.

Các case assistant mới dùng tên `ct`, nhưng hàm sau merge dùng `cancellationToken`. Build báo **9 lỗi CS0103** tại dòng 130, 131, 134, 139, 143, 147, 151, 152, 153. Cần sửa các tham chiếu cancellation token phù hợp, rồi build lại để phát hiện lỗi tiếp theo nếu có.

Đây là lỗi tương thích local sau merge mà lần verification committed branch không bao phủ. Review đã báo người dùng, chưa sửa source.

### 2. Chưa có migration assistant

Đã tìm trong `src/LearnAble.Repositories/Migrations`: chưa có schema assistant/knowledge chunk trong migrations/snapshot. Configuration mới nằm tại `src/LearnAble.Repositories/Configurations/AssistantConfiguration.cs`. Database chỉ tạo bằng migrations hiện tại chưa được cung cấp các bảng mới qua repository.

Chưa kiểm tra schema database đang deploy; không khẳng định trạng thái live DB. Nếu làm tiếp, generate/review migration, không tự apply vào live DB.

### 3. Chưa có ingestion/indexing tạo dữ liệu retrieval

Search source chỉ thấy KnowledgeChunk được đọc và query embeddings được tạo; chưa thấy production pipeline extract → chunk → embed tài liệu → persist/publish chunks. Tests tự seed chunks/embeddings fixture.

Do đó API đã có retrieval orchestration nhưng chưa chứng minh luồng upload tài liệu → bot trả lời theo tài liệu hoạt động end-to-end. Ingestion là dependency riêng trong spec.

### 4. Chưa xác minh kết nối thực tế

- Chưa gọi OpenAI, TTS hoặc storage thật.
- `LearningAssistantSettings.Model` mặc định rỗng; cần cấu hình model và `OPENAI_API_KEY`/options. Không đọc/in secret values để bàn giao.
- Web cần bật `WebEnabled` và trusted domains; speech cần `SpeechEnabled`, TTS và private storage.
- Chưa kiểm thử PostgreSQL relational/concurrency cho assistant; test hiện có dùng mocks/InMemory.
- Chưa xác nhận frontend, screen-reader acceptance hoặc production deployment.

## Verification đã thực sự chạy

### Khi local work đang stash — chỉ committed branch `6a3518e`

- `dotnet build LearnAble.BE.sln`: PASS, 2412 warnings, 0 errors.
- `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --no-restore`: PASS, **626 passed / 42 skipped / 0 failed**, total 668. Skipped tests thuộc PostgreSQL integration.
- **Không dùng kết quả này để nói assistant tests pass**: assistant source/tests lúc đó đang stash.

### Sau restore local work — review assistant

- `dotnet build LearnAble.BE.sln --no-restore -v:q -clp:ErrorsOnly`: FAIL, 9 CS0103 nói trên.
- `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --no-restore --filter "FullyQualifiedName~LearningAssistant|FullyQualifiedName~AssistantSpeech" -v:q -clp:ErrorsOnly`: bị chặn ở compile bởi cùng 9 lỗi; tests chưa chạy được.
- Một số lệnh cần escalation do sandbox chặn `.git` writes hoặc NuGet config trong user profile. Đã retry bằng approval phù hợp; không lách sandbox.

## Files nên đọc khi tiếp tục

- `docs/bot-assistant/LearnAble_Blind_Student_AI_Assistant_Spec.md`: scope, phases, Definition of Done.
- `docs/bot-assistant/implementation-readiness.md`: audit/plan ngày 2026-11-11, **đã cũ một phần** (vẫn ghi chưa có code); dùng làm lịch sử và quyết định domain cần xác nhận.
- `docs/bot-assistant/speech-api.md`: contract/config/limitations TTS.
- `src/LearnAble.Services/Implementations/LearningAssistantService.cs`
- `src/LearnAble.Services/Implementations/OpenAiAssistantClient.cs`
- `src/LearnAble.Services/Implementations/CourseKnowledgeRetriever.cs`
- `src/LearnAble.Services/Implementations/AssistantSpeechService.cs`
- `src/LearnAble.Repositories/Implementations/AssistantRepository.cs`
- `src/LearnAble.Repositories/Configurations/AssistantConfiguration.cs`
- `src/LearnAble.Services/Extensions/LearningAssistantServiceCollectionExtensions.cs`
- `tests/LearnAble.Tests/LearningAssistantTests.cs`
- `tests/LearnAble.Tests/LearningAssistantApiTests.cs`
- `tests/LearnAble.Tests/LearningAssistantProviderTests.cs`
- `tests/LearnAble.Tests/AssistantSpeechTests.cs`

Các tests đã viết bao gồm authorization/owner/course isolation, revoked access, stale chunks, citations, web fallback/privacy, provider failures, quota, history, SSE và speech cache. Chúng chưa được xác nhận pass trên working tree hiện tại.

## Hướng tiếp theo nếu người dùng yêu cầu hoàn thiện

1. Kiểm tra lại status và source vì có thể có thay đổi mới; giữ nguyên local work không liên quan.
2. Sửa lỗi cancellation token, build và chạy nhóm test assistant; xử lý lỗi có thật tiếp theo.
3. Xác nhận business policy courseId/Subject/curriculum nếu cần thay đổi quyền truy cập.
4. Bổ sung/review migration assistant, không tự apply database.
5. Hoàn thiện ingestion/chunk/embedding và versioned publish/reindex contract.
6. Kiểm thử PostgreSQL trên DB disposable được chỉ định; kiểm thử provider thật khi có cấu hình và phạm vi được cho phép.
7. Chỉ commit/push phần assistant khi người dùng yêu cầu; yêu cầu push trước đó đã hoàn tất cho merge main, không tự coi là yêu cầu publish mọi local work về sau.

Kết luận đã báo người dùng: **phần lớn code API đã có nhưng chưa hoàn tất để chạy thực tế**. Không đưa tỷ lệ hoàn thành hoặc cam kết production-ready khi chưa có bằng chứng.
