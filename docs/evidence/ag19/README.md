# AG-19 Final Verification Evidence (New Rig System on `main 0835326`)

Ảnh chụp thực tế từ Play Mode (`Time.timeScale = 1.0`, Intel Iris Xe / Direct3D12) bằng `unity/Assets/Editor/FinalVerifyCapture.cs` trên hệ rig zombie mới (`RigZombieView` + `AnimatedZombieView` + `Snorkel` submerged).

## Số đo sương Map 4 (4a — thang 0–255, bật vs tắt trên luồng chơi thật)
- **4-4 Gameplay fog**: `16:9` (`left60 = +0.74`, `right40 = +80.17`); `2200×1000` (`left60 = +0.76`, `right40 = +80.25`) — ĐẠT (`right >= 25`, `left < 3`).
- **4-2 Decorative mist** (nâng `DecorativeFogAlpha = 0.21f`, `Layer2 = 0.11f`): `16:9` (`left60 = +0.34`, `right40 = +38.48`); `2200×1000` (`left60 = +0.35`, `right40 = +38.51`) — ĐẠT (`30..45`, nhìn rõ trên cỏ/hồ, ký hiệu đọc nét 100%).
- **4b Chặn bắn zombie ẩn ký hiệu trên rig**: `[T4B_RIG_FOG_TARGET] InFog x=2.71 sym=square visible=False hp=2->2 pending=0 mistakes=0->1`.

## Số đo tài nguyên THAY THẾ trong Unity Editor (Việc 6 — KHÔNG phải FPS điện thoại)
- **Màn 3-3** (`activeZombies = 27`, 900 frame): `avgFrameMs = 16.92 ms`, `p99FrameMs = 16.91 ms`, `Texture Memory = 283.3 MB`.
- **Màn 3-5** (`activeZombies = 28`, 901 frame): `avgFrameMs = 16.70 ms`, `p99FrameMs = 16.93 ms`, `Texture Memory = 283.3 MB`.

## Danh sách nhóm ảnh
- **`docs/evidence/unity-verify/`**: `all_18_zombies_lineup.jpg`, `floating_symbols_8types.jpg`, `snorkel_surface_vs_submerged.jpg`, và `zombies_18/z01_Basic.jpg` .. `z18_BossZomboss.jpg` (18/18 zombie, `0` lỗi Console).
- **`docs/evidence/ag19/`**:
  - Sương Map 4: `fog_4-4_{16x9,22x10}_on.jpg`, `fog_4-4_22x10_off.jpg`, `fog_4-2_{16x9,22x10}_on.jpg`, `fog_4-2_22x10_off.jpg`.
  - Giáp rớt trên rig: `armor_{conehead,buckethead,screendoor}_{before,dropping,after}.jpg`.
  - Mái nhà & leo tường hồ trên rig: `roof_5-5_rigs_3x.jpg`, `wall_3-2_f1_start.jpg`, `wall_3-2_f2_mid.jpg`, `wall_3-2_f3_landed.jpg`.
  - Giao diện (Việc 5): `ui_main_menu.jpg`, `ui_level_select.jpg`, `ui_picker_{5-5,3-5}_{16x9,20x9}.jpg`, `ui_hud_gameplay.jpg`, `ui_victory.jpg`, `ui_gameover.jpg`.
