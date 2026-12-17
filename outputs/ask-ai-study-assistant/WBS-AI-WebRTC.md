# Work Breakdown Structure — LearnAble AI & WebRTC

**Cập nhật 17/12/2026 · Theo dõi triển khai P0**

Mục tiêu là phát câu trả lời theo thứ tự, giảm truy xuất lặp và đo được độ trễ từ lúc học viên dứt lời đến lúc bắt đầu nghe. Trạng thái dưới đây dựa trên code và test đã đọc. Chưa có kết quả kiểm chứng trên client đang chạy. Vai trò phụ trách và thứ tự ưu tiên là đề xuất. Người nhận việc, ngày bắt đầu, hạn và % hoàn thành chưa được chốt.

Nhánh triển khai feat/ai-webrtc-p0, từ origin/main tại 2b6fcca9a42c8efb414d1d88fa5012cbd64f5ebe. Phạm vi thay đổi mã nguồn là backend. Đã fetch origin main thành công và sao chép WBS sang worktree riêng để bảo toàn workspace gốc.

## Tổng hợp trạng thái P0

Bản cập nhật này phản ánh code tại worktree C:/Users/June/.codex/worktrees/ai-webrtc-p0/Backend-LearnAble, nhánh feat/ai-webrtc-p0. WBS tại workspace gốc được đồng bộ để theo dõi. Code triển khai nằm trong worktree nêu trên.

| Mã WBS | Trạng thái toàn hạng mục | Phần đã thực hiện và kiểm chứng | Phần còn lại / bước tiếp theo |
| --- | --- | --- | --- |
| 1.1 | Đang làm | Xác định bridge Web và tái hiện thứ tự event bằng mô phỏng. | Xác nhận commit client đang phục vụ và thu log phiên thực. |
| 1.2 | Bị chặn | Backend nhận mã phiên/lượt và ghi log API, retrieval cùng khóa. | Client gửi cùng mã và ghi mốc audio để nối dấu vết đầu cuối. |
| 1.3 | Bị chặn | Có bộ kịch bản và số lần embedding/search phía backend. | Đo P50/P95 trên phiên tích hợp với thiết bị thật. |
| 2.1 | Đang làm | FIFO theo toàn lượt đã được xác nhận. Có đề xuất xử lý nói chen, dừng, queue đầy và mất kết nối. | Xác nhận chính sách còn lại, gồm giới hạn 3 lượt chờ đang là đề xuất. |
| 2.2 | Bị chặn | Backend hỗ trợ clientManagedTurns; test xác nhận cấu hình và quyền ở cả hai chế độ. | Client điều phối FIFO và đợi buffer dừng đúng response_id. |
| 2.3 | Bị chặn | Test backend xác nhận lưu interrupted/failed và xử lý được lượt tiếp theo sau hủy/lỗi. | Kiểm tra dừng audio, timeout phát, mất kết nối và event cũ trên client. |
| 2.4 | Bị chặn | Test API/service xác nhận gửi lại cùng mã trả 409, không gọi lại model hoặc tăng quota; mã khác vẫn nhận câu hỏi cùng nội dung. | Client chống phát lặp; kiểm thử request đồng thời trên PostgreSQL dùng riêng. |
| 4.3 | Bị chặn | Build thành công; bộ test Assistant có 87 đạt, 1 bỏ qua, 0 lỗi. | Nghiệm thu các kịch bản audio trên thiết bị và lưu số liệu trước/sau. |

Các mã P0 vẫn cần bằng chứng tích hợp để đạt đủ tiêu chí hoàn thành. Các lỗi xác minh video xuất hiện khi chạy toàn bộ bộ test backend thuộc nhóm Proctoring. Kết quả đó được lưu trong lịch sử kiểm chứng; các blocker nghiệm thu AI + WebRTC là tích hợp client, baseline audio và kiểm thử đồng thời trên PostgreSQL. Cache embedding/retrieval giữ ở P1, quyết định Redis hay IMemoryCache chờ baseline.

