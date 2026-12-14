# Bằng chứng chấm điểm

Ngày 14/12/2026 đã có báo cáo kiểm thử Unity Editor, bản build APK, ảnh dashboard Azure ghi nhận container backend và kiểm thử pytest cục bộ. Bằng chứng chạy điện thoại thật, ảnh lệnh Docker và video demo còn THIẾU.

| Tiêu chí | Bằng chứng và cách tái tạo | Trạng thái |
|---|---|---|
| Unity 2D · 20 điểm | `unity/Assets/Scenes/{MainMenu,Gameplay}.unity`, `GameManager.cs`, `WaveSpawner.cs`, `TouchDrawCanvas.cs` và `unity/Assets/Data/Levels/Map1` đến `Map5`. Mở `unity/` bằng Unity 6000.5.8f1, chạy MainMenu và quay thao tác chọn map, stage và vẽ ký hiệu. | ĐÃ CÓ test Editor và ảnh/video minh họa trong `docs/evidence/`. |
| Deep learning · 20 điểm | `ml/best_dinov2s_lr/`, checkpoint DINOv2-small + LR, 19 lớp và Unity Sentis. Chạy `./ml/best_dinov2s_lr/prepare_unity_model.ps1` với Python 3.12 x64. Bản ONNX cấp riêng dùng SHA-256 `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675`. Dùng `Get-FileHash unity/Assets/Models/symbol_dinov2s.onnx -Algorithm SHA256` để ghi hash của bản đang thử. LOPO 97,7% ± 1,1% do Khôi báo cáo trong `lopo_summary_19.json`, chưa kiểm chứng độc lập trong phiên này. | ĐÃ CÓ ONNX 19 lớp với SHA-256 ở cột bằng chứng và kết quả AiStroke 13/15 top-1. LOPO do Khôi báo cáo, chưa kiểm chứng độc lập. |
| Mobile deployment · 20 điểm | `unity/Assets/Editor/BuildAndroid.cs`, menu **PlantTouchZombie → Build Android APK**. Dùng Unity có Android Build Support và cấu hình local `api_config.json` nằm ngoài Git. Quay APK trên máy thật và ghi build SHA, mẫu máy và phiên bản Android. | ĐÃ BUILD APK Development ARM64. SHA-256 ở bảng bản build. Chạy điện thoại thật: THIẾU. |
| Cloud integration · 20 điểm | `backend/main.py` và [triển khai Azure](deploy-azure.md), API HTTPS với `X-API-Key`, `/health`, `/stats/overview`. Chạy kiểm tra bên dưới rồi ghi trước/sau một lượt thử trên hồ sơ riêng. | ĐÃ TRIỂN KHAI trên Azure. ĐÃ CÓ bằng chứng `/health`, `/dashboard`, `/stats/overview` trước/sau restart tại [evidence/ag33-cloud-docker/](evidence/ag33-cloud-docker/). Ảnh Azure Portal: THIẾU (Hậu tự chụp). |
| Docker · 20 điểm | `infra/docker-compose.yml`, `infra/Caddyfile`, `backend/Dockerfile`, volume `sqlite_data`. Từ `infra/`, chạy `docker compose up -d --build` và `docker compose ps`; ghi trạng thái backend/Caddy và kiểm tra dữ liệu còn sau khi restart dịch vụ. | ĐÃ CÓ Compose, Caddy, Dockerfile, log `docker compose ps`, `docker stats`, `docker volume ls`, kiểm dữ liệu bền vững sau `docker compose restart backend` trên VM và `docker build`/run cục bộ tại [evidence/ag33-cloud-docker/](evidence/ag33-cloud-docker/). |
| Kế hoạch, kiểm thử, tích hợp, tài liệu, demo | [Test plan](test-plan.md), [thiết kế](gameplay-design-5-map-30-man.md), [hợp đồng API](api.md), [nhận dạng](ai-recognition.md), [trace](gameplay-tracing.md). Dùng mẫu test plan để gắn ảnh, video và log với commit được thử. | ĐÃ CÓ kế hoạch, tài liệu và bằng chứng kiểm thử. Video, tên người và ngày demo: THIẾU. |

