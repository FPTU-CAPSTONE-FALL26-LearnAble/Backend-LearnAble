# LearnAble local TTS agent

Agent kết nối outbound HTTPS tới API và S3. Không mở cổng nhận request, không dùng public IP của máy giảng viên và không giữ AWS credentials. Mỗi máy xử lý một job tại một thời điểm; model được giữ trong bộ nhớ giữa các job.

## Dùng checkpoint Kaggle hiện có

Source đã kiểm tra: `D:/FPTseason/Ky9/capstone/VieNue-LoRA`, SDK 3.3.0. Adapter dùng cho bản triển khai này:

```text
finetune/output/kaggle/vieneu-lora/ngoc_huyen-full-20261108-1234-s42/best_adapter
```

`adapter_config.json` xác định base `pnnbao-ump/VieNeu-TTS-0.3B`, LoRA rank 16; `voices.json` có preset `ngoc_huyen`. Đây là checkpoint đã fine-tune trên Kaggle theo thông tin của bạn. Agent không fine-tune lại và không tự chuyển sang model khác. Code license của SDK là Apache-2.0; quyền phân phối base weights và giọng tham chiếu cần được xác nhận trước khi phát package cho người khác.

Từ thư mục backend, dùng môi trường Python hiện có của SDK để tránh cài lại PyTorch:

```powershell
$ttsSdkRoot = 'D:/FPTseason/Ky9/capstone/VieNue-LoRA'
$ttsAdapter = "$ttsSdkRoot/finetune/output/kaggle/vieneu-lora/ngoc_huyen-full-20261108-1234-s42/best_adapter"
uv pip install --python "$ttsSdkRoot/.venv/Scripts/python.exe" -e ./tts-agent
$env:LEARNABLE_API_URL = 'https://your-api-host/api/v1'
$env:LEARNABLE_VIENEU_PATH = $ttsSdkRoot
& "$ttsSdkRoot/.venv/Scripts/python.exe" -m learnable_tts_agent.cli doctor
& "$ttsSdkRoot/.venv/Scripts/python.exe" -m learnable_tts_agent.cli pair --identifier 'lecturer-account' --device-name 'Lecturer GPU'
$ttsChecksum = (Get-FileHash "$ttsAdapter/adapter_model.safetensors" -Algorithm SHA256).Hash.ToLowerInvariant()
& "$ttsSdkRoot/.venv/Scripts/python.exe" -m learnable_tts_agent.cli run --adapter-dir $ttsAdapter --adapter-sha256 $ttsChecksum --preset-voice ngoc_huyen
```

`pair` hỏi mật khẩu bằng prompt ẩn, dùng JWT để đăng ký máy rồi chỉ lưu device token trong OS credential manager qua `keyring`. Không có fallback lưu plaintext. Device token hết hạn sau tám giờ; ghép lại để đổi token và thu hồi máy cũ trên giao diện web. Đổi phiên bản bảo mật tài khoản cũng làm token cũ mất hiệu lực. Không ghi mật khẩu, JWT hoặc AWS key vào `.env`.

Local mode kiểm tra checksum adapter và dùng base/codec đã có trong cache Hugging Face. Inference chạy offline; thiếu cache sẽ báo lỗi thay vì tải ngầm. Đây là chế độ dùng môi trường Kaggle/local tin cậy của chủ model. Môi trường đã quan sát có torch 2.8.0+cu128, transformers 4.57.6, PEFT 0.14.0, neucodec 0.0.5, soundfile 0.13.1. Checkpoint ghi PEFT 0.21.2 nên runtime cũ có cảnh báo các trường config mới; không tự nâng dependency của repo model.

## Package tải một lần cho máy khác

Script chuẩn bị bundle từ cache có sẵn, không download hoặc upload:

