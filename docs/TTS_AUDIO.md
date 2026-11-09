# Sinh audio TTS cho câu hỏi và đáp án

Backend tự sinh file đọc (WAV) cho từng câu hỏi và từng đáp án bằng service FastAPI VieNeu-TTS
(tài liệu service: `docs/TTS_API.md` trong repo `VieNue-LoRA`). Audio được sinh sẵn và lưu S3,
nên lúc thi không phụ thuộc vào TTS.

## Luồng

1. Giảng viên tạo câu hỏi (`POST /questions`, `POST /questionoptions`) hoặc import Excel
   (`POST /subjects/{id}/questions/import`). Cùng transaction đó, backend thêm một dòng `Pending`
   vào bảng `question_audio_generation` cho câu hỏi và cho **từng** đáp án, rồi trả về ngay.
   Request không gọi TTS.
2. Job nền `AudioGenerationWorker` (chỉ chạy khi `Tts:Enabled=true`):
   - lấy tối đa `BatchSize` đoạn đến hạn;
   - gọi `GET /health`; nếu chưa sẵn sàng thì giữ nguyên `Pending` và chờ `UnavailableDelaySeconds`;
   - xử lý **tuần tự** từng đoạn: `Processing` → `POST /v1/tts` → upload `audio/tts/{X-Cache-Key}.wav`
     (bỏ qua upload nếu object đã tồn tại) → ghi vào `question_audio` / `question_option_audio`
     → `Ready`.
3. Audio `Ready` dùng lại toàn bộ luồng có sẵn: kích hoạt câu hỏi, đóng băng đề thi (copy sang
   prefix `exam/`), và thí sinh nhận presigned URL qua các endpoint exam attempt.

Đoạn đáp án chỉ đọc đúng nội dung đáp án, không thêm "Đáp án B", vì thứ tự đáp án được xáo trộn
theo từng lượt thi.

## Trạng thái và xử lý lỗi

| Tình huống | Kết quả |
|---|---|
| FastAPI tắt, không kết nối được, `503` (đang nạp model), lỗi gateway `502`/`504`/`429`/`52x`/`530` (ví dụ Cloudflare Tunnel khi laptop tắt) | Giữ `Pending`, **không** tính lần thử, thử lại sau `UnavailableDelaySeconds` |
| `401` sai API key | Như trên, kèm log lỗi cấu hình |
| S3 lỗi | Như trên |
| `500`, timeout khi sinh | Tính 1 lần thử, chờ `RetryBaseDelaySeconds × 2^(n-1)` (tối đa `MaxRetryDelaySeconds`); đủ `MaxAttempts` thì `Failed` |
| `422` (text rỗng hoặc dài hơn 2000 ký tự), `400` (voice sai) | `Failed` ngay |
| Worker chết khi đang `Processing` | Đoạn được nhận lại sau `TimeoutSeconds + LeaseMarginSeconds` |
| Dừng ứng dụng giữa chừng | Đoạn đang xử lý trở về `Pending`, không tính lần thử |

Các quy tắc khác:

- **Sửa nội dung** câu hỏi hoặc đáp án thì đoạn đó về `Pending`. Kết quả TTS của nội dung cũ đang
  chạy dở sẽ bị bỏ, nhờ cột `version` (concurrency token).
- **Upload MP3 thủ công** (`PUT .../audio`) thì đoạn chuyển `Ready`, TTS không ghi đè.
- **Xoá audio** (`DELETE .../audio`) của một đoạn `Ready` thì đoạn đó về `Pending` để sinh lại.
- **Kích hoạt câu hỏi và chọn câu vào đề bị chặn** khi còn đoạn `Pending`/`Processing`/`Failed`.
  Nhờ vậy câu đã sửa không thể được duyệt với audio đọc nội dung cũ. Khi TTS đang tắt, sau khi sửa
  nội dung phải upload lại MP3 (kể cả đúng file cũ) thì mới kích hoạt được.
- Object `audio/tts/*.wav` dùng chung theo nội dung (cùng text, giọng và model thì cùng key), nên
  các luồng xoá/thay audio theo câu hỏi **không xoá** chúng. Object cũ không còn được dùng sẽ nằm
  lại trong bucket; có thể dọn sau bằng S3 lifecycle.
- Câu hỏi tạo trước khi có tính năng này không tự vào hàng đợi, để tránh dồn TTS lúc deploy. Dùng
  endpoint retry với `includeMissing=true` để xếp hàng các đoạn chưa có audio.

## API (giảng viên)

| Method | Đường dẫn | Quyền | Mô tả |
|---|---|---|---|
| `GET` | `/api/v1/question-audio-generation/summary?subjectId=&topicId=&examTypeId=` | Lecturer, Examiner | Đếm `ready/pending/processing/failed/missing` và danh sách đoạn `Failed` (tối đa 200) |
| `GET` | `/api/v1/question-audio-generation/questions/{questionId}` | Lecturer, Examiner | Trạng thái câu hỏi và từng đáp án |
| `POST` | `/api/v1/question-audio-generation/retry` | Lecturer | Body `{ "subjectId" \| "questionId", "topicId"?, "examTypeId"?, "includeMissing": true }`, trả `202` với `{ requeued, queued }` |