## Trạng thái và ưu tiên

| Trạng thái | Ý nghĩa |
| --- | --- |
| Chưa làm | Chưa bắt đầu thực hiện. |
| Đang làm | Đã có bằng chứng từng phần, còn tiêu chí cần xác nhận. |
| Bị chặn | Cần đầu vào, môi trường hoặc thay đổi ngoài phạm vi hiện tại. |
| Hoàn thành | Đã kiểm chứng đủ tiêu chí nghiệm thu. |
| Có sẵn | Đã thấy trong code hoặc test. Ghi rõ phần đã quan sát và giới hạn xác minh. |
| Cần xác minh | Cần kiểm tra client, môi trường chạy hoặc số liệu trước khi chốt. |
| Đề xuất | Hạng mục triển khai hoặc kiểm thử mới. |
| Chờ dữ liệu | Quyết định triển khai phụ thuộc số liệu hoặc thử nghiệm trước. |

P0 là luồng cốt lõi và đo lường nền. P1 ưu tiên giảm tải và ổn định vận hành. P2 là thử nghiệm sau khi có baseline.

## 1. Khảo sát và đo lường

| Mã | Công việc / đầu ra | Phụ trách đề xuất | Ưu tiên | Trạng thái | Phụ thuộc | Tiêu chí hoàn thành / ghi chú |
| --- | --- | --- | --- | --- | --- | --- |
| 1.1 | Đối chiếu bridge WebRTC của client đang chạy với cấu hình Realtime và test backend | Frontend + Backend | P0 | Đang làm | — | Xác định nơi nhận event, gọi API, gửi response và điều khiển phát. Có log tái hiện hai lượt hỏi sát nhau. File bridge mà test import hiện thiếu trong checkout backend. **Tiến độ và bằng chứng.** Đã xác định bridge của Web Frontend main (89a31fda1705ea5fd1a07225684c9992a7b078dd). useRealtimeVoice.ts mở kênh, gắn audio track và gọi realtime/sessions; realtimeBridge.ts nhận event, gọi messages và gửi response.create. Mô phỏng hai lượt trên bridge gốc cho thấy số lệnh phát tăng từ 1 lên 2 sau response.done và trước output_audio_buffer.stopped. GitHub Deployments của repo Web không trả bản ghi. Bước tiếp theo xác nhận commit đang phục vụ và thu log bằng phiên thực. |
| 1.2 | Gắn mã tương quan cho phiên và lượt hỏi | Frontend + Backend | P0 | Bị chặn | 1.1 | Một lượt nối được mốc client, API và retrieval. Log chỉ chứa mã tương quan, trạng thái và thời lượng cần thiết. **Tiến độ và bằng chứng.** Backend đã nhận UUID phiên ở realtime/sessions và cặp UUID phiên/lượt ở messages, log HTTP và retrieval cùng khóa. Cần client gửi cùng UUID và ghi các mốc audio. Test HTTP xác nhận chuyển đúng cặp UUID và bỏ qua header trùng. Test service kiểm tra 2 embedding/2 search cho follow-up và 1 embedding/0 search khi embedding lỗi. Xem hợp đồng bên dưới. |
| 1.3 | Lập baseline trước khi chỉnh hành vi | QA + Backend | P0 | Bị chặn | 1.2 | Ghi P50/P95 từ dứt lời đến tiếng đầu, thời gian chờ phát, số lượt embedding/search mỗi câu hỏi. Lưu bộ kịch bản, thiết bị và phiên bản đo. **Tiến độ và bằng chứng.** Đã tái hiện thứ tự event bằng Node và bổ sung số lần embedding/search phía server. Chưa có trace phiên tích hợp với tài khoản Student, tài liệu đã lập chỉ mục và provider. Chạy bộ kịch bản bên dưới trên cùng phiên bản, thiết bị và điều kiện mạng trước khi đổi hành vi phát. |