```powershell
# Set PTZ_BASE_URL and API_KEY privately before running.
Invoke-RestMethod "$env:PTZ_BASE_URL/health"
Invoke-RestMethod "$env:PTZ_BASE_URL/stats/overview" -Headers @{ 'X-API-Key' = $env:API_KEY }
```

## Bản build Android

Theo báo cáo AG-22 và AG-23, Unity 6000.5.8f1 đóng gói bản Development Build ARM64, package `com.hauuto.planttouchzombie`, gồm hai scene MainMenu và Gameplay.

| Bản | Tên tệp | Dung lượng (byte) | SHA-256 | Commit build | Cây `unity/` |
|---|---|---:|---|---|---|
| AG-22 | `plant-touch-zombie-2026-12-14.apk` | 201.320.013 | `DD3D4FB3C86520975E150C777C5027EA88ACA42316FDD30F5CBA380421F7AE28` | `d14aad96b275554eeba6fe7aa1e61b8c9da3b3f9` | `29852bf8af0c65c00a00290fa533805951219219` |
| AG-23 | `plant-touch-zombie-2026-12-14-ag23.apk` | 201.356.285 | `D6155878875C0204AC2B4CAB6153E8284EFE35521916A6148921AB0BFD09E5B5` | `ec6382b31dfa145d317c8de9c9e9758f70fb3d26` | `674eb5861cd3a3acf6c0fc157030aecea3e1989c` |
| AG-24 | `plant-touch-zombie-2026-12-14-ag24.apk` | 201.362.985 | `B060AE51BCDC11DCE99B162D47472BFF1F1B28CE6D50DD8DCB22FD30FBE3730A` | `1031ea2d89ca34cac39df4852f7170121df4871a` | `6aef48e9cfd0f39c55f8fc0409be64fff69f9c2f` |
| AG-25 | `plant-touch-zombie-2026-12-14-ag25.apk` | 201.365.469 | `627262A53D07E830F686A7316021965CFA26F96C12F654B60EB67842C77B2D57` | `6a265f81dbedc138085c03c6c20507350345464e` | `11b87e33e31324820de56027c534d7ac200e5e1c` |
| AG-26 | `plant-touch-zombie-2026-12-14-ag26.apk` | 202.959.859 | `4B5142338069F0C3D6891DDB3C0B69A7C8411A7D7CE32BD09352653305073B03` | `042f6eec0eeb384c282f5f980876472104e8a9cb` | `7c407de950d61b0a042c28817258ccacec932165` |
| AG-27 | `plant-touch-zombie-2026-12-14-ag27.apk` | 202.974.719 | `38CC52ABA714739E1DAC74E6F2346ABBB30C1B50D8070B612DF059EA87FCC873` | `2dff7dd88fadc4b16947fe8c9bc1f74037a4ff1c` | `3a2d289a21492528844ff33069aaa5877fdba1bd` |
| AG-28 | `plant-touch-zombie-2026-12-14-ag28.apk` | 202.980.263 | `3E14B608558808B4233F3CF609C50D9AB34E7F093FFAF4CFEE734BD8E7B9E332` | `2019d19864da286f5151574825fb46cf052ff468` | `15d6800d75ba2bc54c0f7523d50fb269d5e4a3e8` |
| AG-31 | `plant-touch-zombie-2026-12-14-ag31.apk` | 214.953.815 | `170232B1F867EA9815B26FAD67F6D8968F9F5DD6B138A9BED33ADC0887CE6034` | `84f65423acce811c9dce95b37aee5d4506da8404` | `13f066a71e550776f8ce85aef998d4d013616e67` |
| AG-32 | `plant-touch-zombie-2026-12-15-ag32.apk` | 217.032.745 | `EA24709E306F6307A3BCAA08EF403CD55A3311E6695D8FD8C802945E55B40979` | `cb063ea630cbf03dae094b646e43cea97cf87e00` | `4b472a3e5fbb625fd86f8eccbc71b13d2bff2668` |

Commit squash của PR #58 trên `main` là `f06dbcd0b5475ac4df5720cc6c35286b6025f1f8` và có cùng cây `unity/` với bản build AG-23.

