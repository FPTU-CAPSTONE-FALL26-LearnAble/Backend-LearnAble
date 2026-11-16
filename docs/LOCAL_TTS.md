# Local TTS cho học liệu giảng viên

## Phạm vi triển khai

Giữ ba project API → Services → Repositories. Luồng question/exam TTS và assistant speech hiện có không bị thay thế. Riêng audio học liệu được tạo trên máy giảng viên bởi CLI outbound; backend chỉ quản lý nội dung, job và S3.

PDF được tách trang bằng PdfPig trong upload parser hiện có. Mỗi trang giữ `OriginalText` bất biến và `TtsText` có thể sửa; trang trống được đánh dấu cần nhập lời đọc thủ công. Không thêm OCR giả hoặc bật PPT/PPTX khi chưa có parser. DOC/DOCX vẫn dùng API upload cũ nhưng chưa có audio theo trang. PDF có sẵn có thể PUT lại file, kể cả byte-identical, để bổ sung các trang; không tự đọc hàng loạt file S3 hoặc backfill database.

Model Kaggle nằm tại `D:/FPTseason/Ky9/capstone/VieNue-LoRA/finetune/output/kaggle/vieneu-lora/ngoc_huyen-full-20261108-1234-s42/best_adapter`. Đã kiểm tra config LoRA, preset giọng, `standard.py`, `base.py`, `factory.py` và ví dụ inference. Agent dùng standard PyTorch/PEFT, không mode ONNX mặc định của SDK. Xem [cài agent và package](../tts-agent/README.md).

Sibling web frontend hiện dùng React 19/Vite/TypeScript, HTTP client `src/api/client.ts`, chưa có feature học liệu. Để có workflow web mà không sửa repo ngoài workspace này, giao diện giảng viên được thêm trực tiếp tại **`/local-tts/index.html`** do API phục vụ. Nó dùng JWT hiện có, không lưu token vào localStorage và không đưa device token lên browser. API contract dưới đây cũng dùng được khi tích hợp vào React sau này.

## Cấu hình và database

Migration **`20261116173217_AddLocalMaterialTts`** thêm `material_slide`, `slide_audio`, `tts_generation_job`, `tts_agent_registration`. Có Up/Down/designer/snapshot, không áp dụng migration hay deploy trong phiên triển khai. Review và áp dụng qua quy trình database bình thường trên môi trường đã chỉ định.

```dotenv
LocalTts__ModelId=vieneu-learnable
LocalTts__ModelVersion=ngoc-huyen-kaggle-20261108
LocalTts__VoiceId=learnable_vi
LocalTts__LeaseSeconds=180
LocalTts__MaxAttempts=3
LocalTts__AllowSmokeModel=false
```

Dùng lại cấu hình S3/region/IAM hiện có của backend. Agent cần API HTTPS. Audio dùng S3 private kể cả khi storage khác được đặt Local vì presigned PUT yêu cầu S3. Không đổi provider PostgreSQL. EF tooling dùng repository làm cả project và startup vì API không tham chiếu EF Design:

```powershell
dotnet ef migrations add <Name> --project src/LearnAble.Repositories --startup-project src/LearnAble.Repositories
```

Không cần chạy lệnh trên để dùng migration đã có; đó là cách sinh migration mới khi phát triển.

## API contract

Prefix `/api/v1`, response theo `ApiResponse<T>`. Lecturer routes dùng JWT và kiểm tra uploader ownership cùng university scope. Agent routes dùng **`Authorization: TtsAgent <token>`**; JWT giảng viên không claim được job và device token không gọi được lecturer endpoints. Swagger khai báo riêng scheme này.