## 2. Hàng đợi giọng nói

| Mã | Công việc / đầu ra | Phụ trách đề xuất | Ưu tiên | Trạng thái | Phụ thuộc | Tiêu chí hoàn thành / ghi chú |
| --- | --- | --- | --- | --- | --- | --- |
| 2.1 | Chốt chính sách lượt nói và đơn vị hàng đợi | Product + Frontend | P0 | Đang làm | 1.1 | Mặc định đề xuất là FIFO theo lượt trả lời. Xác nhận ý nghĩa “xong câu” là hết lượt hay hết từng câu. Chốt cách xử lý khi nói chen, dừng đọc và queue đầy. **Tiến độ và bằng chứng.** Yêu cầu đã xác nhận FIFO theo toàn lượt trả lời. Chính sách tích hợp đề xuất bên dưới quy định nói chen, dừng lượt, đầy hàng đợi và mất kết nối. Cần xác nhận trên bridge tích hợp và nghiệm thu hành vi. |
| 2.2 | Điều phối tạo response và phát theo phiên | Frontend + Backend | P0 | Bị chặn | 2.1 | Mỗi phiên phát tối đa một lượt. Hai câu hỏi nối tiếp được đọc đúng thứ tự. Chỉ tiến hàng đợi khi nhận tín hiệu kết thúc của lượt đang phát. Với WebRTC, ghép response_id với output_audio_buffer.stopped và kiểm tra hành vi nghe trên thiết bị thật. **Tiến độ và bằng chứng.** Bridge hiện tại tiến hàng đợi ở response.done. Backend đã thêm clientManagedTurns tùy chọn để tắt tự tạo response và tự ngắt khi nói chen, đồng thời giữ server VAD. Mặc định vẫn dùng cấu hình cũ để client hiện tại hoạt động. Test HTTP xác minh chọn chế độ và các kiểm tra quyền ở cả hai chế độ. Test HTTP client xác minh cờ gửi cho provider bằng handler giả lập. Cần bridge chọn chế độ mới, quản lý thứ tự lượt dựa vào audio đã commit và đợi output_audio_buffer.stopped đúng response_id, rồi nghe thử trên thiết bị thật. |
| 2.3 | Dừng, bỏ qua và phục hồi lỗi | Frontend | P0 | Bị chặn | 2.2 | Có thao tác dừng đọc. Timeout, lỗi provider và ngắt kết nối giải phóng lượt đang chờ. Event cũ sau khi đổi phiên không làm phát lại audio. **Tiến độ và bằng chứng.** Client hiện đóng peer, huỷ fetch và dừng microphone khi ngắt phiên. Test backend với EF InMemory xác nhận hủy khi gọi embedding lưu interrupted, lỗi Unavailable mô phỏng timeout lưu failed. Cả hai ca không sinh câu trả lời và lượt sau trong cùng hội thoại thành công. Test này không xác minh tín hiệu WebRTC, timeout phát hay PostgreSQL. Cần client triển khai dừng lượt, timeout phát, bỏ event phiên cũ và xác minh queue sau lỗi/mất kết nối. |
| 2.4 | Chống xử lý lặp theo lượt | Frontend + Backend | P0 | Bị chặn | 1.2, 2.2 | Event hoặc retry lặp của cùng lượt không tạo thêm câu trả lời hay phát thêm audio. Hai lượt chủ động có nội dung giống nhau vẫn được nhận diện là hai lượt riêng. **Tiến độ và bằng chứng.** Bridge hiện có Set theo call_id. Backend đã dùng cặp UUID phiên/lượt trong phạm vi hội thoại để chặn gửi lại sau khi lượt đã được đặt chỗ. Yêu cầu trùng trả 409; câu hỏi giống nhau với UUID lượt khác được xử lý riêng. Test HTTP kiểm tra 409; test service xác nhận lượt lặp không gọi lại model hoặc tăng số lượt tính quota. Cần client giữ nguyên cặp mã khi retry, xử lý 409 mà không phát thêm audio, và nghiệm thu trên thiết bị. Chưa kiểm chứng race trên PostgreSQL vì Docker Engine không sẵn sàng và chưa có cơ sở dữ liệu dùng riêng được chỉ định. |
| 2.5 | Tinh chỉnh nhận biết dứt lời | Frontend + QA | P1 | Chờ dữ liệu | 1.3, 2.2 | So sánh cấu hình hiện tại 600 ms với các ngưỡng thử nghiệm trên giọng Việt, có khoảng ngập ngừng và tiếng nền. Chọn theo độ trễ và tỷ lệ cắt câu. |

