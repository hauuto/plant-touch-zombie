# Bằng chứng kiểm chứng AG-28 (Sửa hiển thị Dưa Hấu/Nấm trên lá sen, zombie làn 4 và các mục 3a–3f)

- **Ngày thực hiện**: 14/12/2026 (Unity `6000.5.8f1` URP, Windows)
- **Nhánh**: `antigravity/ag28-pool-visual` (tạo từ `origin/antigravity/ag27-calib-fixes` = `a5ffcbe9e2afd553bca023c4b7e8d24d3bce8194`)
- **Commit build APK**: `2019d19864da286f5151574825fb46cf052ff468` (`tree`: `8d301de4967f228c267b8ba7af42d4915157804f`, `unity/`: `15d6800d75ba2bc54c0f7523d50fb269d5e4a3e8`)

## 1. Bảng số đo trước / sau

| Hạng mục | Trước AG-28 | Sau AG-28 | Ghi chú |
|---|---|---|---|
| `MelonPult` L2 `Renderer.bounds` | `X[-4.617..-3.483], Y[-0.492..+0.474]` (tràn sang làn trên & viền đá trái `-4.46`) | **`X[-4.372..-3.725], Y[-0.762..-0.163]`** | Biên `B=0.058, T=0.153, L=0.088`, `|dx|=0.001` — nằm gọn trong băng nước `[-0.82..-0.01]` |
| `MelonPult` L3 `Renderer.bounds` | `X[-4.617..-3.483], Y[-1.302..-0.336]` (giỏ dưa tràn lên pad làn 2) | **`X[-4.390..-3.706], Y[-1.599..-0.962]`** | Biên `B=0.031, T=0.142, L=0.070`, `|dx|=0.002` — nằm gọn trong băng nước `[-1.63..-0.82]` |
| `LobShroom` L2 `Renderer.bounds` | `X[-4.440..-3.660], Y[-0.477..+0.293]` | **`X[-4.398..-3.702], Y[-0.754..-0.119]`** | Biên `B=0.066, T=0.109, L=0.062`, `|dx|=0.000` |
| `LobShroom` L3 `Renderer.bounds` | `X[-4.440..-3.660], Y[-1.287..-0.517]` (mũ nấm tràn lên pad làn 2) | **`X[-4.387..-3.712], Y[-1.598..-0.913]`** | Biên `B=0.032, T=0.093, L=0.073`, `|dx|=0.001` |
| `PoolMapLaneFeetY[4]` | `-2.18` | **`-2.50`** | Làn 0–3 và Map 1, 2, 5 giữ nguyên |
| Độ đè lên nước của zombie thường làn 4 (`zombieTopY - PoolWaterWorldMinY`) | `0.714..0.793 wu` | **`0.394..0.473 wu`** | Giảm `0.320 wu`; thân đứng trên cỏ, chỉ phần đầu chạm nhẹ mép dưới hồ |
| Khoảng cách chân làn 4 tới đáy camera (`16:9` & `2.222:1`) | Map 5: `0.150` (`< 0.20`) | **Map 1–2: `0.250`, Map 3–4: `0.400`, Map 5: `0.200`** | `viewBottom=-2.900`, `viewTop=2.800` (`topMargin=0.200 >= 0.15`) |

## 2. Ảnh bằng chứng `2800×1260` (`docs/evidence/ag28/`) — ĐÃ MỞ XEM TRỰC TIẾP

| Tệp ảnh | Mô tả trực quan đã xác nhận |
|---|---|
| `map3_1_melon_lane3_2800x1260.jpg` | Màn 3-1: Melon-pult trên lá sen làn 3, khung xanh nằm trọn trong nửa dưới hồ, không chạm pad làn 2 trống và không vượt viền đá trái; zombie làn 4 đứng gọn trên cỏ. |
| `map3_1_melon_lane2_2800x1260.jpg` | Màn 3-1: Melon-pult chuyển lên lá sen làn 2, khung xanh nằm trọn trong nửa trên hồ, pad làn 3 trống sạch. |
| `map3_2_melon_lane3_2800x1260.jpg` | Màn 3-2: Melon-pult trên làn 3 vừa khung; kiểm thử bắn trúng zombie cùng làn `hitSameLane=True (hp 2->0)`. |
| `map4_1_shroom_lane3_2800x1260.jpg` | Màn 4-1 (hồ đêm): LobShroom nằm gọn trong 1 lá sen làn 3 (mũ nấm không tràn lên pad làn 2); 5 nút chọn làn `1..5` rõ nét bên trái. |
| `map4_1_shroom_lane2_2800x1260.jpg` | Màn 4-1: sau khi mô phỏng bấm nút `1` và `3`, LobShroom trượt lên làn 2 và nằm gọn trong 1 lá sen làn 2 (`btnCount=5, movedLane=2`). |

## 3. Kiểm thử & Bản build APK AG-28

- **EditMode**: **25/25 suite PASS** (22 suite AG-26 `157/157` + `FrostLaneSelfTest` + `Ag27CalibVerify` `3/3` + `Ag28PoolVisualVerify` `4/4`), `C5_ZombieTextureAndroidOverrides: 694/694`, `AUDIT_FAILURES=0`.
- **PlayMode**: `Ag28PoolVisualVerify.RunCapture` (`EXIT=0`, `consoleErrors=0`), `AiStrokeGameplayCheck` (`PASSED`, `13/15` top-1, `laneCommandsVerified=5`), `AnimatedZombieGameplayCheck` (`EXIT=0`), `Ag26VyxVerify` (`EXIT=0`, `consoleErrors=0`).
- **APK AG-28**: `unity/Builds/plant-touch-zombie-2026-12-14-ag28.apk` (ngoài Git) — Development Build ARM64 (`PTZ_ANDROID_BUDGET=1`), `202.980.263` byte, SHA-256 `3E14B608558808B4233F3CF609C50D9AB34E7F093FFAF4CFEE734BD8E7B9E332`, build từ commit `2019d19864da286f5151574825fb46cf052ff468` (`unity/` = `15d6800d75ba2bc54c0f7523d50fb269d5e4a3e8`). 6 APK cũ (AG-22..AG-27) đã xác minh SHA-256 nguyên vẹn.
