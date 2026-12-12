# Bằng chứng AG-20 (2026-12-13)

- **Unity**: `6000.5.8f1` URP (Intel Iris Xe / Direct3D12, Windows 11 laptop)
- **Nền tảng kiểm chứng**: cả `StandaloneWindows64` và `Android` (chuyển target trong batchmode)
- **Cơ sở mã**: `origin/main` = `87e41e3b6cd26ff241d784d7312f7cbafb9a1d54` + fast-forward `origin/codex/fix-android-budget-test` (`e7747c0`, ngoại lệ `512` cho `olive.png` và `DuckyTube.png` trong `P0FeedbackAndBudgetSelfTest`).
- **Build APK**: `NOT RUN` (`HẬU_ĐÃ_TEST_EDITOR = KHÔNG`).

## 1. Kiểm chứng mặt zombie vuông xám (StandaloneWindows64 vs Android)

**Kết luận (1)**: Lỗi mặt hình chữ nhật xám trên `Basic`, `Conehead`, `Buckethead`, `DuckyTube` trong ảnh AG-19 (`docs/evidence/unity-verify/all_18_zombies_lineup.jpg`) là lỗi **chỉ trên Android** do `ZombieHeadArt.Layer.Image` cắt `Sprite.Create(source.texture, new Rect(origin, size), ...)` theo tọa độ pixel gốc của bản import `512` (`defaultMax=512`), trong khi trước PR #49 Android ép hai ảnh nguồn lớn (`olive.png` `1254×1254`, `DuckyTube.png` `1301×1209`) lên `1024`. **PR #49 (`android.maxTextureSize=512`) đã sửa triệt để** — kiểm chứng bằng mắt trên cả hai build target cho thấy toàn bộ 18 zombie đều có đầu tròn có viền, giống hệt nhau giữa Windows và Android.

- `heads_standalone_6types.jpg` — `Basic`, `Conehead`, `Buckethead`, `DuckyTube` + đối chứng `Pogo`, `Football` trên `StandaloneWindows64` (`olive: 512×512`, `DuckyTube: 512×476`).
- `heads_android_6types.jpg` — cùng 6 loại trên `Android` (`olive: 512×512`, `DuckyTube: 512×476`, `ETC2_RGBA8`).
- `heads_standalone_lineup18.jpg` — đủ 18 zombie trên `StandaloneWindows64`.
- `heads_android_lineup18.jpg` — đủ 18 zombie trên `Android`.

## 2. Quét toàn bộ texture cắt pixel-Rect (`Assets/ZombieAnimation` & `Assets/Resources`)

- Quét `693` texture: phát hiện `21` texture cắt theo pixel-Rect (tất cả thuộc `ZombieHeadArt`; `0` texture dùng `SpriteImportMode.Multiple`).
- `olive.png` và `DuckyTube.png`: `defaultMax=512`, `androidMax=512` (khớp).
- `19` texture còn lại (`Classic` `skull/wide/neck/front/back/dentFront/dentBack`, `Football`, `Gargantuar`, `Snorkel`): `androidMax < defaultMax` về cấu hình (`512 < 2048` hoặc `128 < 2048`), nhưng ảnh nguồn chỉ `512×512` (hoặc `56×63`), nên kích thước thực tế sau import trên Android và Default bằng nhau (`downscales=False`). **0 texture còn lệch kích thước thực tế.**

## 3. Leo tường hồ Map 3-2 (luồng chơi thật + telemetry mỗi 0,1s)

Màn `3-2`, `Time.timeScale = 1`, theo dõi zombie đợt tự nhiên đầu tiên (`Basic`, `lane=1`, `laneY=0.460`, `spawnX=3.950`):

- `t=0.00s` (`wall_f1.jpg`): `x=3.950, y=1.410, dy=+0.950, tiltZ=-14.0, state=climb` (đứng trên đỉnh hàng rào/thang bên phải).
- `t=0.20s` (`wall_f2.jpg`): `x=3.881, y=1.126, dy=+0.666, tiltZ=-11.7, state=climb`.
- `t=0.41s` (`wall_f3.jpg`): `x=3.806, y=0.875, dy=+0.415, tiltZ=-9.3, state=climb`.
- `t=0.60s` (`wall_f4.jpg`): `x=3.738, y=0.698, dy=+0.238, tiltZ=-7.0, state=climb`.
- `t=0.81s` (`wall_f5.jpg`): `x=3.663, y=0.560, dy=+0.100, tiltZ=-4.5, state=climb`.
- `t=1.00s` (`wall_f6.jpg`): `x=3.595, y=0.486, dy=+0.026, tiltZ=-2.3, state=climb`.
- `t=1.20s` (`wall_f7.jpg`): `x=3.527, y=0.464, dy=+0.004, tiltZ=0.0, state=climb`.
- `t=1.50s` (`wall_f8.jpg`): `x=3.417, y=0.460, dy=0.000, tiltZ=0.0, state=walk` (chạm nền làn 1, đi bình thường).