## 3. Cache và truy xuất

| Mã | Công việc / đầu ra | Phụ trách đề xuất | Ưu tiên | Trạng thái | Phụ thuộc | Tiêu chí hoàn thành / ghi chú |
| --- | --- | --- | --- | --- | --- | --- |
| 3.1 | Ghi nhận cache WAV hiện hữu | Backend | P1 | Có sẵn | — | Code dùng object storage theo hội thoại, tin nhắn và fingerprint nội dung, giọng, phiên bản cache. Chưa kiểm chứng hit rate hoặc yêu cầu đồng thời trên môi trường chạy. |
| 3.2 | Cache embedding theo truy vấn thực tế | Backend | P1 | Đề xuất | 1.3 | Dùng hash truy vấn sau khi bổ sung ngữ cảnh, model và phiên bản. Chốt TTL và giới hạn bộ nhớ. Hit giảm lượt gọi embedding. Cache miss và cache lỗi vẫn xử lý được theo luồng gốc. |
| 3.3 | Cache kết quả retrieval theo phạm vi quyền | Backend | P1 | Đề xuất | 1.3 | Khóa gồm truy vấn, trường, sinh viên, môn, phạm vi tài liệu/slide và phiên bản chỉ mục. Kiểm tra quyền hiện tại trước khi dùng cache. Ca đổi phiên bản tài liệu hoặc thu hồi quyền không trả nguồn cũ trái quyền. |
| 3.4 | Gộp cache miss đồng thời cùng khóa | Backend | P1 | Đề xuất | 3.2 hoặc 3.3 | Nhiều yêu cầu đồng thời cùng khóa dùng chung một lần tính trong phạm vi triển khai đã chọn. Lỗi hoặc hủy giải phóng công việc đang chờ để lượt sau có thể thử lại. |
| 3.5 | Giảm lượt retrieval bổ sung | Backend + QA | P1 | Chờ dữ liệu | 1.3 | Có số liệu về tần suất và đóng góp của lượt tìm thứ hai. Quy tắc mới giảm lượt search với chất lượng nguồn đạt mức đã chốt trên bộ câu hỏi kiểm chứng. |

## 4. Nội dung đọc và nghiệm thu

