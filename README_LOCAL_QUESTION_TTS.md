# Local TTS cho câu hỏi và đáp án

## Tạo job

Gọi bằng JWT của Lecturer đã tạo câu hỏi:

```http
POST /api/v1/lecturer/questions/{questionId}/audio/generate
Authorization: Bearer <lecturer-jwt>
Content-Type: application/json
```

```json
{
  "idempotencyKey": "7d067ca9-fd61-477f-8dba-220e6056a820",
  "includeOptions": true,
  "force": false,
  "language": "vi"
}
```

API trả `202` với `ApiResponse.data` là danh sách `{ jobId, questionId, optionId, status }`.
`optionId = null` là lời đọc câu hỏi. Mỗi lựa chọn đáp án có một job riêng; nội dung
đáp án tham khảo của câu tự luận không nằm trong danh sách này.

- `includeOptions` mặc định là `true`. Đặt `false` để chỉ xử lý câu hỏi.
- `force` mặc định là `false`: giữ audio Ready đã có và job Local Agent đang chờ/chạy.
  Đặt `true` với UUID mới để tạo lại; lease cũ sẽ mất hiệu lực.
- Dùng lại UUID khi gửi lại cùng request. Sau khi sửa nội dung hoặc thay đổi lựa chọn
  generate, dùng UUID mới. UUID được dùng trong phạm vi các segment của câu hỏi;
  sau khi segment bị reset do sửa nội dung/retry, request cũ không còn được lưu.
- Giọng đọc, tốc độ tổng hợp `1.0` và model lấy từ cấu hình `LocalTts` của BE.
- `language` nhận `vi` (mặc định) hoặc `en`; `voiceId` có thể bỏ trống để chọn
  giọng đầu tiên được cấu hình cho ngôn ngữ đó. Gọi `GET /api/v1/lecturer/tts-options`
  và dùng danh sách `data.questionVoices` để tạo ô chọn giọng trên giao diện câu hỏi.
  Các trường options cũ vẫn dành cho luồng audio tài liệu.
- Khi đổi giọng của job đang chờ/chạy hoặc audio Local Agent đã Ready, dùng UUID
  mới và `force: true`. Dùng lại UUID với giọng khác trả `409`.
- Câu hỏi phải thuộc Lecturer hiện tại và chưa Archived. Narration phải có từ 1
  đến 100000 ký tự. Lời đọc câu hỏi bao gồm mô tả hình theo quy tắc đang có của BE.

Xem trạng thái bằng `GET /api/v1/question-audio-generation/questions/{questionId}`.
API `POST /api/v1/question-audio-generation/retry` tiếp tục retry được các segment
Local Agent đã Failed hoặc thiếu audio. Trường `workerEnabled` trên API trạng thái
phản ánh BE TTS worker; Local Agent vẫn có thể nhận job khi trường này là `false`.

## Agent nhận và hoàn tất job

Agent đăng ký bằng JWT của Lecturer và dùng token thiết bị cho các API sau:

```http
POST /api/v1/tts-agents/jobs/claim
Authorization: TtsAgent <device-token>
```

Ví dụ `ApiResponse.data` của job câu hỏi:

```json
{
  "jobId": "06141097-a7d9-4d26-94ad-6605eb22fa55",
  "slideId": null,
  "jobType": "Question",
  "questionId": "25b7f67d-a969-4562-8778-a72d1cc3e662",
  "optionId": null,
  "leaseToken": "64 hexadecimal characters returned by BE",
  "leaseExpiresAt": "2026-11-25T10:03:00Z",
  "textSnapshot": "Nội dung cần đọc",
  "voiceId": "learnable_vi",
  "speed": 1,
  "modelId": "vieneu-learnable",
  "modelVersion": "ngoc-huyen-kaggle-20261108"
}
```

`jobType` có các giá trị `MaterialSlide`, `Question`, `QuestionOption`.
Job tài liệu vẫn có `slideId`; job câu hỏi/đáp án có `questionId` và có thể có
`optionId`. Agent cần chấp nhận `slideId = null` và dùng `jobId` cho các bước sau.
Model version của Agent phải khớp cấu hình BE. Mỗi Agent giữ tối đa một lease
đang chạy, tính chung cả job tài liệu và câu hỏi. Job tài liệu được xét trước.
Khi hết job phù hợp, `data` là `null`.

1. Tổng hợp WAV từ `textSnapshot` bằng model/voice đã nhận.
2. Trong lúc chạy, gọi `POST /api/v1/tts-jobs/{jobId}/heartbeat` với
   `{ "leaseToken": "..." }` để gia hạn lease.
3. Gọi `POST /api/v1/tts-jobs/{jobId}/upload-url` với cùng body, rồi `PUT` WAV
   lên URL trả về, theo hợp đồng upload đang dùng cho audio tài liệu.
4. Gọi `POST /api/v1/tts-jobs/{jobId}/complete` với cùng body. BE kiểm tra WAV,
   lưu file và cập nhật `QuestionAudio` hoặc `QuestionOptionAudio` thành Ready.
   Có thể gửi lại complete cho lease đã hoàn tất.
5. Nếu tổng hợp thất bại, gọi `POST /api/v1/tts-jobs/{jobId}/fail` với
   `{ "leaseToken": "...", "retryable": true }`. BE retry tới giới hạn
   `LocalTts:MaxAttempts`.