```powershell
& "$ttsSdkRoot/.venv/Scripts/python.exe" -B tts-agent/scripts/prepare_package.py --adapter-dir $ttsAdapter --output artifacts/local-tts/package --base-url 'https://authorized-model-storage.example/version' --weight-license '<reviewed weight terms>' --voice-license '<reviewed voice terms>'
```

Output phải là thư mục mới. Bundle chứa base/tokenizer/config, adapter, preset giọng và offline codec cache. Script tạo `manifest.json`, `manifest.sha256`, kích thước và SHA-256 cho từng file. Không đóng gói `training_args.bin`. Nhà vận hành phát các file qua storage HTTPS được cấp quyền và gửi checksum manifest qua kênh tin cậy; script không tự publish S3 hoặc tạo bucket public.

Trên máy nhận đã cài SDK tương thích:

```powershell
learnable-tts-agent download-model --manifest-url 'https://authorized-model-storage.example/version/manifest.json' --manifest-sha256 '<operator-verified checksum>'
learnable-tts-agent run --model-dir '<cache>/<model-version>'
```

Manifest phải có `modelId`, `modelVersion`, `license`, `provenance`, `files` và `runtime`. Runtime gồm `backbonePath`, `adapterPath`, `codecCachePath`, `presetVoice`, `voiceId`, `weightLicense`, `voiceLicense`. Mỗi file có `path`, `size`, `sha256`, `url`. Download hỗ trợ HTTP Range khi server cho phép; kiểm tra size/checksum trước khi cài và trước khi load. Path traversal, file trùng tên và Windows reserved names bị từ chối. SDK có `trust_remote_code=True`: mọi file Python trong model package cũng phải được review và nằm trong manifest đã pin.

## Inference và phục hồi

Adapter dùng `Vieneu(mode="standard", backbone_device="cuda", gguf_filename=None, codec_device="cpu")`, backbone FP16 và `load_lora_adapter()`. Không dùng mode v3turbo mặc định hay giả định ONNX hỗ trợ checkpoint LoRA. Nhận diện CUDA không đảm bảo mọi GPU đủ VRAM; nếu thiếu bộ nhớ, giải phóng ứng dụng GPU khác hoặc dùng máy phù hợp hơn.

Lời đọc được chia tuần tự thành các đoạn tối đa 200 ký tự, giữ nguyên thứ tự và nội dung đầu vào. SDK nhận `skip_normalize=True` nhưng vẫn phonemize/chuẩn hóa dấu câu nội bộ; cần nghe trước khi duyệt. Chèn khoảng nghỉ 150 ms giữa đoạn. Output là PCM16 WAV; kiểm tra giải mã, số frame, sample rate, channel và giới hạn 32 MB. Chỉ giọng đã cấu hình và tốc độ tổng hợp 1.0 được bật; tốc độ nghe là chức năng player.

Heartbeat lease mỗi 15 giây. Mất lease thì không complete. Upload dùng client riêng, không chuyển API Authorization sang S3 và không theo redirect. Complete có thể retry an toàn khi mất response. Polling backoff tối đa 60 giây. Ctrl+C yêu cầu dừng, không upload kết quả đang tạo dở; backend thu hồi job sau lease expiry. File tạm được xóa sau mỗi job. Log chỉ có job ID, thời gian và loại lỗi.

## Kiểm thử

```powershell
python tts-agent/tests/run_tests.py
& "$ttsSdkRoot/.venv/Scripts/python.exe" -B tts-agent/scripts/gpu_smoke.py --sdk-path $ttsSdkRoot --adapter-dir $ttsAdapter --output artifacts/local-tts/kaggle-smoke.wav
```

Unit test dùng mock SDK/HTTPS và audio smoke. Script GPU dùng đúng adapter của agent với checkpoint Kaggle thật, không gọi API/S3. Nó báo duration, thời gian gồm load model và peak GPU allocation. Nghe file để đánh giá phát âm; không suy ra chất lượng tiếng Anh hay khả năng chạy mọi GPU chỉ từ smoke test này.