| Mã | Công việc / đầu ra | Phụ trách đề xuất | Ưu tiên | Trạng thái | Phụ thuộc | Tiêu chí hoàn thành / ghi chú |
| --- | --- | --- | --- | --- | --- | --- |
| 4.1 | Thử bản đọc ngắn, giữ bản text đầy đủ | Product + Backend | P2 | Chờ dữ liệu | 1.3, 2.2 | Đo thời lượng audio và kiểm tra bản đọc giữ đúng ý, không thêm dữ kiện ngoài nội dung đã duyệt. |
| 4.2 | Thử phát từng đoạn với câu trả lời dài | Frontend + Backend | P2 | Chờ dữ liệu | 2.2, 2.3 | So sánh thời gian đến tiếng đầu. Đoạn đã duyệt phát đúng thứ tự và có thể dừng giữa chừng. |
| 4.3 | Nghiệm thu queue và truy xuất | QA + Frontend + Backend | P0 | Bị chặn | 1.3, 2.2–2.4; thêm 3.2–3.4 khi có cache | Kiểm tra lượt chồng nhau, dừng, timeout, mất kết nối, duplicate, cache hit/miss và thu hồi quyền. Đính kèm kết quả thực tế và số liệu trước/sau theo cùng bộ kịch bản. **Tiến độ và bằng chứng.** Chưa có số liệu trước/sau hay xác minh nghe FIFO trên thiết bị. Đã chạy mô phỏng bridge gốc. Test backend kiểm tra quyền truy cập/thu hồi quyền, cấu hình Realtime và phục hồi hội thoại sau khi hủy request hoặc provider trả Unavailable. Chạy bộ kịch bản P0 khi có client tích hợp. Cache hit/miss và thu hồi quyền trên cache nằm ở nghiệm thu P1. |

## Mốc triển khai đề xuất

1. **Baseline** · Xác định client thực tế, tái hiện vấn đề, khép được dấu vết từ câu hỏi đến audio và lưu số đo ban đầu.
2. **Phát tuần tự** · Hoàn tất FIFO, xử lý dừng/lỗi và chống trùng. Nghiệm thu trên client đang dùng.
3. **Giảm truy xuất** · Ưu tiên cache embedding nếu chi phí nằm ở model. Ưu tiên cache retrieval nếu truy vấn tài liệu chiếm phần lớn độ trễ hoặc tải. Đánh giá chất lượng nguồn cùng với tốc độ.
4. **Cải thiện trải nghiệm nghe** · Chọn chỉnh VAD, rút gọn bản đọc hoặc chia đoạn dựa trên số liệu và kiểm thử thiết bị thật.

Khi cập nhật tiến độ, bổ sung người phụ trách thực tế, ngày bắt đầu, ngày dự kiến hoàn thành, blocker, bước tiếp theo và liên kết bằng chứng cho từng mã WBS. Ghi kết quả kiểm thử hoặc đo đạc vào tiêu chí nghiệm thu khi chuyển việc sang hoàn thành.

## Tham chiếu trong repo

- [Cấu hình OpenAI Realtime](../../src/LearnAble.Services/Implementations/OpenAiAssistantRealtimeClient.cs)
- [Luồng embedding và retrieval](../../src/LearnAble.Services/Implementations/LearningAssistantService.cs)
- [Cache WAV của AssistantSpeechService](../../src/LearnAble.Services/Implementations/AssistantSpeechService.cs)
- [Test bridge WebRTC](../../tests/webrtc/assistant-realtime.test.mjs)

## Chính sách lượt nói và nghiệm thu client

Đơn vị FIFO là một câu trả lời hoàn chỉnh cho một lượt hỏi. Nói chen thêm lượt mới vào cuối hàng đợi theo thứ tự commit. Thao tác dừng đọc bỏ lượt đang phát, giữ các lượt chờ và chỉ chuyển khi nhận xác nhận audio đã dừng. Dự kiến mặc định đặt giới hạn 3 lượt chờ cho mỗi phiên, ngoài 1 lượt đang xử lý hoặc phát. Khi đầy, từ chối lượt mới nhất và báo cho học viên hỏi lại sau. Ngắt kết nối hủy lượt đang xử lý và bỏ toàn bộ hàng đợi của phiên. Giới hạn 3 là đề xuất để kiểm thử, chưa được xác nhận từ số liệu sử dụng.

