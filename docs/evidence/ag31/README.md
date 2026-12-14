# Bằng chứng kiểm chứng AG-31 (Gộp `origin/vyx` vào AG-30 + xuất ONNX 20 lớp CX-17 + build APK)

- **Ngày thực hiện**: 14/12/2026 (Unity `6000.5.8f1` URP, Windows)
- **Nhánh**: `antigravity/ag31-merge-vyx-apk`
- **Nền xuất phát**: `origin/antigravity/ag30-six-class-apk` (`1ce570323e9b576cddcbaa44e13d26cf7967c8cd`)
- **Nhánh Vỹ gộp (`--no-ff`)**: `origin/vyx` (`49213fb8a89b4a7a1d2d42ec8c63140142dbeb87`) → commit merge Phase A `f34cad2d0621451b7f517e88ee64730c9d122e74`
- **Mô hình 20 lớp CX-17**: lấy từ `origin/codex/cx16-mnist-train` (`8c2ec498c5d3265ffb6ce5f912c4fb65f8ce04fd`) → commit build `84f65423acce811c9dce95b37aee5d4506da8404` (`unity/` = `13f066a71e550776f8ce85aef998d4d013616e67`)

## 1. Giải quyết xung đột & chỉnh tối thiểu sau gộp

1. `unity/Assets/Scripts/Gameplay/RigZombieView.cs` (2 khối xung đột):
   - Khối 1 (`Sink`, `motion.authored`): `root.localPosition = new Vector3(drift / transform.lossyScale.x, -SwimDrop / transform.lossyScale.y);` (giữ X của Vỹ và hạ Y của CD-01).
   - Khối 2 (`Sample`): giữ `offset.y -= SwimDrop / Mathf.Max(.01f, Mathf.Abs(transform.lossyScale.y));` ngay trước toàn bộ khối Snorkel `"walk"` `-.32f` và `if (zombie.OnLilyPad)` của Vỹ.
2. `unity/Assets/Scripts/Gameplay/LaneLayout.cs` L108: đổi `new PoolLilyPad[LaneCount]` → `new PoolLilyPad[MaxLaneCount]`.
3. Cập nhật kiểm thử tương thích ghép/20 lớp:
   - `AnimatedZombieGameplayCheck.cs`: L112 `plant.MainRenderer` (do `VisualPivot` AG-28), L610 tọa độ bóng `BossShark` theo `z.transform.position.y`, L637 `SetLaneTerrain(Water)` cho `BossShark`.
   - `AiStrokeGameplayCheck.cs`: L316 `latestProbabilities.Length == report.modelClasses`, L298 tiền tố `cmd_` cho vòng `CheckDigits` để không ghi đè file `.f32` của vòng đầu.

## 2. Số đo & ảnh Phase C (`2800×1260`, đã mở xem trực tiếp)

| Tệp ảnh (`docs/evidence/ag31/`) | Số đo / Mô tả trực quan |
|---|---|
| `map3_1_water_and_pad_2800x1260.jpg` | `DuckWater_L3` (`inPool=True, visY=[-0.922,0.426]`), `SnorkWater_L4` (`sub=True, ctrY=-1.260` vs `padCtrY=-1.225`, lệch `-0.035`), `DuckPad_L3` & `SnorkPad_L4` (`onPad=True, inPool=False`), cỏ L1/L6 `dY=0.0000`. **Không có cộng chồng** giữa `SwimDrop` (`0.237`, chỉ khi `IsInPool`) và Snorkel `"walk"` (`-0.32`, chỉ khi `OnLilyPad`/trên bờ). |
| `map4_1_water_and_pad_2800x1260.jpg` | Hồ đêm 6 làn: `DuckWater_L3`, `SnorkWater_L4` (`ctrY=-1.250` vs `-1.225`), `DuckPad_L3`, `SnorkPad_L4` và cỏ L1/L6 (`dY=0.0000`) khớp hình học nền ngày. |
| `map3_6_boss_shark_2800x1260.jpg` | Màn 3-6 `BossShark` ở làn 4: thân cá mập và zombie cưỡi nằm trọn trong mặt nước (`pos=(0.45,-1.23), visibleY=[-1.444,0.125]`). |
| `map3_1_house_entry_1_start.jpg`, `2_mid.jpg`, `3_end.jpg` | 3 khung hình `HouseEntry` trên nền hồ 6 làn 3-1: camera lia/zoom sang hiên nhà, cửa gỗ mở sạch, zombie bước vào cửa (`enteringHouse=True, isPlaying=False`). |

## 3. Thông tin mô hình 20 lớp CX-17 & Kiểm thử

- **Joblib**: `ml/best_dinov2s_lr/final20_dinov2s_lr.joblib`, SHA-256 `8770f25455297b1f3bfde0d41cb46246e226599c04b2addeea90515a13960fc3` (khớp `docs/model-20-update.md` phần CX-17).
- **ONNX 20 lớp xuất trên máy build** (ngoài Git): `106.349.375` byte, SHA-256 `c4dca6a6fe0cfab44fe2055b3105a62efbbad2fbf56532622761f4010d90da4e` (`0` node `Resize`; tham chiếu Codex `5bbd4eb1...`).
- **Metadata**: `20` lớp ASCII `2..6, E..vuong`, `img_size=224`, `temperature=0.72904913`, `prob_thr=0.97993743`, `dist_thr=0.20655541`.
- **Parity (`audit_unity_recognition.py`)**: `passed=true`, `input_pixels_exact=true`, `all_top1_match=true`, `max_probability_diff=1.153e-5`, `max_distance_diff=5.215e-7`.
- **Kiểm thử**: 25/25 suite EditMode PASS (`AUDIT_FAILURES=0`, `C5_ZombieTextureAndroidOverrides: 694/694`), `Ag31Verify.RunNextButtonSelfTest` `2/2 PASS` (30/30 màn), `FlaggedOneDetectorSelfTest` `55/55 PASS`, `Cd01Verify.RunSelfTest` `0 failures`, `AnimatedZombieGameplayCheck` `EXIT=0`, `AiStrokeGameplayCheck` (20 lớp) `PASSED` (`13/15` top-1, `acceptedCanonical=14`, `digitCorrectTop1=3/4`, `laneCommandsVerified=5`).

## 4. Bản build APK AG-31

- **Tệp**: `unity/Builds/plant-touch-zombie-2026-12-14-ag31.apk` (ngoài Git) — Development Build ARM64 (`PTZ_ANDROID_BUDGET=1`), đóng gói kèm mô hình 20 lớp (`symbol_dinov2s.onnx` + `symbol_dinov2s.meta.json`).
- **Dung lượng**: `214.953.815` byte
- **SHA-256**: `170232B1F867EA9815B26FAD67F6D8968F9F5DD6B138A9BED33ADC0887CE6034`
- **7 APK cũ (AG-22..AG-28)**: đã xác minh SHA-256 nguyên vẹn; `unity\Library\Bee` đã xóa sau build.
