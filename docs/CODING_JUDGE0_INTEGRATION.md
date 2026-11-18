# Coding trong Practice và Official

Coding dùng Python 3 đọc stdin và ghi stdout. Dùng `languageCode: "python3"`. Các API dưới đây dùng tiền tố `/api/v1` và xác thực LearnAble như luồng thi hiện có.

## Soạn đề

1. Lecturer tạo câu hỏi qua `POST /questions` với `questionType: "Coding"` và các trường câu hỏi hiện hành. Coding dùng mô tả câu hỏi và phần cấu hình riêng cho input, output, constraints, starter code và test.
2. Gọi `PUT /questions/{id}/coding` để thay toàn bộ cấu hình. Thứ tự trong `testCases` là thứ tự chạy. Đọc lại qua `GET /questions/{id}/coding`. Chỉ Lecturer sở hữu câu hỏi cùng trường có quyền đọc và ghi toàn bộ test.
3. Có thể kiểm tra cấu hình và xác nhận Python tồn tại trên máy chấm qua `POST /questions/{id}/coding/validate` (204). API này kiểm tra cấu hình và runtime, không chạy lời giải mẫu.
4. Dùng luồng trang bị audio, activate câu hỏi, chọn vào đề và publish Practice hoặc seal Official như hiện tại. Việc sửa cấu hình Coding đưa câu trong ngân hàng về Draft. Khi cần nội dung mới cho một đề Draft đã chọn câu, chọn lại câu theo quy trình sửa đề. Các lần thi dùng snapshot đã chốt.

```json
{
  "inputDescription": "Một số nguyên n.",
  "outputDescription": "In n nhân hai.",
  "constraints": "-100 ≤ n ≤ 100",
  "starterCode": "n = int(input())\n",
  "cpuSeconds": 2,
  "wallSeconds": 5,
  "memoryKb": 128000,
  "testCases": [
    {"input":"2\n","expectedOutput":"4\n","weight":1,"isPublic":true},
    {"input":"-5\n","expectedOutput":"-10\n","weight":3,"isPublic":false}
  ]
}
```

Giới hạn 2–20 test, có ít nhất một Public và một Hidden. Mỗi input hoặc expected output tối đa 8.192 ký tự, source và starter tối đa 16.384 ký tự, trọng số nguyên 1–10.000. Không có custom input. Lấy runtime code cho FE qua `GET /coding/languages`, trả `["python3"]`. FE đọc starter, giới hạn và test mẫu từ `question.coding` trong response attempt.

## Autosave, chạy thử và nộp

Dùng autosave hiện có và tăng revision theo quy tắc cũ. Giá trị `answer` cho Coding:

```json
{"kind":"Coding","languageCode":"python3","sourceCode":"print(2 * int(input()))"}
```

Autosave chỉ lưu code. Khi đọc lại attempt, code đã lưu có trong payload đáp án của sinh viên.

| Phạm vi | Đường dẫn câu hỏi |
| --- | --- |
| Official | `/exam-attempts/{attemptId}/questions/{questionId}` |
| Practice | `/me/practice-sessions/{sessionId}/attempts/{attemptId}/questions/{questionId}` |

Gọi `POST {đường dẫn câu hỏi}/code-runs` hoặc `POST {đường dẫn câu hỏi}/code-submissions` với:

```json
{"operationId":"d03d23d2-9048-4a2c-8e0d-dd7994249254","expectedRevision":3}
```

- `questionId` lấy từ `attemptQuestionId` trong response attempt. `expectedRevision` phải bằng revision đã autosave thành công. Khi gửi lại cùng thao tác, dùng cùng operation ID và revision. API trả 202 và `data.submissionId`.
- Run tối đa 10 lần và Submit tối đa 5 lần trên mỗi câu của một attempt. Run chỉ chạy Public. Poll `GET /me/coding-jobs/{submissionId}`. Run hoàn tất có `publicResults` gồm verdict và preview output. Render output dưới dạng text.
- Submit chỉ trả xác nhận `Submitted`. `GET {đường dẫn câu hỏi}/code-submissions` lấy lịch sử biên nhận. FE không cần poll Submit để lấy kết quả nội bộ. Không hiển thị chi tiết Hidden, số test đạt, thứ tự lỗi, thời gian hoặc bộ nhớ.
- Khi nộp toàn bài hoặc chạm deadline, backend chọn lượt Submit hợp lệ cuối. Nếu chưa Submit riêng thì dùng autosave cuối có source. Nếu chưa có source thì câu không có điểm. Chỉ lượt được chọn chạy Hidden. Các lượt Submit cũ vẫn có biên nhận nhưng không được đưa vào hàng đợi chấm.
- Backend so khớp UTF-8 theo nội dung, chuẩn hóa CRLF và bỏ đúng một dấu xuống dòng cuối, giữ dấu cách. Output không phải UTF-8 không khớp. Điểm bằng điểm tối đa nhân tỷ lệ trọng số test đạt, làm tròn 2 chữ số theo quy tắc midpoint-to-even hiện có.
- Official dùng thao tác Auto Grade của Examiner sau khi các job được chọn hoàn tất, rồi tiếp tục chấm tay, review và release như hiện tại. Practice cộng điểm Coding vào tổng điểm của buổi. Release bị chặn khi job được chọn đang chờ hoặc lỗi hạ tầng.

## Cấu hình backend và vận hành

| Biến môi trường | Giá trị |
| --- | --- |
| `Judge0__Enabled` | `true` để bật worker và Run/Submit code. Mặc định tắt. |
| `Judge0__BaseUrl` | HTTPS URL của Judge0 có chứng chỉ hợp lệ. Cập nhật nếu địa chỉ thay đổi. |
| `Judge0__AuthToken` | Secret của backend, gửi qua `X-Auth-Token`. |
| `Judge0__PythonLanguageName` | Tên đầy đủ, chính xác của Python 3 trên `GET /languages`. Backend lấy ID từ danh sách này. |
| `Judge0__TimeoutSeconds` | Timeout từng HTTP request. Mặc định 15, tối đa 60. |

Migration `AddCodingJudge0` thêm `question.coding_configuration`, `coding_submission` và `coding_execution`. Worker claim qua PostgreSQL và xử lý từng test. Sau khi có token thì chỉ polling token đó. POST mất phản hồi được đánh dấu không chắc chắn và chờ retry được audit. Hàng đợi Judge0 đầy được backoff tối đa năm lần. TLS verification dùng mặc định của .NET. POST dùng JSON plain và giới hạn sau serialize 256 KiB. GET progress chỉ lấy status. GET output dùng base64 với giới hạn đọc và giải mã. Mã lỗi bộ nhớ không thể suy ra chắc chắn từ các mã status runtime của Judge0 nên API không gắn nhãn riêng.

Examiner trong trường hoặc Lecturer sở hữu Practice có thể dùng `GET /coding-jobs?attemptId={id}&practice=false` (`practice=true` cho Practice). Dùng `POST /coding-jobs/{id}/retry` cho job lỗi hạ tầng trước release. Một lần chạy mới sau POST không có phản hồi có thể trùng lượt phía Judge0. Kết quả tính theo job và test được chọn nên không cộng điểm hai lần.

Test HTTP giả lập chạy mặc định. Để xác nhận máy chấm thật, dùng cấu hình backend thật qua secret và đặt `LEARNABLE_JUDGE0_LIVE_TEST=true`, sau đó lọc `FullyQualifiedName~Judge0LiveTests`. Smoke test này chỉ đọc danh sách runtime qua HTTPS.