Bản AG-24 là Development Build ARM64, package com.hauuto.planttouchzombie. Cây unity/ của bản build khớp main sau PR #60. Thay đổi chức năng so với AG-23 chỉ nằm ở giao diện màn Thống kê. Theo báo cáo AG-24, Antigravity ghi nhận 0 lỗi biên dịch, self-test 151/151 trên 21 suite và AUDIT_FAILURES=0. Codex không chạy lại các phép thử này.

Bản AG-25 (`plant-touch-zombie-2026-12-14-ag25.apk`, 201.365.469 byte, SHA-256 `627262A53D07E830F686A7316021965CFA26F96C12F654B60EB67842C77B2D57`) là Development Build ARM64, package `com.hauuto.planttouchzombie`, build từ commit `6a265f81dbedc138085c03c6c20507350345464e` (cây `unity/` `11b87e33e31324820de56027c534d7ac200e5e1c`). Theo báo cáo AG-25: 0 lỗi biên dịch, self-test 157/157 trên 22 suite, `AUDIT_FAILURES=0`, `AiStrokeGameplayCheck` 13/15, độ trễ ký hiệu 1 nét trong Editor giảm từ khoảng 524 ms xuống khoảng 120 đến 161 ms; đo trên điện thoại: THIẾU.

Bản AG-26 (`plant-touch-zombie-2026-12-14-ag26.apk`, 202.959.859 byte, SHA-256 `4B5142338069F0C3D6891DDB3C0B69A7C8411A7D7CE32BD09352653305073B03`) là Development Build ARM64, package `com.hauuto.planttouchzombie`, build từ commit `042f6eec0eeb384c282f5f980876472104e8a9cb` (cây `unity/` `7c407de950d61b0a042c28817258ccacec932165`, gộp `origin/vyx` `6a66bea9dba2f41538fb15cbf1a42a951b2c773f` vào nền AG-25). Theo báo cáo AG-26: 0 lỗi biên dịch, self-test 157/157 trên 22 suite, `C5_ZombieTextureAndroidOverrides` 694/694, `AUDIT_FAILURES=0`, `AiStrokeGameplayCheck` 13/15 (`laneCommandsVerified=5`), `AnimatedZombieGameplayCheck`, `Ag23SettingsStatsVerify` và `Ag26VyxVerify` PASS; đo trên điện thoại: THIẾU.

Bản AG-27 (`plant-touch-zombie-2026-12-14-ag27.apk`, 202.974.719 byte, SHA-256 `38CC52ABA714739E1DAC74E6F2346ABBB30C1B50D8070B612DF059EA87FCC873`) là Development Build ARM64, package `com.hauuto.planttouchzombie`, build từ commit `2dff7dd88fadc4b16947fe8c9bc1f74037a4ff1c` (cây `unity/` `3a2d289a21492528844ff33069aaa5877fdba1bd`, hiệu chỉnh làn hồ bơi Map 3–4, mái nhà Map 5, biên an toàn camera `0.15` + lấp viền phòng thủ và gộp `origin/codex/cx14-frost-lane-ui`). Theo báo cáo AG-27: 0 lỗi biên dịch, 24/24 suite EditMode PASS, `C5_ZombieTextureAndroidOverrides` 694/694, `AUDIT_FAILURES=0`, `AiStrokeGameplayCheck` 13/15 (`laneCommandsVerified=5`), `AnimatedZombieGameplayCheck`, `Ag26VyxVerify` và `Ag27CalibVerify` PASS; đo trên điện thoại: THIẾU.

