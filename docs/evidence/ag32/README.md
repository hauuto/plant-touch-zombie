# Bằng chứng kiểm chứng AG-32 (Đổi sang mô hình 20 lớp CX-19 + build APK từ `main`)

- **Ngày thực hiện**: 15/12/2026 (Unity `6000.5.8f1` URP, Windows)
- **Phương án Hậu chọn**: **PHƯƠNG ÁN B** — Mô hình 20 lớp **CX-19** (`origin/codex/cx19-circle-finger` = `ecd1546f8c5e41ea1f1c5c2481821860547cccb8`, PASS 7/7 trong `docs/model-20-update.md`)
- **Nhánh**: `antigravity/ag32-model-swap-apk` (tạo từ `origin/main` = `604bad4e3ca5d7e62db8da8261c29a44fe3cf92b`)
- **Commit build APK**: `cb063ea630cbf03dae094b646e43cea97cf87e00` (`tree`: `48c6ddfd8d72a705c5a2d5517476cfc34572057c`, `unity/`: `4b472a3e5fbb625fd86f8eccbc71b13d2bff2668`)

## 1. Thông tin mô hình 20 lớp CX-19

- **Joblib**: `ml/best_dinov2s_lr/final20_v5_dinov2s_lr.joblib`, SHA-256 `733c647322ec0659be3771ac499bc1a30e02f0f6c62c03ab23424ef3741e39b4` (khớp SHA Hậu giao và `docs/model-20-update.md`).
- **ONNX xuất trên máy build** (`unity/Assets/Models/symbol_dinov2s.onnx`, ngoài Git): `108.634.943` byte, SHA-256 `2d717edf680248d73073eaee6e2e5966ce30faa8eed9eba58300a9d83e72130e` (`0` node `Resize`, PyTorch vs ONNX `max_prob_diff=0.000000`; tham chiếu Codex A6000: `0a471cdabecd8a4f7a46aa66eb15b6cebbb9846443d7c95cebb49edee3f70217`).
- **Metadata (`symbol_dinov2s.meta.json`)**: 20 lớp ASCII `2,3,4,5,6,E,I,L,M,N,V,gach,gon_song,hexagon,sam,sao,tam_giac,tim,tron,vuong`; `img_size=224`; `temperature=0.78847035`; `prob_thr=0.97034341`; `dist_thr=0.20629497`; `min_ink_pixels=40`.

## 2. Kết quả kiểm thử

| Phép thử | Kết quả | Chi tiết |
|---|---|---|
| `AiStrokeGameplayCheck.Run` | **PASSED (`EXIT=0`)** | `modelClasses=20`, `canonicalCases=15`, `correctTop1=13/15`, `acceptedCanonical=13` (`accepted_wrong=[]`), `digitCorrectTop1=2/4`, `digitAccepted=2/4`, `laneCommandsVerified=5` |
| `audit_unity_recognition.py` | **PASSED (`EXIT=0`)** | `input_pixels_exact=true`, `all_top1_match=true`, `max_probability_diff=9.239e-6`, `max_distance_diff=5.215e-7` |
| EditMode 25 suite (`Ag28PoolVisualVerify.RunAllEditModeSuites`) | **PASS (`EXIT=0`)** | `25/25` suite PASS, `C5_ZombieTextureAndroidOverrides: 694/694`, `AUDIT_FAILURES=0` |
| `Ag31Verify.RunNextButtonSelfTest` | **PASS (`EXIT=0`)** | `2/2 PASS` (`30/30` màn) |
| `FlaggedOneDetectorSelfTest.Run` | **PASS (`EXIT=0`)** | `55/55 PASS` |
| `Cd01Verify.RunSelfTest` | **PASS (`EXIT=0`)** | `0 failures` |

## 3. Bản build APK AG-32

- **Tệp**: `unity/Builds/plant-touch-zombie-2026-12-15-ag32.apk` (ngoài Git) — Development Build ARM64 (`PTZ_ANDROID_BUDGET=1`), đóng gói mô hình 20 lớp CX-19 (`108.634.943` byte ONNX).
- **Dung lượng**: `217.032.745` byte
- **SHA-256**: `EA24709E306F6307A3BCAA08EF403CD55A3311E6695D8FD8C802945E55B40979`
- **8 APK cũ (AG-22..AG-28 & AG-31)**: đã xác minh SHA-256 nguyên vẹn; `unity\Library\Bee` đã xóa sau build.
- **Điện thoại Android thật**: **NOT RUN** (THIẾU).
