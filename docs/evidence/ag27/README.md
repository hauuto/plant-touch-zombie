# Bằng chứng kiểm chứng AG-27 (Hiệu chỉnh hồ bơi, mái nhà, mép trái camera + gộp `codex/cx14-frost-lane-ui`)

- **Ngày thực hiện**: 14/12/2026 (Unity `6000.5.8f1` URP, Windows)
- **Nhánh**: `antigravity/ag27-calib-fixes` (tạo từ `origin/main` = `ac666ceafe021870e010333604fa42c070deb47b`)
- **Gộp Pha 2**: `origin/codex/cx14-frost-lane-ui` (`e490c53634d6cb2474f2185edd6def1ed97d80ec`) — merge `--no-ff` sạch, 0 xung đột.
- **Công cụ đo ảnh nền**: `tools/measure_backgrounds.ps1` (không đưa vào build Unity).

## 1. Bảng số đo trước / sau

| Tham số (`LaneLayout`) | Trước AG-27 | Sau AG-27 | Ghi chú đo thực tế (1400×600 @ 100 PPU) |
|---|---|---|---|
| `PoolWaterWorldMaxY` | `+0.15` | **`-0.01`** | Mép trên nước `map3_pool_day.jpg` & `map4_pool_night.jpg`: `y_px=299..301` |
| `PoolWaterWorldMinY` | `-1.44` | **`-1.63`** | Mép dưới nước `map3_pool_day.jpg` (`y_px=463`) & `map4_pool_night.jpg` (`y_px=462`) |
| `PoolMapLaneFeetY` | `{1.35, 0.46, -0.42, -1.22, -2.05}` | **`{1.50, 0.55, -0.70, -1.50, -2.18}`** | Làn 1 trên cỏ cách viền đá `0.19 wu`; làn 2–3 cách nhau `0.80 wu` nằm trọn trong nước; làn 4 ở giữa hàng cỏ dưới hồ (cách đáy camera `-2.90` là `0.72 wu`) |
| `GetHeroY(2/3, true)` | `-0.313` / `-1.058` | **`-0.415` / `-1.225`** | Tính trực tiếp từ tâm 2 nửa vùng nước `Lerp(PoolWaterWorldMaxY, PoolWaterWorldMinY, 0.25/0.75)` |
| `PoolLilyPad` X (`GameManager`) | `plantX + 0.08` | **`plantX`** (`dx=0.000`, `dy=0.020`) | Căn đồng nhất X/Y cho cả làn 2 và làn 3 (`|dx| <= 0.05`) |
| `RoofMapLaneFeetY` (cột 0) | `{0.75, -0.05, -0.85, -1.65, -2.45}` | **`{0.50, -0.30, -1.10, -1.90, -2.70}`** | Đáy 5 hàng ngói cột 0 đo tại `y_px ≈ 273, 355, 437, 519, 595`; khoảng cách đều `0.80 wu` |
| `GetRoofElevationOffset` đỉnh mái | `+0.90` (tại `x ∈ [0.35, 2.35]`) | **`+0.95`** (đỉnh), `+0.65` (spawn `x=3.95`) | Khớp đường cong mái trên cả `03_Roof_Day.jpg` và `04_Roof_Night.jpg` |

### Nguyên nhân Dưa Hấu (Melon-pult) trông như lệch trái ở làn 2
- Sprite `MelonPult_placeholder.png` (`210×179`, PPU `185`, pivot `(0.5, 0.08)`) đặt **thân cây ở góc dưới-phải** (`dx = +0.202 wu`) và **giỏ + quả dưa lớn ở góc trên-trái** (`dx = -0.216 wu`, `dy = +0.586 wu`). Khi chỉ có 1 Melon-pult đứng trên **làn 3**, phần quả dưa trên-trái vươn lên ngang cao độ lá sen **làn 2** (đang trống) ở phía trái ~`0.30–0.40 wu`.
- Ngoài ra `GameManager.RebuildFixedPoolLilyPads()` từng đặt lá sen lệch `+0.08 wu` sang phải so với `plantX`; nay đã đưa về `plantX` (`dx = 0.000`, `dy = 0.020` giống hệt nhau trên cả làn 2 và làn 3).

## 2. Kết quả camera theo 8 tỉ lệ (`CameraFitter2D`, `edgeMargin = 0.15`)