| Method | Route | Chức năng |
| --- | --- | --- |
| GET | `/lecturer/tts-options` | Model/voice/tốc độ tổng hợp đang hỗ trợ |
| GET | `/lecturer/materials/{materialId}/slides` | Trang theo thứ tự, lời đọc, lịch sử và published pointer |
| PATCH | `/lecturer/slides/{slideId}/tts-text` | `{ "text": "..." }`, tối đa 100000 ký tự |
| POST | `/lecturer/slides/{slideId}/audio/generate` | Xếp job, trả 202 |
| POST | `/lecturer/slides/{slideId}/audio/regenerate` | Cùng contract, UUID mới tạo version mới |
| POST | `/lecturer/materials/{materialId}/audio/generate` | Chọn trang hoặc tất cả có lời đọc; 202, batch ID và jobs |
| GET | `/lecturer/tts-jobs/{jobId}` | Trạng thái và mã lỗi an toàn |
| GET | `/lecturer/tts-batches/{batchId}` | Trạng thái các job của batch trong một request |
| POST | `/lecturer/tts-jobs/{jobId}/cancel` | Hủy job chưa complete, vô hiệu lease |
| GET | `/lecturer/slides/{slideId}/audio/versions` | Lịch sử phiên bản |
| GET | `/lecturer/slides/{slideId}/audio/{audioId}/playback-url` | URL nghe thử 5 phút |
| POST | `/lecturer/slides/{slideId}/audio/{audioId}/approve` | Chọn bản hoàn tất làm audio công bố |
| GET / DELETE | `/lecturer/tts-agents` / `/lecturer/tts-agents/{id}` | Xem máy / thu hồi token |
| POST | `/tts-agents/register` | JWT lecturer: deviceName, agentVersion, modelVersion, capabilities |
| POST | `/tts-agents/heartbeat` | Device: modelVersion, capabilities |
| POST | `/tts-agents/jobs/claim` | Một job phù hợp model hoặc null |
| POST | `/tts-jobs/{id}/heartbeat` | `{ "leaseToken": "..." }` gia hạn lease |
| POST | `/tts-jobs/{id}/upload-url` | Lease body, PUT 2 phút, `Content-Type: audio/wav` |
| POST | `/tts-jobs/{id}/complete` | Lease body; xác minh file chỉ định trước khi READY |
| POST | `/tts-jobs/{id}/fail` | leaseToken + retryable; không nhận raw exception message |
| GET | `/student/materials/{id}/slides` | ID/thứ tự/availability; không trả draft text hay lịch sử |
| GET | `/student/slides/{id}/audio/playback-url` | Bản published hoặc availability `NotGenerated` |

Generate body là `{ "text": null, "voiceId": "learnable_vi", "speed": 1, "idempotencyKey": "uuid" }`. Null text dùng lời đã lưu; supplied text được chụp vào job. Generation từ chối lời đọc rỗng. Batch body dùng `slideIds` (null = tất cả trang có lời đọc), voiceId, speed, idempotencyKey. Giữ UUID khi retry cùng request; tham số khác với cùng UUID trả conflict.

## Trạng thái, quyền và dữ liệu

PostgreSQL advisory lock theo lecturer trong transaction bảo vệ cấp version, idempotency, claim, device limit và approve. Một pointer `PublishedAudioId` trên trang là nguồn xác định audio hiện tại; các bản từng approved giữ timestamp để làm lịch sử. Regenerate/fail không đổi pointer. Trang được nhận diện theo material + source SHA-256 + page number để giữ lịch sử khi thay file. API/student chỉ đọc trang thuộc source hash hiện hành.

Job: PENDING → PROCESSING → UPLOADING → COMPLETED; FAILED/CANCELLED là trạng thái kết thúc. Audio: PENDING → GENERATING → READY_FOR_REVIEW → APPROVED, hoặc FAILED. Lease hết hạn được claim lại với số lần tối đa; job của source đã thay bị hủy. Claim chỉ trả job của lecturer sở hữu máy và đúng model version. Mỗi máy tối đa một job hoạt động, mỗi lecturer tối đa năm credential còn hiệu lực và 1000 job chờ/đang chạy.

Credential random tồn tại tám giờ; database chỉ giữ SHA-256. Authentication kiểm tra token expiry/revocation, user role/status, university, security version và password-change requirement. Repository vẫn kiểm tra session khi ghi. Rate limit 120 request/phút/caller trên mỗi API process; cần gateway nếu muốn quota chung cho cluster. Batch polling tránh gọi riêng từng job.

PUT chỉ nhắm `tts-staging/`; backend kiểm tra type/size, đọc tối đa 32 MB, xác minh PCM16 WAV và tính duration từ data. Sau đó ghi đúng bytes đã kiểm tra vào final key mới mà thiết bị không có PUT grant. Vì vậy PUT URL còn hạn không thể thay audio đã duyệt. Không nhận arbitrary object key, duration, URL hay lecturer ID làm bằng chứng complete.

