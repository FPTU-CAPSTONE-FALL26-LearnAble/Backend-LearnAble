# Cài LearnAble TTS Agent để tạo giọng đọc bằng GPU

Hướng dẫn dành cho giảng viên sử dụng bản thử nghiệm trên Windows. Ứng dụng nhận nội dung cần đọc từ LearnAble, dùng GPU NVIDIA trên máy thầy để tạo audio, rồi gửi kết quả về hệ thống để nghe thử và duyệt.

Thầy không cần chạy backend, truy cập Kaggle, cài Python hoặc fine-tune lại model. Model sử dụng adapter đã được nhóm fine-tune trên Kaggle.

## 1. Chuẩn bị trước khi cài

Máy cần Windows 10/11 x64 và GPU NVIDIA có driver nhận diện được card. Kiểm tra tên GPU tại **Task Manager → Performance → GPU**. Máy cần kết nối Internet tới LearnAble và dịch vụ lưu audio, kể cả khi model đã có sẵn trên máy.

Nhóm phát triển cần gửi cho thầy các mục sau:

| Mục | Nội dung cần nhận |
| --- | --- |
| Bộ cài | `LearnAble-TTS-Setup.exe` do nhóm cung cấp |
| Bộ model | Thư mục model hoàn chỉnh hoặc file nén chứa bộ model đã xác minh |
| Địa chỉ API | Địa chỉ HTTPS kết thúc bằng `/api/v1` |
| Trang giảng viên | Địa chỉ HTTPS để đăng nhập, tạo audio và đăng ký thiết bị |
| Tài khoản | Tài khoản có quyền giảng viên trên môi trường thử nghiệm |

Nếu tải model bằng ứng dụng, nhóm cần cung cấp thêm URL HTTPS của manifest và mã SHA-256 xác minh qua kênh tin cậy. Chưa có URL tải model công khai được xác nhận cho bản thử nghiệm này; thầy dùng bộ model nhóm bàn giao nếu chưa có URL.

Dung lượng trống cần đủ cho bộ cài, runtime, model đã giải nén và file tải tạm. Nhóm cần thông báo dung lượng thực tế của bộ bàn giao; không lấy kích thước riêng file LoRA làm dung lượng model cần cài.

Bản runtime đóng gói đã sinh được một WAV ngắn trên NVIDIA RTX 3050 Ti Laptop GPU, khoảng 4 GB VRAM. Đây chưa phải kết quả xác nhận mọi GPU 4 GB đều xử lý được trang dài hoặc nhiều trang liên tiếp.

## 2. Cài ứng dụng

1. Chạy `LearnAble-TTS-Setup.exe`.
2. Giữ thư mục cài mặc định, trừ khi nhóm có hướng dẫn khác.
3. Chọn `Start LearnAble TTS Agent when I sign in to Windows` nếu muốn ứng dụng tự chạy sau khi đăng nhập Windows.
4. Hoàn tất cài đặt và mở `LearnAble TTS Agent`.
5. Tìm biểu tượng ứng dụng trong khay hệ thống ở góc phải thanh taskbar. Nếu chưa thấy, mở danh sách biểu tượng ẩn.

Ứng dụng chạy ở khay hệ thống nên không luôn có cửa sổ mở trên màn hình. Bản cài đã kèm GPU runtime; chưa cần tự cài CUDA Toolkit. Driver NVIDIA vẫn phải hoạt động trên máy.

## 3. Cấu hình địa chỉ LearnAble

Nhấp chuột phải vào biểu tượng ứng dụng, chọn `Settings` và điền:

| Ô cấu hình | Cách điền |
| --- | --- |
| `API URL (include /api/v1)` | Dán nguyên địa chỉ API do nhóm cung cấp, bao gồm `/api/v1` |
| `Web dashboard URL` | Dán địa chỉ trang giảng viên do nhóm cung cấp |
| `Device label` | Đặt tên dễ nhận biết cho máy đang dùng |
| `Verified model folder` | Chọn/nhập đường dẫn thư mục model theo bước 4 |
| `Runtime executable (optional)` | Để trống khi dùng bộ cài đầy đủ; ứng dụng tự tìm runtime đi kèm |

