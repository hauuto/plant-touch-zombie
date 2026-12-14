# Bằng chứng AG-34 — Nhận dạng hai tầng (CNN tí hon + CX-19 20 lớp) & APK ag34

- **Nhánh**: `antigravity/ag34-twotier-cx19-apk` (tạo trực tiếp từ `origin/main` đã có AG-32, AG-33, `6c2fe19`, `f33e1c7`; bỏ bước merge AG-32 theo chỉ đạo Hậu)
- **`origin/main` gốc**: `f33e1c727ba5c40f3b1697ea18005b83352355d8`
  - `origin/main^{tree}`: `3f2809501d6353974971e6aa336d1cad053a42d1`
  - `origin/main:unity`: `056965b57679d8d5867658e01ecd5726a190e6d3`
- **Commit build APK (chỉ sửa ghi chú Bước 5)**: `405d3472301c61b19ea1efa58e0b4b82f531c153` (`unity/`: `ebacb67e764473c2720cb6820ee0681163619a2a`)

## Kết quả Bước 3–8

| Bước | Nội dung | Kết quả |
|---|---|---|
| 3a | `Gameplay.unity` so với `origin/main` | **PASS** — 0 khác biệt (giữ nguyên `recognizerMode: 3` của Khôi) |
| 3b | `git ls-files` cho `tiny_kd.onnx` & `tiny_kd_classes.json` | **PASS** — `tiny_kd.onnx` (`495,269` B, SHA-256 `04630353A3942062E0F9906623AD80F1BF6B92BE73CEE3F98A90E2A22D8DF70B`) và `tiny_kd_classes.json` đều có trong git |
| 3c | `symbol_dinov2s.meta.json` & `final20_v5_dinov2s_lr.joblib` | **PASS** — 20 lớp CX-19 (`T=0.7884703535111477`, `prob_thr=0.9703434109687805`, `dist_thr=0.2062949687242508`), joblib SHA-256 `733c647322ec0659be3771ac499bc1a30e02f0f6c62c03ab23424ef3741e39b4` |
| 4 | `unity/Assets/Models/symbol_dinov2s.onnx` (gitignored) | **PASS** — `108,634,943` B, SHA-256 `2d717edf680248d73073eaee6e2e5966ce30faa8eed9eba58300a9d83e72130e` (đúng bản CX-19 của AG-32) |
| 5 | Chiều đầu ra thật của `tiny_kd.onnx` | **PASS** — `[('logits', [1, 20])]` (20 lớp). Đã sửa chuỗi ghi chú `"output"` trong `tiny_kd_classes.json` từ `logits[1,19]` thành `logits[1,20]` ở commit riêng `405d347` |
| 6 | Biên dịch Unity 6000.5.8f1 + 25 suite EditMode (`Ag28PoolVisualVerify.RunAllEditModeSuites`) | **PASS** — `0 error CS`, `EDITMODE_EXIT=0`, `AUDIT_FAILURES=0`, `C5_ZombieTextureAndroidOverrides=694/694` |
| 7 | `AiStrokeGameplayCheck.Run` | **PASS** (`EXIT=0`) — **Chế độ 0 (`RecognizerMode.SentisOnDevice`, chỉ DINOv2 tầng 2; KHÔNG đi qua hai tầng)** vì `AiStrokeGameplayCheck` ép `recognizerMode == SentisOnDevice`. Kết quả: `13/15` canonical top-1, `13` accepted, `0` lỗi canonical nhận nhầm (`L -> I` và `M -> V` đều bị từ chối); `digitCorrectTop1=2/4`, `digitAccepted=2/4`, `laneCommandsVerified=5`; `unknown_scribble` nhận thành `star` (`accepted=True`, `conf=0.9998`, `dist=0.1507`). Đo chế độ 3 (TwoTier) + `Fallbacks`: **NOT RUN** (do `AiStrokeGameplayCheck` không hỗ trợ mode 3) |
| 8 | Quét an toàn trước commit | **SẠCH** — `git diff --stat origin/main` chỉ chứa `unity/Assets/Resources/Models/tiny_kd_classes.json` (`+1/-1`); không chứa APK, `api_config.json`, `.env`, `.onnx` mới, khóa API/`sk-`/`Bearer ` |

## APK AG-34 (Bước 9)

- **Đường dẫn**: `c:\GitHub\plant-touch-zombie\unity\Builds\plant-touch-zombie-2026-12-15-ag34.apk`
- **Kích thước**: `217,507,209` byte (`+474,464` byte so với AG-32, phản ánh đóng gói thêm `tiny_kd.onnx` + mã hai tầng)
- **SHA-256**: `6A053433C273F28E166EB38A464172FE9477CFC32FEB2C24FD0BFF2FE657307E`
- **Cấu hình build**: Development Build, ARM64, `PTZ_ANDROID_BUDGET=1`, thời gian `748.7s`, `BUILD_EXIT=0`; đã xóa `unity\Library\Bee` sau build.
- **APK cũ**: Toàn bộ 10 APK cũ đều nguyên vẹn (AG-32: `217,032,745` byte, SHA-256 `EA24709E306F6307A3BCAA08EF403CD55A3311E6695D8FD8C802945E55B40979`).

## Ghi chú & NOT RUN

- Chưa thử trên điện thoại thật; chưa có số đo CNN tí hon trên nét ngón tay (xem CX-20).
- `AiStrokeGameplayCheck` ở chế độ hai tầng (`recognizerMode = 3`) và tỉ lệ `Fallbacks` tầng 1 -> tầng 2: **NOT RUN** (harness kiểm thử chỉ chạy mode 0).
