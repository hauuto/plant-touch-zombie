# Bằng chứng chấm điểm

Bảng chỉ ghi trạng thái bằng chứng hiện có. Unity, điện thoại, Azure, Docker và demo trực tiếp trong phiên này là **NOT RUN**.

| Tiêu chí | Bằng chứng và cách tái tạo | Trạng thái |
|---|---|---|
| Unity 2D · 20 điểm | `unity/Assets/Scenes/{MainMenu,Gameplay}.unity`, `GameManager.cs`, `WaveSpawner.cs`, `TouchDrawCanvas.cs` và `unity/Assets/Data/Levels/Map1` đến `Map5`. Mở `unity/` bằng Unity 6000.5.8f1, chạy MainMenu và quay thao tác chọn map, stage và vẽ ký hiệu. | ĐÃ CÓ TRONG REPO / CẦN CHỤP BẰNG CHỨNG |
| Deep learning · 20 điểm | `ml/best_dinov2s_lr/`, checkpoint DINOv2-small + LR, 19 lớp và Unity Sentis. Chạy `./ml/best_dinov2s_lr/prepare_unity_model.ps1` với Python 3.12 x64. Bản ONNX cấp riêng dùng SHA-256 `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675`. Dùng `Get-FileHash unity/Assets/Models/symbol_dinov2s.onnx -Algorithm SHA256` để ghi hash của bản đang thử. LOPO 97,7% ± 1,1% do Khôi báo cáo trong `lopo_summary_19.json`, chưa kiểm chứng độc lập trong phiên này. | ĐÃ CÓ TRONG REPO / CẦN CHỤP BẰNG CHỨNG |
| Mobile deployment · 20 điểm | `unity/Assets/Editor/BuildAndroid.cs`, menu **PlantTouchZombie → Build Android APK**. Dùng Unity có Android Build Support và cấu hình local `api_config.json` nằm ngoài Git. Có thể bật `PTZ_ANDROID_BUDGET=1` trước khi khởi chạy Unity. Sau build, trong checkout sạch dùng riêng cho build, xem diff rồi `git restore -- unity/Assets/PvZBakedSymbols/`. Quay APK trên máy thật và ghi build SHA, mẫu máy và phiên bản Android. | NOT RUN / CẦN CHỤP BẰNG CHỨNG |
| Cloud integration · 20 điểm | `backend/main.py` và [triển khai Azure](deploy-azure.md), API HTTPS với `X-API-Key`, `/health`, `/stats/overview`. Chạy kiểm tra bên dưới rồi ghi trước/sau một lượt thử trên hồ sơ riêng. | NOT RUN / CẦN CHỤP BẰNG CHỨNG |
| Docker · 20 điểm | `infra/docker-compose.yml`, `infra/Caddyfile`, `backend/Dockerfile`, volume `sqlite_data`. Từ `infra/`, chạy `docker compose up -d --build` và `docker compose ps`; ghi trạng thái backend/Caddy và kiểm tra dữ liệu còn sau khi restart dịch vụ. | ĐÃ CÓ TRONG REPO / NOT RUN |
| Kế hoạch, kiểm thử, tích hợp, tài liệu, demo | [Test plan](test-plan.md), [thiết kế](gameplay-design-5-map-30-man.md), [hợp đồng API](api.md), [nhận dạng](ai-recognition.md), [trace](gameplay-tracing.md). Dùng mẫu test plan để gắn ảnh, video và log với commit được thử. | ĐÃ CÓ TRONG REPO / CẦN CHỤP BẰNG CHỨNG |

```powershell
# Set PTZ_BASE_URL and API_KEY privately before running.
Invoke-RestMethod "$env:PTZ_BASE_URL/health"
Invoke-RestMethod "$env:PTZ_BASE_URL/stats/overview" -Headers @{ 'X-API-Key' = $env:API_KEY }
```

THIẾU ngày và người demo, APK đã xác minh, video tích hợp, kết quả Azure tại thời điểm chấm và bằng chứng Docker chạy thật.