Nhấn `OK` để lưu. Địa chỉ API và dashboard phải dùng HTTPS. Nếu chưa được cung cấp địa chỉ, liên hệ nhóm trước khi tiếp tục; địa chỉ EC2 hoặc trang Swagger không tự động là địa chỉ cần nhập vào các ô này.

## 4. Cài bộ model

### Cách A: Dùng thư mục model nhóm gửi

1. Giải nén bộ model vào một thư mục cố định trên máy thầy.
2. Mở thư mục và xác nhận có `manifest.json`, `manifest.sha256` cùng các thư mục dữ liệu model. Nếu file nén có nhiều lớp thư mục, dùng thư mục trực tiếp chứa hai file manifest này.
3. Vào `Settings`, nhập đường dẫn đó vào `Verified model folder` rồi nhấn `OK`.
4. Giữ nguyên cấu trúc và nội dung bộ model. Không di chuyển thư mục sau khi đã cấu hình.

Chỉ riêng `adapter_model.safetensors` tải từ Kaggle chưa đủ để chạy. Bộ model nhóm bàn giao phải có base model tương thích, LoRA, tokenizer, codec và dữ liệu giọng đọc cần thiết. Ứng dụng sẽ kiểm tra tính toàn vẹn của bộ model.

### Cách B: Tải qua ứng dụng khi nhóm đã cấp URL

1. Chọn `Check for Updates / Install Package` trong menu khay hệ thống.
2. Chọn `Model`.
3. Dán URL HTTPS của manifest do nhóm cung cấp.
4. Nhập mã SHA-256 đã được nhóm xác nhận.
5. Chờ tải và kiểm tra hoàn tất. Ứng dụng chỉ kích hoạt bộ model sau khi xác minh thành công.

Không dùng URL notebook Kaggle hoặc URL checkpoint thay cho URL manifest. Nếu cài theo cách B, ứng dụng tự lưu đường dẫn model vừa kích hoạt.

## 5. Kiểm tra GPU

1. Chọn `Check GPU` trong menu ứng dụng.
2. Chờ hộp thoại `GPU check` xuất hiện.
3. Kiểm tra hộp thoại có tên GPU NVIDIA, dung lượng VRAM, phiên bản PyTorch và CUDA.

Nếu báo lỗi, kiểm tra GPU NVIDIA có xuất hiện trong Task Manager và driver có hoạt động hay không. Nếu có cập nhật driver, khởi động lại Windows rồi thử lại. Gửi tên GPU và thông báo lỗi cho nhóm nếu vẫn chưa kiểm tra được.

`Check GPU` chỉ kiểm tra runtime nhận được GPU. Bước tạo audio thử ở phần 7 mới kiểm tra việc nạp model và tổng hợp giọng đọc.

## 6. Kết nối máy với tài khoản giảng viên

1. Mở trang giảng viên do nhóm cung cấp và đăng nhập bằng tài khoản của thầy.
2. Trên trang hỗ trợ đăng ký thiết bị, mở `Kết nối LearnAble TTS Desktop Agent`.
3. Nhập tên máy rồi chọn `Đăng ký máy`.
4. Giữ lại `Agent ID` và thời điểm `Hết hạn`. Chọn `Sao chép token một lần` để lấy device token.
5. Trong menu ứng dụng Windows, chọn `Pair Device`.
6. Dán token vào `Device token`, nhập `Agent ID` và dán nguyên giá trị hết hạn vào `Expires at (ISO 8601)`.
7. Nhấn `OK`, chờ thông báo kết nối thành công rồi xóa token khỏi clipboard.