| Ca nghiệm thu | Quan sát cần lưu |
| --- | --- |
| Hai câu sát nhau, câu thứ hai sẵn sàng trước khi câu đầu đọc xong | Cặp mã lượt và response_id, thứ tự commit, request tạo audio, bắt đầu nghe và kết thúc nghe. Chỉ yêu cầu phát lượt hai sau tín hiệu kết thúc của lượt một. |
| Dừng giữa câu đầu khi còn câu chờ | Xác nhận dừng khớp response_id, audio cũ ngừng và lượt chờ bắt đầu đúng một lần. |
| Timeout hoặc lỗi provider | Không phát chồng lên lượt lỗi. Nếu xác nhận được audio đã dừng, tiếp tục lượt chờ. Nếu trạng thái audio không rõ, đóng phiên và bỏ hàng đợi. |
| Ngắt kết nối, kết nối lại rồi nhận event phiên cũ | Phiên mới không phát audio từ hàng đợi cũ. |
| Event kết thúc trùng, retry HTTP và hai lượt có cùng câu hỏi | Mỗi mã lượt chỉ phát một lần, HTTP retry trùng trả 409, câu hỏi trùng nội dung với hai mã lượt được phát hai lần theo FIFO. |
| Hàng đợi đầy | Báo từ chối lượt mới nhất. Các lượt đã nhận vẫn giữ thứ tự. |

## Hợp đồng phiên để client điều phối FIFO

- Khi bridge có hỗ trợ FIFO, gửi clientManagedTurns=true trong JSON của POST realtime/sessions cùng trường sdp. Backend giữ server VAD, đặt create_response và interrupt_response thành false. Bỏ trường hoặc gửi false giữ luồng tự động hiện tại. Dùng mặc định để đo baseline trước khi đổi hành vi phát.
- Bridge cần xếp câu hỏi theo thứ tự audio commit và gắn response do client tạo với đúng lượt. Sau khi lấy câu trả lời đã duyệt từ messages, chỉ tạo response phát khi không còn lượt trước. Chờ output_audio_buffer.stopped có response_id đúng với lượt phát. response.done báo kết thúc sinh nội dung. Khi dừng phát, cần xác nhận buffer cleared cho đúng response hoặc đóng phiên nếu trạng thái phát không còn xác định được. Mất kết nối phải hủy hàng đợi của phiên đó.

## Hợp đồng đo lường phía backend

