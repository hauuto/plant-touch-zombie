# Plant Touch Zombie

Game Unity 2D cho Android gồm 5 map, mỗi map 6 màn. Người chơi vẽ ký hiệu trên màn hình để chọn mục tiêu. Unity Sentis chạy bộ nhận dạng trên thiết bị, dùng backbone DINOv2-small và bộ phân loại logistic regression. FastAPI lưu hồ sơ, kết quả lượt và tiến độ map/stage vào SQLite. Docker Compose chạy API và Caddy trên Azure VM theo cấu hình triển khai của repo.

| Thư mục | Nội dung |
|---|---|
| `unity/` | Scene, gameplay, dữ liệu 30 màn và công cụ build Android |
| `ml/`, `shared/` | Checkpoint, export ONNX và danh mục ký hiệu gameplay |
| `backend/` | API FastAPI, SQLite, pytest |
| `infra/` | Compose, Caddy và cấu hình triển khai |
| `docs/` | Thiết kế, kế hoạch thử và bằng chứng |

## Chạy backend

Từ thư mục gốc, dùng PowerShell và Python 3.12.

```powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r backend/requirements.txt
Push-Location backend
..\.venv\Scripts\python.exe -m pytest -q
# Set API_KEY in this shell for authenticated local requests.
..\.venv\Scripts\python.exe -m uvicorn main:app
Pop-Location
```

Kiểm tra `http://127.0.0.1:8000/health`. Với Docker, chuẩn bị `infra/.env` từ `infra/.env.example`, đặt tên miền và khóa qua cấu hình riêng, rồi chạy từ `infra/`:

```powershell
docker compose up -d --build
docker compose ps
```

Xem [triển khai Azure và yêu cầu tên miền](docs/deploy-azure.md), [hợp đồng API](docs/api.md), [Cloud Console](docs/cloud-dashboard.md) và [theo dõi người chơi](docs/player-tracking.md).

## Mở Unity và build APK

1. Cài Unity **6000.5.8f1** và Android Build Support (SDK, NDK, OpenJDK). Mở thư mục `unity/` bằng Unity Hub.
2. Chuẩn bị ONNX và metadata cùng bộ theo [hướng dẫn AI](docs/ai-recognition.md). Mở `Assets/Scenes/MainMenu.unity` để vào game, hoặc `Assets/Scenes/Gameplay.unity` để kiểm tra gameplay trực tiếp.
3. Tạo cấu hình local `unity/Assets/Resources/api_config.json` từ mẫu `unity/api_config.example.json`. Dùng endpoint HTTPS cho Android.
4. Chọn **PlantTouchZombie → Build Android APK**. APK phát triển nằm trong `unity/Builds/`.
5. Dùng [kế hoạch kiểm thử](docs/test-plan.md) và [bảng bằng chứng rubric](docs/rubric-evidence.md) để ghi kết quả trên thiết bị.

Giữ khóa trong môi trường backend hoặc `infra/.env` riêng và cấu hình Unity local. Không đưa khóa, file cấu hình thật hoặc APK có khóa dùng chung lên GitHub. Khóa nhúng trong APK có thể bị trích xuất, nên dùng khóa thử riêng cho bản demo.

Phần lưu trữ bộ ảnh baked nằm tại `art-source/PvZBakedSymbols/`. Game hiện dùng `unity/Assets/ZombieAnimation/`, gồm ảnh lặn của Snorkel trong `Special/`. `tools/import_baked_zombie_assets.py` phục vụ lưu trữ và đối chiếu gói cũ. Xem [hồ sơ bộ ảnh](docs/baked-zombie-assets.md).

## Nhóm và giấy phép

Hậu phụ trách hạ tầng và gameplay, Khôi phụ trách dataset và mô hình, Vỹ phụ trách thiết kế màn và asset. Xem [nguồn và giấy phép asset](docs/licenses.md) và [giấy phép font](docs/fonts-license.md).