Trang đăng ký hiện ẩn thông tin sau hai phút. Chuẩn bị sẵn cửa sổ `Pair Device` trước khi sao chép token. Nếu trang giảng viên đang dùng chưa có mục đăng ký, nhờ nhóm cấp đúng trang thử nghiệm; backend hiện có trang `/local-tts/` phục vụ luồng này.

**Không gửi device token qua ảnh chụp màn hình hoặc tin nhắn hỗ trợ.** Ứng dụng lưu credential bằng Windows Credential Manager.

Credential hiện hết hạn sau tám giờ. Khi ứng dụng yêu cầu kết nối lại, đăng ký thiết bị mới trên web và nhập thông tin mới. Khi đổi tài khoản giảng viên, chọn `Unpair Device` trước.

## 7. Tạo audio thử trên GPU

1. Cắm nguồn cho laptop và đóng ứng dụng khác đang sử dụng nhiều GPU.
2. Mở LearnAble trên web, chọn tài liệu và một trang có nội dung đọc ngắn bằng tiếng Việt.
3. Kiểm tra nội dung narration, chọn giọng được hệ thống hỗ trợ và tốc độ tổng hợp `1.0`.
4. Gửi yêu cầu tạo audio cho một trang trước khi thử cả tài liệu.
5. Giữ agent đang chạy, kết nối mạng và máy không vào chế độ Sleep trong lúc xử lý.
6. Theo dõi trạng thái tại menu khay hệ thống và trạng thái job trên web.
7. Khi web báo audio đã sẵn sàng để duyệt, nghe thử rồi chọn duyệt nếu nội dung đạt yêu cầu.

Các trạng thái thường gặp:

| Trạng thái | Ý nghĩa |
| --- | --- |
| `PAIRING_REQUIRED` | Cần kết nối thiết bị hoặc credential đã hết hạn |
| `MODEL_SETUP_REQUIRED` | Cần kiểm tra cấu hình bộ model/runtime |
| `IDLE` | Đang chờ công việc |
| `CLAIMING` | Đang kiểm tra và nhận công việc từ backend |
| `LOADING_MODEL` | Đang kiểm tra/nạp model |
| `GENERATING` | Đang tổng hợp giọng đọc |
| `UPLOADING` | Đang gửi WAV về hệ thống |
| `PAUSED` | Đã tạm dừng nhận công việc mới |
| `OFFLINE` | Không kết nối được backend |
| `ERROR` | Có lỗi; ghi lại mã lỗi để xử lý |

Ở lần kiểm tra đã thực hiện, runtime đóng gói tạo được WAV dài 3,1 giây trong khoảng 64,28 giây, gồm thời gian nạp model và tổng hợp. Thời gian trên máy thầy có thể khác. Agent nạp model theo từng job và giải phóng GPU khi tiến trình inference kết thúc.

## 8. Tạm dừng, thoát và dùng lại

Chọn `Pause / Resume` để tạm dừng nhận job mới. Job đang chạy được tiếp tục xử lý. Chọn lại để tiếp tục nhận việc.

Chọn `Exit` để thoát. Nếu thoát giữa lúc tạo audio, công việc có thể bị gián đoạn và cần chờ backend xử lý lease trước khi được nhận lại. Các audio đã hoàn tất được lưu trên hệ thống.

Chọn `Open Dashboard` để mở trang giảng viên. Chọn `Start with Windows` để thay đổi việc tự chạy khi đăng nhập Windows. Khi mở lại ứng dụng, kiểm tra trạng thái và kết nối lại nếu credential đã hết hạn.

## 9. Xử lý lỗi

