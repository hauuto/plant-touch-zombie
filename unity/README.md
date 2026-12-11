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

File `*.onnx` bị `.gitignore` chặn. Trước khi chạy game ở chế độ `SentisOnDevice`, xuất lại model:

    cd ml\best_dinov2s_lr
    pip install -r requirements.txt transformers onnx onnxruntime
    python export_onnx.py --model final_dinov2s_lr.joblib --out ..\..\unity\Assets\Models\symbol_dinov2s.onnx

Lưu ý: nếu Unity tự xoá `unity/Assets/Models/symbol_dinov2s.onnx.meta` khi máy chưa có file .onnx, KHÔNG commit việc xoá đó, chạy `git restore unity/Assets/Models/symbol_dinov2s.onnx.meta`. File .meta giữ GUID để scene không mất tham chiếu model.

Sau đó mở `Gameplay.unity`, chọn `TouchDrawCanvas`, kéo `Assets/Models/symbol_dinov2s.onnx` vào ô `Model Asset` của `SentisSymbolRecognizer` nếu bị mất tham chiếu.

## Kết nối backend

Copy `unity/api_config.example.json` vào `unity/Assets/Resources/api_config.json` rồi dán `apiKey` do Hậu gửi riêng. Không commit file này (đã được chặn trong `.gitignore`). Nếu thiếu file, game sẽ dùng mặc định `localhost` (`http://127.0.0.1:8000`) và ghi cảnh báo.