Các API ở bước 2–5 đều dùng `Authorization: TtsAgent ...`. Lease hết hạn, nội dung
đã sửa, audio đã được upload thủ công hoặc request force mới sẽ làm kết quả cũ
bị từ chối. Audio câu hỏi mới làm mất phê duyệt của câu hỏi Active theo quy tắc
hiện có; không có bước approve audio tài liệu trong luồng này.

## Database

Migration `AddLocalQuestionTts` thêm năm cột nullable vào `question_audio_generation`.
Migration cần được triển khai trước khi chạy BE mới. Việc tạo migration không áp
dụng thay đổi vào database. Job được generate qua API này sẽ được xử lý bởi Local
Agent; BE TTS worker bỏ qua chúng. Các segment chưa chuyển sang Local Agent vẫn
đi theo luồng BE worker hiện tại.

## Cấu hình giọng cho câu hỏi

Giọng Việt mặc định vẫn lấy từ `LocalTts:VoiceId`, `ModelId`, `ModelVersion`.
Thêm từng giọng qua `LocalTts:QuestionVoices` với bốn thuộc tính `Language`,
`VoiceId`, `ModelId`, `ModelVersion`. Có thể cấu hình qua biến môi trường:

```text
LocalTts__QuestionVoices__0__Language=en
LocalTts__QuestionVoices__0__VoiceId=english_voice
LocalTts__QuestionVoices__0__ModelId=english-model
LocalTts__QuestionVoices__0__ModelVersion=english-v1
```

Với Docker Compose (CD), container chỉ nhận các biến được liệt kê trong mục `environment:` của
`docker-compose.yml`. Giọng/model mặc định được ánh xạ sẵn và đặt trong `/home/ubuntu/apps/learnable/Backend-LearnAble/.env`:

```text
LOCAL_TTS_MODEL_ID=vieneu-learnable
LOCAL_TTS_MODEL_VERSION=ngoc-huyen-kaggle-20261108
LOCAL_TTS_VOICE_ID=learnable_vi
```

Bỏ trống thì dùng đúng các giá trị trên. `LOCAL_TTS_MODEL_VERSION` phải trùng `modelVersion` của gói
model mà Agent đã cài, nếu không Agent vẫn kết nối nhưng không nhận được job. `QuestionVoices` chưa
được ánh xạ: thêm vào `environment:` cùng lúc với lúc phát hành model tiếng Anh, vì giá trị rỗng làm
BE không khởi động được.

Các tên giọng/model/version trên chỉ là ví dụ, phải thay bằng giá trị thực tế trong
bộ model mà Agent đã cài. BE không tự tải model từ Hugging Face hoặc fine-tune.
Chưa cấu hình model tiếng Anh thì API từ chối request `language: en`; options cũng
không liệt kê giọng Anh. Chọn `en` không dịch nội dung câu hỏi hay mô tả hình ảnh.

Job lưu ngôn ngữ, model, phiên bản và voice tại thời điểm generate. Đổi cấu hình
BE không đổi model của job đã tạo. Sửa nội dung/retry giữ lựa chọn giọng của job.
Migration `AddQuestionTtsVoiceSelection` thêm hai cột nullable để lưu thông tin này;
cần áp dụng trước khi khởi động BE mới. Migration chưa được tự động áp dụng.

Claim của câu hỏi/đáp án có thêm `language`. Agent cũ chỉ khai báo `modelVersion`
vẫn có thể nhận job khớp phiên bản đó. Agent hỗ trợ nhiều model có thể gửi
`capabilities` là một chuỗi JSON qua register/heartbeat:

```json
{"models":[{"modelId":"english-model","modelVersion":"english-v1"}]}
```

Khi có mảng `models`, BE chỉ giao job câu hỏi khớp cả model ID và phiên bản trong
mảng. Agent phải tự nạp đúng model, giọng và xử lý ngôn ngữ từ job; BE không thể
xác nhận một model đọc tiếng Anh tốt chỉ từ chuỗi capabilities. Hỗ trợ nhiều model
của API này cần phần triển khai tương ứng trong source TTS Agent.

### Model VieNeu được trao đổi trong phiên này

Repo [blaze-voice-ai/vienue-v3-turbo-enhanced](https://huggingface.co/blaze-voice-ai/vienue-v3-turbo-enhanced)
mô tả bản fine-tune cho nhân bản giọng tiếng Việt. Model card yêu cầu đường GPU
chạy fp32, có hướng dẫn nhận giọng mẫu qua `ref_audio`; không công bố đánh giá
riêng đủ để kết luận chất lượng câu hỏi hoàn toàn bằng tiếng Anh.

Để thử tiếng Anh trước khi chuẩn bị dataset, có thể đánh giá
[pnnbao-ump/VieNeu-TTS-v3-Turbo](https://huggingface.co/pnnbao-ump/VieNeu-TTS-v3-Turbo),
model gốc công bố hỗ trợ Anh–Việt và clone giọng từ đoạn mẫu 3–8 giây. Cần nghe thử
câu hỏi/đáp án thực tế, số, viết tắt và thuật ngữ môn học trước khi cấu hình thành
giọng dùng trong hệ thống. Đây là phương án thử nghiệm, chưa phải kết quả đo
chất lượng trên dữ liệu LearnAble. Việc fine-tune trên Kaggle chưa được thực hiện.