Bản AG-28 (`plant-touch-zombie-2026-12-14-ag28.apk`, 202.980.263 byte, SHA-256 `3E14B608558808B4233F3CF609C50D9AB34E7F093FFAF4CFEE734BD8E7B9E332`) là Development Build ARM64, package `com.hauuto.planttouchzombie`, build từ commit `2019d19864da286f5151574825fb46cf052ff468` (cây `unity/` `15d6800d75ba2bc54c0f7523d50fb269d5e4a3e8`, căn bounds cây làn nước `MelonPult`/`LobShroom` gọn trong 1 lá sen, hạ `PoolMapLaneFeetY[4]=-2.50`, tối ưu nút làn, khoảng cách đáy 5 map, retry Cloud 30s vô hạn và `AudioSettingsPopup.OnDestroy`). Theo báo cáo AG-28: 0 lỗi biên dịch, 25/25 suite EditMode PASS, `C5_ZombieTextureAndroidOverrides` 694/694, `AUDIT_FAILURES=0`, `AiStrokeGameplayCheck` 13/15 (`laneCommandsVerified=5`), `AnimatedZombieGameplayCheck`, `Ag26VyxVerify` và `Ag28PoolVisualVerify` PASS; đo trên điện thoại: THIẾU.

Bản AG-31 (`plant-touch-zombie-2026-12-14-ag31.apk`, 214.953.815 byte, SHA-256 `170232B1F867EA9815B26FAD67F6D8968F9F5DD6B138A9BED33ADC0887CE6034`) là Development Build ARM64, package `com.hauuto.planttouchzombie`, build từ commit `84f65423acce811c9dce95b37aee5d4506da8404` (cây `unity/` `13f066a71e550776f8ce85aef998d4d013616e67`, gộp `origin/vyx` `49213fb` vào nền hồ bơi 6 làn CD-01 + AG-30 và tích hợp mô hình ONNX 20 lớp CX-17 `c4dca6a6...`). Theo báo cáo AG-31: 0 lỗi biên dịch, 25/25 suite EditMode PASS, `Ag31Verify.RunNextButtonSelfTest` 2/2 PASS (30/30 màn), `FlaggedOneDetectorSelfTest` 55/55, `Cd01Verify` 0 failures, `AUDIT_FAILURES=0`, `AnimatedZombieGameplayCheck` PASS, `AiStrokeGameplayCheck` (20 lớp) 13/15 (`acceptedCanonical=14`, `digitCorrectTop1=3/4`, `laneCommandsVerified=5`), `audit_unity_recognition.py` parity PASS (`max_prob_diff=1.153e-5`, `max_dist_diff=5.215e-7`); đo trên điện thoại: THIẾU.

Bản AG-32 (`plant-touch-zombie-2026-12-15-ag32.apk`, 217.032.745 byte, SHA-256 `EA24709E306F6307A3BCAA08EF403CD55A3311E6695D8FD8C802945E55B40979`) là Development Build ARM64, package `com.hauuto.planttouchzombie`, build từ commit `cb063ea630cbf03dae094b646e43cea97cf87e00` (cây `unity/` `4b472a3e5fbb625fd86f8eccbc71b13d2bff2668`, đổi mô hình sang bản 20 lớp **CX-19** `final20_v5_dinov2s_lr.joblib` `733c6473...` / ONNX `2d717edf...` trên nền `main` `604bad4e`). Theo báo cáo AG-32: 25/25 suite EditMode PASS, `Ag31Verify.RunNextButtonSelfTest` 2/2, `FlaggedOneDetectorSelfTest` 55/55, `Cd01Verify` 0 failures, `AUDIT_FAILURES=0`, `AiStrokeGameplayCheck` (20 lớp CX-19) 13/15 (`acceptedCanonical=13`, `accepted_wrong=[]`, `digitCorrectTop1=2/4`, `laneCommandsVerified=5`), `audit_unity_recognition.py` parity PASS (`max_prob_diff=9.239e-6`, `max_dist_diff=5.215e-7`); đo trên điện thoại: THIẾU.

## Kết quả Unity Editor theo báo cáo AG-23

[Báo cáo AG-23](evidence/ag23/README.md) ghi nhận 150/150 PASS trên 21 suite, `AUDIT_FAILURES=0` (30/30 màn) và AiStrokeGameplayCheck đạt 13/15 top-1. Mô hình `symbol_dinov2s.onnx` có 19 lớp và SHA-256 `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675`. Các phép thử này chạy trên máy Antigravity. Codex không chạy lại trong phiên CX-11.

## Azure tại thời điểm chụp