- POST realtime/sessions nhận tùy chọn X-Assistant-Voice-Session-Id. POST messages nhận cặp X-Assistant-Voice-Session-Id và X-Assistant-Voice-Turn-Id. Mỗi giá trị là một UUID khác rỗng dạng 8-4-4-4-12. Client tạo UUID mới mỗi phiên/mỗi lượt tương ứng và tái sử dụng trong log của lượt. Header thiếu hoặc sai được bỏ qua cho tương thích. Quyền Student, quyền hội thoại và giới hạn hiện có vẫn áp dụng.
- Cặp UUID hợp lệ trong POST messages cũng là khóa chống lặp trong phạm vi hội thoại. Backend đặt chỗ bằng khóa chính tin nhắn người dùng hiện có, cùng transaction với câu trả lời đang chờ. Retry sau khi lượt đã đặt chỗ trả HTTP 409, kể cả lượt trước đó thất bại hoặc bị hủy. Client dùng lịch sử để lấy câu trả lời đã lưu khi cần, không tạo lượt mới chỉ để retry. Hỏi lại chủ động dùng UUID lượt mới.
- Sự kiện log Assistant voice API ghi loại request, UUID, mã HTTP và thời gian từ khi action bắt đầu đo đến khi phản hồi hoàn tất. Assistant voice retrieval đếm số lần gọi embedding và search tài liệu đã bắt đầu, kể cả lời gọi lỗi, và cộng thời gian của các lần retrieval. Log đo lường chỉ ghi mã tương quan, trạng thái và số đo. Lượt bị từ chối trước khi đặt chỗ có thể chỉ có log API.
- Để đo baseline thật, ghi commit frontend/backend và deployment, phiên bản trình duyệt, thiết bị và đường ra audio. Đo câu đơn, hai câu sát nhau, câu lặp chủ động và câu cần retrieval lần hai. Dùng mốc dứt lời thực tế và mốc nghe tiếng đầu trên cùng đồng hồ; ghi thêm mốc VAD và buffer để phân tích. Tính P50/P95 độ trễ và thời gian chờ phát, đối chiếu số lần embedding và search theo UUID lượt. Khi nghiệm thu FIFO, chạy thêm dừng đọc, timeout, mất kết nối, event trùng, lỗi provider và thu hồi quyền.
- Desktop main aa293927900d6f8e2309091dbe2e3307b7d5cd03 không có kết quả tìm RTCPeerConnection, realtime/sessions hoặc ask_course_assistant. Web main có [realtimeBridge.ts](https://github.com/FPTU-CAPSTONE-FALL26-LearnAble/Web-Frontend-LearnAble/blob/89a31fda1705ea5fd1a07225684c9992a7b078dd/src/features/assistant/hooks/realtimeBridge.ts) và [useRealtimeVoice.ts](https://github.com/FPTU-CAPSTONE-FALL26-LearnAble/Web-Frontend-LearnAble/blob/89a31fda1705ea5fd1a07225684c9992a7b078dd/src/features/assistant/hooks/useRealtimeVoice.ts). Theo [Realtime server events](https://developers.openai.com/api/reference/resources/realtime/server-events), output_audio_buffer.stopped có response_id và báo buffer phía server đã thoát hết. Độ trễ nghe vẫn cần kiểm tra ở thiết bị.
- Cache embedding và retrieval giữ ở P1. Quyết định Redis hay IMemoryCache chờ baseline.

## Kiểm chứng AI + WebRTC

- Đã fetch origin main và kiểm tra HEAD...origin/main có 0 commit chênh lệch trước khi commit P0. Nhánh triển khai được đổi tên thành feat/ai-webrtc-p0 theo yêu cầu.

- git fetch origin main thành công. Workspace gốc có thay đổi tracked và untracked; worktree triển khai dùng bản sao WBS hiện tại.
- node --test tests/webrtc/assistant-realtime.test.mjs báo ERR_MODULE_NOT_FOUND ở docs/bot-assistant/examples/assistant-realtime.mjs trên backend main. Mô phỏng bằng Node trên bridge Web thật chạy thành công và tái hiện lần phát thứ hai được yêu cầu trước khi buffer lần đầu dừng. Đây là bằng chứng thứ tự event với channel giả lập.
- dotnet build LearnAble.BE.sln thành công ở Debug với 0 lỗi và 2767 cảnh báo ở lần build sau khi thêm clientManagedTurns.
- dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj --filter FullyQualifiedName~Assistant có 87 pass, 1 skip, 0 fail, gồm hai chế độ Realtime, phục hồi khi hủy/lỗi và retry trùng mã. Bài skip là smoke test provider có tính phí, cần bật opt-in và chỉ xác minh signaling tổng hợp. Không chạy migration hoặc deploy.
- npm run test -- src/features/assistant/hooks/realtimeBridge.test.ts trên mã Web gốc có 9 pass. Các test này dùng mock và không chứng minh FIFO khi phát audio thật.

- git diff --check thành công. Frontend sạch sau khi kiểm tra. Backend worktree chứa các thay đổi P0 và WBS. Workspace gốc vẫn ở feat/staff-create-topic với các thay đổi cục bộ.

## Lịch sử chạy toàn bộ test backend

- dotnet test tests/LearnAble.Tests/LearnAble.Tests.csproj (toàn bộ) trả exit 1 với 1258 pass, 76 skip, 7 fail. Bảy lỗi nằm trong ProctoringRecordingApiTests và ProctoringStorageTests, do bước xác minh video trả ServiceUnavailable hoặc MEDIA_VERIFICATION_UNAVAILABLE. Get-Command không tìm thấy ffprobe. Phần Assistant chạy riêng vẫn đạt như trên.