| Lỗi hoặc hiện tượng | Cách kiểm tra |
| --- | --- |
| `GPU_UNAVAILABLE` | Chạy lại `Check GPU`; kiểm tra driver NVIDIA và runtime đi kèm bộ cài |
| `GPU_OUT_OF_MEMORY` | Đóng ứng dụng dùng GPU; thử narration ngắn hơn; chọn Resume sau khi xử lý nguyên nhân |
| `MODEL_MISSING` hoặc `MODEL_SETUP_REQUIRED` | Kiểm tra đường dẫn model, hai file manifest và thư mục runtime; gửi nhóm kiểm tra nếu lỗi vẫn còn |
| `MODEL_VERSION_MISMATCH` | Nhờ nhóm đối chiếu model trên máy với phiên bản backend yêu cầu |
| `AUTH_EXPIRED` hoặc `PAIRING_REQUIRED` | Đăng ký thiết bị mới và thực hiện lại bước kết nối |
| `OFFLINE` | Kiểm tra Internet và API URL; xác nhận backend thử nghiệm đang hoạt động |
| `LEASE_EXPIRED` | Kiểm tra mạng và chế độ Sleep; theo dõi trạng thái job trên web trước khi gửi lại |
| `INVALID_WAV` hoặc `INFERENCE_FAILED` | Ghi lại mã lỗi, chọn `View Logs` và gửi nhóm kiểm tra runtime/model |
| Chỉ thấy `IDLE` sau khi bấm tạo audio | Kiểm tra đúng tài khoản giảng viên, job đã được tạo và phiên bản model phù hợp |
| Báo ứng dụng đã chạy | Tìm biểu tượng trong khay hệ thống thay vì mở thêm một bản |

Sau lỗi runtime/model, agent có thể tạm dừng để tránh tiếp tục làm hỏng các job khác. Khắc phục nguyên nhân rồi dùng `Pause / Resume` để tiếp tục.

Khi cần hỗ trợ, gửi tên GPU, dung lượng VRAM, trạng thái/mã lỗi và thời điểm xảy ra lỗi. Có thể mở log bằng `View Logs`; không gửi token hoặc nội dung bài giảng nhạy cảm.

## 10. Dữ liệu và gỡ cài đặt

Ứng dụng lưu cấu hình, log, file tạm và model tải qua ứng dụng trong `%LOCALAPPDATA%\LearnAbleTTS\`. Bộ model chọn trực tiếp theo cách A nằm ở thư mục thầy đã chọn.

Trước khi gỡ ứng dụng, chọn `Unpair Device` để thu hồi kết nối và xóa credential local. Nếu máy đang mất mạng và chưa xác nhận thu hồi được, ngắt kết nối thiết bị trên web khi có mạng trở lại.

Gỡ `LearnAble TTS Agent` trong phần ứng dụng đã cài của Windows. Bộ gỡ hiện giữ lại model, cấu hình và dữ liệu người dùng; chỉ xóa các thư mục này khi đã xác nhận không cần sử dụng nữa.

## Ghi chú cho nhóm bàn giao

Installer thử nghiệm hiện ở `artifacts/local-tts/desktop-dist/installer/LearnAble-TTS-Setup.exe` trong workspace backend. Source desktop ở `VieNue-LoRA/tts-agent`. Không gửi đường dẫn nội bộ này như một link tải cho giảng viên; cần chuyển bộ cài và bộ model qua kênh bàn giao thực tế.

Bộ model local đã dùng cho kiểm tra là `artifacts/local-tts/desktop-model-v2`. Manifest hiện dùng địa chỉ `artifacts.invalid`, nên không dùng URL trong bộ này để hướng dẫn tải qua mạng. Nếu bàn giao model trực tiếp, giữ nguyên bộ đã xác minh; nếu phân phối qua mạng, chuẩn bị manifest và URL artifact thực tế trước.

Đã kiểm tra runtime đóng gói tạo WAV ngắn trên GPU local. Chưa nghiệm thu luồng web → agent → S3 → duyệt audio trên môi trường thực tế, cài đặt trên Windows sạch hoặc khả năng xử lý trang dài. Nhóm cần chạy thử một trang với thầy trước khi dùng cho cả tài liệu.