Phạm vi dữ liệu theo trường đại học trong token, giống các API câu hỏi khác. Thí sinh **không** có
endpoint mới. Audio đến tay thí sinh qua exam attempt, dưới dạng presigned URL của bản đã đóng băng.

## Cấu hình

`appsettings.json` chứa giá trị mặc định. Khi deploy, đặt qua biến môi trường. `docker-compose.yml`
đã map sẵn các biến này từ `/opt/learnable/.env`.

| Biến `.env` (compose) | Khoá cấu hình | Mặc định | Ghi chú |
|---|---|---|---|
| `TTS_ENABLED` | `Tts:Enabled` | `false` | Bật worker. Khi tắt, câu hỏi vẫn vào `Pending` |
| `TTS_BASE_URL` | `Tts:BaseUrl` | — | Ví dụ `http://10.0.1.20:8000` hoặc URL Cloudflare Tunnel. Bắt buộc khi bật |
| `TTS_API_KEY` | `Tts:ApiKey` | — | Trùng `VIENEU_API_KEY`. **Không** ghi vào appsettings |
| `TTS_VOICE` | `Tts:Voice` | rỗng = giọng mặc định | |
| `TTS_TIMEOUT_SECONDS` | `Tts:TimeoutSeconds` | `300` | Một đoạn mất ~12 s trên GPU, có thể vài phút trên CPU |
| `TTS_MAX_ATTEMPTS` | `Tts:MaxAttempts` | `5` | |
| — | `Tts:BatchSize`, `PollIntervalSeconds`, `UnavailableDelaySeconds`, `RetryBaseDelaySeconds`, `MaxRetryDelaySeconds`, `LeaseMarginSeconds`, `HealthTimeoutSeconds` | xem appsettings | Đặt bằng `Tts__<Tên>` nếu cần |
| `STORAGE_PROVIDER` | `Storage:Provider` | `S3` | `Local` lưu file vào `Storage:LocalRootPath` (mặc định `storage-local/`) cho dev/test |
| `AWS_S3_BUCKET`, `AWS_REGION`, `AWS_S3_AUDIO_PREFIX` | (có sẵn) | `learnanble`, `ap-southeast-2`, `audio` | Dùng chung với audio upload tay. Key TTS: `{prefix}/tts/{sha256}.wav` |

Credentials S3 lấy theo default chain của AWS SDK (IAM role của EC2 hoặc biến `AWS_*`), không nằm
trong code hay appsettings. Bucket để private. Presigned URL cho giảng viên nghe thử có hạn 10 phút;
thí sinh nhận URL theo hạn của luồng exam attempt hiện có.

Lưu ý với `Storage:Provider=Local`: URL đọc là `file://` trên máy chạy API. Dùng để kiểm tra file
trên máy dev, trình duyệt ở máy khác không mở được. Provider này thay cả lưu trữ tài liệu và audio
đề thi.

Chạy local với FastAPI trên cùng máy, thêm vào `.env` ở gốc repo:

```dotenv
Tts__Enabled=true
Tts__BaseUrl=http://localhost:8000
Tts__ApiKey=<VIENEU_API_KEY>
Storage__Provider=Local
```

## Database

Migration `AddQuestionAudioGeneration` tạo bảng `question_audio_generation`. Mỗi đoạn một dòng: dòng
câu hỏi có `option_id` null, dòng đáp án có `option_id`. Bảng có unique index cho từng loại, xoá
cascade theo câu hỏi/đáp án, và index `(status, next_attempt_at)` cho worker. Các cột: `status`,
`content_sha256`, `attempt_count`, `last_error`, `next_attempt_at`, `locked_until`,
`audio_storage_key`, `audio_duration_seconds`, `tts_cache_key`, `voice`, `model_version`,
`created_at`, `updated_at`, `version`.

> [!IMPORTANT]
> Chạy migration này trên database production **trước** khi code được deploy. Sau khi deploy, tạo, sửa
> và import câu hỏi đều ghi vào bảng mới, còn kích hoạt câu hỏi và chọn câu vào đề đều đọc bảng này.
> Thiếu bảng thì toàn bộ luồng soạn câu hỏi lỗi, không chỉ phần TTS. CD hiện tự deploy `main` nhưng không
> chạy migration.

Áp dụng migration là một bước deploy riêng:

```powershell
dotnet ef database update --project src/LearnAble.Repositories --startup-project src/LearnAble.Repositories
```

Worker chạy ngoài HTTP request nên không có claim trường đại học. Nó dùng một DbContext riêng,
không có phạm vi request (`AudioGenerationJobRepository`), và chỉ ghi trạng thái TTS cùng audio của
chính đoạn đang xử lý.