Ảnh do Hậu cung cấp lúc 10:56 ngày 14/12/2026 (UTC+7) ghi nhận backend tại `memory-sweeper-iuh.eastasia.cloudapp.azure.com` qua HTTPS và Caddy. VM `vm-memory-sweeper` chạy Linux, ở vùng `eastasia`, cấu hình `Standard_B2als_v2`, thuộc resource group `RG-MEMORY-SWEEPER`.

[Cloud Console](cloud-dashboard.md) tại `/dashboard` hiển thị container `8bb66bdaced0` và Python 3.12.16. Ảnh dashboard là bằng chứng container backend đang chạy trên VM theo cấu hình Docker Compose. Ảnh kết quả `docker compose ps` còn THIẾU. `/health` công khai. `/admin/*` và `/stats/overview` yêu cầu header `X-API-Key`.

| Người chơi | Lượt chơi | Lượt thắng | Tỉ lệ thắng | Độ chính xác nét vẽ |
|---:|---:|---:|---:|---:|
| 6 | 92 | 39 | 42,39% | 78,27% |

Các số liệu phản ánh thời điểm chụp và sẽ thay đổi.

## Bằng chứng nộp kèm

| Hạng mục | Đường dẫn |
|---|---|
| AG-17 | [evidence/ag17/](evidence/ag17/) |
| AG-18 | [evidence/ag18/](evidence/ag18/) |
| AG-19 | [evidence/ag19/](evidence/ag19/) |
| AG-20 | [evidence/ag20/](evidence/ag20/) |
| AG-21 | [evidence/ag21/](evidence/ag21/) |
| AG-22 | [evidence/ag22/](evidence/ag22/) |
| AG-23 | [evidence/ag23/](evidence/ag23/) |
| AG-24 | [evidence/ag24/](evidence/ag24/) |
| AG-25 | [evidence/ag25/](evidence/ag25/) |
| AG-26 | [evidence/ag26/](evidence/ag26/) |
| AG-27 | [evidence/ag27/](evidence/ag27/) |
| AG-28 | [evidence/ag28/](evidence/ag28/) |
| AG-31 | [evidence/ag31/](evidence/ag31/) |
| AG-32 | [evidence/ag32/](evidence/ag32/) |
| AG-33 (Cloud & Docker: VM + cục bộ) | [evidence/ag33-cloud-docker/](evidence/ag33-cloud-docker/) |
| AG-34 | [evidence/ag34/](evidence/ag34/) |
| Cloud Console | [cloud-dashboard.md](cloud-dashboard.md) |
| Checklist điện thoại | [phone-test-checklist.md](phone-test-checklist.md) |
| Kịch bản demo | [demo-script.md](demo-script.md) |

## Còn THIẾU trước khi nộp

- THIẾU xác nhận và ảnh chạy trên điện thoại thật, mẫu máy, phiên bản Android và FPS. Khôi đang thử.
- ~~THIẾU ảnh `docker compose ps` và ảnh phản hồi `/health` trên VM.~~ → **ĐÃ CÓ** trong [evidence/ag33-cloud-docker/](evidence/ag33-cloud-docker/) (`part-a-docker-compose-ps.txt`, `part-a-health.txt`, `part-a-restart-persistence.txt`, `part-a-dashboard.png`, `local-docker-part-b.txt`). Còn THIẾU ảnh Azure Portal (Hậu tự chụp, ẩn subscription ID/credit) và ảnh GitHub Actions `backend-tests.yml`.
- THIẾU video demo, tên người demo và ngày demo.
- Việc cần làm sau khi chấm là đổi khóa API.

## Kết quả backend pytest

Chạy `python -m pytest -q` trong `backend/` ngày 14/12/2026, kết thúc lúc 11:38:32 (UTC+7), với Python 3.12.16 tại commit `f06dbcd0b5475ac4df5720cc6c35286b6025f1f8`. Kết quả 50 passed, 0 failed và một cảnh báo deprecation từ Starlette.

## CD-01 (2026-12-14)

Hồ bơi 6 làn, căn cây trên lá sen, nhận "1 có cờ". Bằng chứng: [evidence/cd01/](evidence/cd01/). Đã kiểm tra trong Unity Editor; chưa build APK, chưa thử trên điện thoại.
