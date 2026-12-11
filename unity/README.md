# Unity Project: plant-touch-zombie

- **Unity Version**: `6000.5.8f1`
- **Target Platform**: Android
- **Product Name**: `plant-touch-zombie`
- **Package Name (Bundle Identifier)**: `com.hauuto.planttouchzombie`

## Quy ước làm việc

- Mỗi scene chỉ một người sửa tại một thời điểm để tránh xung đột merge trên file `.unity`.
- Mở project bằng đúng phiên bản Unity `6000.5.8f1`.
- Không tạo Unity project mới trong thư mục này và không commit lại file `ProjectSettings`/`Packages` từ project khác (sẽ xung đột). Chỉ thêm nội dung vào `unity/Assets/`.

## Model nhận dạng (.onnx không nằm trong Git)

File `*.onnx` bị `.gitignore` chặn. Tại **gốc repository**, dùng Python **3.12 x64** và kết nối mạng cho lần đầu, chạy:

```powershell
.\ml\best_dinov2s_lr\prepare_unity_model.ps1
```

Script tạo môi trường `.venv` riêng, dùng dependency lock và backbone revision cố định để xuất ONNX từ checkpoint `final_dinov2s_lr.joblib` đang có trong repo. Backbone DINOv2-small được tải từ Hugging Face; phần classifier/temperature/kNN lấy từ checkpoint của dự án. Xem [hướng dẫn AI và giới hạn nhận dạng](../docs/ai-recognition.md).

Lưu ý: nếu Unity tự xoá `unity/Assets/Models/symbol_dinov2s.onnx.meta` khi máy chưa có file .onnx, KHÔNG commit việc xoá đó, chạy `git restore unity/Assets/Models/symbol_dinov2s.onnx.meta`. File .meta giữ GUID để scene không mất tham chiếu model.

Sau đó mở project `unity`, chọn **PlantTouchZombie → Prepare AI Recognition** khi đang dừng Play Mode. Menu kiểm tra model/metadata và gán lại vào `Assets/Scenes/Gameplay.unity`. Mở scene này rồi Play.

## Zombie mặt ký hiệu và kiểm tra

- [Gameplay hiện tại, ảnh trước/sau và kiểm tra boss](../docs/pvz-symbols-gameplay.md).
- [Ghi log lượt chơi: nét vẽ → AI → mục tiêu → đạn → máu/ký hiệu](../docs/gameplay-tracing.md).
- [Bộ asset và demo riêng](../docs/pvz-symbols-import.md).

## Kết nối backend

Copy `unity/api_config.example.json` vào `unity/Assets/Resources/api_config.json` rồi dán `apiKey` do Hậu gửi riêng. Không commit file này (đã được chặn trong `.gitignore`). Nếu thiếu file, game sẽ dùng mặc định `localhost` (`http://127.0.0.1:8000`) và ghi cảnh báo.