| Tỉ lệ | `aspect` | `ortho` | `center` | Khung nhìn `[L, R, B, T]` | Biên tối thiểu |
|---|---:|---:|---|---|---:|
| `4:3` | `1.3333` | `2.850` | `(-0.550, 0.000)` | `[-4.350, 3.250, -2.850, 2.850]` | `0.150` |
| `16:10` | `1.6000` | `2.850` | `(-0.550, 0.000)` | `[-5.110, 4.010, -2.850, 2.850]` | `0.150` |
| `16:9` | `1.7778` | `2.850` | `(-0.550, 0.000)` | `[-5.617, 4.517, -2.850, 2.850]` | `0.150` |
| `18:9` | `2.0000` | `2.850` | `(-0.550, 0.000)` | `[-6.250, 5.150, -2.850, 2.850]` | `0.150` |
| `19.5:9` | `2.1667` | `2.850` | `(-0.550, 0.000)` | `[-6.725, 5.625, -2.850, 2.850]` | `0.150` |
| `2.222:1` (`2800×1260`) | `2.2222` | `2.850` | `(-0.517, 0.000)` | `[-6.850, 5.817, -2.850, 2.850]` | `0.150` |
| `21:9` | `2.3333` | `2.850` | `(-0.200, 0.000)` | `[-6.850, 6.450, -2.850, 2.850]` | `0.150` |
| `2800×1080` | `2.5926` | `2.642` | `(0.000, 0.208)` | `[-6.850, 6.850, -2.434, 2.850]` | `0.150` |

## 3. Ảnh bằng chứng (`docs/evidence/ag27/`)

| Tệp ảnh | Nội dung đã mở xem trực tiếp |
|---|---|
| `map3_1_overlay_16x9.jpg`, `map3_1_overlay_222.jpg`, `map3_1_overlay_4x3.jpg` | Màn 3-1 (hồ ngày) ở 16:9, 2800×1260 và 4:3 có đường overlay 5 làn + khung nước tím; DuckyTube nằm trọn trong nước, mép trái không hở. |
| `map3_2_overlay_222.jpg` | Màn 3-2 ở 2800×1260 có overlay làn & khung nước. |
| `map4_1_overlay_16x9.jpg`, `map4_1_overlay_222.jpg`, `map4_1_overlay_4x3.jpg` | Màn 4-1 (hồ đêm) ở 16:9, 2800×1260 và 4:3 có overlay; khớp hoàn toàn với hình học hồ ngày. |
| `map5_1_overlay_16x9.jpg`, `map5_1_overlay_222.jpg`, `map5_1_overlay_4x3.jpg` | Màn 5-1 (mái nhà) ở 16:9, 2800×1260 và 4:3 có 5 đường cong bám đáy 5 hàng ngói, hàng ngói dưới cùng có zombie đứng đúng. |
| `codex_pool_rig_frost.jpg` | Tính năng Codex: zombie Rig (`DuckyTube` trong hồ & `Football` trên cỏ) hiện tint xanh + bông tuyết + sương băng rõ ràng. |
| `codex_shroom_lane_buttons.jpg` | Tính năng Codex: màn nấm 2-1 hiện đủ 5 nút chọn làn `1..5` mép trái, bấm nút `4` di chuyển Nấm Thẳng sang làn 3 (hàng 4). |

## 4. Kiểm thử tự động & Bản build APK AG-27

- **EditMode**: **24/24 suite PASS** (`160+` ca gồm 22 suite AG-26 `157/157` + `FrostLaneSelfTest` + `Ag27CalibVerify.RunSelfTest` `3/3`), `C5_ZombieTextureAndroidOverrides: 694/694`, `AUDIT_FAILURES=0`.
- **PlayMode**: `Ag27CalibVerify.RunCapture` (`EXIT=0`, `consoleErrors=0`), `AiStrokeGameplayCheck` (`PASSED`, `13/15` top-1, `laneCommandsVerified=5`), `AnimatedZombieGameplayCheck` (`EXIT=0`), `Ag26VyxVerify` (`EXIT=0`, `consoleErrors=0`).
- **APK AG-27**: `unity/Builds/plant-touch-zombie-2026-12-14-ag27.apk` (ngoài Git) — Development Build ARM64 (`PTZ_ANDROID_BUDGET=1`), `202.974.719` byte, SHA-256 `38CC52ABA714739E1DAC74E6F2346ABBB30C1B50D8070B612DF059EA87FCC873`, build từ commit `2dff7dd88fadc4b16947fe8c9bc1f74037a4ff1c` (`unity/` = `3a2d289a21492528844ff33069aaa5877fdba1bd`). 5 APK cũ (AG-22..AG-26) đã xác minh SHA-256 nguyên vẹn.