Sinh viên dùng quyền xem material hiện có: published material trong university; không mở rộng sang draft hoặc tài liệu university khác. Các phiên bản audio chưa duyệt không có route playback cho sinh viên. Source file cũng phải được publish bằng material endpoint hiện có.

S3 cần Block Public Access và IAM GET/PUT cho các prefix liên quan. Đặt lifecycle expire `tts-staging/` sau một ngày. Final versions được giữ; không tự xóa bản approved/superseded. Upload final xong nhưng database fail có thể để orphan: operator đối chiếu với `SlideAudio.ObjectKey` sau safety window trước khi dọn, không xóa object còn được tham chiếu. Không cache dùng chung giữa lecturer.

## Kiểm tra thủ công

1. Review migration, áp dụng vào database thử nghiệm được chỉ định và cấu hình private S3/API HTTPS. Không dùng database đang phục vụ thật để kiểm tra concurrency.
2. Mở `/local-tts/index.html`, đăng nhập lecturer, chọn chủ đề và tải PDF. Kiểm tra thứ tự trang, original text và trang ảnh trống.
3. Ghép máy/chạy CLI theo README. Khi máy offline, xếp một job/batch và kiểm tra trạng thái chờ; bật agent để nó tự nhận lại.
4. Nghe thử, duyệt audio và công bố material. Dùng tài khoản student cùng university để kiểm tra chỉ audio approved được phát.
5. Sửa lời đọc, regenerate rồi cố tình fail/disconnect. Audio đang published phải giữ nguyên đến khi approve bản mới. Thử lease cũ, token bị revoke, lecturer khác và university khác; API phải từ chối.
6. Thử file không phải WAV, upload thiếu và retry cùng idempotency UUID. Kiểm tra bucket không public. Chạy hai agent để kiểm tra PostgreSQL claim/approve thực tế.
7. Nghe checkpoint trên tập câu học thuật, viết tắt, số, công thức và tiếng Anh. GPU smoke xác nhận chạy được không thay thế đánh giá phát âm hoặc benchmark dài.

Lệnh kiểm tra: `dotnet build LearnAble.BE.sln -c Release --no-restore`, `dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj -c Release`, `python tts-agent/tests/run_tests.py`, `node --test tests/local-tts-ui.test.cjs`. Node test dùng JSDOM từ dependencies của sibling web frontend. Unit/API tests dùng InMemory và fake S3; migration test chỉ sinh SQL, không kết nối database. Xem kết quả thực chạy trong phản hồi triển khai; không coi các test này là bằng chứng PostgreSQL/S3 end-to-end.

## Kết quả đã chạy

- Build Release `--no-restore`: thành công, không có compile error; repository vẫn có các analyzer warning.
- Full Release test `--no-build`: 760 pass, 7 fail, 59 skip trên tổng 826. Bảy lỗi thuộc proctoring/media verification vì môi trường thiếu `ffprobe`; PostgreSQL tests cần database disposable nên bị skip. Local TTS service/API/migration tests nằm trong các test pass.
- Agent Python: 8/8 pass. UI JSDOM: 1/1 pass, kiểm tra lưu trước khi queue, giữ edit khi polling, không render HTML từ nội dung tài liệu và xác nhận trước khi approve.
- GPU thật dùng Kaggle adapter, preset `ngoc_huyen`, backbone FP16 trên RTX 3050 Ti 4 GB: WAV 3,2 giây; thời gian gồm model load 226,89 giây; peak PyTorch allocation 1.087.877.632 bytes. File nằm tại `artifacts/local-tts/kaggle-smoke.wav` và được gitignore. Adapter SHA-256: `ff93e9d4d599873a2db3636220a31fe7771d884f5fe0583e7314cca9280bd745`.

Một lượt chạy FP32 trước đó bị OOM; phép thử FP16 thành công không đảm bảo tất cả GPU hoặc tài liệu dài đều chạy được. Chưa kiểm định phát âm, tiếng Anh, package đã phát hành, S3 thật hoặc cạnh tranh trên PostgreSQL thật. Không apply migration, upload model hay deploy trong phiên này.
